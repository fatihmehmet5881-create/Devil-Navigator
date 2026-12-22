using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

public class CompanionDialogueManager : MonoBehaviour
{
    public static CompanionDialogueManager Instance { get; private set; }

    [Header("References")]
    [SerializeField] private CompanionCameraController companionCamera;
    [SerializeField] private PlayerNavController playerNavController;
    [SerializeField] private Transform playerCameraTransform;
    [SerializeField] private NavMeshAgent playerAgent;
    [SerializeField] private PlayerCargoController cargoController;

    [Header("Dialogue Text File")]
    [SerializeField] private TextAsset dialogueTextFile;
    [SerializeField] private string speakerName = "CAMERA";

    [Header("Cinematic Look Settings")]
    [SerializeField] private float lookToCompanionDuration = 0.65f;
    [SerializeField] private float returnLookDuration = 0.55f;
    [SerializeField] private float liveTrackSpeed = 8f;

    [Header("Typewriter & UI Settings")]
    [SerializeField] private float charactersPerSecond = 45f;
    [SerializeField] private float bodyFontSize = 30f;
    [SerializeField] private float speakerFontSize = 22f;
    [SerializeField] private string continueHint = "[SPACE / CLICK]";

    public bool IsDialogueActive => isDialogueActive;

    private readonly Dictionary<string, List<string>> dialogueTable =
        new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

    private bool isDialogueActive = false;
    private Coroutine activeDialogueRoutine;

    // Auto-created subtitle UI
    private GameObject subtitleRoot;
    private TMP_Text speakerText;
    private TMP_Text bodyText;
    private TMP_Text hintText;

    [Obsolete]
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        if (companionCamera == null)
            companionCamera = FindFirstObjectByType<CompanionCameraController>();

        if (playerNavController == null)
            playerNavController = FindFirstObjectByType<PlayerNavController>();

        if (playerNavController != null)
        {
            if (playerAgent == null) playerAgent = playerNavController.GetComponent<NavMeshAgent>();
            if (cargoController == null) cargoController = playerNavController.GetComponent<PlayerCargoController>();
        }

        if (playerCameraTransform == null && Camera.main != null)
            playerCameraTransform = Camera.main.transform;

