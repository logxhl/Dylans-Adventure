using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LoadingScreenController : MonoBehaviour
{
    [Header("Loading Behavior")]
    [SerializeField] private float minimumLoadDuration = 2.8f;
    [SerializeField] private float readyHoldDuration = 0.35f;
    [SerializeField] private float runFrameInterval = 0.14f;
    [SerializeField] private float tipRotateInterval = 2.6f;

    [Header("Progress Bar & Runner")]
    [SerializeField] private RectTransform progressFillRect;
    [SerializeField] private UnityEngine.UI.Image progressFillImage;
    [SerializeField] private RectTransform dylanTrackRect;
    [SerializeField] private RectTransform dylanRunnerRect;
    [SerializeField] private UnityEngine.UI.Image dylanRunnerImage;

    [Header("Dylan Run Sprites (2 Frames Each)")]
    [SerializeField] private Sprite[] baseRunFrames;
    [SerializeField] private Sprite[] snorkelRunFrames;
    [SerializeField] private Sprite[] shoesRunFrames;
    [SerializeField] private Sprite[] completeRunFrames;

    [Header("Power-Up Checkpoints")]
    [SerializeField] private RectTransform snorkelCheckpoint;
    [SerializeField] private RectTransform shoesCheckpoint;
    [SerializeField] private RectTransform potionCheckpoint;
    [SerializeField] private UnityEngine.UI.Image dotSnorkel;
    [SerializeField] private UnityEngine.UI.Image dotShoes;
    [SerializeField] private UnityEngine.UI.Image dotPotion;
    [SerializeField] private TextMeshProUGUI powerTagText;
    [SerializeField] private RectTransform burstRingRect;
    [SerializeField] private UnityEngine.UI.Image burstRingImage;

    [Header("Text Labels")]
    [SerializeField] private TextMeshProUGUI stageBadgeText;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private TextMeshProUGUI percentText;
    [SerializeField] private TextMeshProUGUI tipText;

    [Header("Ambient Bubbles")]
    [SerializeField] private RectTransform[] bubbleRects;
    [SerializeField] private float bubbleRiseSpeed = 38f;
    [SerializeField] private float bubbleMaxHeight = 165f;

    [Header("Optional Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip pickupClip;

    private static readonly string[] GameplayTips =
    {
        "Grab the Snorkel to breathe indefinitely underwater!",
        "Yellow Shoes boost your jump height to reach high ledges.",
        "Drink the Red Potion to unlock Laser Eyes (Left Click).",
        "Watch your Oxygen bar — surfacing refills your breath.",
        "Defeat the giant Boss Slime to unlock the next level!"
    };

    private static readonly Color InactiveDotColor = new Color(0.075f, 0.114f, 0.169f, 1f);
    private static readonly Color SnorkelColor = new Color(0.478f, 0.843f, 0.941f, 1f);
    private static readonly Color ShoesColor = new Color(0.969f, 0.886f, 0.145f, 1f);
    private static readonly Color PotionColor = new Color(0.937f, 0.137f, 0.235f, 1f);

    private const float SnorkelThreshold = 0.33f;
    private const float ShoesThreshold = 0.66f;
    private const float PotionThreshold = 0.94f;

    private Vector2[] bubbleStartPositions;
    private float[] bubblePhases;
    private Vector2 snorkelBasePos;
    private Vector2 shoesBasePos;
    private Vector2 potionBasePos;

    private float displayedProgress;
    private float frameTimer;
    private float tipTimer;
    private float powerTagTimer;
    private float burstTimer;
    private int runFrameIndex;
    private int currentTipIndex;
    private int currentTier;
    private string activeStatusMessage;
    private bool isLoadingRoutineActive;

    private void Awake()
    {
        if (snorkelCheckpoint != null) snorkelBasePos = snorkelCheckpoint.anchoredPosition;
        if (shoesCheckpoint != null) shoesBasePos = shoesCheckpoint.anchoredPosition;
        if (potionCheckpoint != null) potionBasePos = potionCheckpoint.anchoredPosition;

        if (bubbleRects != null && bubbleRects.Length > 0)
        {
            bubbleStartPositions = new Vector2[bubbleRects.Length];
            bubblePhases = new float[bubbleRects.Length];
            for (int i = 0; i < bubbleRects.Length; i++)
            {
                if (bubbleRects[i] != null)
                {
                    bubbleStartPositions[i] = bubbleRects[i].anchoredPosition;
                    bubblePhases[i] = i * 0.75f;
                }
            }
        }

        if (powerTagText != null) powerTagText.gameObject.SetActive(false);
        if (burstRingRect != null) burstRingRect.gameObject.SetActive(false);
    }

    private void Start()
    {
        string targetScene = SceneLoader.ResolveTargetScene();
        if (stageBadgeText != null)
            stageBadgeText.text = SceneLoader.ResolveStageLabel();

        activeStatusMessage = SceneLoader.ResolveStatusMessage();
        if (statusText != null)
            statusText.text = activeStatusMessage;

        currentTipIndex = Random.Range(0, GameplayTips.Length);
        if (tipText != null)
            tipText.text = GameplayTips[currentTipIndex];

        ApplyProgressVisuals(0f, false);
        StartCoroutine(LoadTargetSceneRoutine(targetScene));
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        UpdateRunnerAnimation(dt);
        UpdateCheckpointBobbing();
        UpdateBubbles(dt);
        UpdatePowerTag(dt);
        UpdateBurstRing(dt);
        UpdateTips(dt);
    }

    public void SetPreviewProgress(float normalizedProgress)
    {
        isLoadingRoutineActive = false;
        StopAllCoroutines();
        ApplyProgressVisuals(Mathf.Clamp01(normalizedProgress), true);
    }

    private IEnumerator LoadTargetSceneRoutine(string targetScene)
    {
        isLoadingRoutineActive = true;

        AsyncOperation asyncOp = null;
        if (!string.IsNullOrEmpty(targetScene) && SceneLoader.IsSceneInBuildSettings(targetScene))
        {
            asyncOp = SceneManager.LoadSceneAsync(targetScene);
            if (asyncOp != null)
                asyncOp.allowSceneActivation = false;
        }

        float elapsed = 0f;
        float duration = Mathf.Max(0.5f, minimumLoadDuration);

        while (isLoadingRoutineActive)
        {
            elapsed += Time.unscaledDeltaTime;
            float timeProgress = Mathf.Clamp01(elapsed / duration);
            float asyncProgress = asyncOp != null ? Mathf.Clamp01(asyncOp.progress / 0.9f) : 1f;
            float targetProgress = Mathf.Min(timeProgress, asyncProgress);

            ApplyProgressVisuals(targetProgress, true);

            bool readyToActivate = timeProgress >= 1f && (asyncOp == null || asyncOp.progress >= 0.9f);
            if (readyToActivate)
                break;

            yield return null;
        }

        if (!isLoadingRoutineActive)
            yield break;

        ApplyProgressVisuals(1f, true);
        if (statusText != null)
            statusText.text = "READY! ENTERING SCENE...";

        yield return new WaitForSecondsRealtime(readyHoldDuration);

        SceneLoader.ClearTarget();
        if (asyncOp != null)
        {
            asyncOp.allowSceneActivation = true;
        }
    }

    private void ApplyProgressVisuals(float progress, bool triggerEffects)
    {
        displayedProgress = Mathf.Clamp01(progress);

        if (progressFillImage != null && progressFillImage.type == UnityEngine.UI.Image.Type.Filled)
        {
            progressFillImage.fillAmount = displayedProgress;
        }
        else if (progressFillRect != null)
        {
            Vector2 maxAnchor = progressFillRect.anchorMax;
            maxAnchor.x = displayedProgress;
            progressFillRect.anchorMax = maxAnchor;
            progressFillRect.offsetMax = Vector2.zero;
        }

        if (dylanRunnerRect != null && dylanTrackRect != null)
        {
            float clampedX = Mathf.Lerp(0.04f, 0.96f, displayedProgress);
            Vector2 anchor = new Vector2(clampedX, 0f);
            dylanRunnerRect.anchorMin = anchor;
            dylanRunnerRect.anchorMax = anchor;
            dylanRunnerRect.anchoredPosition = new Vector2(0f, 0f);
        }

        if (percentText != null)
            percentText.text = $"{Mathf.RoundToInt(displayedProgress * 100f)}%";

        bool hasSnorkel = displayedProgress >= SnorkelThreshold;
        bool hasShoes = displayedProgress >= ShoesThreshold;
        bool hasPotion = displayedProgress >= PotionThreshold;

        if (snorkelCheckpoint != null) snorkelCheckpoint.gameObject.SetActive(!hasSnorkel);
        if (shoesCheckpoint != null) shoesCheckpoint.gameObject.SetActive(!hasShoes);
        if (potionCheckpoint != null) potionCheckpoint.gameObject.SetActive(!hasPotion);

        if (dotSnorkel != null) dotSnorkel.color = hasSnorkel ? SnorkelColor : InactiveDotColor;
        if (dotShoes != null) dotShoes.color = hasShoes ? ShoesColor : InactiveDotColor;
        if (dotPotion != null) dotPotion.color = hasPotion ? PotionColor : InactiveDotColor;

        int newTier = hasPotion ? 3 : hasShoes ? 2 : hasSnorkel ? 1 : 0;
        if (triggerEffects && newTier > currentTier)
        {
            if (newTier == 1) TriggerPickupEffect(SnorkelThreshold, "+SNORKEL", SnorkelColor);
            else if (newTier == 2) TriggerPickupEffect(ShoesThreshold, "+SHOES", ShoesColor);
            else if (newTier == 3) TriggerPickupEffect(PotionThreshold, "LASER READY!", PotionColor);
        }

        currentTier = newTier;
        RefreshRunnerSprite();

        if (statusText != null && displayedProgress < 1f && !string.IsNullOrEmpty(activeStatusMessage))
            statusText.text = activeStatusMessage;
    }

    private void TriggerPickupEffect(float anchorX, string label, Color color)
    {
        if (powerTagText != null)
        {
            powerTagText.text = label;
            powerTagText.color = color;
            powerTagText.gameObject.SetActive(true);
            powerTagTimer = 0.85f;
        }

        if (burstRingRect != null && burstRingImage != null)
        {
            Vector2 anchor = new Vector2(anchorX, 0f);
            burstRingRect.anchorMin = anchor;
            burstRingRect.anchorMax = anchor;
            burstRingRect.anchoredPosition = new Vector2(0f, 28f);
            burstRingRect.localScale = Vector3.one * 0.5f;
            burstRingImage.color = color;
            burstRingRect.gameObject.SetActive(true);
            burstTimer = 0.42f;
        }

        if (audioSource != null && pickupClip != null)
            audioSource.PlayOneShot(pickupClip, 0.5f);
    }

    private void UpdateRunnerAnimation(float dt)
    {
        if (displayedProgress >= 1f) return;

        frameTimer += dt;
        if (frameTimer >= runFrameInterval)
        {
            frameTimer -= runFrameInterval;
            runFrameIndex = (runFrameIndex + 1) % 2;
            RefreshRunnerSprite();
        }
    }

    private void RefreshRunnerSprite()
    {
        if (dylanRunnerImage == null) return;

        Sprite[] activeSet = currentTier switch
        {
            3 => completeRunFrames,
            2 => shoesRunFrames,
            1 => snorkelRunFrames,
            _ => baseRunFrames
        };

        if (activeSet != null && activeSet.Length > 0)
        {
            Sprite chosen = activeSet[runFrameIndex % activeSet.Length];
            if (chosen != null)
                dylanRunnerImage.sprite = chosen;
        }
    }

    private void UpdateCheckpointBobbing()
    {
        float t = Time.unscaledTime * 4.5f;
        if (snorkelCheckpoint != null && snorkelCheckpoint.gameObject.activeSelf)
            snorkelCheckpoint.anchoredPosition = snorkelBasePos + new Vector2(0f, Mathf.Sin(t) * 6f);
        if (shoesCheckpoint != null && shoesCheckpoint.gameObject.activeSelf)
            shoesCheckpoint.anchoredPosition = shoesBasePos + new Vector2(0f, Mathf.Sin(t + 1.5f) * 6f);
        if (potionCheckpoint != null && potionCheckpoint.gameObject.activeSelf)
            potionCheckpoint.anchoredPosition = potionBasePos + new Vector2(0f, Mathf.Sin(t + 3.0f) * 6f);
    }

    private void UpdateBubbles(float dt)
    {
        if (bubbleRects == null || bubbleStartPositions == null) return;

        for (int i = 0; i < bubbleRects.Length; i++)
        {
            RectTransform bubble = bubbleRects[i];
            if (bubble == null) continue;

            bubblePhases[i] += dt * (0.75f + (i % 3) * 0.2f);
            float cycle = (bubblePhases[i] * bubbleRiseSpeed) % bubbleMaxHeight;
            float swayX = Mathf.Sin(bubblePhases[i] * 2.2f) * 8f;
            bubble.anchoredPosition = bubbleStartPositions[i] + new Vector2(swayX, cycle);
        }
    }

    private void UpdatePowerTag(float dt)
    {
        if (powerTagTimer <= 0f || powerTagText == null) return;

        powerTagTimer -= dt;
        if (powerTagTimer <= 0f)
            powerTagText.gameObject.SetActive(false);
    }

    private void UpdateBurstRing(float dt)
    {
        if (burstTimer <= 0f || burstRingRect == null || burstRingImage == null) return;

        burstTimer -= dt;
        float norm = 1f - Mathf.Clamp01(burstTimer / 0.42f);
        burstRingRect.localScale = Vector3.one * Mathf.Lerp(0.5f, 2.0f, norm);

        Color c = burstRingImage.color;
        c.a = 1f - norm;
        burstRingImage.color = c;

        if (burstTimer <= 0f)
            burstRingRect.gameObject.SetActive(false);
    }

    private void UpdateTips(float dt)
    {
        if (tipText == null || GameplayTips.Length <= 1) return;

        tipTimer += dt;
        if (tipTimer >= tipRotateInterval)
        {
            tipTimer -= tipRotateInterval;
            currentTipIndex = (currentTipIndex + 1) % GameplayTips.Length;
            tipText.text = GameplayTips[currentTipIndex];
        }
    }
}
