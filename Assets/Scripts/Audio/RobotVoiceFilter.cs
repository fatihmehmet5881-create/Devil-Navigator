using System;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class RobotVoiceFilter : MonoBehaviour
{
    [Header("Ring Modulator (Metallic Robot Tone)")]
    [Range(0f, 1f)] [SerializeField] private float ringModMix = 0.65f;
    [Range(20f, 160f)] [SerializeField] private float ringModFrequency = 55f;

    [Header("Bitcrusher (Digital Glitch / Lo-Fi)")]
    [Range(0f, 1f)] [SerializeField] private float bitcrushMix = 0.35f;
    [Range(3, 12)] [SerializeField] private int bitDepth = 6;
    [Range(1, 16)] [SerializeField] private int downsampleFactor = 4;

    [Header("Master Wet/Dry")]
    [Range(0f, 1f)] [SerializeField] private float overallEffectMix = 0.85f;

    private double sampleRate = 48000.0;
    private double phase = 0.0;
    private int holdCounter = 0;
    private readonly float[] heldSamples = new float[8];

    void Awake()
    {
        if (AudioSettings.outputSampleRate > 0)
        {
            sampleRate = AudioSettings.outputSampleRate;
        }
    }

    void OnAudioFilterRead(float[] data, int channels)
    {
        if (overallEffectMix <= 0.001f || channels <= 0) return;

        double phaseIncrement = (2.0 * Math.PI * ringModFrequency) / sampleRate;
        float quantizeLevels = Mathf.Pow(2f, bitDepth) - 1f;
        int step = Mathf.Max(1, downsampleFactor);
        int safeChannels = Mathf.Min(channels, heldSamples.Length);

        for (int i = 0; i < data.Length; i += channels)
        {
            float mod = (float)Math.Sin(phase);
            phase += phaseIncrement;
            if (phase >= 2.0 * Math.PI) phase -= 2.0 * Math.PI;

            bool updateHold = (holdCounter == 0);
            holdCounter++;
            if (holdCounter >= step) holdCounter = 0;

            for (int c = 0; c < safeChannels; c++)
            {
                float dry = data[i + c];
                float processed = dry;

                // 1. Ring Modulation
                if (ringModMix > 0.001f)
                {
                    float ringed = processed * mod;
                    processed = Mathf.Lerp(processed, ringed, ringModMix);
                }

                // 2. Downsample + Bitcrush
                if (bitcrushMix > 0.001f)
                {
                    if (updateHold)
                    {
                        heldSamples[c] = Mathf.Round(processed * quantizeLevels) / quantizeLevels;
                    }
                    processed = Mathf.Lerp(processed, heldSamples[c], bitcrushMix);
                }

                data[i + c] = Mathf.Lerp(dry, processed, overallEffectMix);
            }
        }
    }
}