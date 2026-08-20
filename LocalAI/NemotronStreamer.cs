using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

public class NemotronStreamer : MonoBehaviour
{
    public GameObject recordingIndicatorUI;

    public string serverUrl = "http://127.0.0.1:8081/v1/audio/transcriptions/live";
    public string modelName = "nemotron-streaming";
    public string language = "en-US";

    public int sampleRate = 16000;

    private HttpClient httpClient;
    private CancellationTokenSource cts;

    private bool isRecording = false;
    private AudioClip micClip;
    private int lastMicPosition = 0;

    private BlockingCollection<byte[]> audioQueue;
    private List<float> sampleBuffer = new List<float>();

    private string currentTranscript = "";
    public event Action<string> OnTranscriptionComplete;

    private class ASREvent
    {
        public string type;
        public string delta;
        public string text;
    }

    private class ChunkedAudioContent : HttpContent
    {
        private readonly BlockingCollection<byte[]> _queue;

        public ChunkedAudioContent(BlockingCollection<byte[]> queue)
        {
            _queue = queue;
        }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context)
        {
            foreach (var chunk in _queue.GetConsumingEnumerable())
            {
                await stream.WriteAsync(chunk, 0, chunk.Length);
                await stream.FlushAsync();
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = -1;
            return false;
        }
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        httpClient = new HttpClient();
        httpClient.Timeout = Timeout.InfiniteTimeSpan;
        if (recordingIndicatorUI != null)
        {
            recordingIndicatorUI.SetActive(false);
        }
    }

    // Update is called once per frame
    void Update()
    {
        if (Keyboard.current != null)
        {
            if (Keyboard.current.vKey.wasPressedThisFrame)
            {
                StartRecording();
            }
            if (Keyboard.current.vKey.wasReleasedThisFrame)
            {
                StopRecording();
            }
        }

        if (isRecording)
        {
            ProcessMicrophoneData();
        }
    }

    private void StartRecording()
    {
        if (Microphone.devices.Length == 0)
        {
            Debug.LogError("No microphone detected!");
            return;
        }

        // Debug.Log("Recording started. Speak now...");

        currentTranscript = "";
        isRecording = true;
        sampleBuffer.Clear();
        audioQueue = new BlockingCollection<byte[]>();

        cts = new CancellationTokenSource();

        micClip = Microphone.Start(null, true, 10, sampleRate);
        lastMicPosition = Microphone.GetPosition(null);

        if (recordingIndicatorUI != null)
        {
            recordingIndicatorUI.SetActive(true);
        }

        _ = StreamAudioToServerAsync(cts.Token);
    }

    private void StopRecording()
    {
        if (!isRecording) return;
        // Debug.Log("Recording stopped. Sending remaining audio and waiting for transcript...");

        ProcessMicrophoneData();

        isRecording = false;
        Microphone.End(null);

        if (recordingIndicatorUI != null)
        {
            recordingIndicatorUI.SetActive(false);
        }

        int neededSamples = sampleRate - sampleBuffer.Count;
        for (int i = 0; i < neededSamples; i++)
        {
            sampleBuffer.Add(0f);
        }
        audioQueue.Add(ConvertToPCM(sampleBuffer.ToArray()));
        sampleBuffer.Clear();

        // Debug.Log("Sent final padded audio chunk to flush the AI model.");

        audioQueue.CompleteAdding();
    }

    private void ProcessMicrophoneData()
    {
        int pos = Microphone.GetPosition(null);
        if (pos < 0 || pos == lastMicPosition) return;

        int sampleCount = pos - lastMicPosition;
        if (sampleCount < 0) sampleCount += micClip.samples;

        float[] data = new float[sampleCount];
        micClip.GetData(data, lastMicPosition);
        lastMicPosition = pos;

        sampleBuffer.AddRange(data);

        while (sampleBuffer.Count >= sampleRate)
        {
            float[] chunk = sampleBuffer.GetRange(0, sampleRate).ToArray();
            sampleBuffer.RemoveRange(0, sampleRate);
            audioQueue.Add(ConvertToPCM(chunk));
            // Debug.Log("Sent 1-second audio chunk.");
        }
    }

    private byte[] ConvertToPCM(float[] samples)
    {
        byte[] pcm = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short val = (short)(Mathf.Clamp(samples[i], -1f, 1f) * 32767f);
            byte[] bytes = BitConverter.GetBytes(val);
            pcm[i * 2] = bytes[0];
            pcm[i * 2 + 1] = bytes[1];
        }
        return pcm;
    }

    private async Task StreamAudioToServerAsync(CancellationToken token)
    {
        string requestUrl = $"{serverUrl}?model={modelName}&sample_rate={sampleRate}&channels=1&sample_format=s16le&language={language}";
        await Task.Run(async () =>
        {
            try
            {
                using (var request = new HttpRequestMessage(HttpMethod.Post, requestUrl))
                {
                    request.Headers.ExpectContinue = false;
                    request.Headers.TransferEncodingChunked = true;
                    request.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("text/event-stream"));
                    request.Content = new ChunkedAudioContent(audioQueue);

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

                                if (line.StartsWith("data:"))
                                {
                                    string dataStr = line.Substring(5).Trim();
                                    if (dataStr == "[DONE]")
                                    {
                                        // Debug.Log("Stream [DONE]");
                                        break;
                                    }

                                    ASREvent asrEvent = JsonUtility.FromJson<ASREvent>(dataStr);
                                    if (asrEvent != null)
                                    {
                                        if (asrEvent.type == "transcript.text.delta")
                                        {
                                            currentTranscript += asrEvent.delta;
                                            // Debug.Log($"<color=yellow>Delta:</color> {currentTranscript}");

                                        }
                                        else if (asrEvent.type == "transcript.text.done")
                                        {
                                            Debug.Log($"<color=green>Final Transcript:</color> {asrEvent.text}");
                                            OnTranscriptionComplete?.Invoke(asrEvent.text);
                                        }
                                        else if (asrEvent.type == "error")
                                        {
                                            Debug.LogError("ASR Server Error!");
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (TaskCanceledException)
            {
                Debug.Log("ASR Stream canceled.");
            }
            catch (Exception e)
            {
                Debug.LogError($"ASR Stream error: {e.Message}");
            }

        }, token);


    }

    void OnDestroy()
    {
        if (isRecording)
        {
            Microphone.End(null);
        }
        if (audioQueue != null && !audioQueue.IsAddingCompleted)
        {
            audioQueue.CompleteAdding();
            audioQueue.Dispose();
        }
        if (cts != null)
        {
            cts.Cancel();
            cts.Dispose();
        }
    }
}
