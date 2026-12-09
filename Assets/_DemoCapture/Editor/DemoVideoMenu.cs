using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor entry point for recording the scripted demo video (see DemoDirector).
/// Tools > Demo Video > Record Full Demo: forces a 1920x1080 Game view and enters Play Mode (from any scene).
/// </summary>
public static class DemoVideoMenu
{
    private const string PrevSizeKey = "DemoVideoMenu.PrevGameViewSize";

    [MenuItem("Tools/Demo Video/Record Full Demo")]
    public static void Record()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[DemoVideo] Exit Play Mode first.");
            return;
        }

        int prev = SetGameViewSize(DemoDirector.Width, DemoDirector.Height);
        SessionState.SetInt(PrevSizeKey, prev);
        SessionState.SetBool(DemoDirector.SessionKey, true);

        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;

        // Any open scene works: DemoDirector warms up unrecorded, then routes Home through the real LoadingScene.
        // Entering Play Mode never touches unsaved edits in the open scene.
        EditorApplication.isPlaying = true;
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        SessionState.SetBool(DemoDirector.SessionKey, false);

        int prev = SessionState.GetInt(PrevSizeKey, -1);
        if (prev >= 0) SelectGameViewSize(prev);
    }

    /// <summary>Selects (adding if needed) a fixed WxH Game view size. Returns the previously selected index.</summary>
    public static int SetGameViewSize(int width, int height)
    {
        Assembly asm = typeof(Editor).Assembly;
        Type sizesType = asm.GetType("UnityEditor.GameViewSizes");
        Type singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
        object instance = singleton.GetProperty("instance").GetValue(null);
        object groupType = sizesType.GetProperty("currentGroupType").GetValue(instance);
        object group = sizesType.GetMethod("GetGroup").Invoke(instance, new[] { groupType });
        Type groupT = group.GetType();

        int total = (int)groupT.GetMethod("GetTotalCount").Invoke(group, null);
        int index = -1;
        for (int i = 0; i < total; i++)
        {
            object size = groupT.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
            Type st = size.GetType();
            int w = (int)st.GetProperty("width").GetValue(size);
            int h = (int)st.GetProperty("height").GetValue(size);
            string kind = st.GetProperty("sizeType").GetValue(size).ToString();
            if (w == width && h == height && kind == "FixedResolution")
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            Type sizeT = asm.GetType("UnityEditor.GameViewSize");
            Type kindT = asm.GetType("UnityEditor.GameViewSizeType");
            ConstructorInfo ctor = sizeT.GetConstructor(new[] { kindT, typeof(int), typeof(int), typeof(string) });
            object newSize = ctor.Invoke(new[] { Enum.Parse(kindT, "FixedResolution"), width, height, "Demo Video 1080p" });
            groupT.GetMethod("AddCustomSize").Invoke(group, new[] { newSize });
            index = (int)groupT.GetMethod("GetTotalCount").Invoke(group, null) - 1;
        }

        int prev = GetSelectedIndex();
        SelectGameViewSize(index);
        return prev;
    }

    private static EditorWindow GetGameView()
    {
        Type gvT = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
        UnityEngine.Object[] views = Resources.FindObjectsOfTypeAll(gvT);
        return views.Length > 0 ? (EditorWindow)views[0] : EditorWindow.GetWindow(gvT);
    }

    private static int GetSelectedIndex()
    {
        EditorWindow gv = GetGameView();
        PropertyInfo p = gv.GetType().GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        return p != null ? (int)p.GetValue(gv) : -1;
    }

    private static void SelectGameViewSize(int index)
    {
        EditorWindow gv = GetGameView();
        Type t = gv.GetType();
        MethodInfo cb = t.GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (cb != null)
        {
            cb.Invoke(gv, new object[] { index, null });
        }
        else
        {
            PropertyInfo p = t.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p != null) p.SetValue(gv, index);
        }
        gv.Repaint();
    }
}
