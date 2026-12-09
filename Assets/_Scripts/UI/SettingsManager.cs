using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SettingsManager
{
    private const string KeyMaster = "Settings_MasterVolume";
    private const string KeyMusic = "Settings_MusicVolume";
    private const string KeySfx = "Settings_SfxVolume";
    private const string KeyFullscreen = "Settings_Fullscreen";

    public const float DefaultMasterVolume = 1f;
    public const float DefaultMusicVolume = 0.8f;
    public const float DefaultSfxVolume = 1f;
    public const bool DefaultFullscreen = true;

    private static bool initialized;
    private static readonly Dictionary<int, float> baseVolumes = new Dictionary<int, float>();

    public static float MasterVolume { get; private set; } = DefaultMasterVolume;
    public static float MusicVolume { get; private set; } = DefaultMusicVolume;
    public static float SfxVolume { get; private set; } = DefaultSfxVolume;
    public static bool IsFullscreen { get; private set; } = DefaultFullscreen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        EnsureInitialized();
        ApplyAudioToActiveScene();
    }

    public static void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMaster, DefaultMasterVolume));
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusic, DefaultMusicVolume));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfx, DefaultSfxVolume));
        IsFullscreen = PlayerPrefs.GetInt(KeyFullscreen, DefaultFullscreen ? 1 : 0) == 1;

        AudioListener.volume = MasterVolume;
        Screen.fullScreen = IsFullscreen;

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    public static void SetMasterVolume(float value)
    {
        EnsureInitialized();
        MasterVolume = Mathf.Clamp01(value);
        AudioListener.volume = MasterVolume;
        PlayerPrefs.SetFloat(KeyMaster, MasterVolume);
        PlayerPrefs.Save();
    }

    public static void SetMusicVolume(float value)
    {
        EnsureInitialized();
        MusicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
        PlayerPrefs.Save();
        ApplyAudioToActiveScene();
    }

    public static void SetSfxVolume(float value)
    {
        EnsureInitialized();
        SfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(KeySfx, SfxVolume);
        PlayerPrefs.Save();
        ApplyAudioToActiveScene();
    }

    public static void SetFullscreen(bool fullscreen)
    {
        EnsureInitialized();
        IsFullscreen = fullscreen;
        Screen.fullScreen = IsFullscreen;
        PlayerPrefs.SetInt(KeyFullscreen, IsFullscreen ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void ResetToDefaults()
    {
        EnsureInitialized();
        MasterVolume = DefaultMasterVolume;
        MusicVolume = DefaultMusicVolume;
        SfxVolume = DefaultSfxVolume;
        IsFullscreen = DefaultFullscreen;

        PlayerPrefs.SetFloat(KeyMaster, MasterVolume);
        PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
        PlayerPrefs.SetFloat(KeySfx, SfxVolume);
        PlayerPrefs.SetInt(KeyFullscreen, IsFullscreen ? 1 : 0);
        PlayerPrefs.Save();

        AudioListener.volume = MasterVolume;
        Screen.fullScreen = IsFullscreen;
        ApplyAudioToActiveScene();
    }

    public static void ApplyAudioToActiveScene()
    {
        AudioListener.volume = MasterVolume;
        AudioSource[] sources = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (AudioSource source in sources)
        {
            if (source == null || UIAudioPlayer.IsPersistentSource(source)) continue;

            int id = source.GetInstanceID();
            if (!baseVolumes.TryGetValue(id, out float baseVol))
            {
                baseVol = source.volume > 0f ? source.volume : 1f;
                baseVolumes[id] = baseVol;
            }

            bool isMusic = IsMusicSource(source);
            source.volume = baseVol * (isMusic ? MusicVolume : SfxVolume);
        }
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        baseVolumes.Clear();
        ApplyAudioToActiveScene();
    }

    private static bool IsMusicSource(AudioSource source)
    {
        if (source.loop) return true;
        string n = source.gameObject.name;
        return n.IndexOf("music", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("bgm", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
