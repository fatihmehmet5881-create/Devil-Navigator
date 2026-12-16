using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

[Serializable]
public class ChessPieceSpriteSet
{
    public Sprite whitePawn;
    public Sprite whiteKnight;
    public Sprite whiteBishop;
    public Sprite whiteRook;
    public Sprite whiteQueen;
    public Sprite whiteKing;

    public Sprite blackPawn;
    public Sprite blackKnight;
    public Sprite blackBishop;
    public Sprite blackRook;
    public Sprite blackQueen;
    public Sprite blackKing;
}

public class Quest5Manager : MonoBehaviour
{
    private enum PuzzleState
    {
        WaitingForStart,
        SelectPiece,
        SelectFile,
        SelectRank,
        ReadyToSubmit,
        Evaluating,
        Completed
    }

    private struct ChessPuzzleData
    {
        public string fenBoard;
        public bool whiteToMove;
        public string solution;
    }

    [Header("Player & Camera")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Transform respawnPoint;

    [Header("Companion Dialogues")]
    [SerializeField] private string wrongAnswerDialogueId = "Quest5_Wrong";
    [SerializeField] private string completeDialogueId = "Quest5_Complete";

    [Header("Start Checkpoint")]
    [SerializeField] private Transform startCheckpoint;
    [SerializeField] private float checkpointRadius = 1.5f;

    [Header("Input & Screen")]
    [SerializeField] private TMP_Text monitorText;
    [SerializeField] private Key interactKey = Key.E;
    [SerializeField] private float interactDistance = 8f;
    [SerializeField] private float coordinateSwitchDelay = 0.5f;
    [SerializeField] private float wrongAnswerDelay = 3f;

    [Header("Screen Messages")]
    [SerializeField] private string idleMessage = "Step onto the platform to start.";
    [SerializeField] private string wrongAnswerMessage = "Wrong answer!\nRestarting...";
    [SerializeField] private string correctAnswerMessage = "Correct!\nProceed to the exit.";

    [Header("Panel Buttons")]
    [SerializeField] private ChessPanelButton[] pieceButtons;
    [SerializeField] private ChessPanelButton[] coordinateButtons;
    [SerializeField] private ChessPanelButton enterButton;
    [SerializeField] private ChessPanelButton resetButton;

    [Header("Chess Board & Puzzles")]
    [SerializeField] private TextAsset puzzlesFile;
    [SerializeField] private Transform chessBoardParent;
    [SerializeField] private ChessPieceSpriteSet pieceSprites;
    [SerializeField] private Vector3 boardPieceOffset = new Vector3(-0.22f, 0f, 0f);
    [SerializeField] private Vector3 boardPieceRotation = new Vector3(0f, 90f, 0f);
    [SerializeField] private float boardPieceScale = 1.4f;
    [SerializeField] private bool transposeBoard = true;

    [Header("Exit Path & Blockers")]
    [SerializeField] private Renderer[] exitPathRenderers;
    [SerializeField] private GameObject[] exitBlockersToDisable;
    [SerializeField] private GameObject[] permanentBlockers;
    [SerializeField] private float pathFadeDuration = 0.8f;

    private static readonly string[] FileLabels = { "a", "b", "c", "d", "e", "f", "g", "h" };
    private static readonly string[] RankLabels = { "1", "2", "3", "4", "5", "6", "7", "8" };

    private readonly List<ChessPuzzleData> puzzlePool = new List<ChessPuzzleData>();
    private readonly Dictionary<string, SpriteRenderer> squareRenderers = new Dictionary<string, SpriteRenderer>();

    private PuzzleState currentState = PuzzleState.WaitingForStart;
    private ChessPuzzleData activePuzzle;
    private int lastPuzzleIndex = -1;
    private string currentAnswer = "";
    private bool isTransitioning = false;
    private bool boardBuilt = false;

    void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        ParsePuzzles();
        BuildBoardVisuals();
    }

    void OnEnable()
    {
        StopAllCoroutines();
        if (puzzlePool.Count == 0) ParsePuzzles();
        BuildBoardVisuals();
        ResetQuestState();
    }

