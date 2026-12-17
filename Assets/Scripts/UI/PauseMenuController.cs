using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class PauseMenuController : MonoBehaviour
{
    public static bool IsPaused { get; private set; } = false;

    [Header("Scene & Transition")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private float fadeOutDuration = 0.45f;

    [Header("Player & Audio References")]
    [SerializeField] private PlayerNavController playerNavController;
    [SerializeField] private AudioMixer mainMixer;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;
    [SerializeField] private AudioClip clickSound;
    [Range(0f, 1f)] [SerializeField] private float clickVolume = 0.65f;

    [Header("Panels")]
    [SerializeField] private GameObject pauseRootPanel;
    [SerializeField] private GameObject pauseMainPanel;
    [SerializeField] private GameObject settingsPanel;

    [Header("Settings Sliders")]
    [SerializeField] private Slider masterSlider;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private Slider sensitivitySlider;
    [SerializeField] private TMP_Text sensitivityText;

    private AudioSource uiAudioSource;
    private CanvasGroup fadeCanvasGroup;
    private bool isTransitioning = false;
    private CursorLockMode previousCursorLockState = CursorLockMode.Locked;
    private bool previousCursorVisible = false;

    void Awake()
    {
        uiAudioSource = gameObject.AddComponent<AudioSource>();
        uiAudioSource.playOnAwake = false;
        uiAudioSource.spatialBlend = 0f;

        if (sfxMixerGroup != null)
        {
            uiAudioSource.outputAudioMixerGroup = sfxMixerGroup;
        }
    }

    [System.Obsolete]
    void Start()
    {
        IsPaused = false;
        Time.timeScale = 1f;

        if (playerNavController == null)
        {
            playerNavController = FindFirstObjectByType<PlayerNavController>();
        }

        if (pauseRootPanel != null) pauseRootPanel.SetActive(false);
        if (pauseMainPanel != null) pauseMainPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);

        BindSettingsSliders();
    }

    void OnDestroy()
    {
        IsPaused = false;
        Time.timeScale = 1f;
    }

    void Update()
    {
        if (isTransitioning || Keyboard.current == null) return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (!IsPaused)
            {
                PauseGame();
            }
            else if (settingsPanel != null && settingsPanel.activeSelf)
            {
                OnCloseSettingsClicked();
            }
            else
            {
                ResumeGame();
            }
        }
    }

    public void PauseGame()
    {
        if (IsPaused || isTransitioning) return;

        previousCursorLockState = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        IsPaused = true;
        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (pauseRootPanel != null) pauseRootPanel.SetActive(true);
        if (pauseMainPanel != null) pauseMainPanel.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);

        RefreshSlidersFromSaved();
    }

    public void ResumeGame()
    {
        if (!IsPaused || isTransitioning) return;

        PlayClick();
        PlayerPrefs.Save();

        IsPaused = false;
        Time.timeScale = 1f;

        if (pauseRootPanel != null) pauseRootPanel.SetActive(false);
        if (pauseMainPanel != null) pauseMainPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);

        Cursor.lockState = previousCursorLockState;
        Cursor.visible = previousCursorVisible;
    }

    public void OnSettingsClicked()
    {
        if (isTransitioning) return;

        PlayClick();
        RefreshSlidersFromSaved();

        if (pauseMainPanel != null) pauseMainPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
    }

    public void OnCloseSettingsClicked()
    {
        if (isTransitioning) return;

        PlayClick();
        PlayerPrefs.Save();

        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (pauseMainPanel != null) pauseMainPanel.SetActive(true);
    }

    public void OnMainMenuClicked()
    {
        if (isTransitioning) return;

        PlayClick();
        PlayerPrefs.Save();
        StartCoroutine(FadeAndReturnToMainMenuRoutine());
    }

    private IEnumerator FadeAndReturnToMainMenuRoutine()
    {
        isTransitioning = true;
        EnsureFadeOverlay();
        fadeCanvasGroup.blocksRaycasts = true;

        float elapsed = 0f;
        while (elapsed < fadeOutDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            fadeCanvasGroup.alpha = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fadeOutDuration));
            yield return null;
        }

        fadeCanvasGroup.alpha = 1f;
        IsPaused = false;
        Time.timeScale = 1f;

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(mainMenuSceneName);
        if (asyncLoad != null)
        {
            while (!asyncLoad.isDone)
            {
                yield return null;
            }
        }
    }

    private void EnsureFadeOverlay()
    {
        if (fadeCanvasGroup != null) return;

        GameObject fadeCanvasObj = new GameObject("PauseFadeCanvas");
        Canvas canvas = fadeCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;
        fadeCanvasObj.AddComponent<GraphicRaycaster>();

        GameObject imgObj = new GameObject("FadeImage", typeof(RectTransform));
        imgObj.transform.SetParent(fadeCanvasObj.transform, false);

        RectTransform rect = imgObj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image img = imgObj.AddComponent<Image>();
        img.color = Color.black;

        fadeCanvasGroup = imgObj.AddComponent<CanvasGroup>();
        fadeCanvasGroup.alpha = 0f;
        fadeCanvasGroup.blocksRaycasts = false;
    }

    private void BindSettingsSliders()
    {
        RefreshSlidersFromSaved();

        if (masterSlider != null) masterSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(OnSfxVolumeChanged);
        if (sensitivitySlider != null) sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
    }

    private void RefreshSlidersFromSaved()
    {
        float master = GameSettingsManager.MasterVolume;
        float music = GameSettingsManager.MusicVolume;
        float sfx = GameSettingsManager.SfxVolume;
        float sens = GameSettingsManager.SensitivityMultiplier;

        if (masterSlider != null) masterSlider.SetValueWithoutNotify(master);
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(music);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(sfx);
        if (sensitivitySlider != null)
        {
            sensitivitySlider.SetValueWithoutNotify(sens);
            UpdateSensitivityText(sens);
        }
    }

    private void OnMasterVolumeChanged(float val)
    {
        GameSettingsManager.ApplyVolume(mainMixer, GameSettingsManager.MasterParam, val);
        PlayerPrefs.SetFloat(GameSettingsManager.MasterVolKey, val);
    }

    private void OnMusicVolumeChanged(float val)
    {
        GameSettingsManager.ApplyVolume(mainMixer, GameSettingsManager.MusicParam, val);
        PlayerPrefs.SetFloat(GameSettingsManager.MusicVolKey, val);
    }

    private void OnSfxVolumeChanged(float val)
    {
        GameSettingsManager.ApplyVolume(mainMixer, GameSettingsManager.SfxParam, val);
        PlayerPrefs.SetFloat(GameSettingsManager.SfxVolKey, val);
    }

    private void OnSensitivityChanged(float val)
    {
        UpdateSensitivityText(val);
        PlayerPrefs.SetFloat(GameSettingsManager.SensitivityKey, val);

        if (playerNavController != null)
        {
            playerNavController.RefreshSensitivity();
        }
    }

    private void UpdateSensitivityText(float val)
    {
        if (sensitivityText != null)
        {
            sensitivityText.text = val.ToString("0.00");
        }
    }

    private void PlayClick()
    {
        if (clickSound != null && uiAudioSource != null)
        {
            uiAudioSource.PlayOneShot(clickSound, clickVolume);
        }
    }
}