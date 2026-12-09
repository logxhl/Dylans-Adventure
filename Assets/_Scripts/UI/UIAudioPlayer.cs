using UnityEngine;

/// <summary>
/// Persistent 2D AudioSource for UI clicks and popup SFX so sounds are never cut off
/// when a button immediately triggers a scene load (PLAY, NEXT LEVEL, REPLAY, HOME, etc.).
/// </summary>
public class UIAudioPlayer : MonoBehaviour
{
    private static UIAudioPlayer instance;
    private AudioSource source;

    public static bool IsPersistentSource(AudioSource audioSource)
    {
        return instance != null && instance.source == audioSource;
    }

    public static void Play(AudioClip clip, float volumeScale = 0.75f, AudioSource fallbackSource = null)
    {
        if (clip == null) return;

        SettingsManager.EnsureInitialized();
        float finalVolume = Mathf.Clamp01(volumeScale) * SettingsManager.SfxVolume;
        if (finalVolume <= 0.0001f) return;

        AudioSource target = EnsureInstance();
        if (target != null)
        {
            target.volume = 1f;
            target.PlayOneShot(clip, finalVolume);
        }
        else if (fallbackSource != null)
        {
            fallbackSource.PlayOneShot(clip, finalVolume);
        }
    }

    private static AudioSource EnsureInstance()
    {
        if (!Application.isPlaying)
            return null;

        if (instance == null)
        {
            GameObject go = new GameObject("UIAudioPlayer");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<UIAudioPlayer>();
            instance.source = go.AddComponent<AudioSource>();
            instance.source.playOnAwake = false;
            instance.source.loop = false;
            instance.source.spatialBlend = 0f;
            instance.source.ignoreListenerPause = true;
            instance.source.volume = 1f;
        }

        return instance.source;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }
}
