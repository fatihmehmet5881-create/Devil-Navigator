using UnityEngine;
using UnityEngine.Audio;

public static class GameSettingsManager
{
    public const string MasterVolKey = "Settings_MasterVol";
    public const string MusicVolKey = "Settings_MusicVol";
    public const string SfxVolKey = "Settings_SfxVol";
    public const string SensitivityKey = "Settings_Sensitivity";

    public const string MasterParam = "MasterVol";
    public const string MusicParam = "MusicVol";
    public const string SfxParam = "SfxVol";

    public static float MasterVolume => PlayerPrefs.GetFloat(MasterVolKey, 0.75f);
    public static float MusicVolume => PlayerPrefs.GetFloat(MusicVolKey, 0.75f);
    public static float SfxVolume => PlayerPrefs.GetFloat(SfxVolKey, 0.75f);
    public static float SensitivityMultiplier => PlayerPrefs.GetFloat(SensitivityKey, 1.0f);

    public static void ApplyAllAudioSettings(AudioMixer mixer)
    {
        if (mixer == null) return;

        ApplyVolume(mixer, MasterParam, MasterVolume);
        ApplyVolume(mixer, MusicParam, MusicVolume);
        ApplyVolume(mixer, SfxParam, SfxVolume);
    }

    public static void ApplyVolume(AudioMixer mixer, string paramName, float sliderVal)
    {
        if (mixer == null) return;

        float clamped = Mathf.Clamp(sliderVal, 0.0001f, 1f);
        float db = sliderVal <= 0.001f ? -80f : Mathf.Log10(clamped) * 20f;
        mixer.SetFloat(paramName, db);
    }
}