        ParseDialogueFile();
        BuildSubtitleUI();
    }

    void OnDisable()
    {
        if (SFXManager.Instance != null)
        {
            SFXManager.Instance.SetTypingLoopActive(false);
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void ReloadDialogueFile()
    {
        ParseDialogueFile();
    }

    private void ParseDialogueFile()
    {
        dialogueTable.Clear();
        if (dialogueTextFile == null || string.IsNullOrEmpty(dialogueTextFile.text)) return;

        string[] rawLines = dialogueTextFile.text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        string currentId = null;

        for (int i = 0; i < rawLines.Length; i++)
        {
            string line = rawLines[i].Trim();
            if (string.IsNullOrEmpty(line)) continue;
            if (line.StartsWith("#") || line.StartsWith("//")) continue;

            if (line.StartsWith("[") && line.EndsWith("]") && line.Length > 2)
            {
                currentId = line.Substring(1, line.Length - 2).Trim();
                if (!dialogueTable.ContainsKey(currentId))
                {
                    dialogueTable[currentId] = new List<string>();
                }
                continue;
            }

            if (!string.IsNullOrEmpty(currentId))
            {
                dialogueTable[currentId].Add(line);
            }
        }
    }

    public bool StartDialogue(string dialogueId, Action onComplete = null)
    {
        if (isDialogueActive) return false;
        if (string.IsNullOrWhiteSpace(dialogueId)) return false;

        if (!dialogueTable.TryGetValue(dialogueId.Trim(), out List<string> lines) || lines.Count == 0)
        {
            Debug.LogWarning($"CompanionDialogueManager: '{dialogueId}' not found or empty!");
            return false;
        }

        StartDialogueLines(lines, onComplete);
        return true;
    }

    public bool StartDialogueLines(IReadOnlyList<string> lines, Action onComplete = null)
    {
        if (isDialogueActive || lines == null || lines.Count == 0) return false;

        activeDialogueRoutine = StartCoroutine(DialogueSequenceRoutine(lines, onComplete));
        return true;
    }

    public bool StartAutoDialogue(string dialogueId, float autoAdvanceDelay = 2.2f, bool forceInterrupt = false, Action onComplete = null)
    {
        if (string.IsNullOrWhiteSpace(dialogueId)) return false;

        if (isDialogueActive)
        {
            if (!forceInterrupt) return false;
            StopActiveDialogue();
        }

        if (!dialogueTable.TryGetValue(dialogueId.Trim(), out List<string> lines) || lines.Count == 0)
        {
            Debug.LogWarning($"CompanionDialogueManager: '{dialogueId}' not found or empty!");
            return false;
        }

        activeDialogueRoutine = StartCoroutine(AutoDialogueSequenceRoutine(lines, autoAdvanceDelay, onComplete));
        return true;
    }

    public void StopActiveDialogue()
    {
        if (activeDialogueRoutine != null)
        {
            StopCoroutine(activeDialogueRoutine);
            activeDialogueRoutine = null;
        }

        SFXManager.Instance?.SetTypingLoopActive(false);
        if (subtitleRoot != null) subtitleRoot.SetActive(false);
        isDialogueActive = false;
    }

    private IEnumerator AutoDialogueSequenceRoutine(IReadOnlyList<string> lines, float autoAdvanceDelay, Action onComplete)
    {
        isDialogueActive = true;

        if (subtitleRoot != null) subtitleRoot.SetActive(true);
        if (speakerText != null) speakerText.text = speakerName;
        if (hintText != null) hintText.gameObject.SetActive(false);

        for (int i = 0; i < lines.Count; i++)
        {
            string fullLine = lines[i];
            if (bodyText != null)
            {
                bodyText.text = fullLine;
                bodyText.maxVisibleCharacters = 0;
            }

            int totalChars = fullLine.Length;
            float visibleCount = 0f;
            int lastRevealedCount = 0;

            SFXManager.Instance?.SetTypingLoopActive(true);

            while (visibleCount < totalChars)
            {
                if (Time.timeScale > 0f && !PauseMenuController.IsPaused)
                {
                    visibleCount += charactersPerSecond * Time.unscaledDeltaTime;
                    int currentRevealed = Mathf.Clamp(Mathf.FloorToInt(visibleCount), 0, totalChars);

                    if (currentRevealed > lastRevealedCount)
                    {
                        char latestChar = fullLine[currentRevealed - 1];
                        if (!char.IsWhiteSpace(latestChar))
                        {
                            SFXManager.Instance?.PlayTypeBeep();
                        }
                        lastRevealedCount = currentRevealed;
                    }

                    if (bodyText != null) bodyText.maxVisibleCharacters = currentRevealed;
                }
                yield return null;
            }

            SFXManager.Instance?.SetTypingLoopActive(false);
            if (bodyText != null) bodyText.maxVisibleCharacters = totalChars;

            float waitElapsed = 0f;
            while (waitElapsed < autoAdvanceDelay)
            {
                if (Time.timeScale > 0f && !PauseMenuController.IsPaused)
                {
                    waitElapsed += Time.unscaledDeltaTime;
                }
                yield return null;
            }
        }

        if (subtitleRoot != null) subtitleRoot.SetActive(false);
        isDialogueActive = false;
        activeDialogueRoutine = null;
        onComplete?.Invoke();
    }

    private IEnumerator DialogueSequenceRoutine(IReadOnlyList<string> lines, Action onComplete)
    {
        isDialogueActive = true;

        // 1. Lock player movement, camera look, weapon & cargo
        bool prevNavEnabled = playerNavController != null && playerNavController.enabled;
        if (playerNavController != null) playerNavController.enabled = false;

        if (playerAgent != null && playerAgent.enabled && playerAgent.isOnNavMesh)
        {
            playerAgent.isStopped = true;
            playerAgent.ResetPath();
            playerAgent.velocity = Vector3.zero;
        }

        if (cargoController != null) cargoController.SetInputLocked(true);

        // Save exact pre-dialogue look rotation
        Quaternion savedCamLocalRot = playerCameraTransform != null ? playerCameraTransform.localRotation : Quaternion.identity;
        Quaternion savedCamWorldRot = playerCameraTransform != null ? playerCameraTransform.rotation : Quaternion.identity;

        // 2. Smooth cinematic turn toward the companion camera
        if (playerCameraTransform != null && companionCamera != null)
        {
            float elapsed = 0f;
            float dur = Mathf.Max(0.05f, lookToCompanionDuration);

            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float smoothT = t * t * (3f - 2f * t);

                Quaternion targetRot = GetLookAtCompanionRotation(savedCamWorldRot);
                playerCameraTransform.rotation = Quaternion.Slerp(savedCamWorldRot, targetRot, smoothT);
                yield return null;
            }
        }

        // 3. Show subtitle box and play each line with typewriter effect
        if (subtitleRoot != null) subtitleRoot.SetActive(true);
        if (speakerText != null) speakerText.text = speakerName;

        // Prevent accidental instant-skip from an input pressed on the exact start frame
        yield return null;

        for (int i = 0; i < lines.Count; i++)
        {
            string fullLine = lines[i];
            yield return StartCoroutine(PlaySingleLineRoutine(fullLine));
        }

        if (subtitleRoot != null) subtitleRoot.SetActive(false);

        // 4. Smooth cinematic turn back to original look direction
        if (playerCameraTransform != null)
        {
            Quaternion endCamWorldRot = playerCameraTransform.rotation;
            Quaternion returnTargetWorldRot = playerCameraTransform.parent != null
                ? playerCameraTransform.parent.rotation * savedCamLocalRot
                : savedCamLocalRot;

            float elapsed = 0f;
            float dur = Mathf.Max(0.05f, returnLookDuration);

            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float smoothT = t * t * (3f - 2f * t);

                playerCameraTransform.rotation = Quaternion.Slerp(endCamWorldRot, returnTargetWorldRot, smoothT);
                yield return null;
            }

            // Snap to exact original local rotation so mouse look resumes with zero glitch
            playerCameraTransform.localRotation = savedCamLocalRot;
        }

        // 5. Restore player controls
        if (playerAgent != null && playerAgent.enabled && playerAgent.isOnNavMesh)
        {
            playerAgent.isStopped = false;
        }

        if (cargoController != null)
        {
            PlayerInventoryWeapon weapon = playerNavController != null
                ? playerNavController.GetComponent<PlayerInventoryWeapon>()
                : null;
            bool holdingWeapon = weapon != null && weapon.IsWeaponEquipped;
            cargoController.SetInputLocked(holdingWeapon);
        }

        if (playerNavController != null && prevNavEnabled)
        {
            playerNavController.enabled = true;
        }

        isDialogueActive = false;
        activeDialogueRoutine = null;
        onComplete?.Invoke();
    }

    private IEnumerator PlaySingleLineRoutine(string fullLine)
    {
        if (bodyText != null)
        {
            bodyText.text = fullLine;
            bodyText.maxVisibleCharacters = 0;
        }

        if (hintText != null) hintText.gameObject.SetActive(false);

        int totalChars = fullLine.Length;
        float visibleCount = 0f;
        int lastRevealedCount = 0;
        float inputGrace = 0.12f;

        SFXManager.Instance?.SetTypingLoopActive(true);

        // Typewriter phase: pressing Space or Left Click finishes the line immediately
        while (visibleCount < totalChars)
        {
            TrackCompanionSmoothly();

            if (inputGrace > 0f) inputGrace -= Time.deltaTime;

            visibleCount += charactersPerSecond * Time.deltaTime;
            int currentRevealed = Mathf.Clamp(Mathf.FloorToInt(visibleCount), 0, totalChars);

            if (currentRevealed > lastRevealedCount)
            {
                char latestChar = fullLine[currentRevealed - 1];
                if (!char.IsWhiteSpace(latestChar))
                {
                    SFXManager.Instance?.PlayTypeBeep();
                }
                lastRevealedCount = currentRevealed;
            }

            if (bodyText != null)
            {
                bodyText.maxVisibleCharacters = currentRevealed;
            }

            if (inputGrace <= 0f && WasAdvancePressed())
            {
                if (bodyText != null) bodyText.maxVisibleCharacters = totalChars;
                break;
            }

            yield return null;
        }

        SFXManager.Instance?.SetTypingLoopActive(false);

        if (bodyText != null) bodyText.maxVisibleCharacters = totalChars;
        if (hintText != null) hintText.gameObject.SetActive(true);

        // Wait one frame so the click that finished typing doesn't immediately skip the line
        yield return null;

        // Wait for Space or Left Click to advance to the next line
        while (!WasAdvancePressed())
        {
            TrackCompanionSmoothly();
            yield return null;
        }
    }

    private bool WasAdvancePressed()
    {
        bool spacePressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
        bool leftClickPressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        return spacePressed || leftClickPressed;
    }

    private void TrackCompanionSmoothly()
    {
        if (playerCameraTransform == null || companionCamera == null) return;

        Quaternion targetRot = GetLookAtCompanionRotation(playerCameraTransform.rotation);
        playerCameraTransform.rotation = Quaternion.Slerp(
            playerCameraTransform.rotation,
            targetRot,
            Time.deltaTime * liveTrackSpeed
        );
    }

    private Quaternion GetLookAtCompanionRotation(Quaternion fallback)
    {
        if (playerCameraTransform == null || companionCamera == null) return fallback;

        Vector3 dir = companionCamera.LookTarget.position - playerCameraTransform.position;
        if (dir.sqrMagnitude < 0.0001f) return fallback;

        return Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    private void BuildSubtitleUI()
    {
        GameObject canvasObj = new GameObject("CompanionDialogueCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();
        subtitleRoot = canvasObj;

        // Bottom Subtitle Panel
        GameObject panelObj = new GameObject("SubtitlePanel", typeof(RectTransform));
        panelObj.transform.SetParent(subtitleRoot.transform, false);
        RectTransform panelRect = panelObj.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0f);
        panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = new Vector2(0f, 52f);
        panelRect.sizeDelta = new Vector2(1180f, 185f);

        Image panelBg = panelObj.AddComponent<Image>();
        panelBg.color = new Color(0.05f, 0.06f, 0.09f, 0.86f);

        // Speaker Label
        speakerText = CreateTMP("SpeakerName", panelObj.transform, speakerName, speakerFontSize, TextAlignmentOptions.TopLeft);
        RectTransform spRect = speakerText.GetComponent<RectTransform>();
        spRect.anchorMin = new Vector2(0f, 1f);
        spRect.anchorMax = new Vector2(1f, 1f);
        spRect.pivot = new Vector2(0.5f, 1f);
        spRect.anchoredPosition = new Vector2(0f, -14f);
        spRect.sizeDelta = new Vector2(-56f, 34f);
        speakerText.color = new Color(0.35f, 0.82f, 1f, 1f);
        speakerText.fontStyle = FontStyles.Bold;

        // Dialogue Body
        bodyText = CreateTMP("DialogueBody", panelObj.transform, "", bodyFontSize, TextAlignmentOptions.TopLeft);
        RectTransform bodyRect = bodyText.GetComponent<RectTransform>();
        bodyRect.anchorMin = Vector2.zero;
        bodyRect.anchorMax = Vector2.one;
        bodyRect.offsetMin = new Vector2(28f, 40f);
        bodyRect.offsetMax = new Vector2(-28f, -52f);
        bodyText.color = Color.white;
        bodyText.textWrappingMode = TextWrappingModes.Normal;

        // Continue Hint
        hintText = CreateTMP("ContinueHint", panelObj.transform, continueHint, 18f, TextAlignmentOptions.BottomRight);
        RectTransform hintRect = hintText.GetComponent<RectTransform>();
        hintRect.anchorMin = Vector2.zero;
        hintRect.anchorMax = Vector2.one;
        hintRect.offsetMin = new Vector2(28f, 12f);
        hintRect.offsetMax = new Vector2(-28f, -12f);
        hintText.color = new Color(0.72f, 0.78f, 0.85f, 0.85f);

        subtitleRoot.SetActive(false);
    }

    private TMP_Text CreateTMP(string name, Transform parent, string text, float size, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }
}