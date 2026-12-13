using System;
using UnityEngine;

// Player settings shared by every scene: music and sound volume, camera style, sky and graphics quality.
// Values are saved in PlayerPrefs and loaded automatically before the first scene starts.
public static class GameSettings
{
    // Cinematic = all camera effects (lag, tilt, FOV, drift look). Classic = simple camera behind the car.
    public enum CameraMode
    {
        Cinematic = 0,
        Classic = 1
    }

    private const string MusicKey = "MusicVolume";
    private const string SoundKey = "SoundVolume";
    private const string QualityKey = "QualityLevel";
    private const string CameraKey = "CameraMode";
    private const string SkyKey = "SkyIndex";

    // Names shown in the settings. The order must match the presets in SkyController.
    public static readonly string[] SkyNames = { "SUNSET", "DAY", "MORNING", "NIGHT", "STARS" };
    private const float DefaultMusicVolume = 0.8f;
    private const float DefaultSoundVolume = 0.8f;

    // Fired after any setting changes.
    public static event Action Changed;

    // 0..1
    public static float MusicVolume { get; private set; } = DefaultMusicVolume;

    // 0..1, for car sounds and ambience.
    public static float SoundVolume { get; private set; } = DefaultSoundVolume;

    public static CameraMode CurrentCameraMode { get; private set; } = CameraMode.Cinematic;

    public static int SkyIndex { get; private set; }

    public static string SkyName => SkyNames[SkyIndex];

    public static string CameraModeName => CurrentCameraMode == CameraMode.Cinematic ? "CINEMATIC" : "CLASSIC";

    // Index in Project Settings > Quality. The list goes from best (top, index 0) to worst (bottom),
    // like in Unity's HDRP template: High Fidelity, Balanced, Performant.
    public static int QualityLevel => QualitySettings.GetQualityLevel();

    // Name of the current quality level, as written in Project Settings > Quality.
    public static string QualityName => QualitySettings.names[QualityLevel];

    public static bool IsHighestQuality => QualityLevel <= 0;
    public static bool IsLowestQuality => QualityLevel >= QualitySettings.names.Length - 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Load()
    {
        MusicVolume = PlayerPrefs.GetFloat(MusicKey, DefaultMusicVolume);
        SoundVolume = PlayerPrefs.GetFloat(SoundKey, DefaultSoundVolume);
        CurrentCameraMode = (CameraMode)Mathf.Clamp(PlayerPrefs.GetInt(CameraKey, 0), 0, 1);
        SkyIndex = Mathf.Clamp(PlayerPrefs.GetInt(SkyKey, 0), 0, SkyNames.Length - 1);

        int savedQuality = PlayerPrefs.GetInt(QualityKey, -1);
        if (savedQuality >= 0 && savedQuality < QualitySettings.names.Length) QualitySettings.SetQualityLevel(savedQuality, true);
    }

    public static void SetMusicVolume(float volume)
    {
        MusicVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(MusicKey, MusicVolume);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void SetSoundVolume(float volume)
    {
        SoundVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(SoundKey, SoundVolume);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // step = -1 or +1. There are only two modes, so both arrows simply switch to the other one.
    public static void ChangeCameraMode(int step)
    {
        int count = 2;
        int value = ((int)CurrentCameraMode + step + count) % count;

        CurrentCameraMode = (CameraMode)value;
        PlayerPrefs.SetInt(CameraKey, value);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // step = -1 or +1. Goes around in a circle: after STARS comes SUNSET again.
    public static void ChangeSky(int step)
    {
        int count = SkyNames.Length;
        SkyIndex = (SkyIndex + step + count) % count;

        PlayerPrefs.SetInt(SkyKey, SkyIndex);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // step = -1 (lower quality) or +1 (higher quality). Stops at the best and the worst level.
    // Better quality = smaller index, because the best level is at the top of the list.
    public static void ChangeQuality(int step)
    {
        int level = Mathf.Clamp(QualityLevel - step, 0, QualitySettings.names.Length - 1);
        if (level == QualityLevel) return;

        QualitySettings.SetQualityLevel(level, true);
        PlayerPrefs.SetInt(QualityKey, level);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}
