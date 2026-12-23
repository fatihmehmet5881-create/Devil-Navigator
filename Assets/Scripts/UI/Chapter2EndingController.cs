using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class Chapter2EndingController : MonoBehaviour
{
    [Header("Scene & Audio")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private AudioClip buttonClickSound;
    [Range(0f, 1f)] [SerializeField] private float clickVolume = 0.7f;

    [Header("Text Content")]
    [SerializeField] private string titleText = "CHAPTER 3: THE DARK LABYRINTH";
    [SerializeField] private string mainMessage = "TO BE CONTINUED...";
    [SerializeField] private string buttonLabel = "RETURN TO MAIN MENU";

    private AudioSource uiAudioSource;
    private CanvasGroup fadeOverlay;
    private bool isTransitioning = false;

    void Awake()
    {
        uiAudioSource = gameObject.AddComponent<AudioSource>();
        uiAudioSource.playOnAwake = false;
        uiAudioSource.spatialBlend = 0f;
    }

    [System.Obsolete]
    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        EnsureEventSystem();
        BuildEndingUI();
        StartCoroutine(FadeInRoutine());
    }

    [System.Obsolete]
    private void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();
    }

    private void BuildEndingUI()
    {
        GameObject canvasObj = new GameObject("Chapter3EndingCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        // Fullscreen dark background
        GameObject bgObj = new GameObject("Background", typeof(RectTransform));
        bgObj.transform.SetParent(canvasObj.transform, false);
        StretchFull(bgObj.GetComponent<RectTransform>());
        bgObj.AddComponent<Image>().color = new Color(0.03f, 0.04f, 0.07f, 1f);

        // Subtitle
        TMP_Text sub = CreateTMP("ChapterTitle", canvasObj.transform, titleText, 26f, new Vector2(0f, 120f), new Vector2(900f, 44f));
        sub.color = new Color(0.25f, 0.85f, 1f, 0.9f);
        sub.fontStyle = FontStyles.Bold;

        // Main "TO BE CONTINUED..." text
        TMP_Text mainTxt = CreateTMP("MainMessage", canvasObj.transform, mainMessage, 68f, new Vector2(0f, 40f), new Vector2(1200f, 100f));
        mainTxt.color = Color.white;
        mainTxt.fontStyle = FontStyles.Bold;

        // Return to Main Menu Button
        GameObject btnObj = new GameObject("MainMenuButton", typeof(RectTransform));
        btnObj.transform.SetParent(canvasObj.transform, false);
        RectTransform btnRect = btnObj.GetComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(0.5f, 0.5f);
        btnRect.anchorMax = new Vector2(0.5f, 0.5f);
        btnRect.pivot = new Vector2(0.5f, 0.5f);
        btnRect.anchoredPosition = new Vector2(0f, -110f);
        btnRect.sizeDelta = new Vector2(360f, 64f);

        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = new Color(0.08f, 0.14f, 0.22f, 1f);

        Button btn = btnObj.AddComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = new Color(0.08f, 0.14f, 0.22f, 1f);
        colors.highlightedColor = new Color(0.12f, 0.45f, 0.65f, 1f);
        colors.pressedColor = new Color(0.06f, 0.28f, 0.42f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(OnMainMenuClicked);

        TMP_Text btnText = CreateTMP("Label", btnObj.transform, buttonLabel, 24f, Vector2.zero, new Vector2(340f, 54f));
        btnText.color = Color.white;
        btnText.fontStyle = FontStyles.Bold;

        // Fade overlay
        GameObject fadeObj = new GameObject("FadeOverlay", typeof(RectTransform));
        fadeObj.transform.SetParent(canvasObj.transform, false);
        StretchFull(fadeObj.GetComponent<RectTransform>());
        Image fadeImg = fadeObj.AddComponent<Image>();
        fadeImg.color = Color.black;
        fadeImg.raycastTarget = false;

        fadeOverlay = fadeObj.AddComponent<CanvasGroup>();
        fadeOverlay.alpha = 1f;
        fadeOverlay.blocksRaycasts = false;
    }

    private void OnMainMenuClicked()
    {
        if (isTransitioning) return;
        isTransitioning = true;

        if (buttonClickSound != null && uiAudioSource != null)
        {
            uiAudioSource.PlayOneShot(buttonClickSound, clickVolume);
        }

        StartCoroutine(FadeOutAndLoadMenuRoutine());
    }

    private IEnumerator FadeInRoutine()
    {
        float elapsed = 0f;
        while (elapsed < 0.8f)
        {
            elapsed += Time.unscaledDeltaTime;
            if (fadeOverlay != null) fadeOverlay.alpha = 1f - Mathf.Clamp01(elapsed / 0.8f);
            yield return null;
        }
        if (fadeOverlay != null) fadeOverlay.alpha = 0f;
    }

    private IEnumerator FadeOutAndLoadMenuRoutine()
    {
        if (fadeOverlay != null) fadeOverlay.blocksRaycasts = true;
        float elapsed = 0f;
        while (elapsed < 0.5f)
        {
            elapsed += Time.unscaledDeltaTime;
            if (fadeOverlay != null) fadeOverlay.alpha = Mathf.Clamp01(elapsed / 0.5f);
            yield return null;
        }

        SceneManager.LoadSceneAsync(mainMenuSceneName);
    }

    private TMP_Text CreateTMP(string name, Transform parent, string text, float size, Vector2 pos, Vector2 sizeDelta)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = sizeDelta;

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}