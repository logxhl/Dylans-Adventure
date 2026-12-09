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

        if (level1Button != null) level1Button.onClick.AddListener(() => LoadStage(SceneLoader.Level1SceneName));
        if (level2Button != null) level2Button.onClick.AddListener(() => LoadStage(SceneLoader.Level2SceneName));
        if (level3Button != null) level3Button.onClick.AddListener(() => LoadStage(SceneLoader.Level3SceneName));
        if (backButton != null) backButton.onClick.AddListener(CloseLevelSelect);
    }

    private void HandlePlay()
    {
        LoadStage(SceneLoader.Level1SceneName);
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
