using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SceneLoader
{
    public const string LoadingSceneName = "LoadingScene";
    public const string HomeSceneName = "HomeScene";
    public const string Level1SceneName = "SampleScene";
    public const string Level2SceneName = "Level2";
    public const string Level3SceneName = "Level3";

    public static string TargetSceneName { get; private set; }
    public static string TargetStageLabel { get; private set; }
    public static string TargetStatusMessage { get; private set; }

    public static void LoadScene(string sceneName, string stageLabel = null, string statusMessage = null)
    {
        if (string.IsNullOrEmpty(sceneName) ||
            string.Equals(sceneName, LoadingSceneName, System.StringComparison.OrdinalIgnoreCase))
        {
            sceneName = ResolveDefaultStartScene();
        }

        TargetSceneName = sceneName;
        TargetStageLabel = string.IsNullOrEmpty(stageLabel) ? GetDefaultStageLabel(sceneName) : stageLabel;
        TargetStatusMessage = string.IsNullOrEmpty(statusMessage) ? GetDefaultStatusMessage(sceneName) : statusMessage;

        if (IsSceneInBuildSettings(LoadingSceneName))
        {
            SceneManager.LoadScene(LoadingSceneName);
        }
        else
        {
            SceneManager.LoadScene(ResolveTargetScene());
        }
    }

    public static void LoadSceneByBuildIndex(int buildIndex, string stageLabel = null, string statusMessage = null)
    {
        if (buildIndex < 0 || buildIndex >= SceneManager.sceneCountInBuildSettings)
        {
            LoadScene(ResolveDefaultStartScene(), stageLabel, statusMessage);
            return;
        }

        string scenePath = SceneUtility.GetScenePathByBuildIndex(buildIndex);
        string sceneName = Path.GetFileNameWithoutExtension(scenePath);
        LoadScene(sceneName, stageLabel, statusMessage);
    }

    public static string ResolveTargetScene()
    {
        if (!string.IsNullOrEmpty(TargetSceneName) && IsSceneInBuildSettings(TargetSceneName))
            return TargetSceneName;

        return ResolveDefaultStartScene();
    }

    public static string ResolveStageLabel()
    {
        if (!string.IsNullOrEmpty(TargetStageLabel))
            return TargetStageLabel;

        return GetDefaultStageLabel(ResolveTargetScene());
    }

    public static string ResolveStatusMessage()
    {
        if (!string.IsNullOrEmpty(TargetStatusMessage))
            return TargetStatusMessage;

        return GetDefaultStatusMessage(ResolveTargetScene());
    }

    public static void ClearTarget()
    {
        TargetSceneName = null;
        TargetStageLabel = null;
        TargetStatusMessage = null;
    }

    public static bool IsSceneInBuildSettings(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
            return false;

        int count = SceneManager.sceneCountInBuildSettings;
        for (int i = 0; i < count; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            if (string.Equals(Path.GetFileNameWithoutExtension(path), sceneName, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static string ResolveDefaultStartScene()
    {
        if (IsSceneInBuildSettings(HomeSceneName))
            return HomeSceneName;

        if (IsSceneInBuildSettings(Level1SceneName))
            return Level1SceneName;

        int count = SceneManager.sceneCountInBuildSettings;
        for (int i = 0; i < count; i++)
        {
            string name = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
            if (!string.Equals(name, LoadingSceneName, System.StringComparison.OrdinalIgnoreCase))
                return name;
        }

        return Level1SceneName;
    }

    private static string GetDefaultStageLabel(string sceneName)
    {
        if (string.Equals(sceneName, HomeSceneName, System.StringComparison.OrdinalIgnoreCase))
            return "NEXT: HOME MENU";

        if (string.Equals(sceneName, Level1SceneName, System.StringComparison.OrdinalIgnoreCase))
            return "ENTERING: LEVEL 1";

        if (string.Equals(sceneName, Level2SceneName, System.StringComparison.OrdinalIgnoreCase))
            return "ENTERING: LEVEL 2";

        if (string.Equals(sceneName, Level3SceneName, System.StringComparison.OrdinalIgnoreCase))
            return "ENTERING: LEVEL 3";

        return string.IsNullOrEmpty(sceneName) ? "LOADING" : $"ENTERING: {sceneName.ToUpperInvariant()}";
    }

    private static string GetDefaultStatusMessage(string sceneName)
    {
        if (string.Equals(sceneName, HomeSceneName, System.StringComparison.OrdinalIgnoreCase))
            return "PREPARING ADVENTURE...";

        if (string.Equals(sceneName, Level1SceneName, System.StringComparison.OrdinalIgnoreCase))
            return "FLOODING CAVERN...";

        if (string.Equals(sceneName, Level2SceneName, System.StringComparison.OrdinalIgnoreCase))
            return "SUMMONING BOSS SLIME...";

        if (string.Equals(sceneName, Level3SceneName, System.StringComparison.OrdinalIgnoreCase))
            return "ENTERING THE DEEP CAVERN...";

        return "LOADING CAVERN...";
    }
}
