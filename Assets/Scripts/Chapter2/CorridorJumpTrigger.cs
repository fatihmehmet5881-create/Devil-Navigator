using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(BoxCollider))]
public class CorridorJumpTrigger : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Chapter2RunnerController runnerController;
    [SerializeField] private Transform landingPlatform;

    [Header("Prompt UI Settings")]
    [SerializeField] private string promptText = "PRESS [SPACE]";
    [SerializeField] private float promptFontSize = 46f;
    [SerializeField] private Color promptColor = new Color(0.25f, 0.92f, 1f, 1f);
    [SerializeField] private float pulseSpeed = 4.2f;
    [SerializeField] private float minPulseScale = 0.92f;
    [SerializeField] private float maxPulseScale = 1.14f;

    [Header("Editor Visuals")]
    [SerializeField] private bool hideRendererOnStart = true;

    private bool playerInside = false;
    private bool hasJumped = false;
    private GameObject promptCanvasObj;
    private RectTransform promptRect;
    private TMP_Text promptLabel;

    public Transform LandingPlatform => landingPlatform;

    public void DisableTrigger()
    {
        hasJumped = true;
        playerInside = false;
        SetPromptVisible(false);
        gameObject.SetActive(false);
    }

    void Awake()
    {
        BoxCollider col = GetComponent<BoxCollider>();
        col.isTrigger = true;

        if (hideRendererOnStart)
        {
            MeshRenderer rend = GetComponent<MeshRenderer>();
            if (rend != null) rend.enabled = false;
        }
    }

    [System.Obsolete]
    void Start()
    {
        if (runnerController == null)
        {
            runnerController = FindFirstObjectByType<Chapter2RunnerController>();
        }

        BuildPromptUI();
        SetPromptVisible(false);
    }

    void OnDestroy()
    {
        if (promptCanvasObj != null)
        {
            Destroy(promptCanvasObj);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasJumped || !other.CompareTag("Player")) return;
        playerInside = true;
        SetPromptVisible(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (hasJumped || !other.CompareTag("Player")) return;
        playerInside = false;
        SetPromptVisible(false);
    }

    [System.Obsolete]
    void Update()
    {
        if (hasJumped || !playerInside) return;
        if (PauseMenuController.IsPaused || Time.timeScale <= 0f) return;

        if (promptRect != null)
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
            float scale = Mathf.Lerp(minPulseScale, maxPulseScale, wave);
            promptRect.localScale = Vector3.one * scale;
        }

        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            TriggerJump();
        }
    }

    [System.Obsolete]
    private void TriggerJump()
    {
        if (runnerController == null || landingPlatform == null)
        {
            Debug.LogWarning("[CorridorJumpTrigger] Missing RunnerController or LandingPlatform reference!");
            return;
        }

        hasJumped = true;
        playerInside = false;
        SetPromptVisible(false);

        runnerController.StartRunFromCorridorJump(landingPlatform);
    }

    private void BuildPromptUI()
    {
        promptCanvasObj = new GameObject("CorridorJumpPromptCanvas");
        Canvas canvas = promptCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 80;

        CanvasScaler scaler = promptCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject textObj = new GameObject("JumpPromptText", typeof(RectTransform));
        textObj.transform.SetParent(promptCanvasObj.transform, false);

        promptRect = textObj.GetComponent<RectTransform>();
        promptRect.anchorMin = new Vector2(0.5f, 0.28f);
        promptRect.anchorMax = new Vector2(0.5f, 0.28f);
        promptRect.pivot = new Vector2(0.5f, 0.5f);
        promptRect.anchoredPosition = Vector2.zero;
        promptRect.sizeDelta = new Vector2(760f, 120f);

        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.text = promptText;
        tmp.fontSize = promptFontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = promptColor;
        tmp.raycastTarget = false;
        promptLabel = tmp;
    }

    private void SetPromptVisible(bool visible)
    {
        if (promptCanvasObj != null)
        {
            promptCanvasObj.SetActive(visible);
        }
    }
}