    void Update()
    {
        if (playerTransform == null || isTransitioning) return;
        if (CompanionDialogueManager.Instance != null && CompanionDialogueManager.Instance.IsDialogueActive) return;

        if (currentState == PuzzleState.WaitingForStart)
        {
            if (startCheckpoint == null) return;

            Vector2 playerXZ = new Vector2(playerTransform.position.x, playerTransform.position.z);
            Vector2 cpXZ = new Vector2(startCheckpoint.position.x, startCheckpoint.position.z);

            if (Vector2.Distance(playerXZ, cpXZ) <= checkpointRadius)
            {
                StartPuzzle();
            }
            return;
        }

        if (currentState == PuzzleState.SelectPiece ||
            currentState == PuzzleState.SelectFile ||
            currentState == PuzzleState.SelectRank ||
            currentState == PuzzleState.ReadyToSubmit)
        {
            HandleButtonInput();
        }
    }

    private IEnumerator PlayDialogueAndWait(string dialogueId, Action<bool> onStartedResult = null)
    {
        if (string.IsNullOrWhiteSpace(dialogueId) || CompanionDialogueManager.Instance == null)
        {
            onStartedResult?.Invoke(false);
            yield break;
        }

        while (CompanionDialogueManager.Instance.IsDialogueActive)
        {
            yield return null;
        }

        bool done = false;
        bool started = CompanionDialogueManager.Instance.StartDialogue(dialogueId, () => done = true);
        onStartedResult?.Invoke(started);

        if (started)
        {
            yield return new WaitUntil(() => done);
        }
    }

    private void BuildBoardVisuals()
    {
        if (boardBuilt || chessBoardParent == null) return;

        GameObject visualsRoot = new GameObject("BoardPieceVisuals");
        visualsRoot.transform.SetParent(transform, false);
        visualsRoot.transform.localPosition = Vector3.zero;
        visualsRoot.transform.localRotation = Quaternion.identity;
        visualsRoot.transform.localScale = Vector3.one;

        for (int i = 0; i < chessBoardParent.childCount; i++)
        {
            Transform square = chessBoardParent.GetChild(i);
            string key = square.name.Trim().ToLowerInvariant();
            if (key.Length != 2 || squareRenderers.ContainsKey(key)) continue;

            GameObject spriteObj = new GameObject("Piece_" + key);
            spriteObj.transform.SetParent(visualsRoot.transform, true);
            spriteObj.transform.position = square.position + boardPieceOffset;
            spriteObj.transform.rotation = Quaternion.Euler(boardPieceRotation);
            spriteObj.transform.localScale = Vector3.one * boardPieceScale;

            SpriteRenderer sr = spriteObj.AddComponent<SpriteRenderer>();
            sr.sprite = null;
            squareRenderers[key] = sr;
        }

        boardBuilt = true;
    }

