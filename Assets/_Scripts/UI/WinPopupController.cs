using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class WinPopupController : MonoBehaviour
{
    public static bool IsAnyOpen { get; private set; }

    [Header("Root Overlay & Card")]
    [SerializeField] private GameObject popupOverlay;
    [SerializeField] private RectTransform popupCardRect;

    [Header("Header")]
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI subtitleText;

    [Header("Hero Celebration")]
    [SerializeField] private RectTransform dylanRect;
    [SerializeField] private UnityEngine.UI.Image dylanImage;
    [SerializeField] private Sprite dylanJumpSprite;
    [SerializeField] private Sprite dylanIdleSprite;
    [SerializeField] private RectTransform burstRingRect;
    [SerializeField] private UnityEngine.UI.Image burstRingImage;
    [SerializeField] private RectTransform[] bubbleRects;

    [Header("Stats")]
    [SerializeField] private TextMeshProUGUI clearTimeText;
    [SerializeField] private TextMeshProUGUI powerUpsLabelText;

    [Header("Power-Up Slots")]
    [SerializeField] private UnityEngine.UI.Image snorkelSlotBorder;
    [SerializeField] private UnityEngine.UI.Image snorkelSlotBg;
    [SerializeField] private UnityEngine.UI.Image snorkelIcon;

    [SerializeField] private UnityEngine.UI.Image shoesSlotBorder;
    [SerializeField] private UnityEngine.UI.Image shoesSlotBg;
    [SerializeField] private UnityEngine.UI.Image shoesIcon;

    [SerializeField] private UnityEngine.UI.Image potionSlotBorder;
    [SerializeField] private UnityEngine.UI.Image potionSlotBg;
    [SerializeField] private UnityEngine.UI.Image potionIcon;

    [Header("Buttons")]
    [SerializeField] private UnityEngine.UI.Button primaryButton;
    [SerializeField] private TextMeshProUGUI primaryButtonText;
    [SerializeField] private UnityEngine.UI.Button replayButton;
    [SerializeField] private UnityEngine.UI.Button homeButton;

    [Header("Optional Audio")]
    [SerializeField] private AudioSource uiAudioSource;
    [SerializeField] private AudioClip victoryClip;
    [SerializeField] private AudioClip clickClip;

    private static readonly Color SnorkelBorderActive = new Color(0.478f, 0.843f, 0.941f, 1f);
    private static readonly Color SnorkelBgActive = new Color(0.086f, 0.169f, 0.239f, 1f);
    private static readonly Color ShoesBorderActive = new Color(0.965f, 0.882f, 0.145f, 1f);
    private static readonly Color ShoesBgActive = new Color(0.173f, 0.165f, 0.094f, 1f);
    private static readonly Color PotionBorderActive = new Color(0.937f, 0.137f, 0.235f, 1f);
    private static readonly Color PotionBgActive = new Color(0.188f, 0.086f, 0.133f, 1f);

    private static readonly Color SlotBorderInactive = new Color(0.149f, 0.259f, 0.349f, 1f);
    private static readonly Color SlotBgInactive = new Color(0.067f, 0.106f, 0.169f, 1f);
    private static readonly Color IconActiveColor = Color.white;
    private static readonly Color IconInactiveColor = new Color(0.55f, 0.62f, 0.72f, 0.38f);

    private float elapsedLevelTime;
    private bool isOpen;
    private bool isFinalLevel;
    private int nextBuildIndex = -1;

    private Vector2 dylanBasePos;
    private Vector2[] bubbleBasePositions;
    private float animTimer;
    private float cardPopTimer;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        if (dylanRect != null)
            dylanBasePos = dylanRect.anchoredPosition;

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

        isOpen = false;
        IsAnyOpen = false;
        elapsedLevelTime = 0f;

        if (popupOverlay != null)
            popupOverlay.SetActive(false);
    }

    private void Start()
    {
        if (!isOpen && popupOverlay != null)
            popupOverlay.SetActive(false);
    }

    private void OnDestroy()
    {
        if (isOpen)
        {
            Time.timeScale = 1f;
            IsAnyOpen = false;
        }
    }

    private void Update()
    {
        if (!isOpen)
        {
            elapsedLevelTime += Time.deltaTime;
            return;
        }

        AnimateCelebration(Time.unscaledDeltaTime);
    }

    public void ShowWin(bool hasSnorkel, bool hasShoes, bool hasPotion)
    {
        if (isOpen) return;

        SettingsPopupController settings = FindFirstObjectByType<SettingsPopupController>();
        if (settings != null && settings.IsOpen)
        {
            settings.SetOpen(false, false);
        }

        isOpen = true;
        IsAnyOpen = true;
        animTimer = 0f;
        cardPopTimer = 0f;

        ResolveStageMetadata(out int stageNumber, out int totalStages, out string stageTitle, out string stageSubtitle);

        if (titleText != null)
            titleText.text = stageTitle;

        if (subtitleText != null)
            subtitleText.text = stageSubtitle;

        if (primaryButtonText != null)
            primaryButtonText.text = isFinalLevel ? "PLAY AGAIN" : "NEXT LEVEL";

        if (clearTimeText != null)
            clearTimeText.text = FormatTime(elapsedLevelTime);

        int collected = (hasSnorkel ? 1 : 0) + (hasShoes ? 1 : 0) + (hasPotion ? 1 : 0);
        if (powerUpsLabelText != null)
            powerUpsLabelText.text = $"POWER-UPS {collected}/3";

        ApplySlotVisual(hasSnorkel, snorkelSlotBorder, snorkelSlotBg, snorkelIcon, SnorkelBorderActive, SnorkelBgActive);
        ApplySlotVisual(hasShoes, shoesSlotBorder, shoesSlotBg, shoesIcon, ShoesBorderActive, ShoesBgActive);
        ApplySlotVisual(hasPotion, potionSlotBorder, potionSlotBg, potionIcon, PotionBorderActive, PotionBgActive);

        if (popupCardRect != null)
            popupCardRect.localScale = Vector3.one * 0.92f;

        if (popupOverlay != null)
            popupOverlay.SetActive(true);

        if (titleText != null)
        {
            RectTransform titleRow = titleText.transform.parent as RectTransform;
            if (titleRow != null)
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(titleRow);
        }

        Time.timeScale = 0f;
        PlaySfx(victoryClip, 0.85f);
    }

    private void WireListeners()
    {
        if (primaryButton != null) primaryButton.onClick.AddListener(HandlePrimaryAction);
        if (replayButton != null) replayButton.onClick.AddListener(HandleReplay);
        if (homeButton != null) homeButton.onClick.AddListener(HandleHome);
    }

    private void ResolveStageMetadata(out int stageNumber, out int totalStages, out string stageTitle, out string stageSubtitle)
    {
        Scene active = SceneManager.GetActiveScene();
        int activeIndex = active.buildIndex;
        int sceneCount = SceneManager.sceneCountInBuildSettings;

        totalStages = 0;
        stageNumber = 1;
        nextBuildIndex = -1;

        for (int i = 0; i < sceneCount; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);

            if (string.Equals(name, SceneLoader.LoadingSceneName, System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, SceneLoader.HomeSceneName, System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            totalStages++;
            if (i == activeIndex)
            {
                stageNumber = totalStages;
            }
            else if (i > activeIndex && nextBuildIndex < 0)
            {
                nextBuildIndex = i;
            }
        }

        if (totalStages <= 0) totalStages = 1;
        isFinalLevel = nextBuildIndex < 0;

        if (isFinalLevel)
        {
            stageTitle = "VICTORY!";
            stageSubtitle = totalStages > 1 ? $"ALL {totalStages} LEVELS CLEARED!" : "BOSS SLIME DEFEATED";
        }
        else
        {
            stageTitle = $"LEVEL {stageNumber} CLEAR!";
            string flavor = stageNumber == 2 ? "MIRROR CAVERN CONQUERED" : "BOSS SLIME DEFEATED";
            stageSubtitle = $"STAGE {stageNumber} / {totalStages}  |  {flavor}";
        }
    }

    private void ApplySlotVisual(
        bool collected,
        UnityEngine.UI.Image borderImg,
        UnityEngine.UI.Image bgImg,
        UnityEngine.UI.Image iconImg,
        Color activeBorder,
        Color activeBg)
    {
        if (borderImg != null)
            borderImg.color = collected ? activeBorder : SlotBorderInactive;
        if (bgImg != null)
            bgImg.color = collected ? activeBg : SlotBgInactive;
        if (iconImg != null)
            iconImg.color = collected ? IconActiveColor : IconInactiveColor;
    }

    private void AnimateCelebration(float dt)
    {
        animTimer += dt;

        // Subtle entrance pop
        if (popupCardRect != null && cardPopTimer < 0.18f)
        {
            cardPopTimer += dt;
            float t = Mathf.Clamp01(cardPopTimer / 0.18f);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            popupCardRect.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, ease);
        }

        // Hopping Dylan + jump/idle sprite toggle
        if (dylanRect != null)
        {
            float hopWave = Mathf.Abs(Mathf.Sin(animTimer * 3.5f));
            dylanRect.anchoredPosition = dylanBasePos + new Vector2(0f, Mathf.Round(hopWave * 14f));
        }

        if (dylanImage != null && dylanJumpSprite != null && dylanIdleSprite != null)
        {
            bool showJump = ((int)(animTimer / 0.45f) % 2) == 0;
            dylanImage.sprite = showJump ? dylanJumpSprite : dylanIdleSprite;
        }

        // Pulsing burst ring behind Dylan
        if (burstRingRect != null)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(animTimer * 3.9f);
            burstRingRect.localScale = Vector3.one * Mathf.Lerp(0.94f, 1.08f, pulse);
            if (burstRingImage != null)
            {
                Color c = burstRingImage.color;
                c.a = Mathf.Lerp(0.72f, 1f, pulse);
                burstRingImage.color = c;
            }
        }

        // Mirrored ambient rising bubbles
        if (bubbleRects != null && bubbleBasePositions != null)
        {
            for (int i = 0; i < bubbleRects.Length; i++)
            {
                RectTransform b = bubbleRects[i];
                if (b == null) continue;

                float phaseOffset = (i / 2) * 1.1f;
                float cycle = Mathf.Repeat((animTimer + phaseOffset) / 2.5f, 1f);
                b.anchoredPosition = bubbleBasePositions[i] + new Vector2(0f, cycle * 44f);

                UnityEngine.UI.Image img = b.GetComponent<UnityEngine.UI.Image>();
                if (img != null)
                {
                    float alpha = cycle < 0.25f
                        ? Mathf.Lerp(0f, 0.75f, cycle / 0.25f)
                        : Mathf.Lerp(0.75f, 0f, (cycle - 0.25f) / 0.75f);
                    Color c = img.color;
                    c.a = alpha;
                    img.color = c;
                }
            }
        }
    }

    private void HandlePrimaryAction()
    {
        PlaySfx(clickClip, 0.65f);
        Time.timeScale = 1f;
        isOpen = false;
        IsAnyOpen = false;

        if (isFinalLevel)
        {
            SceneLoader.LoadScene(SceneLoader.Level1SceneName);
        }
        else
        {
            SceneLoader.LoadSceneByBuildIndex(nextBuildIndex);
        }
    }

    private void HandleReplay()
    {
        PlaySfx(clickClip, 0.65f);
        Time.timeScale = 1f;
        isOpen = false;
        IsAnyOpen = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void HandleHome()
    {
        PlaySfx(clickClip, 0.65f);
        Time.timeScale = 1f;
        isOpen = false;
        IsAnyOpen = false;
        SceneLoader.LoadScene(SceneLoader.HomeSceneName);
    }

    private static string FormatTime(float seconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(seconds));
        int mins = totalSeconds / 60;
        int secs = totalSeconds % 60;
        return $"{mins:00}:{secs:00}";
    }

    private void PlaySfx(AudioClip clip, float baseVolume)
    {
        UIAudioPlayer.Play(clip, baseVolume, uiAudioSource);
    }
}
