using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum DeathCause
{
    Slime,
    Boss,
    Spikes,
    Drowned
}

public class LosePopupController : MonoBehaviour
{
    public static bool IsAnyOpen { get; private set; }

    // Consecutive attempts on the same scene (reset when another scene is played).
    private static string attemptSceneName;
    private static int attemptCount;

    [Header("Root Overlay & Card")]
    [SerializeField] private GameObject popupOverlay;
    [SerializeField] private RectTransform popupCardRect;

    [Header("Header")]
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI subtitleText;

    [Header("Fallen Dylan")]
    [SerializeField] private RectTransform dylanRect;
    [SerializeField] private UnityEngine.UI.Image dylanImage;
    [SerializeField] private Sprite deadBaseSprite;
    [SerializeField] private Sprite deadSnorkelSprite;
    [SerializeField] private Sprite deadShoesSprite;
    [SerializeField] private Sprite deadCompleteSprite;
    [SerializeField] private RectTransform[] starRects;
    [SerializeField] private RectTransform[] bubbleRects;

    [Header("Cause & Tip")]
    [SerializeField] private TextMeshProUGUI causeText;
    [SerializeField] private TextMeshProUGUI tipText;

    [Header("Stats")]
    [SerializeField] private TextMeshProUGUI timeSurvivedText;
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
    [SerializeField] private UnityEngine.UI.Button retryButton;
    [SerializeField] private UnityEngine.UI.Button homeButton;

    [Header("Optional Audio")]
    [SerializeField] private AudioSource uiAudioSource;
    [SerializeField] private AudioClip loseClip;
    [SerializeField] private AudioClip clickClip;

    // Same slot palette as WinPopupController so both popups read as a pair.
    private static readonly Color SnorkelBorderActive = new Color(0.478f, 0.843f, 0.941f, 1f);
    private static readonly Color SnorkelBgActive = new Color(0.086f, 0.169f, 0.239f, 1f);
    private static readonly Color ShoesBorderActive = new Color(0.965f, 0.882f, 0.145f, 1f);
    private static readonly Color ShoesBgActive = new Color(0.173f, 0.165f, 0.094f, 1f);
    private static readonly Color PotionBorderActive = new Color(0.937f, 0.137f, 0.235f, 1f);
    private static readonly Color PotionBgActive = new Color(0.188f, 0.086f, 0.133f, 1f);

    private static readonly Color SlotBorderInactive = new Color(0.149f, 0.259f, 0.349f, 1f);
    private static readonly Color SlotBgInactive = new Color(0.067f, 0.106f, 0.169f, 1f);
    private static readonly Color IconActiveColor = Color.white;
    private static readonly Color IconInactiveColor = new Color(0.62f, 0.66f, 0.72f, 0.45f);

    // Dizzy stars orbit an ellipse above Dylan's head (banner-local, top-center anchored).
    private static readonly Vector2 StarOrbitCenter = new Vector2(-13f, -16f);
    private static readonly Vector2 StarOrbitRadius = new Vector2(34f, 6f);

    private bool isOpen;
    private DeathCause currentCause;
    private Vector2 dylanBasePos;
    private Vector2[] bubbleBasePositions;
    private UnityEngine.UI.Graphic[] starGraphics;
    private UnityEngine.UI.Graphic[] bubbleGraphics;
    private float animTimer;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        if (dylanRect != null)
            dylanBasePos = dylanRect.anchoredPosition;

        if (bubbleRects != null)
        {
            bubbleBasePositions = new Vector2[bubbleRects.Length];
            bubbleGraphics = new UnityEngine.UI.Graphic[bubbleRects.Length];
            for (int i = 0; i < bubbleRects.Length; i++)
            {
                if (bubbleRects[i] == null) continue;
                bubbleBasePositions[i] = bubbleRects[i].anchoredPosition;
                bubbleGraphics[i] = bubbleRects[i].GetComponent<UnityEngine.UI.Graphic>();
            }
        }

        if (starRects != null)
        {
            starGraphics = new UnityEngine.UI.Graphic[starRects.Length];
            for (int i = 0; i < starRects.Length; i++)
            {
                if (starRects[i] != null)
                    starGraphics[i] = starRects[i].GetComponent<UnityEngine.UI.Graphic>();
            }
        }

