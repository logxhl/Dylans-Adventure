using UnityEngine;

/// <summary>
/// Persists how many levels the player has cleared (PlayerPrefs) and answers which stages are unlocked.
/// Level N+1 unlocks after Level N is cleared (boss defeated).
/// </summary>
public static class LevelProgress
{
    private const string ClearedCountKey = "LevelProgress.ClearedCount";

    private static readonly string[] levelScenes =
    {
        SceneLoader.Level1SceneName,
        SceneLoader.Level2SceneName,
        SceneLoader.Level3SceneName
    };

    public static int LevelCount => levelScenes.Length;

    /// <summary>Number of levels cleared in order (0..LevelCount).</summary>
    public static int ClearedCount => Mathf.Clamp(PlayerPrefs.GetInt(ClearedCountKey, 0), 0, LevelCount);

    public static bool AllCleared => ClearedCount >= LevelCount;

    /// <summary>Index of the level PLAY should start: the first uncleared one, or Level 1 once all are cleared.</summary>
    public static int NextLevelIndex => AllCleared ? 0 : ClearedCount;

    public static string GetSceneName(int index)
    {
        return index >= 0 && index < LevelCount ? levelScenes[index] : levelScenes[0];
    }

    public static int IndexOf(string sceneName)
    {
        for (int i = 0; i < levelScenes.Length; i++)
        {
            if (string.Equals(levelScenes[i], sceneName, System.StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    public static bool IsUnlocked(int index) => index >= 0 && index < LevelCount && index <= ClearedCount;

    public static bool IsCleared(int index) => index >= 0 && index < ClearedCount;

    /// <summary>Records that the given level scene was cleared, unlocking the next one.</summary>
    public static void MarkCleared(string sceneName)
    {
        int index = IndexOf(sceneName);
        if (index < 0 || index + 1 <= ClearedCount)
            return;

        PlayerPrefs.SetInt(ClearedCountKey, index + 1);
        PlayerPrefs.Save();
    }

    public static void ResetProgress()
    {
        PlayerPrefs.DeleteKey(ClearedCountKey);
        PlayerPrefs.Save();
    }
}
