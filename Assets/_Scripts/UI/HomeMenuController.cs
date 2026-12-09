using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class HomeMenuController : MonoBehaviour
{
    public static bool IsLevelSelectOpen { get; private set; }

    [Header("Views")]
    [SerializeField] private GameObject mainMenuGroup;
    [SerializeField] private GameObject levelSelectOverlay;
    [SerializeField] private RectTransform levelSelectCardRect;

    [Header("Main Menu Buttons")]
    [SerializeField] private UnityEngine.UI.Button playButton;
    [SerializeField] private UnityEngine.UI.Button levelsButton;
    [SerializeField] private UnityEngine.UI.Button settingsButton;
    [SerializeField] private UnityEngine.UI.Button quitButton;

    [Header("Level Select Buttons")]
    [SerializeField] private UnityEngine.UI.Button level1Button;
    [SerializeField] private UnityEngine.UI.Button level2Button;
    [SerializeField] private UnityEngine.UI.Button level3Button;
    [SerializeField] private UnityEngine.UI.Button backButton;

    [Header("Diorama Animation")]
    [SerializeField] private UnityEngine.UI.Image dylanImage;
    [SerializeField] private Sprite[] dylanRunFrames;
    [SerializeField] private RectTransform burstRingRect;
    [SerializeField] private UnityEngine.UI.Image burstRingImage;
    [SerializeField] private RectTransform slimeRect;
    [SerializeField] private RectTransform[] powerUpSlots;
    [SerializeField] private RectTransform[] bubbleRects;

    [Header("Optional Settings Reference & SFX")]
    [SerializeField] private SettingsPopupController settingsPopup;
    [SerializeField] private AudioSource uiAudioSource;
    [SerializeField] private AudioClip clickClip;
    [SerializeField] private AudioClip popupOpenClip;
    [SerializeField] private AudioClip popupCloseClip;

    [Header("Level Progression (Level N+1 unlocks after clearing Level N)")]
    [SerializeField] private Sprite lockIconSprite;
    [SerializeField] private TMPro.TMP_Text playButtonText;
    [SerializeField] private TMPro.TMP_Text controlsText;

    private static readonly Color LockedFrameColor = new Color32(0x22, 0x30, 0x3F, 0xFF);
    private static readonly Color LockedInnerColor = new Color32(0x0A, 0x11, 0x1C, 0xFF);
    private static readonly Color LockedStageColor = new Color32(0x3E, 0x54, 0x68, 0xFF);
    private static readonly Color LockedNameColor = new Color32(0x4D, 0x63, 0x78, 0xFF);
    private static readonly Color LockedDescColor = new Color32(0x7D, 0x93, 0xA8, 0xFF);
    private static readonly Color LockedTagColor = new Color32(0x2A, 0x36, 0x46, 0xFF);
    private static readonly Color LockedTagTextColor = new Color32(0x6F, 0x8B, 0xA3, 0xFF);
    private static readonly Color AccentYellow = new Color32(0xF7, 0xE2, 0x25, 0xFF);
    private static readonly Color FrameColor = new Color32(0x26, 0x42, 0x59, 0xFF);
    private static readonly Color InnerColor = new Color32(0x0D, 0x17, 0x26, 0xFF);
    private static readonly Color LabelColor = new Color32(0x9E, 0xC6, 0xDE, 0xFF);

    private class LevelCardView
    {
        public RectTransform rect;
        public UnityEngine.UI.Image frame, inner, tag;
        public TMPro.TMP_Text stageText, nameText, descText, tagText;
        public Color frameColor, innerColor, tagColor, stageColor, nameColor, descColor, tagTextColor;
        public string descLabel, tagLabel;
        public GameObject lockIcon, clearedBadge;
    }

    private LevelCardView[] levelCards;
    private UnityEngine.UI.Image[] progressPips;
    private TMPro.TMP_Text progressCountText;
    private string controlsDefaultText;
    private Coroutine controlsWarnRoutine;
    private Coroutine shakeRoutine;
    private RectTransform shakingRect;
    private Vector2 shakeBasePos;

    private Vector2[] powerUpBasePositions;
    private Vector2[] bubbleBasePositions;
    private Vector2 slimeBasePos;
    private float animTimer;
    private float modalPopTimer;
    private bool levelSelectOpen;

    private void Awake()
    {
        Time.timeScale = 1f;
        IsLevelSelectOpen = false;
        levelSelectOpen = false;

        if (slimeRect != null)
            slimeBasePos = slimeRect.anchoredPosition;

        if (powerUpSlots != null && powerUpSlots.Length > 0)
        {
            powerUpBasePositions = new Vector2[powerUpSlots.Length];
            for (int i = 0; i < powerUpSlots.Length; i++)
            {
                if (powerUpSlots[i] != null)
                    powerUpBasePositions[i] = powerUpSlots[i].anchoredPosition;
            }
        }

        if (bubbleRects != null && bubbleRects.Length > 0)
        {
            bubbleBasePositions = new Vector2[bubbleRects.Length];
            for (int i = 0; i < bubbleRects.Length; i++)
            {
                if (bubbleRects[i] != null)
                    bubbleBasePositions[i] = bubbleRects[i].anchoredPosition;
            }
        }

        WireListeners();
        SetupProgression();
        SetLevelSelectOpen(false, false);
    }

    private void Start()
    {
        if (settingsPopup == null)
            settingsPopup = FindFirstObjectByType<SettingsPopupController>();

        SettingsManager.EnsureInitialized();
        SettingsManager.ApplyAudioToActiveScene();
    }

    private void OnDestroy()
    {
        IsLevelSelectOpen = false;
    }

    private void Update()
    {
        if (levelSelectOpen &&
            (settingsPopup == null || !settingsPopup.IsOpen) &&
            Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CloseLevelSelect();
        }

        AnimateDiorama(Time.unscaledDeltaTime);
    }

    public void OpenLevelSelect()
    {
        RefreshProgression();
        SetLevelSelectOpen(true, true);
    }

    public void CloseLevelSelect()
    {
        SetLevelSelectOpen(false, true);
    }

    public void SetLevelSelectOpen(bool open, bool playSound)
    {
        levelSelectOpen = open;
        IsLevelSelectOpen = open;

        if (levelSelectOverlay != null)
            levelSelectOverlay.SetActive(open);

        if (mainMenuGroup != null)
            mainMenuGroup.SetActive(!open);

        if (open)
        {
            modalPopTimer = 0f;
            if (levelSelectCardRect != null)
                levelSelectCardRect.localScale = Vector3.one * 0.94f;
        }

        if (playSound)
        {
            AudioClip clip = open ? (popupOpenClip != null ? popupOpenClip : clickClip)
                                  : (popupCloseClip != null ? popupCloseClip : clickClip);
            UIAudioPlayer.Play(clip, 0.72f, uiAudioSource);
        }
    }

    private void WireListeners()
    {
        if (playButton != null) playButton.onClick.AddListener(HandlePlay);
        if (levelsButton != null) levelsButton.onClick.AddListener(OpenLevelSelect);
        if (settingsButton != null) settingsButton.onClick.AddListener(HandleOpenSettings);
        if (quitButton != null) quitButton.onClick.AddListener(HandleQuit);

        if (level1Button != null) level1Button.onClick.AddListener(() => HandleLevelCard(0));
        if (level2Button != null) level2Button.onClick.AddListener(() => HandleLevelCard(1));
        if (level3Button != null) level3Button.onClick.AddListener(() => HandleLevelCard(2));
        if (backButton != null) backButton.onClick.AddListener(CloseLevelSelect);
    }

    private void HandlePlay()
    {
        LoadStage(LevelProgress.GetSceneName(LevelProgress.NextLevelIndex));
    }

    private void HandleLevelCard(int index)
    {
        if (LevelProgress.IsUnlocked(index))
        {
            LoadStage(LevelProgress.GetSceneName(index));
            return;
        }

        PlayClickSfx();
        if (levelCards != null && index < levelCards.Length && levelCards[index] != null)
            Shake(levelCards[index].rect);
        ShowControlsWarning($"<color=#EF233C>LOCKED</color>   CLEAR LEVEL {index} TO UNLOCK LEVEL {index + 1}");
    }

    // ---------- Level progression / lock UI ----------

    private void SetupProgression()
    {
        if (playButtonText == null && playButton != null)
            playButtonText = playButton.GetComponentInChildren<TMPro.TMP_Text>(true);

        if (controlsText == null && mainMenuGroup != null)
        {
            Transform t = mainMenuGroup.transform.Find("MenuCard/ContentStack/ControlsBar/Inner/ControlsText");
            if (t != null) controlsText = t.GetComponent<TMPro.TMP_Text>();
        }
        if (controlsText != null)
            controlsDefaultText = controlsText.text;

        UnityEngine.UI.Button[] buttons = { level1Button, level2Button, level3Button };
        levelCards = new LevelCardView[buttons.Length];
        for (int i = 0; i < buttons.Length; i++)
            levelCards[i] = BuildCardView(buttons[i]);

        BuildProgressRow();
        RefreshProgression();
    }

    private LevelCardView BuildCardView(UnityEngine.UI.Button button)
    {
        if (button == null) return null;

        Transform inner = button.transform.Find("Inner");
        if (inner == null) return null;

        var v = new LevelCardView
        {
            rect = button.transform as RectTransform,
            frame = button.GetComponent<UnityEngine.UI.Image>(),
            inner = inner.GetComponent<UnityEngine.UI.Image>(),
            stageText = FindText(inner, "StageTag"),
            nameText = FindText(inner, "LevelName"),
            descText = FindText(inner, "LevelDesc"),
        };

        Transform tag = inner.Find("PlayTag");
        if (tag != null)
        {
            v.tag = tag.GetComponent<UnityEngine.UI.Image>();
            v.tagText = tag.GetComponentInChildren<TMPro.TMP_Text>(true);
        }

        if (v.frame != null) v.frameColor = v.frame.color;
        if (v.inner != null) v.innerColor = v.inner.color;
        if (v.tag != null) v.tagColor = v.tag.color;
        if (v.stageText != null) v.stageColor = v.stageText.color;
        if (v.nameText != null) v.nameColor = v.nameText.color;
        if (v.descText != null) { v.descColor = v.descText.color; v.descLabel = v.descText.text; }
        if (v.tagText != null) { v.tagTextColor = v.tagText.color; v.tagLabel = v.tagText.text; }

        TMPro.TMP_FontAsset font = v.nameText != null ? v.nameText.font : null;

        // Lock icon to the left of the "LOCKED" label inside the play tag.
        if (tag != null && lockIconSprite != null)
        {
            var icon = new GameObject("LockIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            var rt = (RectTransform)icon.transform;
            rt.SetParent(tag, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(26f, 26f);
            rt.anchoredPosition = new Vector2(-84f, 0f);
            var img = icon.GetComponent<UnityEngine.UI.Image>();
            img.sprite = lockIconSprite;
            img.color = LockedTagTextColor;
            img.raycastTarget = false;
            v.lockIcon = icon;
        }

        // Yellow "CLEARED" badge sitting on the card's top edge.
        var badge = new GameObject("ClearedBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
        var brt = (RectTransform)badge.transform;
        brt.SetParent(button.transform, false);
        brt.anchorMin = brt.anchorMax = new Vector2(1f, 1f);
        brt.pivot = new Vector2(1f, 0.5f);
        brt.sizeDelta = new Vector2(104f, 28f);
        brt.anchoredPosition = new Vector2(-12f, 0f);
        var bimg = badge.GetComponent<UnityEngine.UI.Image>();
        bimg.color = AccentYellow;
        bimg.raycastTarget = false;
        TMPro.TMP_Text btxt = CreateText(brt, "Text", "CLEARED", 16f, InnerColor, font);
        btxt.rectTransform.anchorMin = Vector2.zero;
        btxt.rectTransform.anchorMax = Vector2.one;
        btxt.rectTransform.sizeDelta = Vector2.zero;
        v.clearedBadge = badge;

        return v;
    }

    private void BuildProgressRow()
    {
        if (mainMenuGroup == null) return;
        Transform menuCard = mainMenuGroup.transform.Find("MenuCard");
        var menuRect = menuCard as RectTransform;
        if (menuRect == null) return;

        TMPro.TMP_FontAsset font = controlsText != null ? controlsText.font : null;

        var row = new GameObject("ProgressRow", typeof(RectTransform), typeof(UnityEngine.UI.HorizontalLayoutGroup), typeof(UnityEngine.UI.ContentSizeFitter));
        var rowRect = (RectTransform)row.transform;
        rowRect.SetParent(mainMenuGroup.transform, false);
        rowRect.anchorMin = rowRect.anchorMax = menuRect.anchorMin;
        rowRect.pivot = new Vector2(0.5f, 0.5f);
        rowRect.anchoredPosition = menuRect.anchoredPosition + new Vector2(0f, -menuRect.sizeDelta.y * 0.5f - 34f);
        var layout = row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var fitter = row.GetComponent<UnityEngine.UI.ContentSizeFitter>();
        fitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

        TMPro.TMP_Text label = CreateText(rowRect, "Label", "CLEARED", 20f, LabelColor, font);
        label.rectTransform.sizeDelta = new Vector2(110f, 30f);

        progressPips = new UnityEngine.UI.Image[LevelProgress.LevelCount];
        for (int i = 0; i < progressPips.Length; i++)
        {
            var pip = new GameObject("Pip" + (i + 1), typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            var prt = (RectTransform)pip.transform;
            prt.SetParent(rowRect, false);
            prt.sizeDelta = new Vector2(26f, 26f);
            var frameImg = pip.GetComponent<UnityEngine.UI.Image>();
            frameImg.color = FrameColor;
            frameImg.raycastTarget = false;

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            var frt = (RectTransform)fill.transform;
            frt.SetParent(prt, false);
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.sizeDelta = new Vector2(-6f, -6f);
            progressPips[i] = fill.GetComponent<UnityEngine.UI.Image>();
            progressPips[i].raycastTarget = false;
        }

        progressCountText = CreateText(rowRect, "Count", "0 / 3", 20f, AccentYellow, font);
        progressCountText.rectTransform.sizeDelta = new Vector2(70f, 30f);
    }

    private void RefreshProgression()
    {
        int cleared = LevelProgress.ClearedCount;

        if (playButtonText != null)
        {
            playButtonText.richText = true;
            playButtonText.text = (cleared == 0 || LevelProgress.AllCleared)
                ? "PLAY"
                : $"CONTINUE  <size=62%><color=#CFF5D3>LEVEL {LevelProgress.NextLevelIndex + 1}</color></size>";
        }

        if (progressPips != null)
        {
            for (int i = 0; i < progressPips.Length; i++)
            {
                if (progressPips[i] != null)
                    progressPips[i].color = i < cleared ? AccentYellow : InnerColor;
            }
        }
        if (progressCountText != null)
            progressCountText.text = $"{cleared} / {LevelProgress.LevelCount}";

        if (levelCards == null) return;
        for (int i = 0; i < levelCards.Length; i++)
            ApplyCardState(levelCards[i], i);
    }

    private void ApplyCardState(LevelCardView v, int index)
    {
        if (v == null) return;
        bool unlocked = LevelProgress.IsUnlocked(index);

        if (v.frame != null) v.frame.color = unlocked ? v.frameColor : LockedFrameColor;
        if (v.inner != null) v.inner.color = unlocked ? v.innerColor : LockedInnerColor;
        if (v.tag != null) v.tag.color = unlocked ? v.tagColor : LockedTagColor;
        if (v.stageText != null) v.stageText.color = unlocked ? v.stageColor : LockedStageColor;
        if (v.nameText != null) v.nameText.color = unlocked ? v.nameColor : LockedNameColor;
        if (v.descText != null)
        {
            v.descText.text = unlocked ? v.descLabel : $"Clear Level {index} first";
            v.descText.color = unlocked ? v.descColor : LockedDescColor;
        }
        if (v.tagText != null)
        {
            v.tagText.text = unlocked ? v.tagLabel : "LOCKED";
            v.tagText.color = unlocked ? v.tagTextColor : LockedTagTextColor;
        }
        if (v.lockIcon != null) v.lockIcon.SetActive(!unlocked);
        if (v.clearedBadge != null) v.clearedBadge.SetActive(LevelProgress.IsCleared(index));
    }

    private void ShowControlsWarning(string message)
    {
        if (controlsText == null) return;
        if (controlsWarnRoutine != null) StopCoroutine(controlsWarnRoutine);
        controlsWarnRoutine = StartCoroutine(ControlsWarningRoutine(message));
    }

    private IEnumerator ControlsWarningRoutine(string message)
    {
        controlsText.text = message;
        yield return new WaitForSecondsRealtime(2.2f);
        controlsText.text = controlsDefaultText;
        controlsWarnRoutine = null;
    }

    private void Shake(RectTransform target)
    {
        if (target == null) return;
        if (shakeRoutine != null)
        {
            StopCoroutine(shakeRoutine);
            if (shakingRect != null) shakingRect.anchoredPosition = shakeBasePos;
        }
        shakeRoutine = StartCoroutine(ShakeRoutine(target));
    }

    private IEnumerator ShakeRoutine(RectTransform target)
    {
        shakingRect = target;
        shakeBasePos = target.anchoredPosition;
        const float duration = 0.32f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float damp = 1f - t / duration;
            target.anchoredPosition = shakeBasePos + new Vector2(Mathf.Round(Mathf.Sin(t * 60f) * 8f * damp), 0f);
            yield return null;
        }
        target.anchoredPosition = shakeBasePos;
        shakingRect = null;
        shakeRoutine = null;
    }

    private static TMPro.TMP_Text FindText(Transform parent, string childName)
    {
        Transform t = parent.Find(childName);
        return t != null ? t.GetComponent<TMPro.TMP_Text>() : null;
    }

    private static TMPro.TMP_Text CreateText(RectTransform parent, string name, string text, float size, Color color, TMPro.TMP_FontAsset font)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        var tmp = go.GetComponent<TMPro.TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = TMPro.FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }

    private void LoadStage(string sceneName)
    {
        PlayClickSfx();
        Time.timeScale = 1f;
        IsLevelSelectOpen = false;
        SceneLoader.LoadScene(sceneName);
    }

    private void HandleOpenSettings()
    {
        if (settingsPopup == null)
            settingsPopup = FindFirstObjectByType<SettingsPopupController>();

        if (settingsPopup != null)
        {
            settingsPopup.OpenPopup();
        }
        else
        {
            PlayClickSfx();
        }
    }

    private void HandleQuit()
    {
        PlayClickSfx();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void AnimateDiorama(float dt)
    {
        animTimer += dt;

        // Modal pop-in
        if (levelSelectOpen && levelSelectCardRect != null && modalPopTimer < 0.16f)
        {
            modalPopTimer += dt;
            float t = Mathf.Clamp01(modalPopTimer / 0.16f);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            levelSelectCardRect.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, ease);
        }

        // Dylan run cycle
        if (dylanImage != null && dylanRunFrames != null && dylanRunFrames.Length > 0)
        {
            int idx = ((int)(animTimer / 0.24f)) % dylanRunFrames.Length;
            if (dylanRunFrames[idx] != null)
                dylanImage.sprite = dylanRunFrames[idx];
        }

        // Burst glow pulse behind Dylan
        if (burstRingRect != null)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(animTimer * 3.2f);
            burstRingRect.localScale = Vector3.one * Mathf.Lerp(0.92f, 1.06f, pulse);
            if (burstRingImage != null)
            {
                Color c = burstRingImage.color;
                c.a = Mathf.Lerp(0.45f, 0.72f, pulse);
                burstRingImage.color = c;
            }
        }

        // Floating Power-Ups
        if (powerUpSlots != null && powerUpBasePositions != null)
        {
            for (int i = 0; i < powerUpSlots.Length; i++)
            {
                RectTransform slot = powerUpSlots[i];
                if (slot == null) continue;
                float bob = Mathf.Sin((animTimer + i * 0.35f) * 3.4f) * 7f;
                slot.anchoredPosition = powerUpBasePositions[i] + new Vector2(0f, Mathf.Round(bob));
            }
        }

        // Slime squish idle
        if (slimeRect != null)
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(animTimer * 4.5f);
            float sx = Mathf.Lerp(1f, 1.07f, wave);
            float sy = Mathf.Lerp(1f, 0.92f, wave);
            slimeRect.localScale = new Vector3(sx, sy, 1f);
            slimeRect.anchoredPosition = slimeBasePos + new Vector2(0f, -wave * 3f);
        }

        // Rising ambient bubbles from underground water
        if (bubbleRects != null && bubbleBasePositions != null)
        {
            for (int i = 0; i < bubbleRects.Length; i++)
            {
                RectTransform b = bubbleRects[i];
                if (b == null) continue;

                float phaseOffset = (i / 2) * 1.25f;
                float cycle = Mathf.Repeat((animTimer + phaseOffset) / 3.0f, 1f);
                b.anchoredPosition = bubbleBasePositions[i] + new Vector2(0f, cycle * 110f);

                UnityEngine.UI.Image img = b.GetComponent<UnityEngine.UI.Image>();
                if (img != null)
                {
                    float alpha = cycle < 0.25f
                        ? Mathf.Lerp(0f, 0.72f, cycle / 0.25f)
                        : Mathf.Lerp(0.72f, 0f, (cycle - 0.25f) / 0.75f);
                    Color c = img.color;
                    c.a = alpha;
                    img.color = c;
                }
            }
        }
    }

    private void PlayClickSfx()
    {
        UIAudioPlayer.Play(clickClip, 0.65f, uiAudioSource);
    }
}
