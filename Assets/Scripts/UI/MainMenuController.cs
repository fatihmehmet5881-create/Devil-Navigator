using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Audio;
using TMPro;

public class MainMenuController : MonoBehaviour
{
    [Header("Scene Settings")]
    [SerializeField] private string firstChapterScene = "Chapter1";
    [SerializeField] private float fadeOutDuration = 0.5f;

    [Header("Audio Mixer")]
    [SerializeField] private AudioMixer mainMixer;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;

    [Header("Panels")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject confirmNewGamePanel;

    [Header("Main Panel References")]
    [SerializeField] private GameObject continueButtonObject;

    [Header("Settings UI References")]
    [SerializeField] private Slider masterSlider;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private Slider sensitivitySlider;
    [SerializeField] private TMP_Text sensitivityText;

    [Header("Audio")]
    [SerializeField] private AudioClip clickSound;
    [SerializeField] private AudioSource menuMusicSource;
    [Range(0f, 1f)] [SerializeField] private float clickVolume = 0.65f;

    private AudioSource uiAudioSource;
    private CanvasGroup fadeCanvasGroup;
    private bool isTransitioning = false;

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

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (mainPanel != null) mainPanel.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (confirmNewGamePanel != null) confirmNewGamePanel.SetActive(false);

        RefreshContinueButton();
        LoadAndBindSettings();
    }

    public void RefreshContinueButton()
    {
        if (continueButtonObject != null)
        {
            continueButtonObject.SetActive(GameSaveManager.HasSave);
        }
    }

    public void OnContinueClicked()
    {
        if (isTransitioning || !GameSaveManager.HasSave) return;

        PlayClick();
        GameSaveManager.PrepareContinue();
        StartCoroutine(FadeAndLoadSceneRoutine(GameSaveManager.SavedScene));
    }

    public void OnNewGameClicked()
    {
        if (isTransitioning) return;

        PlayClick();

        if (GameSaveManager.HasSave && confirmNewGamePanel != null)
        {
            confirmNewGamePanel.SetActive(true);
        }
        else
        {
            StartFreshGame();
        }
    }

    public void OnConfirmNewGameYes()
    {
        if (isTransitioning) return;

        PlayClick();
        StartFreshGame();
    }

    public void OnConfirmNewGameCancel()
    {
        PlayClick();
        if (confirmNewGamePanel != null) confirmNewGamePanel.SetActive(false);
    }

    public void OnSettingsClicked()
    {
        if (isTransitioning) return;

        PlayClick();
        if (mainPanel != null) mainPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
    }

    public void OnCloseSettingsClicked()
    {
        PlayClick();
        SaveSettings();
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (mainPanel != null) mainPanel.SetActive(true);
    }

    public void OnQuitClicked()
    {
        if (isTransitioning) return;

        PlayClick();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void StartFreshGame()
    {
        GameSaveManager.PrepareNewGame();
        StartCoroutine(FadeAndLoadSceneRoutine(firstChapterScene));
    }

    private IEnumerator FadeAndLoadSceneRoutine(string targetScene)
    {
        isTransitioning = true;
        EnsureFadeOverlay();

        fadeCanvasGroup.blocksRaycasts = true;

        float elapsed = 0f;
        float startVol = menuMusicSource != null ? menuMusicSource.volume : 0f;
        while (elapsed < fadeOutDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            fadeCanvasGroup.alpha = Mathf.Clamp01(elapsed / fadeOutDuration);
            if (menuMusicSource != null) menuMusicSource.volume = Mathf.Lerp(startVol, 0f, elapsed / fadeOutDuration);
            yield return null;
        }

        fadeCanvasGroup.alpha = 1f;

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(targetScene);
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

        GameObject fadeCanvasObj = new GameObject("MenuFadeCanvas");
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

    private void PlayClick()
    {
        if (clickSound != null && uiAudioSource != null)
        {
            uiAudioSource.PlayOneShot(clickSound, clickVolume);
        }
    }

    private void LoadAndBindSettings()
    {
        float master = PlayerPrefs.GetFloat("Settings_MasterVol", 0.75f);
        float music = PlayerPrefs.GetFloat("Settings_MusicVol", 0.75f);
        float sfx = PlayerPrefs.GetFloat("Settings_SfxVol", 0.75f);
        float sens = PlayerPrefs.GetFloat("Settings_Sensitivity", 1.0f);

        if (masterSlider != null)
        {
            masterSlider.SetValueWithoutNotify(master);
            masterSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
        }

        if (musicSlider != null)
        {
            musicSlider.SetValueWithoutNotify(music);
            musicSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
        }

        if (sfxSlider != null)
        {
            sfxSlider.SetValueWithoutNotify(sfx);
            sfxSlider.onValueChanged.AddListener(OnSfxVolumeChanged);
        }

        if (sensitivitySlider != null)
        {
            sensitivitySlider.SetValueWithoutNotify(sens);
            UpdateSensitivityText(sens);
            sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
        }

        ApplyVolume("MasterVol", master);
        ApplyVolume("MusicVol", music);
        ApplyVolume("SfxVol", sfx);
    }

    private void OnMasterVolumeChanged(float val)
    {
        ApplyVolume("MasterVol", val);
        PlayerPrefs.SetFloat("Settings_MasterVol", val);
    }

    private void OnMusicVolumeChanged(float val)
    {
        ApplyVolume("MusicVol", val);
        PlayerPrefs.SetFloat("Settings_MusicVol", val);
    }

    private void OnSfxVolumeChanged(float val)
    {
        ApplyVolume("SfxVol", val);
        PlayerPrefs.SetFloat("Settings_SfxVol", val);
    }

    private void OnSensitivityChanged(float val)
    {
        UpdateSensitivityText(val);
        PlayerPrefs.SetFloat("Settings_Sensitivity", val);
    }

    private void SaveSettings()
    {
        if (masterSlider != null) PlayerPrefs.SetFloat("Settings_MasterVol", masterSlider.value);
        if (musicSlider != null) PlayerPrefs.SetFloat("Settings_MusicVol", musicSlider.value);
        if (sfxSlider != null) PlayerPrefs.SetFloat("Settings_SfxVol", sfxSlider.value);
        if (sensitivitySlider != null) PlayerPrefs.SetFloat("Settings_Sensitivity", sensitivitySlider.value);
        PlayerPrefs.Save();
    }

    private void UpdateSensitivityText(float val)
    {
        if (sensitivityText != null)
        {
            sensitivityText.text = val.ToString("0.00");
        }
    }

    private void ApplyVolume(string paramName, float sliderVal)
    {
        if (mainMixer == null) return;
        float clamped = Mathf.Clamp(sliderVal, 0.0001f, 1f);
        float db = sliderVal <= 0.001f ? -80f : Mathf.Log10(clamped) * 20f;
        mainMixer.SetFloat(paramName, db);
    }
}