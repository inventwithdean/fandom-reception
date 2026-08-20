using Live2D.Cubism.Framework;
using Live2D.Cubism.Framework.MouthMovement;
using UnityEngine;

public class Live2DLipSync : MonoBehaviour
{
    public OmniVoiceStreamer voiceStreamer;
    public CubismMouthController mouthController;

    [Header("Lip Sync Settings")]
    public float sensitivity = 7.0f;
    public float smoothness = 20.0f;
    public float noiseGate = 0.01f;
    private float[] sampleData = new float[256];
    private float currentMouthOpening = 0f;



    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (voiceStreamer == null) voiceStreamer = GetComponent<OmniVoiceStreamer>();
        if (mouthController != null)
        {
            mouthController.BlendMode = CubismParameterBlendMode.Override;
        }
    }

    // Update is called once per frame
    void Update()
    {
        if (mouthController == null || voiceStreamer == null) return;

        float targetOpening = 0f;

        if (voiceStreamer.isSpeaking)
        {
            float rms = voiceStreamer.CurrentVolume;
            if (rms > noiseGate)
            {
                targetOpening = Mathf.Clamp01((rms - noiseGate) * sensitivity);
            }
        }

        currentMouthOpening = Mathf.Lerp(currentMouthOpening, targetOpening, Time.deltaTime * smoothness);
        mouthController.MouthOpening = currentMouthOpening;
    }
}