        if (retryButton != null) retryButton.onClick.AddListener(HandleRetry);
        if (homeButton != null) homeButton.onClick.AddListener(HandleHome);
    }

    private void Start()
    {
        isOpen = false;
        IsAnyOpen = false;

        string sceneName = SceneManager.GetActiveScene().name;
        if (attemptSceneName != sceneName)
        {
            attemptSceneName = sceneName;
            attemptCount = 1;
        }
        else
        {
            attemptCount++;
        }

        if (popupOverlay != null)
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
        if (!isOpen) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                HandleRetry();
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                HandleHome();
                return;
            }
        }

        Animate(Time.unscaledDeltaTime);
    }

    public void ShowLose(DeathCause cause, bool hasSnorkel, bool hasShoes, bool hasPotion)
    {
        if (isOpen || WinPopupController.IsAnyOpen) return;

        SettingsPopupController settings = FindFirstObjectByType<SettingsPopupController>();
        if (settings != null && settings.IsOpen)
            settings.SetOpen(false, false);

        isOpen = true;
        IsAnyOpen = true;
        animTimer = 0f;
        currentCause = cause;

        ResolveStage(out int stageNumber, out int totalStages);

        if (titleText != null)
            titleText.text = $"LEVEL {stageNumber} FAILED";

        if (subtitleText != null)
            subtitleText.text = $"STAGE {stageNumber} / {totalStages}  |  ATTEMPT {attemptCount}";

        if (causeText != null)
            causeText.text = GetCauseLabel(cause);

        if (tipText != null)
            tipText.text = "<color=#F6E125><cspace=2>TIP</cspace></color>   " + GetTip(cause);

        if (timeSurvivedText != null)
            timeSurvivedText.text = FormatTime(Time.timeSinceLevelLoad);

        int collected = (hasSnorkel ? 1 : 0) + (hasShoes ? 1 : 0) + (hasPotion ? 1 : 0);
        if (powerUpsLabelText != null)
            powerUpsLabelText.text = $"POWER-UPS {collected}/3";

        ApplySlotVisual(hasSnorkel, snorkelSlotBorder, snorkelSlotBg, snorkelIcon, SnorkelBorderActive, SnorkelBgActive);
        ApplySlotVisual(hasShoes, shoesSlotBorder, shoesSlotBg, shoesIcon, ShoesBorderActive, ShoesBgActive);
        ApplySlotVisual(hasPotion, potionSlotBorder, potionSlotBg, potionIcon, PotionBorderActive, PotionBgActive);

        if (dylanImage != null)
        {
            Sprite dead = GetDeadSprite(hasSnorkel, hasShoes, hasPotion);
            if (dead != null) dylanImage.sprite = dead;
        }

        if (popupCardRect != null)
            popupCardRect.localScale = Vector3.one * 0.92f;

        if (popupOverlay != null)
            popupOverlay.SetActive(true);

        Animate(0f);

        if (retryButton != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(retryButton.gameObject);

        Time.timeScale = 0f;
        PlaySfx(loseClip, 0.85f);
    }

    // Mirrors PlayerMovement.UpdateAnimations' fallback order.
    private Sprite GetDeadSprite(bool hasSnorkel, bool hasShoes, bool hasPotion)
    {
        if (hasSnorkel && hasShoes && hasPotion) return deadCompleteSprite;
        if (hasSnorkel && hasShoes) return deadShoesSprite;
        if (hasSnorkel) return deadSnorkelSprite;
        return deadBaseSprite;
    }

    private static string GetCauseLabel(DeathCause cause)
    {
        switch (cause)
        {
            case DeathCause.Boss: return "DEFEATED BY BOSS SLIME";
            case DeathCause.Spikes: return "FELL ONTO THE SPIKES";
            case DeathCause.Drowned: return "RAN OUT OF BREATH";
            default: return "SQUASHED BY A SLIME";
        }
    }

    private static string GetTip(DeathCause cause)
    {
        switch (cause)
        {
            case DeathCause.Boss: return "GRAB THE POTION FIRST: LASER EYES HIT FROM AFAR.";
            case DeathCause.Spikes: return "THE SHOES BOOST YOUR JUMP OVER WIDE PITS.";
            case DeathCause.Drowned: return "SURFACE TO REFILL BREATH, OR FIND THE SNORKEL.";
            default: return "WAIT FOR THE SLIME TO TURN, THEN RUN PAST.";
        }
    }

    private static void ResolveStage(out int stageNumber, out int totalStages)
    {
        int activeIndex = SceneManager.GetActiveScene().buildIndex;
        int sceneCount = SceneManager.sceneCountInBuildSettings;
        stageNumber = 1;
        totalStages = 0;

        for (int i = 0; i < sceneCount; i++)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
            if (string.Equals(name, SceneLoader.LoadingSceneName, System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, SceneLoader.HomeSceneName, System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            totalStages++;
            if (i == activeIndex)
                stageNumber = totalStages;
        }

        if (totalStages <= 0) totalStages = 1;
    }

    private static void ApplySlotVisual(
        bool collected,
        UnityEngine.UI.Image borderImg,
        UnityEngine.UI.Image bgImg,
        UnityEngine.UI.Image iconImg,
        Color activeBorder,
        Color activeBg)
    {
        if (borderImg != null) borderImg.color = collected ? activeBorder : SlotBorderInactive;
        if (bgImg != null) bgImg.color = collected ? activeBg : SlotBgInactive;
        if (iconImg != null) iconImg.color = collected ? IconActiveColor : IconInactiveColor;
    }

    private void Animate(float dt)
    {
        animTimer += dt;
        float t = animTimer;

        // Card entrance pop (same as WinUI)
        if (popupCardRect != null)
        {
            float k = Mathf.Clamp01(t / 0.18f);
            float ease = 1f - Mathf.Pow(1f - k, 3f);
            popupCardRect.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, ease);
        }

        // Dylan drops onto the ledge with one small bounce, then rests
        if (dylanRect != null)
        {
            float y = 0f;
            if (t < 0.35f)
            {
                float k = t / 0.35f;
                y = 40f * (1f - k * k);
            }
            else if (t < 0.6f)
            {
                y = 8f * Mathf.Sin(Mathf.PI * (t - 0.35f) / 0.25f);
            }
            dylanRect.anchoredPosition = dylanBasePos + new Vector2(0f, Mathf.Round(y));
        }

        bool drowned = currentCause == DeathCause.Drowned;

        // Dizzy stars orbit above the head (hidden when drowned)
        if (starRects != null)
        {
            for (int i = 0; i < starRects.Length; i++)
            {
                RectTransform s = starRects[i];
                if (s == null) continue;

                float a = t * 2.4f + i * 2.094f;
                float sin = Mathf.Sin(a);
                s.anchoredPosition = StarOrbitCenter + new Vector2(
                    Mathf.Round(Mathf.Cos(a) * StarOrbitRadius.x),
                    -Mathf.Round(sin * StarOrbitRadius.y));

                UnityEngine.UI.Graphic g = starGraphics[i];
                if (g != null)
                {
                    Color c = g.color;
                    c.a = drowned ? 0f : (sin > -0.2f ? 1f : 0.45f);
                    g.color = c;
                }
            }
        }

        // Rising bubbles only when drowned
        if (bubbleRects != null && bubbleBasePositions != null)
        {
            for (int i = 0; i < bubbleRects.Length; i++)
            {
                RectTransform b = bubbleRects[i];
                if (b == null) continue;

                float cycle = Mathf.Repeat((t + (i / 2) * 1.1f) / 2.5f, 1f);
                b.anchoredPosition = bubbleBasePositions[i] + new Vector2(0f, cycle * 60f);

                UnityEngine.UI.Graphic g = bubbleGraphics[i];
                if (g != null)
                {
                    float alpha = cycle < 0.25f
                        ? Mathf.Lerp(0f, 0.75f, cycle / 0.25f)
                        : Mathf.Lerp(0.75f, 0f, (cycle - 0.25f) / 0.75f);
                    Color c = g.color;
                    c.a = drowned ? alpha : 0f;
                    g.color = c;
                }
            }
        }
    }

    private void HandleRetry()
    {
        if (!isOpen) return; // Enter also submits the selected button in the same frame

        PlaySfx(clickClip, 0.65f);
        Close();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void HandleHome()
    {
        if (!isOpen) return; // Enter also submits the selected button in the same frame

        PlaySfx(clickClip, 0.65f);
        Close();
        SceneLoader.LoadScene(SceneLoader.HomeSceneName);
    }

    private void Close()
    {
        Time.timeScale = 1f;
        isOpen = false;
        IsAnyOpen = false;
    }

    private static string FormatTime(float seconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }

    private void PlaySfx(AudioClip clip, float baseVolume)
    {
        UIAudioPlayer.Play(clip, baseVolume, uiAudioSource);
    }
}
