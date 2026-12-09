using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class SettingsPopupController : MonoBehaviour
{
    [Header("Mode")]
    [SerializeField] private bool isGameplayScene = true;

    [Header("Root Panels & Buttons")]
    [SerializeField] private UnityEngine.UI.Button gearButton;
    [SerializeField] private GameObject popupOverlay;
    [SerializeField] private UnityEngine.UI.Button closeXButton;
    [SerializeField] private UnityEngine.UI.Button resumeButton;
    [SerializeField] private TextMeshProUGUI resumeButtonText;
    [SerializeField] private UnityEngine.UI.Button restartButton;
    [SerializeField] private UnityEngine.UI.Button homeButton;
    [SerializeField] private UnityEngine.UI.Button resetButton;

    [Header("Master Volume")]
    [SerializeField] private UnityEngine.UI.Slider masterSlider;
    [SerializeField] private UnityEngine.UI.Image masterFillImage;
    [SerializeField] private TextMeshProUGUI masterValueText;
    [SerializeField] private UnityEngine.UI.Button masterMuteButton;
    [SerializeField] private UnityEngine.UI.Image masterMuteIcon;

    [Header("Music Volume")]
    [SerializeField] private UnityEngine.UI.Slider musicSlider;
    [SerializeField] private UnityEngine.UI.Image musicFillImage;
    [SerializeField] private TextMeshProUGUI musicValueText;
    [SerializeField] private UnityEngine.UI.Button musicMuteButton;
    [SerializeField] private UnityEngine.UI.Image musicMuteIcon;

    [Header("SFX Volume")]
    [SerializeField] private UnityEngine.UI.Slider sfxSlider;
    [SerializeField] private UnityEngine.UI.Image sfxFillImage;
    [SerializeField] private TextMeshProUGUI sfxValueText;
    [SerializeField] private UnityEngine.UI.Button sfxMuteButton;
    [SerializeField] private UnityEngine.UI.Image sfxMuteIcon;

    [Header("Display")]
    [SerializeField] private UnityEngine.UI.Button fullscreenButton;
    [SerializeField] private UnityEngine.UI.Image fullscreenButtonImage;
    [SerializeField] private TextMeshProUGUI fullscreenButtonText;

    [Header("Mute Icon Sprites")]
    [SerializeField] private Sprite speakerOnSprite;
    [SerializeField] private Sprite musicOnSprite;
    [SerializeField] private Sprite sfxOnSprite;
    [SerializeField] private Sprite mutedSprite;

    [Header("Optional UI Audio")]
    [SerializeField] private AudioSource uiAudioSource;
    [SerializeField] private AudioClip clickClip;
    [SerializeField] private AudioClip popupOpenClip;
    [SerializeField] private AudioClip popupCloseClip;

    private static readonly Color FullscreenOnColor = new Color(0.212f, 0.541f, 0.267f, 1f);
    private static readonly Color FullscreenOffColor = new Color(0.294f, 0.333f, 0.388f, 1f);
    private static readonly Color IconActiveMaster = new Color(0.478f, 0.843f, 0.941f, 1f);
    private static readonly Color IconActiveMusic = new Color(0.478f, 0.843f, 0.941f, 1f);
    private static readonly Color IconActiveSfx = new Color(0.518f, 0.878f, 0.529f, 1f);
    private static readonly Color IconMutedColor = new Color(0.55f, 0.62f, 0.70f, 0.75f);

    private float prevMaster = SettingsManager.DefaultMasterVolume;
    private float prevMusic = SettingsManager.DefaultMusicVolume;
    private float prevSfx = SettingsManager.DefaultSfxVolume;
    private bool isOpen;
    private bool suppressCallbacks;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        SettingsManager.EnsureInitialized();
        WireListeners();
        ApplyModeVisibility();
    }

    private void Start()
    {
        SettingsManager.ApplyAudioToActiveScene();
        SyncUIFromManager();
        SetOpen(false, false);
    }

    private void Update()
    {
        if (WinPopupController.IsAnyOpen || LosePopupController.IsAnyOpen || (!isOpen && HomeMenuController.IsLevelSelectOpen))
            return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            TogglePopup();
        }
    }

    private void OnDestroy()
    {
        if (isOpen && isGameplayScene)
        {
            Time.timeScale = 1f;
        }
    }

    public void SetGameplayMode(bool gameplay)
    {
        isGameplayScene = gameplay;
        ApplyModeVisibility();
    }

    public void TogglePopup()
    {
        SetOpen(!isOpen, true);
    }

    public void OpenPopup()
    {
        SetOpen(true, true);
    }

    public void ClosePopup()
    {
        SetOpen(false, true);
    }

    public void SetOpen(bool open, bool playSound = false)
    {
        isOpen = open;
        if (popupOverlay != null)
            popupOverlay.SetActive(isOpen);

        if (isGameplayScene)
            Time.timeScale = isOpen ? 0f : 1f;

        if (isOpen)
            SyncUIFromManager();

        if (playSound)
        {
            AudioClip clip = isOpen ? (popupOpenClip != null ? popupOpenClip : clickClip)
                                    : (popupCloseClip != null ? popupCloseClip : clickClip);
            UIAudioPlayer.Play(clip, 0.72f, uiAudioSource);
        }
    }

    private void WireListeners()
    {
        if (gearButton != null) gearButton.onClick.AddListener(TogglePopup);
        if (closeXButton != null) closeXButton.onClick.AddListener(ClosePopup);
        if (resumeButton != null) resumeButton.onClick.AddListener(ClosePopup);
        if (restartButton != null) restartButton.onClick.AddListener(HandleRestart);
        if (homeButton != null) homeButton.onClick.AddListener(HandleHome);
        if (resetButton != null) resetButton.onClick.AddListener(HandleReset);
        if (fullscreenButton != null) fullscreenButton.onClick.AddListener(HandleToggleFullscreen);

        if (masterSlider != null) masterSlider.onValueChanged.AddListener(HandleMasterChanged);
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(HandleMusicChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(HandleSfxChanged);

        if (masterMuteButton != null) masterMuteButton.onClick.AddListener(HandleToggleMasterMute);
        if (musicMuteButton != null) musicMuteButton.onClick.AddListener(HandleToggleMusicMute);
        if (sfxMuteButton != null) sfxMuteButton.onClick.AddListener(HandleToggleSfxMute);
    }

    private void ApplyModeVisibility()
    {
        if (restartButton != null) restartButton.gameObject.SetActive(isGameplayScene);
        if (homeButton != null) homeButton.gameObject.SetActive(isGameplayScene);
        if (resumeButtonText != null) resumeButtonText.text = isGameplayScene ? "RESUME" : "CLOSE";
    }

    private void SyncUIFromManager()
    {
        suppressCallbacks = true;

        float m = SettingsManager.MasterVolume;
        float mu = SettingsManager.MusicVolume;
        float s = SettingsManager.SfxVolume;

        if (m > 0.01f) prevMaster = m;
        if (mu > 0.01f) prevMusic = mu;
        if (s > 0.01f) prevSfx = s;

        if (masterSlider != null) masterSlider.value = m;
        if (musicSlider != null) musicSlider.value = mu;
        if (sfxSlider != null) sfxSlider.value = s;

        UpdateVolumeVisuals(m, masterFillImage, masterValueText, masterMuteIcon, speakerOnSprite, IconActiveMaster);
        UpdateVolumeVisuals(mu, musicFillImage, musicValueText, musicMuteIcon, musicOnSprite, IconActiveMusic);
        UpdateVolumeVisuals(s, sfxFillImage, sfxValueText, sfxMuteIcon, sfxOnSprite, IconActiveSfx);
        UpdateFullscreenVisuals(SettingsManager.IsFullscreen);

        suppressCallbacks = false;
    }

    private void HandleMasterChanged(float value)
    {
        if (suppressCallbacks) return;
        if (value > 0.01f) prevMaster = value;
        SettingsManager.SetMasterVolume(value);
        UpdateVolumeVisuals(value, masterFillImage, masterValueText, masterMuteIcon, speakerOnSprite, IconActiveMaster);
    }

    private void HandleMusicChanged(float value)
    {
        if (suppressCallbacks) return;
        if (value > 0.01f) prevMusic = value;
        SettingsManager.SetMusicVolume(value);
        UpdateVolumeVisuals(value, musicFillImage, musicValueText, musicMuteIcon, musicOnSprite, IconActiveMusic);
    }

    private void HandleSfxChanged(float value)
    {
        if (suppressCallbacks) return;
        if (value > 0.01f) prevSfx = value;
        SettingsManager.SetSfxVolume(value);
        UpdateVolumeVisuals(value, sfxFillImage, sfxValueText, sfxMuteIcon, sfxOnSprite, IconActiveSfx);
    }

    private void HandleToggleMasterMute()
    {
        float next = SettingsManager.MasterVolume > 0.01f ? 0f : Mathf.Max(0.2f, prevMaster);
        SettingsManager.SetMasterVolume(next);
        SyncUIFromManager();
        PlayClickSfx();
    }

    private void HandleToggleMusicMute()
    {
        float next = SettingsManager.MusicVolume > 0.01f ? 0f : Mathf.Max(0.2f, prevMusic);
        SettingsManager.SetMusicVolume(next);
        SyncUIFromManager();
        PlayClickSfx();
    }

    private void HandleToggleSfxMute()
    {
        float next = SettingsManager.SfxVolume > 0.01f ? 0f : Mathf.Max(0.2f, prevSfx);
        SettingsManager.SetSfxVolume(next);
        SyncUIFromManager();
        PlayClickSfx();
    }

    private void HandleToggleFullscreen()
    {
        SettingsManager.SetFullscreen(!SettingsManager.IsFullscreen);
        UpdateFullscreenVisuals(SettingsManager.IsFullscreen);
        PlayClickSfx();
    }

    private void HandleReset()
    {
        SettingsManager.ResetToDefaults();
        prevMaster = SettingsManager.DefaultMasterVolume;
        prevMusic = SettingsManager.DefaultMusicVolume;
        prevSfx = SettingsManager.DefaultSfxVolume;
        SyncUIFromManager();
        PlayClickSfx();
    }

    private void HandleRestart()
    {
        PlayClickSfx();
        Time.timeScale = 1f;
        isOpen = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void HandleHome()
    {
        PlayClickSfx();
        Time.timeScale = 1f;
        isOpen = false;
        SceneLoader.LoadScene(SceneLoader.HomeSceneName);
    }

    private void UpdateVolumeVisuals(
        float value,
        UnityEngine.UI.Image fillImg,
        TextMeshProUGUI valText,
        UnityEngine.UI.Image muteIcon,
        Sprite onSprite,
        Color activeColor)
    {
        if (fillImg != null)
            fillImg.fillAmount = Mathf.Clamp01(value);

        if (valText != null)
            valText.text = $"{Mathf.RoundToInt(value * 100f)}%";

        bool isMuted = value <= 0.001f;
        if (muteIcon != null)
        {
            if (mutedSprite != null && onSprite != null)
                muteIcon.sprite = isMuted ? mutedSprite : onSprite;
            muteIcon.color = isMuted ? IconMutedColor : activeColor;
        }
    }

    private void UpdateFullscreenVisuals(bool isFull)
    {
        if (fullscreenButtonText != null)
            fullscreenButtonText.text = isFull ? "ON" : "OFF";
        if (fullscreenButtonImage != null)
            fullscreenButtonImage.color = isFull ? FullscreenOnColor : FullscreenOffColor;
    }

    private void PlayClickSfx()
    {
        UIAudioPlayer.Play(clickClip, 0.65f, uiAudioSource);
    }
}
