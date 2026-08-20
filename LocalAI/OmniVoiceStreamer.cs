using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class OmniVoiceStreamer : MonoBehaviour
{
    public string serverUrl = "http://127.0.0.1:8080/v1/audio/speech";
    public string modelName = "omnivoice-streaming";
    public string voice = "emily";

    public int sampleRate = 24000;

    #region Events & State
    public event Action OnSpeechStarted;
    public event Action OnSpeechFinished;
    public bool isSpeaking { get; private set; } = false;
    private volatile bool isStreamReceiving = false;
    private float silenceTimer = 0f;
    #endregion

    private AudioSource audioSource;
    private HttpClient httpClient;
    private CancellationTokenSource cts;

    private ConcurrentQueue<float> audioQueue = new ConcurrentQueue<float>();

    // Variables for audio resampling
    private float lastSample = 0f;
    private float currentSample = 0f;
    private double phase = 0.0;
    private double phaseIncrement;

    public float CurrentVolume { get; private set; }


    [Serializable]
    private class TTSOptions
    {
        public int text_chunk_size;
        public string text_chunk_mode;
    }

    [Serializable]
    private class TTSRequest
    {
        public string model;
        public string input;
        public string response_format;
        public string stream_format;
        public string voice;
        public TTSOptions options;
    }

    [Serializable]
    private class SSEPayload
    {
        public string audio;
    }


    void Awake()
    {
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 1;
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        httpClient = new HttpClient();

        phaseIncrement = (double)sampleRate / AudioSettings.outputSampleRate;

        audioSource.clip = AudioClip.Create("StreamingDummy", sampleRate, 1, sampleRate, true);
        audioSource.loop = true;
        audioSource.Play();

        // Speak("Wait. What the fuck was that? Is that...Is that soldier boy?");
        // Speak("You hit the nail on the head! The issue is exactly how OnAudioFilterRead interacts with Unity's audio engine. When you use OnAudioFilterRead, you are injecting audio directly into Unity's master DSP (Digital Signal Processing) pipeline. This pipeline runs at the project's global sample rate—usually 48000 Hz or 44100 Hz (AudioSettings.outputSampleRate). Because OmniVoice gives you 24000 Hz audio, and you are feeding it directly into a 48000 Hz pipeline one sample at a time, Unity consumes the audio twice as fast. This results in the voice playing at double speed and pitching up an entire octave.");
    }

    public void Speak(string text)
    {
        if (cts != null)
        {
            cts.Cancel();
            cts.Dispose();
        }

        lastSample = 0f;
        currentSample = 0f;
        phase = 0.0;

        while (audioQueue.TryDequeue(out _)) { }
        isSpeaking = true;
        isStreamReceiving = true;
        silenceTimer = 0f;

        OnSpeechStarted?.Invoke();

        cts = new CancellationTokenSource();
        _ = StreamAudioAsync(text, cts.Token);
    }

    public async Task WaitForSpeechToEndAsync()
    {
        while (isSpeaking)
        {
            await Task.Yield();
        }
    }

    private async Task StreamAudioAsync(string text, CancellationToken token)
    {
        var requestObj = new TTSRequest
        {
            model = modelName,
            input = text,
            response_format = "pcm",
            stream_format = "sse",
            voice = voice,
            options = new TTSOptions
            {
                text_chunk_size = 160,
                text_chunk_mode = "tag_aware"
            }
        };

        string jsonBody = JsonUtility.ToJson(requestObj);

        await Task.Run(async () =>
        {
            try
            {
                using (var request = new HttpRequestMessage(HttpMethod.Post, serverUrl))
                {
                    request.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("text/event-stream"));
                    request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

                    using (var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token))
                    {
                        response.EnsureSuccessStatusCode();
                        using (var stream = await response.Content.ReadAsStreamAsync())
                        using (var reader = new StreamReader(stream))
                        {
                            while (!reader.EndOfStream && !token.IsCancellationRequested)
                            {
                                string line = await reader.ReadLineAsync();
                                if (string.IsNullOrWhiteSpace(line)) continue;

                                if (line.StartsWith("data: "))
                                {
                                    string dataStr = line.Substring(6).Trim();
                                    if (dataStr == "[DONE]") break;

                                    SSEPayload payload = JsonUtility.FromJson<SSEPayload>(dataStr);
                                    if (payload != null && !string.IsNullOrEmpty(payload.audio))
                                    {
                                        byte[] pcm16data = Convert.FromBase64String(payload.audio);
                                        ProcessPCM(pcm16data);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (TaskCanceledException)
            {
                Debug.Log("TTS Stream canceled.");
            }
            catch (Exception e)
            {
                Debug.LogError($"TTS Stream error: {e.Message}");
            }
            finally
            {
                isStreamReceiving = false;
            }
        }, token);


    }

    private void ProcessPCM(byte[] pcmBytes)
    {
        int sampleCount = pcmBytes.Length / 2;

        for (int i = 0; i < sampleCount; i++)
        {
            short sample = BitConverter.ToInt16(pcmBytes, i * 2);
            float floatSample = sample / 32768f;

            audioQueue.Enqueue(floatSample);
        }
    }

    void OnAudioFilterRead(float[] data, int channels)
    {
        float sum = 0f;
        for (int i = 0; i < data.Length; i += channels)
        {
            while (phase >= 1.0)
            {
                lastSample = currentSample;
                if (audioQueue.TryDequeue(out float nextSample))
                {
                    currentSample = nextSample;
                }
                else
                {
                    currentSample = 0f;
                }
                phase -= 1.0;
            }

            float outSample = Mathf.Lerp(lastSample, currentSample, (float)phase);

            phase += phaseIncrement;

            for (int c = 0; c < channels; c++)
            {
                data[i + c] = outSample;
            }

            sum += outSample * outSample;
        }
        CurrentVolume = Mathf.Sqrt(sum / (data.Length / channels));
    }

    void Update()
    {
        if (isSpeaking && !isStreamReceiving && audioQueue.IsEmpty)
        {
            silenceTimer += Time.deltaTime;

            if (silenceTimer > 0.05f)
            {
                isSpeaking = false;
                silenceTimer = 0f;
                Debug.Log("<color=lime>Speech playback finished.</color>");
                OnSpeechFinished?.Invoke();
            }
        }
    }

    void OnDestroy()
    {
        if (cts != null)
        {
            cts.Cancel();
            cts.Dispose();
        }
        httpClient?.Dispose();
    }


}
