#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using TMPro;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor-only scripted demo: drives the real game (menus, popups, gameplay, boss, win/lose),
/// draws a fake cursor + captions + end title card, and encodes a 1080p30 MP4 with a mixed audio track.
/// Started from Tools > Demo Video > Record Full Demo. Game time is locked to the video frame rate
/// (Time.captureFramerate), so the result is smooth even when the Editor renders slowly.
/// </summary>
public class DemoDirector : MonoBehaviour
{
    public const string SessionKey = "DemoDirector.Record";
    public const int Width = 1920, Height = 1080, Fps = 30, SampleRate = 48000;
    private const int SamplesPerFrame = SampleRate / Fps;
    private const float HomeCaptionY = -928f; // bottom-left on Home, clear of the logo and badge

    private const string AudioDir = "Temp/DemoAudio";
    private const string PreviewDir = "Temp/DemoFrames";
    private const string StatusPath = "Temp/demo_status.txt";
    public const string OutputPath = "Recordings/DylansAdventure_Demo.mp4";

    private static readonly Color Yellow = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
    private static readonly Color Ink = new Color32(0x14, 0x12, 0x24, 0xE8);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!SessionState.GetBool(SessionKey, false)) return;
        SessionState.SetBool(SessionKey, false);
        var go = new GameObject("~DemoDirector");
        DontDestroyOnLoad(go);
        go.AddComponent<DemoDirector>();
    }

    // ---------------- state ----------------
    private MediaEncoder encoder;
    private Texture2D frameTex;
    private NativeArray<float> audioBuf;
    private bool recording;
    private int frameIndex;
    private string shotName = "boot";
    private int sceneLoadCount;
    private bool finished;

    // overlay
    private Canvas overlay;
    private RectTransform overlayRect;
    private UnityEngine.UI.Image fadeImage;
    private RectTransform captionRoot;
    private CanvasGroup captionGroup;
    private TextMeshProUGUI captionTitle, captionSub;
    private RectTransform cursorRect;
    private CanvasGroup cursorGroup;
    private RectTransform ringRect;
    private UnityEngine.UI.Image ringImage;
    private Vector2 cursorPos = new Vector2(1500, 300);
    private GameObject hovered;
    private RectTransform hoveredScaleRect;
    private Vector3 hoveredScaleBase;
    private Coroutine captionAnim;
    private float captionY = -40f;

    // cached art
    private Sprite panelSprite, ringSprite, backdropSprite;
    private Sprite[] dylanCompleteFrames, dylanBaseFrames;

    // player
    private PlayerMovement pm;
    private Rigidbody2D rb;
    private bool lastSnorkel, lastShoes, lastPotion, lastLoseOpen, lastWinOpen;

    // audio
    private class Voice { public float[] data; public int pos; public float vol; }
    private readonly Dictionary<string, float[]> clips = new Dictionary<string, float[]>();
    private readonly List<Voice> voices = new List<Voice>();
    private float[] music;
    private int musicPos;
    private float musicGain = 0f, musicTarget = 0.30f;
    private int duckUntilFrame = -1;

    // restore
    private readonly Dictionary<string, object> savedPrefs = new Dictionary<string, object>();
    private static readonly string[] IntKeys = { "LevelProgress.ClearedCount", "Settings_Fullscreen" };
    private static readonly string[] FloatKeys = { "Settings_MasterVolume", "Settings_MusicVolume", "Settings_SfxVolume" };
    private bool savedIgnore;

    // ======================================================================
    private void Awake()
    {
        Time.captureFramerate = Fps;
        Application.runInBackground = true;
        SceneManager.sceneLoaded += OnSceneLoaded;

        BackupPrefs();
        PlayerPrefs.SetInt("LevelProgress.ClearedCount", 1); // Level 1 cleared, Level 2 open, Level 3 locked
        SettingsManager.ResetToDefaults();
        savedIgnore = Physics2D.GetIgnoreLayerCollision(8, 10);

        LoadArt();
        LoadAudio();
        BuildOverlay();
        SetFade(1f);

        StartCoroutine(CaptureLoop());
        StartCoroutine(Script());
    }

    private void BeginRecording()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
        Directory.CreateDirectory(PreviewDir);
        foreach (string f in Directory.GetFiles(PreviewDir)) File.Delete(f);
        if (File.Exists(OutputPath)) File.Delete(OutputPath);

        var v = new VideoTrackAttributes
        {
            frameRate = new MediaRational(Fps),
            width = Width,
            height = Height,
            includeAlpha = false,
            bitRateMode = VideoBitrateMode.High
        };
        var a = new AudioTrackAttributes
        {
            sampleRate = new MediaRational(SampleRate),
            channelCount = 2,
            language = "en"
        };
        encoder = new MediaEncoder(OutputPath, v, a);
        frameTex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        audioBuf = new NativeArray<float>(SamplesPerFrame * 2, Allocator.Persistent);
        recording = true;
    }

    private void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        sceneLoadCount++;
        if (shotName == "lose") SetFade(1f); // TRY AGAIN reloads Level1: cut straight to black, no flash of the fresh level
        hovered = null;
        hoveredScaleRect = null;
    }

    private void Update()
    {
        // game-driven SFX we can observe
        if (pm != null)
        {
            if (pm.HasSnorkel != lastSnorkel || pm.HasShoes != lastShoes || pm.HasPotion != lastPotion)
            {
                if ((pm.HasSnorkel && !lastSnorkel) || (pm.HasShoes && !lastShoes) || (pm.HasPotion && !lastPotion))
                    Sfx("powerup", 0.55f);
                lastSnorkel = pm.HasSnorkel; lastShoes = pm.HasShoes; lastPotion = pm.HasPotion;
            }
        }
        if (LosePopupController.IsAnyOpen && !lastLoseOpen) { Sfx("SFX_Lose_FallThud", 0.9f); Duck(3.2f); }
        if (WinPopupController.IsAnyOpen && !lastWinOpen) { Sfx("SFX_Win_Fanfare", 0.9f); Duck(3.5f); }
        lastLoseOpen = LosePopupController.IsAnyOpen;
        lastWinOpen = WinPopupController.IsAnyOpen;

        // keep cursor / ring drawn
        if (cursorRect != null) cursorRect.anchoredPosition = cursorPos;
    }

    // ======================================================================
    //  THE SCRIPT
    // ======================================================================
    private IEnumerator Script()
    {
        // warm-up (not recorded): let the Editor settle, then go Home through the real loading screen
        yield return Wait(1f);
        SceneLoader.LoadScene(SceneLoader.HomeSceneName);
        yield return WaitScene(SceneLoader.LoadingSceneName, 10f);

        // ---- 1. Loading -> Home
        BeginRecording();
        shotName = "loading";
        GrabLoadingFrames();
        StartCoroutine(FadeTo(0f, 0.5f));
        ShowCaption("LOADING SCREEN", "Dylan collects power-ups while the game loads");
        yield return WaitScene(SceneLoader.HomeSceneName, 20f);
        HideCaption();

        // ---- 2. Home menu tour
        shotName = "home";
        yield return Wait(0.6f);
        var home = FindFirstObjectByType<HomeMenuController>();
        if (home != null) dylanBaseFrames = F<Sprite[]>(home, "dylanRunFrames");
        ShowCaption("MAIN MENU", "Play  /  Levels  /  Settings  /  Quit", HomeCaptionY);
        yield return Wait(1.4f);
        ShowCursor(true);
        yield return Hover(Btn(home, "playButton"), 0.7f);
        yield return Hover(Btn(home, "levelsButton"), 0.45f);
        yield return Hover(Btn(home, "settingsButton"), 0.45f);
        yield return Hover(Btn(home, "quitButton"), 0.7f);

        // Level select
        shotName = "levels";
        yield return Click(Btn(home, "levelsButton"), "UI_PopupOpen");
        ShowCaption("LEVEL SELECT", "Clear a level to unlock the next one", HomeCaptionY);
        yield return Wait(0.9f);
        yield return Hover(Btn(home, "level1Button"), 0.9f);
        yield return Hover(Btn(home, "level2Button"), 0.8f);
        ShowCaption("LOCKED LEVEL", "Level 3 opens after Level 2 is cleared", HomeCaptionY);
        yield return Click(Btn(home, "level3Button"));
        yield return Wait(2.0f);
        yield return Click(Btn(home, "backButton"), "UI_PopupClose");
        yield return Wait(0.5f);

        // Settings
        shotName = "settings";
        yield return Click(Btn(home, "settingsButton"), "UI_PopupOpen");
        ShowCaption("SETTINGS", "Volume  /  Mute  /  Fullscreen  /  Reset", HomeCaptionY);
        yield return Wait(0.8f);
        var sp = FindFirstObjectByType<SettingsPopupController>();
        yield return DragSlider(F<UnityEngine.UI.Slider>(sp, "masterSlider"), 0.6f);
        yield return DragSlider(F<UnityEngine.UI.Slider>(sp, "musicSlider"), 0.35f);
        yield return DragSlider(F<UnityEngine.UI.Slider>(sp, "sfxSlider"), 0.75f);
        yield return Click(Btn(sp, "sfxMuteButton"));
        yield return Wait(0.5f);
        yield return Click(Btn(sp, "sfxMuteButton"));
        yield return Wait(0.3f);
        yield return Click(Btn(sp, "musicMuteButton"));
        yield return Wait(0.5f);
        yield return Click(Btn(sp, "musicMuteButton"));
        yield return Wait(0.3f);
        yield return Click(Btn(sp, "fullscreenButton"));
        yield return Wait(0.6f);
        yield return Click(Btn(sp, "fullscreenButton"));
        yield return Wait(0.3f);
        yield return Click(Btn(sp, "resetButton"));
        yield return Wait(0.8f);
        yield return Click(Btn(sp, "closeXButton"), "UI_PopupClose");
        yield return Wait(0.5f);

        // Start Level 1 from the level select
        shotName = "start-level1";
        yield return Click(Btn(home, "levelsButton"), "UI_PopupOpen");
        yield return Wait(0.6f);
        yield return Click(Btn(home, "level1Button"));
        ShowCursor(false);
        ShowCaption("LOADING", "Stage 1  -  Level 1");
        yield return WaitScene("Level1", 20f);
        HideCaption();

        // ---- 3. Gameplay: goal, movement, air meter
        shotName = "gameplay";
        yield return Wait(0.3f);
        BindPlayer();
        ShowCaption("GAMEPLAY", "Goal: collect 3 power-ups, then defeat the boss");
        yield return Wait(0.6f);
        SetMove(1f);
        yield return Wait(0.35f);
        Jump();
        yield return WaitUntil(() => pm.transform.position.x > -2.6f, 4f);
        ShowCaption("AIR METER", "Underwater your air runs out  -  surface in time or drown");
        yield return Wait(1.9f);
        Jump(true);
        yield return Wait(1.0f);
        SetMove(0f);
        yield return Wait(0.3f);

        // Pause menu in gameplay
        shotName = "pause";
        var gsp = FindFirstObjectByType<SettingsPopupController>();
        cursorPos = new Vector2(1500, 650);
        ShowCursor(true);
        yield return Click(Btn(gsp, "gearButton"), "UI_PopupOpen");
        ShowCaption("PAUSE MENU", "Resume  /  Restart  /  Home  +  audio settings");
        yield return Wait(0.8f);
        yield return Hover(Btn(gsp, "restartButton"), 0.6f);
        yield return Hover(Btn(gsp, "homeButton"), 0.6f);
        yield return Click(Btn(gsp, "resumeButton"), "UI_PopupClose");
        ShowCursor(false);
        yield return Wait(0.3f);

        // Ladders
        shotName = "ladder";
        yield return FadeTo(1f, 0.35f);
        Teleport(new Vector2(-4.5f, -21.3f));
        yield return Wait(0.3f);
        ShowCaption("CLIMB LADDERS", "Press W / S to climb up and down");
        yield return FadeTo(0f, 0.3f);
        SetMove(0f, 1f);
        yield return Wait(2.6f);
        SetMove(0f);
        yield return Wait(0.4f);

        // ---- 4. Power-ups, each followed by what it unlocks
        shotName = "powerups";
        // Snorkel -> breathe underwater
        yield return FadeTo(1f, 0.35f);
        yield return PickUp(PowerUpType.Snorkel, "SNORKEL", "Power-up 1 of 3: breathe underwater forever");
        yield return FadeTo(1f, 0.3f);
        Teleport(new Vector2(2.5f, -29.6f));
        Face(1);
        yield return Wait(0.3f);
        ShowCaption("SNORKEL", "Swim through flooded tunnels  -  the air meter stays full");
        yield return FadeTo(0f, 0.3f);
        SetMove(1f);
        yield return Wait(1.6f);
        Jump(true);
        yield return Wait(1.8f);
        SetMove(0f);
        yield return Wait(0.3f);

        // Shoes -> higher jumps
        yield return FadeTo(1f, 0.35f);
        yield return PickUp(PowerUpType.Shoes, "SHOES", "Power-up 2 of 3: jump 1.5x higher");
        SetMove(-1f);
        yield return Wait(0.25f);
        SetMove(0f);
        yield return Wait(0.2f);
        Jump();
        yield return Wait(1.6f);
        Jump();
        yield return Wait(1.7f);

        // Moving platform over the spike pit
        shotName = "platform";
        yield return FadeTo(1f, 0.35f);
        var platform = FindFirstObjectByType<MovingPlatform>();
        if (platform != null)
        {
            Teleport((Vector2)platform.transform.position + new Vector2(0f, 1.0f));
            yield return Wait(0.3f);
            ShowCaption("MOVING PLATFORMS", "Time your ride across the spike pits");
            yield return FadeTo(0f, 0.3f);
            yield return Wait(3.6f);
        }

        // Potion -> laser eyes
        shotName = "laser";
        yield return FadeTo(1f, 0.35f);
        yield return PickUp(PowerUpType.Potion, "LASER POTION", "Power-up 3 of 3: laser eyes");
        yield return FadeTo(1f, 0.3f);
        EnemyHealth slime = null;
        foreach (var e in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
            if (e.GetComponent<BossMovement>() == null && e.transform.position.x > 15.5f && e.transform.position.x < 25f && e.transform.position.y > -19f)
                slime = e;
        Teleport(new Vector2(slime != null ? Mathf.Min(slime.transform.position.x + 5.5f, 24f) : 23.5f, -17.4f));
        Face(-1);
        yield return Wait(0.3f);
        ShowCaption("LASER POTION", "Shoot lasers to defeat slimes and the boss");
        yield return FadeTo(0f, 0.3f);
        yield return Wait(0.4f);
        for (int i = 0; i < 6 * Fps && slime != null; i++)
        {
            Face(slime.transform.position.x < pm.transform.position.x ? -1 : 1);
            Fire();
            yield return null;
        }
        yield return Wait(1.0f);
        yield return FadeTo(1f, 0.3f);

        // ---- 5. Lose
        shotName = "lose";
        Teleport(new Vector2(11f, -17.3f));
        Face(-1);
        yield return Wait(0.5f);
        ShowCaption("DANGER!", "Slimes, spikes and deep water can end your run");
        yield return FadeTo(0f, 0.3f);
        yield return Wait(0.4f);
        SetMove(-1f);
        yield return WaitUntil(() => LosePopupController.IsAnyOpen, 8f);
        SetMove(0f);
        ShowCaption("GAME OVER", "Cause, tip, time survived and power-ups");
        yield return Wait(2.2f);
        var lose = FindFirstObjectByType<LosePopupController>();
        ShowCursor(true);
        yield return Hover(Btn(lose, "homeButton"), 0.7f);
        int loads = sceneLoadCount;
        yield return Click(Btn(lose, "retryButton"));
        ShowCursor(false);
        yield return WaitUntil(() => sceneLoadCount > loads, 5f);
        SetFade(1f);
        yield return Wait(0.2f);

        // ---- 6. Boss fight
        shotName = "boss";
        BindPlayer();
        foreach (PowerUpType type in new[] { PowerUpType.Snorkel, PowerUpType.Shoes, PowerUpType.Potion })
        {
            PowerUp pu = FindPowerUp(type);
            if (pu != null) pu.transform.position = pm.transform.position + new Vector3(0f, type == PowerUpType.Shoes ? 1.5f : 1.0f, 0f);
            yield return Wait(0.1f);
        }
        Teleport(new Vector2(32.5f, -7.4f));
        Face(-1);
        yield return Wait(0.6f);
        ShowCaption("BOSS FIGHT", "Laser eyes vs. the Bear  -  15 hits to win");
        yield return FadeTo(0f, 0.4f);
        yield return BossFight();
        ShowCaption("LEVEL CLEAR!", "Clear time, power-ups and the next level unlocked");
        yield return Wait(2.4f);
        var win = FindFirstObjectByType<WinPopupController>();
        ShowCursor(true);
        yield return Hover(Btn(win, "replayButton"), 0.6f);
        yield return Hover(Btn(win, "homeButton"), 0.6f);
        yield return Click(Btn(win, "primaryButton"));
        ShowCursor(false);
        Physics2D.IgnoreLayerCollision(8, 10, savedIgnore);

        // ---- 7. Next level
        shotName = "level2";
        ShowCaption("NEXT LEVEL", "Loading Level 2");
        yield return WaitScene("Level2", 20f);
        yield return Wait(0.2f);
        BindPlayer();
        ShowCaption("LEVEL 2", "Faster enemies, less air, new challenges");
        SetMove(-1f);
        yield return Wait(0.4f);
        Jump();
        yield return Wait(1.6f);
        SetMove(0f);
        yield return Wait(0.4f);

        // ---- 8. End card
        shotName = "endcard";
        HideCaption();
        yield return FadeTo(1f, 0.6f);
        BuildEndCard();
        musicTarget = 0.34f;
        yield return FadeTo(0f, 0.6f);
        yield return Wait(4.8f);
        musicTarget = 0f;
        yield return FadeTo(1f, 1.2f);
        yield return Wait(0.3f);

        Finish();
    }

    // ======================================================================
    //  Boss AI
    // ======================================================================
    private IEnumerator BossFight()
    {
        Physics2D.IgnoreLayerCollision(8, 10, true); // safety net: the take must not end in a death
        BossMovement boss = FindFirstObjectByType<BossMovement>();
        int jumpDir = 0;
        int airFrames = 0;
        int limit = 45 * Fps;
        while (!WinPopupController.IsAnyOpen && limit-- > 0)
        {
            if (boss != null && pm != null)
            {
                float dx = boss.transform.position.x - pm.transform.position.x;
                bool grounded = Grounded();
                if (jumpDir != 0)
                {
                    SetMove(jumpDir);
                    airFrames++;
                    if (grounded && airFrames > 8)
                    {
                        jumpDir = 0;
                        SetMove(0f);
                    }
                }
                else if (Mathf.Abs(dx) < 2.4f && grounded)
                {
                    jumpDir = dx > 0 ? 1 : -1;
                    airFrames = 0;
                    SetMove(jumpDir);
                    Jump();
                }
                else
                {
                    SetMove(0f);
                    Face(dx > 0 ? 1 : -1);
                    Fire();
                }
            }
            yield return null;
        }
        SetMove(0f);
    }

    // ======================================================================
    //  Player control (drives PlayerMovement's own fields/methods)
    // ======================================================================
    private void BindPlayer()
    {
        pm = FindFirstObjectByType<PlayerMovement>();
        rb = pm != null ? pm.GetComponent<Rigidbody2D>() : null;
        if (pm != null)
        {
            lastSnorkel = pm.HasSnorkel; lastShoes = pm.HasShoes; lastPotion = pm.HasPotion;
        }
    }

    private void SetMove(float x, float y = 0f)
    {
        if (pm != null) SetF(pm, "moveInput", new Vector2(x, y));
    }

    /// <summary>Drops Dylan onto a power-up (fade must already be black), fades in and waits for the pickup.</summary>
    private IEnumerator PickUp(PowerUpType type, string title, string sub)
    {
        PowerUp pu = FindPowerUp(type);
        if (pu == null) yield break;
        Vector3 p = pu.transform.position;
        Teleport(new Vector2(p.x, p.y + 2.2f));
        yield return Wait(0.3f);
        ShowCaption(title, sub);
        yield return FadeTo(0f, 0.3f);
        yield return WaitUntil(() => pu == null, 2.5f);
        yield return Wait(1.0f);
    }

    private bool Grounded()
    {
        var gc = F<Transform>(pm, "groundCheck");
        return gc != null && Physics2D.OverlapCircle(gc.position, F<float>(pm, "groundCheckRadius"), F<LayerMask>(pm, "groundLayer"));
    }

    private void Jump(bool allowUnderwater = false)
    {
        if (pm == null) return;
        bool under = F<bool>(pm, "isUnderwater");
        if (!Grounded() && !(allowUnderwater && under)) return;
        float v = (under ? F<float>(pm, "underwaterJumpSpeed") : F<float>(pm, "jumpSpeed")) * F<float>(pm, "jumpMultiplier");
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, v);
        Sfx("jump", 0.35f);
    }

    private void Fire()
    {
        float before = F<float>(pm, "lastFireTime");
        MethodInfo m = typeof(PlayerMovement).GetMethod("OnFire", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        m?.Invoke(pm, new object[] { null });
        if (!Mathf.Approximately(before, F<float>(pm, "lastFireTime"))) Sfx("shoot", 0.4f);
    }

    private void Face(int dir)
    {
        if (pm == null) return;
        SetF(pm, "facingDirection", dir);
        pm.transform.localScale = new Vector3(dir, 1f, 1f);
    }

    private void Teleport(Vector2 p)
    {
        if (pm == null) return;
        Vector3 delta = (Vector3)p - pm.transform.position;
        pm.transform.position = p;
        rb.position = p;
        rb.linearVelocity = Vector2.zero;
        SetMove(0f);
        // a cut is a fresh start: refill air so earlier underwater time can't drown Dylan mid-shot
        SetF(pm, "currentBreathTime", F<float>(pm, "maxBreathTime"));
        var core = Cinemachine.CinemachineCore.Instance;
        for (int i = 0; i < core.VirtualCameraCount; i++)
            core.GetVirtualCamera(i).OnTargetObjectWarped(pm.transform, delta);
    }

    private static PowerUp FindPowerUp(PowerUpType type)
    {
        foreach (var pu in FindObjectsByType<PowerUp>(FindObjectsSortMode.None))
            if (F<PowerUpType>(pu, "powerUpType") == type) return pu;
        return null;
    }

    // ======================================================================
    //  Cursor + UI interaction
    // ======================================================================
    private static UnityEngine.UI.Button Btn(object owner, string field) => owner == null ? null : F<UnityEngine.UI.Button>(owner, field);

    private static Vector2 ScreenCenter(RectTransform rt)
    {
        var c = new Vector3[4];
        rt.GetWorldCorners(c);
        return (c[0] + c[2]) * 0.5f;
    }

    private void ShowCursor(bool show)
    {
        StartCoroutine(FadeGroup(cursorGroup, show ? 1f : 0f, 0.25f));
        if (!show) SetHovered(null);
    }

    private IEnumerator MoveCursor(Vector2 target, float dur)
    {
        Vector2 start = cursorPos;
        float dist = Vector2.Distance(start, target);
        if (dist < 2f) yield break;
        dur = Mathf.Clamp(dur * Mathf.Lerp(0.6f, 1.2f, dist / 1200f), 0.2f, 1.1f);
        Vector2 ctrl = (start + target) * 0.5f + new Vector2(0f, Mathf.Min(120f, dist * 0.12f));
        int n = Mathf.Max(1, Mathf.RoundToInt(dur * Fps));
        for (int i = 1; i <= n; i++)
        {
            float t = i / (float)n;
            t = t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
            Vector2 a = Vector2.Lerp(start, ctrl, t), b = Vector2.Lerp(ctrl, target, t);
            cursorPos = Vector2.Lerp(a, b, t);
            yield return null;
        }
        cursorPos = target;
    }

    private Vector2 TargetPoint(RectTransform rt)
    {
        // aim slightly right/below the centre, as a human would
        Vector2 c = ScreenCenter(rt);
        return c + new Vector2(Mathf.Min(rt.rect.width * 0.12f, 30f), -6f);
    }

    private PointerEventData Ped()
    {
        var es = EventSystem.current;
        return new PointerEventData(es) { button = PointerEventData.InputButton.Left, position = cursorPos };
    }

    private void SetHovered(GameObject go)
    {
        if (hovered == go) return;
        if (hovered != null)
        {
            ExecuteEvents.Execute(hovered, Ped(), ExecuteEvents.pointerExitHandler);
            if (hoveredScaleRect != null) hoveredScaleRect.localScale = hoveredScaleBase;
        }
        hovered = go;
        hoveredScaleRect = null;
        if (go != null)
        {
            ExecuteEvents.Execute(go, Ped(), ExecuteEvents.pointerEnterHandler);
            hoveredScaleRect = go.transform as RectTransform;
            hoveredScaleBase = hoveredScaleRect.localScale;
            hoveredScaleRect.localScale = hoveredScaleBase * 1.05f;
        }
    }

    private IEnumerator Hover(UnityEngine.UI.Selectable s, float hold)
    {
        if (s == null || !s.gameObject.activeInHierarchy) yield break;
        yield return MoveCursor(TargetPoint((RectTransform)s.transform), 0.55f);
        SetHovered(s.gameObject);
        yield return Wait(hold);
    }

    private IEnumerator Click(UnityEngine.UI.Selectable s, string sfx = "UI_ButtonClick")
    {
        if (s == null || !s.gameObject.activeInHierarchy) yield break;
        yield return MoveCursor(TargetPoint((RectTransform)s.transform), 0.55f);
        SetHovered(s.gameObject);
        yield return Wait(0.18f);
        GameObject go = s.gameObject;
        ExecuteEvents.Execute(go, Ped(), ExecuteEvents.pointerDownHandler);
        StartCoroutine(ClickFx());
        Sfx("UI_ButtonClick", 0.7f);
        if (sfx != "UI_ButtonClick") Sfx(sfx, 0.6f);
        yield return Wait(0.1f);
        if (hoveredScaleRect != null) hoveredScaleRect.localScale = hoveredScaleBase;
        hovered = null;
        hoveredScaleRect = null;
        ExecuteEvents.Execute(go, Ped(), ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(go, Ped(), ExecuteEvents.pointerClickHandler);
        if (go != null) ExecuteEvents.Execute(go, Ped(), ExecuteEvents.pointerExitHandler);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        yield return Wait(0.12f);
    }

    private IEnumerator DragSlider(UnityEngine.UI.Slider slider, float target)
    {
        if (slider == null) yield break;
        RectTransform handle = slider.handleRect != null ? slider.handleRect : (RectTransform)slider.transform;
        yield return MoveCursor(ScreenCenter(handle) + new Vector2(4f, -4f), 0.5f);
        SetHovered(slider.gameObject);
        StartCoroutine(ClickFx());
        Sfx("UI_ButtonClick", 0.45f);
        yield return Wait(0.12f);
        float start = slider.value;
        int n = Mathf.RoundToInt(0.7f * Fps);
        for (int i = 1; i <= n; i++)
        {
            float t = Mathf.SmoothStep(0f, 1f, i / (float)n);
            slider.value = Mathf.Lerp(start, Mathf.Lerp(slider.minValue, slider.maxValue, target), t);
            if (slider.handleRect != null) cursorPos = ScreenCenter(slider.handleRect) + new Vector2(4f, -4f);
            else
            {
                Vector2 c = ScreenCenter((RectTransform)slider.transform);
                float w = ((RectTransform)slider.transform).rect.width;
                cursorPos = new Vector2(c.x - w * 0.5f + w * slider.normalizedValue, c.y);
            }
            yield return null;
        }
        yield return Wait(0.25f);
        SetHovered(null);
    }

    private IEnumerator ClickFx()
    {
        ringRect.anchoredPosition = cursorPos;
        int n = Mathf.RoundToInt(0.35f * Fps);
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            ringRect.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.25f, t);
            ringImage.color = new Color(1f, 0.92f, 0.45f, (1f - t) * 0.95f);
            cursorRect.localScale = Vector3.one * (t < 0.3f ? 0.86f : 1f);
            yield return null;
        }
        ringImage.color = Color.clear;
        cursorRect.localScale = Vector3.one;
    }

    // ======================================================================
    //  Overlay: fade, captions, cursor, end card
    // ======================================================================
    private void LoadArt()
    {
        panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/UI_PixelPanel.png");
        ringSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/UI_BurstRing.png");
        backdropSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/UI_CavernBackdrop.png");
    }

    private void GrabLoadingFrames()
    {
        var lsc = FindFirstObjectByType<LoadingScreenController>();
        if (lsc != null) dylanCompleteFrames = F<Sprite[]>(lsc, "completeRunFrames");
    }

    private static T NewUI<T>(string name, Transform parent) where T : Component
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.AddComponent<T>();
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private TextMeshProUGUI NewText(string name, Transform parent, string text, float size, Color color, FontStyles style)
    {
        var t = NewUI<TextMeshProUGUI>(name, parent);
        t.font = TMP_Settings.defaultFontAsset;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.fontStyle = style;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    private void BuildOverlay()
    {
        var go = new GameObject("DemoOverlay", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        overlay = go.AddComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 500;
        var scaler = go.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(Width, Height);
        scaler.matchWidthOrHeight = 0.5f;
        overlayRect = (RectTransform)go.transform;

        // caption chip (top-left)
        var cap = NewUI<UnityEngine.UI.Image>("Caption", overlayRect);
        captionRoot = cap.rectTransform;
        captionRoot.anchorMin = captionRoot.anchorMax = new Vector2(0f, 1f);
        captionRoot.pivot = new Vector2(0f, 1f);
        captionRoot.anchoredPosition = new Vector2(40f, -40f);
        cap.sprite = panelSprite;
        cap.type = panelSprite != null && panelSprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
        cap.color = Ink;
        cap.raycastTarget = false;
        captionGroup = cap.gameObject.AddComponent<CanvasGroup>();
        captionGroup.alpha = 0f;
        var bar = NewUI<UnityEngine.UI.Image>("Accent", captionRoot);
        bar.color = Yellow;
        bar.raycastTarget = false;
        bar.rectTransform.anchorMin = new Vector2(0f, 0f);
        bar.rectTransform.anchorMax = new Vector2(0f, 1f);
        bar.rectTransform.pivot = new Vector2(0f, 0.5f);
        bar.rectTransform.sizeDelta = new Vector2(10f, -28f);
        bar.rectTransform.anchoredPosition = new Vector2(18f, 0f);
        captionTitle = NewText("Title", captionRoot, "", 38f, Yellow, FontStyles.Bold);
        captionSub = NewText("Sub", captionRoot, "", 25f, new Color(0.93f, 0.96f, 1f), FontStyles.Normal);
        foreach (var t in new[] { captionTitle, captionSub })
        {
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0f, 1f);
            t.rectTransform.pivot = new Vector2(0f, 1f);
            t.alignment = TextAlignmentOptions.TopLeft;
        }
        captionTitle.characterSpacing = 4f;
        captionTitle.rectTransform.anchoredPosition = new Vector2(44f, -20f);
        captionSub.rectTransform.anchoredPosition = new Vector2(46f, -68f);

        // click ring
        ringImage = NewUI<UnityEngine.UI.Image>("ClickRing", overlayRect);
        ringRect = ringImage.rectTransform;
        ringRect.anchorMin = ringRect.anchorMax = Vector2.zero;
        ringRect.sizeDelta = new Vector2(90f, 90f);
        ringImage.sprite = ringSprite;
        ringImage.color = Color.clear;
        ringImage.raycastTarget = false;

        // cursor (pixel arrow + shadow)
        var cur = new GameObject("Cursor", typeof(RectTransform));
        cur.transform.SetParent(overlayRect, false);
        cursorRect = (RectTransform)cur.transform;
        cursorRect.anchorMin = cursorRect.anchorMax = Vector2.zero;
        cursorRect.pivot = new Vector2(0f, 1f);
        cursorRect.sizeDelta = new Vector2(36f, 57f);
        cursorGroup = cur.AddComponent<CanvasGroup>();
        cursorGroup.alpha = 0f;
        cursorGroup.blocksRaycasts = false;
        Sprite arrow = BuildArrowSprite();
        var shadow = NewUI<UnityEngine.UI.Image>("Shadow", cursorRect);
        shadow.sprite = arrow;
        shadow.color = new Color(0f, 0f, 0f, 0.35f);
        shadow.raycastTarget = false;
        Stretch(shadow.rectTransform);
        shadow.rectTransform.anchoredPosition = new Vector2(4f, -4f);
        var arrowImg = NewUI<UnityEngine.UI.Image>("Arrow", cursorRect);
        arrowImg.sprite = arrow;
        arrowImg.raycastTarget = false;
        Stretch(arrowImg.rectTransform);

        // fade (top-most)
        fadeImage = NewUI<UnityEngine.UI.Image>("Fade", overlayRect);
        fadeImage.color = Color.black;
        fadeImage.raycastTarget = false;
        Stretch(fadeImage.rectTransform);
    }

    private static Sprite BuildArrowSprite()
    {
        string[] rows =
        {
            "X...........",
            "XX..........",
            "XWX.........",
            "XWWX........",
            "XWWWX.......",
            "XWWWWX......",
            "XWWWWWX.....",
            "XWWWWWWX....",
            "XWWWWWWWX...",
            "XWWWWWWWWX..",
            "XWWWWWWWWWX.",
            "XWWWWWWXXXXX",
            "XWWWXWWX....",
            "XWWXXWWX....",
            "XWX..XWWX...",
            "XX...XWWX...",
            "X.....XWWX..",
            "......XWWX..",
            ".......XX...",
        };
        int w = rows[0].Length, h = rows.Length;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int r = 0; r < h; r++)
            for (int x = 0; x < w; x++)
            {
                char c = rows[r][x];
                Color col = c == 'X' ? new Color(0.08f, 0.07f, 0.14f, 1f) : c == 'W' ? Color.white : Color.clear;
                tex.SetPixel(x, h - 1 - r, col);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 1f), 1f);
    }

    private void ShowCaption(string title, string sub, float y = -40f)
    {
        captionY = y;
        captionTitle.text = title;
        captionSub.text = sub;
        float w = Mathf.Max(captionTitle.GetPreferredValues(title).x, captionSub.GetPreferredValues(sub).x + 2f);
        captionRoot.sizeDelta = new Vector2(w + 90f, 112f);
        if (captionAnim != null) StopCoroutine(captionAnim);
        captionAnim = StartCoroutine(CaptionIn());
    }

    private IEnumerator CaptionIn()
    {
        int n = Mathf.RoundToInt(0.35f * Fps);
        float startAlpha = captionGroup.alpha;
        for (int i = 1; i <= n; i++)
        {
            float t = i / (float)n;
            float e = 1f - Mathf.Pow(1f - t, 3f);
            captionGroup.alpha = Mathf.Lerp(startAlpha, 1f, e);
            captionRoot.anchoredPosition = new Vector2(Mathf.Lerp(-30f, 40f, e), captionY);
            yield return null;
        }
    }

    private void HideCaption()
    {
        if (captionAnim != null) StopCoroutine(captionAnim);
        captionAnim = StartCoroutine(FadeGroup(captionGroup, 0f, 0.25f));
    }

    private IEnumerator FadeGroup(CanvasGroup g, float target, float dur)
    {
        float start = g.alpha;
        int n = Mathf.Max(1, Mathf.RoundToInt(dur * Fps));
        for (int i = 1; i <= n; i++)
        {
            g.alpha = Mathf.Lerp(start, target, i / (float)n);
            yield return null;
        }
    }

    private void SetFade(float a) => fadeImage.color = new Color(0f, 0f, 0f, a);

    private IEnumerator FadeTo(float target, float dur)
    {
        float start = fadeImage.color.a;
        int n = Mathf.Max(1, Mathf.RoundToInt(dur * Fps));
        for (int i = 1; i <= n; i++)
        {
            SetFade(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, i / (float)n)));
            yield return null;
        }
    }

    private void BuildEndCard()
    {
        ShowCursor(false);
        var card = NewUI<UnityEngine.UI.Image>("EndCard", overlayRect);
        card.transform.SetSiblingIndex(fadeImage.transform.GetSiblingIndex()); // below the fade
        Stretch(card.rectTransform);
        card.color = new Color32(0x10, 0x0E, 0x1E, 0xFF);
        card.raycastTarget = false;

        if (backdropSprite != null)
        {
            var bg = NewUI<UnityEngine.UI.Image>("Backdrop", card.transform);
            bg.sprite = backdropSprite;
            bg.raycastTarget = false;
            Stretch(bg.rectTransform);
            bg.color = new Color(1f, 1f, 1f, 0.8f);
        }
        var vignette = NewUI<UnityEngine.UI.Image>("Tint", card.transform);
        Stretch(vignette.rectTransform);
        vignette.color = new Color(0.04f, 0.03f, 0.10f, 0.35f);
        vignette.raycastTarget = false;

        var root = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(card.transform, false);
        Stretch(root);

        var shadow = NewText("TitleShadow", root, "DYLAN'S ADVENTURE", 132f, new Color(0f, 0f, 0f, 0.55f), FontStyles.Bold);
        var title = NewText("Title", root, "DYLAN'S ADVENTURE", 132f, Yellow, FontStyles.Bold);
        foreach (var t in new[] { shadow, title })
        {
            t.alignment = TextAlignmentOptions.Center;
            t.characterSpacing = 6f;
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(1800f, 200f);
        }
        title.outlineWidth = 0.18f;
        title.outlineColor = new Color32(0x2B, 0x14, 0x05, 0xFF);
        title.rectTransform.anchoredPosition = new Vector2(0f, 190f);
        shadow.rectTransform.anchoredPosition = new Vector2(8f, 182f);

        var sub = NewText("Sub", root, "A 2D pixel-art platformer  -  made with Unity 6", 40f, new Color(0.93f, 0.96f, 1f), FontStyles.Normal);
        sub.alignment = TextAlignmentOptions.Center;
        sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        sub.rectTransform.sizeDelta = new Vector2(1600f, 60f);
        sub.rectTransform.anchoredPosition = new Vector2(0f, 70f);

        var thanks = NewText("Thanks", root, "THANKS FOR WATCHING!", 34f, new Color32(0x9B, 0xE7, 0xFF, 0xFF), FontStyles.Bold);
        thanks.alignment = TextAlignmentOptions.Center;
        thanks.characterSpacing = 8f;
        thanks.rectTransform.anchorMin = thanks.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        thanks.rectTransform.sizeDelta = new Vector2(1600f, 60f);
        thanks.rectTransform.anchoredPosition = new Vector2(0f, -400f);

        // character / power-up row: Dylan, three framed power-up slots, slime, boss
        Sprite[] dylan = dylanCompleteFrames != null && dylanCompleteFrames.Length > 0 ? dylanCompleteFrames : dylanBaseFrames;
        var items = new List<RectTransform>();
        UnityEngine.UI.Image dylanImg = null;
        var defs = new (Sprite s, float w, float h, Color frame)[]
        {
            (dylan != null && dylan.Length > 0 ? dylan[0] : PrefabSprite("Assets/_Prefabs/Dylan.prefab"), 210f, 210f, Color.clear),
            (PrefabSprite("Assets/_Prefabs/Snorkel.prefab"), 150f, 150f, new Color32(0x4C, 0xC9, 0xF0, 0xFF)),
            (PrefabSprite("Assets/_Prefabs/Shoes.prefab"), 150f, 150f, Yellow),
            (PrefabSprite("Assets/_Prefabs/Potion.prefab"), 150f, 150f, new Color32(0xEF, 0x23, 0x3C, 0xFF)),
            (PrefabSprite("Assets/_Prefabs/EnemySmall.prefab"), 140f, 120f, Color.clear),
            (PrefabSprite("Assets/_Prefabs/BossEnemy.prefab"), 240f, 250f, Color.clear),
        };
        float[] xs = { -640f, -330f, -130f, 70f, 330f, 620f };
        for (int i = 0; i < defs.Length; i++)
        {
            if (defs[i].s == null) continue;
            var box = new GameObject("Item" + i, typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(root, false);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.pivot = new Vector2(0.5f, 0f);
            box.sizeDelta = new Vector2(defs[i].w, defs[i].h);
            box.anchoredPosition = new Vector2(xs[i], -300f);
            box.gameObject.AddComponent<CanvasGroup>();
            float pad = 0f;
            if (defs[i].frame.a > 0f)
            {
                var border = NewUI<UnityEngine.UI.Image>("Frame", box);
                Stretch(border.rectTransform);
                border.color = defs[i].frame;
                border.raycastTarget = false;
                var inner = NewUI<UnityEngine.UI.Image>("Inner", box);
                Stretch(inner.rectTransform);
                inner.rectTransform.offsetMin = new Vector2(7f, 7f);
                inner.rectTransform.offsetMax = new Vector2(-7f, -7f);
                inner.color = new Color32(0x14, 0x16, 0x2C, 0xF0);
                inner.raycastTarget = false;
                pad = 24f;
            }
            var img = NewUI<UnityEngine.UI.Image>("Art", box);
            Stretch(img.rectTransform);
            img.rectTransform.offsetMin = new Vector2(pad, pad);
            img.rectTransform.offsetMax = new Vector2(-pad, -pad);
            // power-up sprites are 24x24 with transparent padding: crop to the visible pixels so they fill the slot
            img.sprite = pad > 0f ? TightSprite(defs[i].s) : defs[i].s;
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (i == 0) dylanImg = img;
            items.Add(box);
        }
        StartCoroutine(AnimateEndCard(title, shadow, sub, thanks, items, dylanImg, dylan));
    }

    private static Sprite TightSprite(Sprite src)
    {
        string path = AssetDatabase.GetAssetPath(src);
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return src;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(File.ReadAllBytes(path))) return src;
        tex.filterMode = FilterMode.Point;
        int minX = tex.width, minY = tex.height, maxX = -1, maxY = -1;
        Color32[] px = tex.GetPixels32();
        for (int y = 0; y < tex.height; y++)
            for (int x = 0; x < tex.width; x++)
                if (px[y * tex.width + x].a > 10)
                {
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                }
        if (maxX < 0) return src;
        return Sprite.Create(tex, new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite PrefabSprite(string path)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var sr = go != null ? go.GetComponentInChildren<SpriteRenderer>(true) : null;
        return sr != null ? sr.sprite : null;
    }

    private IEnumerator AnimateEndCard(TextMeshProUGUI title, TextMeshProUGUI shadow, TextMeshProUGUI sub, TextMeshProUGUI thanks,
        List<RectTransform> items, UnityEngine.UI.Image dylanImg, Sprite[] dylanFrames)
    {
        var basePos = new List<Vector2>();
        var groups = new List<CanvasGroup>();
        foreach (var i in items) { basePos.Add(i.anchoredPosition); groups.Add(i.GetComponent<CanvasGroup>()); }
        sub.alpha = 0f;
        thanks.alpha = 0f;
        for (int f = 0; f < 12 * Fps && overlay != null; f++)
        {
            float t = f / (float)Fps;
            float pop = Mathf.Clamp01(t / 0.55f);
            float s = pop < 1f ? Mathf.LerpUnclamped(0.6f, 1f, 1f + 2.7f * Mathf.Pow(pop - 1f, 3f) + 1.7f * Mathf.Pow(pop - 1f, 2f)) : 1f + Mathf.Sin(t * 2.2f) * 0.012f;
            title.rectTransform.localScale = shadow.rectTransform.localScale = Vector3.one * s;
            sub.alpha = Mathf.Clamp01((t - 0.45f) / 0.4f);
            thanks.alpha = Mathf.Clamp01((t - 1.6f) / 0.5f);
            for (int k = 0; k < items.Count; k++)
            {
                float appear = Mathf.Clamp01((t - 0.5f - k * 0.1f) / 0.35f);
                float bob = Mathf.Sin(t * 3.1f + k * 0.9f) * 8f;
                items[k].anchoredPosition = basePos[k] + new Vector2(0f, bob - (1f - appear) * 60f);
                groups[k].alpha = appear;
            }
            if (dylanImg != null && dylanFrames != null && dylanFrames.Length > 1)
                dylanImg.sprite = dylanFrames[(int)(t / 0.12f) % dylanFrames.Length];
            yield return null;
        }
    }

    // ======================================================================
    //  Audio
    // ======================================================================
    private void LoadAudio()
    {
        if (!Directory.Exists(AudioDir)) { Debug.LogWarning("[DemoVideo] No Temp/DemoAudio; video will be silent."); return; }
        foreach (string f in Directory.GetFiles(AudioDir, "*.wav"))
            clips[Path.GetFileNameWithoutExtension(f)] = LoadWav(f);
        clips.TryGetValue("music", out music);
    }

    private static float[] LoadWav(string path)
    {
        byte[] b = File.ReadAllBytes(path);
        int pos = 12;
        while (pos + 8 <= b.Length)
        {
            string id = Encoding.ASCII.GetString(b, pos, 4);
            int size = BitConverter.ToInt32(b, pos + 4);
            if (id == "data")
            {
                size = Mathf.Min(size, b.Length - pos - 8);
                var f = new float[size / 2];
                for (int i = 0; i < f.Length; i++) f[i] = BitConverter.ToInt16(b, pos + 8 + i * 2) / 32768f;
                return f;
            }
            pos += 8 + size + (size & 1);
        }
        return new float[0];
    }

    private void Sfx(string name, float vol)
    {
        if (clips.TryGetValue(name, out var d) && d.Length > 0) voices.Add(new Voice { data = d, pos = 0, vol = vol });
    }

    private void Duck(float seconds) => duckUntilFrame = frameIndex + Mathf.RoundToInt(seconds * Fps);

    private void MixFrame()
    {
        float target = frameIndex < duckUntilFrame ? musicTarget * 0.25f : musicTarget;
        float step = 1f / (SampleRate * 0.35f);
        for (int i = 0; i < SamplesPerFrame; i++)
        {
            musicGain = Mathf.MoveTowards(musicGain, target, step);
            float l = 0f, r = 0f;
            if (music != null && music.Length > 1)
            {
                l = music[musicPos] * musicGain;
                r = music[musicPos + 1] * musicGain;
                musicPos += 2;
                if (musicPos >= music.Length - 1) musicPos = 0;
            }
            for (int v = 0; v < voices.Count; v++)
            {
                Voice vo = voices[v];
                if (vo.pos >= vo.data.Length - 1) continue;
                l += vo.data[vo.pos] * vo.vol;
                r += vo.data[vo.pos + 1] * vo.vol;
                vo.pos += 2;
            }
            audioBuf[i * 2] = SoftClip(l);
            audioBuf[i * 2 + 1] = SoftClip(r);
        }
        voices.RemoveAll(v => v.pos >= v.data.Length - 1);
    }

    private static float SoftClip(float x) => x > 0.9f || x < -0.9f ? (float)Math.Tanh(x) : x;

    // ======================================================================
    //  Capture
    // ======================================================================
    private IEnumerator CaptureLoop()
    {
        var eof = new WaitForEndOfFrame();
        while (!finished)
        {
            yield return eof;
            if (recording) CaptureFrame();
        }
    }

    private void CaptureFrame()
    {
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        if (shot.width == Width && shot.height == Height && shot.format == TextureFormat.RGBA32)
        {
            frameTex.SetPixels32(shot.GetPixels32());
            frameTex.Apply(false);
        }
        else
        {
            RenderTexture rt = RenderTexture.GetTemporary(Width, Height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(shot, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            frameTex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            frameTex.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
        }
        Destroy(shot);

        encoder.AddFrame(frameTex);
        MixFrame();
        encoder.AddSamples(audioBuf);

        if (frameIndex % 15 == 0)
            File.WriteAllBytes($"{PreviewDir}/f{frameIndex:00000}_{shotName}.jpg", frameTex.EncodeToJPG(70));
        if (frameIndex % 30 == 0)
            File.WriteAllText(StatusPath, $"REC frame={frameIndex} t={frameIndex / (float)Fps:F1}s shot={shotName} scene={SceneManager.GetActiveScene().name} shotSize={shot.width}x{shot.height}");
        frameIndex++;
    }

    private void Finish()
    {
        if (finished) return;
        finished = true;
        recording = false;
        try { encoder?.Dispose(); } catch (Exception e) { Debug.LogException(e); }
        encoder = null;
        if (audioBuf.IsCreated) audioBuf.Dispose();
        RestoreState();
        File.WriteAllText(StatusPath, $"DONE frames={frameIndex} duration={frameIndex / (float)Fps:F1}s file={OutputPath}");
        Debug.Log($"[DemoVideo] Saved {OutputPath} ({frameIndex} frames)");
        EditorApplication.isPlaying = false;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (!finished)
        {
            finished = true;
            recording = false;
            try { encoder?.Dispose(); } catch (Exception e) { Debug.LogException(e); }
            if (audioBuf.IsCreated) audioBuf.Dispose();
            RestoreState();
            File.WriteAllText(StatusPath, $"ABORTED frames={frameIndex} shot={shotName}");
        }
    }

    // ======================================================================
    //  Helpers
    // ======================================================================
    private void BackupPrefs()
    {
        foreach (string k in IntKeys) savedPrefs[k] = PlayerPrefs.HasKey(k) ? (object)PlayerPrefs.GetInt(k) : null;
        foreach (string k in FloatKeys) savedPrefs[k] = PlayerPrefs.HasKey(k) ? (object)PlayerPrefs.GetFloat(k) : null;
    }

    private void RestoreState()
    {
        Time.captureFramerate = 0;
        Physics2D.IgnoreLayerCollision(8, 10, savedIgnore);
        foreach (var kv in savedPrefs)
        {
            if (kv.Value == null) PlayerPrefs.DeleteKey(kv.Key);
            else if (kv.Value is int i) PlayerPrefs.SetInt(kv.Key, i);
            else if (kv.Value is float f) PlayerPrefs.SetFloat(kv.Key, f);
        }
        PlayerPrefs.Save();
    }

    private static IEnumerator Wait(float seconds)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(seconds * Fps));
        for (int i = 0; i < n; i++) yield return null;
    }

    private static IEnumerator WaitUntil(Func<bool> cond, float timeout)
    {
        int n = Mathf.RoundToInt(timeout * Fps);
        while (n-- > 0 && !cond()) yield return null;
    }

    private static IEnumerator WaitScene(string name, float timeout)
    {
        yield return WaitUntil(() => SceneManager.GetActiveScene().name == name, timeout);
        yield return null;
    }

    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static T F<T>(object o, string name)
    {
        if (o == null) return default;
        FieldInfo f = o.GetType().GetField(name, AnyInstance);
        object v = f?.GetValue(o);
        return v is T t ? t : default;
    }

    private static void SetF(object o, string name, object value)
    {
        o?.GetType().GetField(name, AnyInstance)?.SetValue(o, value);
    }
}
#endif