    private void ParsePuzzles()
    {
        puzzlePool.Clear();
        if (puzzlesFile == null) return;

        string[] lines = puzzlesFile.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (string.IsNullOrEmpty(line)) continue;

            string[] parts = line.Split('|');
            if (parts.Length < 3) continue;

            string fenField = parts[0].Trim().Split(' ')[0];
            string turnField = parts[1].Trim().ToLowerInvariant();
            string solutionField = parts[2].Trim();

            if (string.IsNullOrEmpty(fenField) || string.IsNullOrEmpty(solutionField)) continue;

            ChessPuzzleData data = new ChessPuzzleData
            {
                fenBoard = fenField,
                whiteToMove = (turnField != "b"),
                solution = solutionField
            };

            puzzlePool.Add(data);
        }
    }

    private void StartPuzzle()
    {
        if (puzzlePool.Count == 0)
        {
            activePuzzle = new ChessPuzzleData
            {
                fenBoard = "6k1/5ppp/8/8/8/8/5PPP/3R2K1",
                whiteToMove = true,
                solution = "Rd8"
            };
        }
        else
        {
            int idx = UnityEngine.Random.Range(0, puzzlePool.Count);
            if (puzzlePool.Count > 1 && idx == lastPuzzleIndex)
            {
                idx = (idx + 1) % puzzlePool.Count;
            }
            lastPuzzleIndex = idx;
            activePuzzle = puzzlePool[idx];
        }

        RenderBoardFromFen(activePuzzle.fenBoard);
        UpdatePieceButtonIcons(activePuzzle.whiteToMove);
        EnterSelectPieceState();
    }

    private void EnterSelectPieceState()
    {
        currentAnswer = "";
        currentState = PuzzleState.SelectPiece;

        SetButtonsInteractable(pieceButtons, true);
        SetButtonsInteractable(coordinateButtons, false);
        ClearCoordinateTexts();

        if (enterButton != null) enterButton.SetInteractable(false);
        if (resetButton != null) resetButton.SetInteractable(false);

        UpdateAnswerDisplay();
    }

    private void HandleButtonInput()
    {
        if (mainCamera == null || Keyboard.current == null) return;
        if (!Keyboard.current[interactKey].wasPressedThisFrame) return;

        Ray ray = new Ray(mainCamera.transform.position, mainCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            ChessPanelButton btn = hit.collider.GetComponentInParent<ChessPanelButton>();
            if (btn == null || !btn.IsInteractable) return;

            btn.PlayPressAnimation();

            switch (btn.ButtonType)
            {
                case ChessButtonType.Piece:
                    if (currentState == PuzzleState.SelectPiece)
                    {
                        OnPieceSelected(btn.PieceCode);
                    }
                    break;

                case ChessButtonType.Coordinate:
                    if (currentState == PuzzleState.SelectFile)
                    {
                        OnFileSelected(btn.CoordinateIndex);
                    }
                    else if (currentState == PuzzleState.SelectRank)
                    {
                        OnRankSelected(btn.CoordinateIndex);
                    }
                    break;

                case ChessButtonType.Enter:
                    if (currentState == PuzzleState.ReadyToSubmit)
                    {
                        StartCoroutine(EvaluateAnswerRoutine());
                    }
                    break;

                case ChessButtonType.Reset:
                    EnterSelectPieceState();
                    break;
            }
        }
    }

    private void OnPieceSelected(string pieceCode)
    {
        currentAnswer = pieceCode;
        currentState = PuzzleState.SelectFile;

        SetButtonsInteractable(pieceButtons, false);
        SetCoordinateTexts(FileLabels);
        SetButtonsInteractable(coordinateButtons, true);

        if (enterButton != null) enterButton.SetInteractable(false);
        if (resetButton != null) resetButton.SetInteractable(true);

        UpdateAnswerDisplay();
    }

    private void OnFileSelected(int index)
    {
        if (index < 0 || index >= FileLabels.Length) return;

        currentAnswer += FileLabels[index];
        UpdateAnswerDisplay();
        StartCoroutine(SwitchToRankSelectionRoutine());
    }

    private IEnumerator SwitchToRankSelectionRoutine()
    {
        isTransitioning = true;
        yield return new WaitForSeconds(coordinateSwitchDelay);

        SetCoordinateTexts(RankLabels);
        currentState = PuzzleState.SelectRank;
        isTransitioning = false;
    }

    private void OnRankSelected(int index)
    {
        if (index < 0 || index >= RankLabels.Length) return;

        currentAnswer += RankLabels[index];
        currentState = PuzzleState.ReadyToSubmit;

        SetButtonsInteractable(coordinateButtons, false);
        if (enterButton != null) enterButton.SetInteractable(true);
        if (resetButton != null) resetButton.SetInteractable(true);

        UpdateAnswerDisplay();
    }

    private IEnumerator EvaluateAnswerRoutine()
    {
        currentState = PuzzleState.Evaluating;
        isTransitioning = true;

        SetAllButtonsInteractable(false);

        bool isCorrect = string.Equals(currentAnswer, activePuzzle.solution, StringComparison.OrdinalIgnoreCase);

        if (isCorrect)
        {
            SFXManager.Instance?.PlayQuizCorrect();
            SetScreenText(correctAnswerMessage);
            SetObjectsActive(exitBlockersToDisable, false);

            if (exitPathRenderers != null && exitPathRenderers.Length > 0)
            {
                StartCoroutine(FadeRenderers(exitPathRenderers, 0f, 1f));
            }

            yield return StartCoroutine(PlayDialogueAndWait(completeDialogueId));

            currentState = PuzzleState.Completed;
            isTransitioning = false;
        }
        else
        {
            SFXManager.Instance?.PlayQuizWrong();
            SetScreenText(wrongAnswerMessage);
            yield return new WaitForSeconds(0.5f);

            bool dialogueStarted = false;
            yield return StartCoroutine(PlayDialogueAndWait(wrongAnswerDialogueId, started => dialogueStarted = started));

            if (!dialogueStarted && wrongAnswerDelay > 0.5f)
            {
                yield return new WaitForSeconds(wrongAnswerDelay - 0.5f);
            }

            WarpPlayer(respawnPoint);
            ResetQuestState();
            isTransitioning = false;
        }
    }

    private void UpdateAnswerDisplay()
    {
        string turnText = activePuzzle.whiteToMove ? "White to move." : "Black to move.";
        SetScreenText(turnText + "\nYour answer: " + currentAnswer);
    }

    private void RenderBoardFromFen(string fenBoard)
    {
        ClearBoardVisuals();
        if (string.IsNullOrEmpty(fenBoard)) return;

        string[] ranks = fenBoard.Split('/');
        int rankNumber = 8;

        for (int r = 0; r < ranks.Length && rankNumber >= 1; r++)
        {
            int fileIndex = 0;
            string row = ranks[r];

            for (int c = 0; c < row.Length && fileIndex < 8; c++)
            {
                char ch = row[c];
                if (char.IsDigit(ch))
                {
                    fileIndex += (ch - '0');
                }
                else
                {
                    string squareKey = transposeBoard
                        ? ((char)('a' + (rankNumber - 1))).ToString() + (fileIndex + 1).ToString()
                        : ((char)('a' + fileIndex)).ToString() + rankNumber.ToString();

                    if (squareRenderers.TryGetValue(squareKey, out SpriteRenderer sr))
                    {
                        sr.sprite = GetSpriteForFenChar(ch);
                    }
                    fileIndex++;
                }
            }

            rankNumber--;
        }
    }

    private void ClearBoardVisuals()
    {
        foreach (KeyValuePair<string, SpriteRenderer> kvp in squareRenderers)
        {
            if (kvp.Value != null) kvp.Value.sprite = null;
        }
    }

    private void UpdatePieceButtonIcons(bool isWhite)
    {
        if (pieceButtons == null) return;

        for (int i = 0; i < pieceButtons.Length; i++)
        {
            if (pieceButtons[i] == null) continue;
            string code = pieceButtons[i].PieceCode;
            if (string.IsNullOrEmpty(code)) continue;

            char fenChar = isWhite ? char.ToUpperInvariant(code[0]) : char.ToLowerInvariant(code[0]);
            pieceButtons[i].SetIcon(GetSpriteForFenChar(fenChar));
        }
    }

    private Sprite GetSpriteForFenChar(char fenChar)
    {
        if (pieceSprites == null) return null;

        switch (fenChar)
        {
            case 'P': return pieceSprites.whitePawn;
            case 'N': return pieceSprites.whiteKnight;
            case 'B': return pieceSprites.whiteBishop;
            case 'R': return pieceSprites.whiteRook;
            case 'Q': return pieceSprites.whiteQueen;
            case 'K': return pieceSprites.whiteKing;
            case 'p': return pieceSprites.blackPawn;
            case 'n': return pieceSprites.blackKnight;
            case 'b': return pieceSprites.blackBishop;
            case 'r': return pieceSprites.blackRook;
            case 'q': return pieceSprites.blackQueen;
            case 'k': return pieceSprites.blackKing;
            default: return null;
        }
    }

    private void SetCoordinateTexts(string[] labels)
    {
        if (coordinateButtons == null) return;

        for (int i = 0; i < coordinateButtons.Length; i++)
        {
            if (coordinateButtons[i] == null) continue;
            int idx = coordinateButtons[i].CoordinateIndex;
            if (idx >= 0 && idx < labels.Length)
            {
                coordinateButtons[i].SetLabelText(labels[idx]);
            }
        }
    }

    private void ClearCoordinateTexts()
    {
        if (coordinateButtons == null) return;

        for (int i = 0; i < coordinateButtons.Length; i++)
        {
            if (coordinateButtons[i] != null)
            {
                coordinateButtons[i].SetLabelText("");
            }
        }
    }

    private void SetButtonsInteractable(ChessPanelButton[] buttons, bool state)
    {
        if (buttons == null) return;

        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != null) buttons[i].SetInteractable(state);
        }
    }

    private void SetAllButtonsInteractable(bool state)
    {
        SetButtonsInteractable(pieceButtons, state);
        SetButtonsInteractable(coordinateButtons, state);
        if (enterButton != null) enterButton.SetInteractable(state);
        if (resetButton != null) resetButton.SetInteractable(state);
    }

    private void SetScreenText(string text)
    {
        if (monitorText != null) monitorText.text = text;
    }

    private void WarpPlayer(Transform targetPoint)
    {
        if (playerTransform == null || targetPoint == null) return;

        NavMeshAgent agent = playerTransform.GetComponent<NavMeshAgent>();
        if (agent != null && agent.isOnNavMesh)
        {
            agent.Warp(targetPoint.position);
        }
        else
        {
            playerTransform.position = targetPoint.position;
        }

        playerTransform.rotation = targetPoint.rotation;
    }

    private IEnumerator FadeRenderers(Renderer[] renderers, float startAlpha, float endAlpha)
    {
        bool[] wasOpaque = new bool[renderers.Length];

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                Material mat = renderers[i].material;
                wasOpaque[i] = !mat.HasProperty("_Surface") || mat.GetFloat("_Surface") < 0.5f;
                MakeMaterialTransparent(mat);
                renderers[i].gameObject.SetActive(true);
                SetAlpha(renderers[i], startAlpha);
            }
        }

        float dur = Mathf.Max(0.01f, pathFadeDuration);
        float elapsed = 0f;
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(startAlpha, endAlpha, Mathf.Clamp01(elapsed / dur));
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) SetAlpha(renderers[i], alpha);
            }
            yield return null;
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                SetAlpha(renderers[i], endAlpha);
                if (endAlpha >= 0.999f && wasOpaque[i])
                {
                    MakeMaterialOpaque(renderers[i].material);
                }
            }
        }
    }

    private void MakeMaterialTransparent(Material mat)
    {
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
    }

    private void MakeMaterialOpaque(Material mat)
    {
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.One);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.Zero);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 1);

        mat.SetOverrideTag("RenderType", "Opaque");
        mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Geometry;
    }

    private void SetAlpha(Renderer rend, float alpha)
    {
        Material mat = rend.material;
        if (mat.HasProperty("_BaseColor"))
        {
            Color c = mat.GetColor("_BaseColor");
            c.a = alpha;
            mat.SetColor("_BaseColor", c);
        }
        else if (mat.HasProperty("_Color"))
        {
            Color c = mat.color;
            c.a = alpha;
            mat.color = c;
        }
    }

    private void DisableRenderers(GameObject[] objects)
    {
        if (objects == null) return;
        for (int i = 0; i < objects.Length; i++)
        {
            if (objects[i] == null) continue;
            MeshRenderer[] renderers = objects[i].GetComponentsInChildren<MeshRenderer>(true);
            for (int j = 0; j < renderers.Length; j++)
            {
                renderers[j].enabled = false;
            }
        }
    }

    private void SetObjectsActive(GameObject[] objects, bool state)
    {
        if (objects == null) return;
        for (int i = 0; i < objects.Length; i++)
        {
            if (objects[i] != null) objects[i].SetActive(state);
        }
    }

    private void ResetQuestState()
    {
        currentState = PuzzleState.WaitingForStart;
        currentAnswer = "";
        isTransitioning = false;

        if (startCheckpoint != null)
        {
            MeshRenderer rend = startCheckpoint.GetComponent<MeshRenderer>();
            if (rend != null) rend.enabled = false;

            Collider col = startCheckpoint.GetComponent<Collider>();
            if (col != null) col.enabled = false;
        }

        ClearBoardVisuals();
        ClearCoordinateTexts();
        SetAllButtonsInteractable(false);
        SetScreenText(idleMessage);

        if (exitPathRenderers != null)
        {
            for (int i = 0; i < exitPathRenderers.Length; i++)
            {
                if (exitPathRenderers[i] != null) exitPathRenderers[i].gameObject.SetActive(false);
            }
        }

        DisableRenderers(exitBlockersToDisable);
        SetObjectsActive(exitBlockersToDisable, true);
        DisableRenderers(permanentBlockers);
        SetObjectsActive(permanentBlockers, true);
    }
}