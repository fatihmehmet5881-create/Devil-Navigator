using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class Quest4Manager : MonoBehaviour
{
    private struct QuizQuestion
    {
        public string question;
        public string option1;
        public string option2;
        public string option3;
        public int correctOption;
    }

    private struct SavedMaterialColor
    {
        public Color baseColor;
        public bool hasEmission;
        public Color emissionColor;
    }

    [Header("Player & Camera")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private MonoBehaviour[] scriptsToDisableDuringCutscene;
    [SerializeField] private Transform respawnPoint;
    [SerializeField] private Transform stage2RespawnPoint;

    [Header("Companion Dialogues")]
    [SerializeField] private string stage1StartDialogueId = "Quest4_Stage1Start";
    [SerializeField] private string stage1WrongDialogueId = "Quest4_Stage1Wrong";
    [SerializeField] private string stage2StartDialogueId = "Quest4_Stage2Start";
    [SerializeField] private string stage2WrongDialogueId = "Quest4_Stage2Wrong";
    [SerializeField] private string stage3StartDialogueId = "Quest4_Stage3Start";
    [SerializeField] private string completeDialogueId = "Quest4_Complete";
    [SerializeField] private bool playIntroDialoguesOnlyOnce = true;

    [Header("Terminal & Input")]
    [SerializeField] private TMP_Text terminalScreenText;
    [SerializeField] private TerminalButton[] terminalButtons;
    [SerializeField] private Key interactKey = Key.E;
    [SerializeField] private float interactDistance = 6f;

    [Header("Screen Messages")]
    [SerializeField] private string idleMessage = "Step onto the platform to start.";
    [SerializeField] private string stage1Message = "Find the path that leads to the figure ahead.\nPress 1 - 5 on the panel.";
    [SerializeField] private string stage3Message = "Now go and hit the player in front of you.";
    [SerializeField] private string completedMessage = "Proceed to the exit.";

    [Header("Stage 1")]
    [SerializeField] private Transform startCheckpoint;
    [SerializeField] private float checkpointRadius = 1.5f;
    [SerializeField] private GameObject[] stage1Paths;
    [SerializeField] private int correctStage1Path = 4;

    [Header("Stage 2")]
    [SerializeField] private TextAsset questionsFile;
    [SerializeField] private GameObject stage2GatesGroup;
    [SerializeField] private GameObject[] stage2Paths;
    [SerializeField] private float dropHeight = 10f;
    [SerializeField] private float dropDuration = 0.5f;

    [Header("Feedback Colors")]
    [SerializeField] private Color wrongColor = Color.red;
    [SerializeField] private Color correctColor = Color.green;
    [SerializeField] private float feedbackDuration = 3f;

    [Header("Stage 3 & Jumpscare")]
    [SerializeField] private GameObject fakePlayer;
    [SerializeField] private float fakePlayerInitialYRot = -90f;
    [SerializeField] private float fakePlayerStage3YRot = 90f;
    [SerializeField] private Color fakePlayerAngryColor = Color.red;
    [SerializeField] private float fakePlayerTriggerDistance = 4f;
    [SerializeField] private float knockbackDistance = 10f;
    [SerializeField] private float knockbackDuration = 0.3f;
    [SerializeField] private float fakePlayerTurnDuration = 0.25f;
    [SerializeField] private float fakePlayerChargeSpeed = 45f;
    [SerializeField] private float jumpscareShakeDuration = 0.45f;
    [SerializeField] private float jumpscareShakeMagnitude = 0.25f;
    [SerializeField] private AudioClip jumpscareClip;

    [Header("Stage 3 & Exit Paths / Blockers")]
    [SerializeField] private Renderer[] stage3PathRenderers;
    [SerializeField] private GameObject[] stage3BlockersToDisable;
    [SerializeField] private Renderer[] exitPathRenderers;
    [SerializeField] private GameObject[] exitBlockersToDisable;
    [SerializeField] private float pathFadeDuration = 0.8f;

    private readonly List<QuizQuestion> questionPool = new List<QuizQuestion>();
    private readonly Dictionary<Renderer, SavedMaterialColor> originalColors = new Dictionary<Renderer, SavedMaterialColor>();

    private AudioSource audioSource;
    private Vector3 stage2GatesTargetPos;
    private Vector3 fakePlayerStartPos;
    private bool isCached = false;

    private int currentStage = 0;
    private bool isBusy = false;
    private bool jumpscareTriggered = false;
    private int lastQuestionIndex = -1;
    private QuizQuestion currentQuestion;

    private bool hasPlayedStage1Start = false;
    private bool hasPlayedStage2Start = false;

    void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;

        ParseQuestions();
        CacheInitialState();
    }

    void OnEnable()
    {
        StopAllCoroutines();
        if (questionPool.Count == 0) ParseQuestions();
        CacheInitialState();
        hasPlayedStage1Start = false;
        hasPlayedStage2Start = false;
        ResetQuestState();
    }

    private void CacheInitialState()
    {
        if (isCached) return;

        if (stage2GatesGroup != null)
        {
            stage2GatesTargetPos = stage2GatesGroup.transform.position;
        }

        if (fakePlayer != null)
        {
            fakePlayerStartPos = fakePlayer.transform.position;
            CacheRenderersInObject(fakePlayer);
        }

        if (stage1Paths != null)
        {
            for (int i = 0; i < stage1Paths.Length; i++)
            {
                CacheRenderersInObject(stage1Paths[i]);
            }
        }

        if (stage2Paths != null)
        {
            for (int i = 0; i < stage2Paths.Length; i++)
            {
                CacheRenderersInObject(stage2Paths[i]);
            }
        }

        isCached = true;
    }

    private void CacheRenderersInObject(GameObject obj)
    {
        if (obj == null) return;
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || originalColors.ContainsKey(r)) continue;

            Material mat = r.material;
            SavedMaterialColor saved = new SavedMaterialColor();

            if (mat.HasProperty("_BaseColor"))
            {
                saved.baseColor = mat.GetColor("_BaseColor");
            }
            else if (mat.HasProperty("_Color"))
            {
                saved.baseColor = mat.color;
            }
            else
            {
                saved.baseColor = Color.white;
            }

            if (mat.HasProperty("_EmissionColor"))
            {
                saved.hasEmission = true;
                saved.emissionColor = mat.GetColor("_EmissionColor");
            }

            originalColors[r] = saved;
        }
    }

    private void ParseQuestions()
    {
        questionPool.Clear();
        if (questionsFile == null) return;

        string[] lines = questionsFile.text.Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (string.IsNullOrEmpty(line)) continue;

            string[] parts = line.Split('|');
            if (parts.Length < 5) continue;

            if (int.TryParse(parts[4].Trim(), out int correctIdx))
            {
                QuizQuestion q = new QuizQuestion
                {
                    question = parts[0].Trim(),
                    option1 = parts[1].Trim(),
                    option2 = parts[2].Trim(),
                    option3 = parts[3].Trim(),
                    correctOption = Mathf.Clamp(correctIdx, 1, 3)
                };
                questionPool.Add(q);
            }
        }
    }

    void Update()
    {
        if (playerTransform == null || isBusy) return;
        if (CompanionDialogueManager.Instance != null && CompanionDialogueManager.Instance.IsDialogueActive) return;

        if (currentStage == 0 && startCheckpoint != null)
        {
            Vector2 playerXZ = new Vector2(playerTransform.position.x, playerTransform.position.z);
            Vector2 cpXZ = new Vector2(startCheckpoint.position.x, startCheckpoint.position.z);
            if (Vector2.Distance(playerXZ, cpXZ) <= checkpointRadius)
            {
                StartCoroutine(StartStage1Routine());
            }
        }
        else if (currentStage == 1 || currentStage == 2)
        {
            HandleButtonInput();
        }
        else if (currentStage == 3 && !jumpscareTriggered && fakePlayer != null)
        {
            Vector2 playerXZ = new Vector2(playerTransform.position.x, playerTransform.position.z);
            Vector2 fpXZ = new Vector2(fakePlayer.transform.position.x, fakePlayer.transform.position.z);
            if (Vector2.Distance(playerXZ, fpXZ) <= fakePlayerTriggerDistance)
            {
                jumpscareTriggered = true;
                StartCoroutine(RunJumpscareRoutine());
            }
        }
    }

    private IEnumerator PlayDialogueAndWait(string dialogueId)
    {
        if (string.IsNullOrWhiteSpace(dialogueId) || CompanionDialogueManager.Instance == null)
        {
            yield break;
        }

        while (CompanionDialogueManager.Instance.IsDialogueActive)
        {
            yield return null;
        }

        bool done = false;
        bool started = CompanionDialogueManager.Instance.StartDialogue(dialogueId, () => done = true);
        if (started)
        {
            yield return new WaitUntil(() => done);
        }
    }

    private void HandleButtonInput()
    {
        if (mainCamera == null || Keyboard.current == null) return;
        if (!Keyboard.current[interactKey].wasPressedThisFrame) return;

        Ray ray = new Ray(mainCamera.transform.position, mainCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            TerminalButton btn = hit.collider.GetComponentInParent<TerminalButton>();
            if (btn != null && btn.gameObject.activeInHierarchy)
            {
                btn.PlayPressAnimation();

                if (currentStage == 1 && btn.ButtonNumber >= 1 && btn.ButtonNumber <= 5)
                {
                    StartCoroutine(EvaluateStage1Choice(btn.ButtonNumber));
                }
                else if (currentStage == 2 && btn.ButtonNumber >= 1 && btn.ButtonNumber <= 3)
                {
                    StartCoroutine(EvaluateStage2Choice(btn.ButtonNumber));
                }
            }
        }
    }

    private IEnumerator StartStage1Routine()
    {
        isBusy = true;
        currentStage = 1;
        SetScreenText(stage1Message);
        SetActiveButtonCount(5);

        if (stage1Paths != null)
        {
            for (int i = 0; i < stage1Paths.Length; i++)
            {
                if (stage1Paths[i] != null)
                {
                    stage1Paths[i].SetActive(true);
                    RestoreObjectColors(stage1Paths[i]);
                }
            }
        }

        if (!playIntroDialoguesOnlyOnce || !hasPlayedStage1Start)
        {
            hasPlayedStage1Start = true;
            yield return StartCoroutine(PlayDialogueAndWait(stage1StartDialogueId));
        }

        isBusy = false;
    }

    private IEnumerator EvaluateStage1Choice(int choice)
    {
        isBusy = true;

        int pathIdx = choice - 1;
        bool isCorrect = (choice == correctStage1Path);

        if (stage1Paths != null && pathIdx >= 0 && pathIdx < stage1Paths.Length && stage1Paths[pathIdx] != null)
        {
            SetObjectColor(stage1Paths[pathIdx], isCorrect ? correctColor : wrongColor);
        }

        yield return new WaitForSeconds(feedbackDuration);

        if (isCorrect)
        {
            SetObjectsActive(stage1Paths, false);
            yield return StartCoroutine(StartStage2Routine());
        }
        else
        {
            yield return StartCoroutine(PlayDialogueAndWait(stage1WrongDialogueId));
            WarpPlayer(respawnPoint);
            ResetQuestState();
        }

        isBusy = false;
    }

    private IEnumerator StartStage2Routine()
    {
        currentStage = 2;
        isBusy = true;

        SetActiveButtonCount(3);
        SetScreenText("...");

        if (stage2Paths != null)
        {
            for (int i = 0; i < stage2Paths.Length; i++)
            {
                if (stage2Paths[i] != null)
                {
                    stage2Paths[i].SetActive(true);
                    RestoreObjectColors(stage2Paths[i]);
                }
            }
        }

        if (stage2GatesGroup != null)
        {
            stage2GatesGroup.SetActive(true);
            yield return StartCoroutine(DropObject(stage2GatesGroup, stage2GatesTargetPos));
        }

        PickAndDisplayRandomQuestion();

        if (!playIntroDialoguesOnlyOnce || !hasPlayedStage2Start)
        {
            hasPlayedStage2Start = true;
            yield return StartCoroutine(PlayDialogueAndWait(stage2StartDialogueId));
        }

        isBusy = false;
    }

    private void PickAndDisplayRandomQuestion()
    {
        if (questionPool.Count == 0)
        {
            currentQuestion = new QuizQuestion
            {
                question = "What is 2 + 2?",
                option1 = "3",
                option2 = "4",
                option3 = "5",
                correctOption = 2
            };
        }
        else
        {
            int idx = Random.Range(0, questionPool.Count);
            if (questionPool.Count > 1 && idx == lastQuestionIndex)
            {
                idx = (idx + 1) % questionPool.Count;
            }
            lastQuestionIndex = idx;
            currentQuestion = questionPool[idx];
        }

        string formatted = currentQuestion.question + "\n\n1) " + currentQuestion.option1 + "\n2) " + currentQuestion.option2 + "\n3) " + currentQuestion.option3;
        SetScreenText(formatted);
    }

    private IEnumerator EvaluateStage2Choice(int choice)
    {
        isBusy = true;

        int pathIdx = choice - 1;
        bool isCorrect = (choice == currentQuestion.correctOption);

        if (stage2Paths != null && pathIdx >= 0 && pathIdx < stage2Paths.Length && stage2Paths[pathIdx] != null)
        {
            SetObjectColor(stage2Paths[pathIdx], isCorrect ? correctColor : wrongColor);
        }

        yield return new WaitForSeconds(feedbackDuration);

        if (isCorrect)
        {
            SetObjectsActive(stage2Paths, false);
            if (stage2GatesGroup != null) stage2GatesGroup.SetActive(false);
            yield return StartCoroutine(StartStage3Routine());
            isBusy = false;
        }
        else
        {
            yield return StartCoroutine(PlayDialogueAndWait(stage2WrongDialogueId));

            if (stage2RespawnPoint != null)
            {
                WarpPlayer(stage2RespawnPoint);
            }
            if (stage2GatesGroup != null) stage2GatesGroup.SetActive(false);
            yield return StartCoroutine(StartStage2Routine());
        }
    }

    private IEnumerator StartStage3Routine()
    {
        currentStage = 3;
        jumpscareTriggered = false;

        SetActiveButtonCount(0);
        SetScreenText(stage3Message);

        if (fakePlayer != null)
        {
            fakePlayer.transform.rotation = Quaternion.Euler(0f, fakePlayerStage3YRot, 0f);
        }

        SetObjectsActive(stage3BlockersToDisable, false);

        if (stage3PathRenderers != null && stage3PathRenderers.Length > 0)
        {
            yield return StartCoroutine(FadeRenderers(stage3PathRenderers, 0f, 1f));
        }

        yield return StartCoroutine(PlayDialogueAndWait(stage3StartDialogueId));
    }

    private IEnumerator RunJumpscareRoutine()
    {
        isBusy = true;
        SetPlayerControl(false);

        Vector3 startPos = playerTransform.position;
        Vector3 desiredEndPos = startPos + Vector3.left * knockbackDistance;
        Vector3 targetEndPos = desiredEndPos;

        if (NavMesh.SamplePosition(desiredEndPos, out NavMeshHit navHit, 3f, NavMesh.AllAreas))
        {
            targetEndPos = navHit.position;
        }

        NavMeshAgent agent = playerTransform.GetComponent<NavMeshAgent>();
        float elapsed = 0f;

        while (elapsed < knockbackDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / knockbackDuration);
            float easeOut = 1f - (1f - t) * (1f - t);
            Vector3 nextPos = Vector3.Lerp(startPos, targetEndPos, easeOut);

            if (agent != null && agent.isOnNavMesh)
            {
                agent.Warp(nextPos);
            }
            else
            {
                playerTransform.position = nextPos;
            }

            FocusCameraOnFakePlayer(10f);
            yield return null;
        }

        if (agent != null && agent.isOnNavMesh)
        {
            agent.Warp(targetEndPos);
        }
        else
        {
            playerTransform.position = targetEndPos;
        }

        if (fakePlayer != null)
        {
            SetObjectColor(fakePlayer, fakePlayerAngryColor);

            Quaternion startRot = fakePlayer.transform.rotation;
            Quaternion endRot = Quaternion.Euler(0f, fakePlayerStage3YRot + 180f, 0f);
            elapsed = 0f;

            while (elapsed < fakePlayerTurnDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / fakePlayerTurnDuration);
                fakePlayer.transform.rotation = Quaternion.Slerp(startRot, endRot, t);
                FocusCameraOnFakePlayer(12f);
                yield return null;
            }

            fakePlayer.transform.rotation = endRot;

            yield return new WaitForSeconds(0.15f);

            while (fakePlayer != null)
            {
                Vector3 chargeTarget = new Vector3(playerTransform.position.x, fakePlayer.transform.position.y, playerTransform.position.z);
                fakePlayer.transform.position = Vector3.MoveTowards(
                    fakePlayer.transform.position,
                    chargeTarget,
                    fakePlayerChargeSpeed * Time.deltaTime
                );

                FocusCameraOnFakePlayer(18f);

                if (Vector3.Distance(fakePlayer.transform.position, chargeTarget) <= 1.3f)
                {
                    break;
                }

                yield return null;
            }

            fakePlayer.SetActive(false);
        }

        if (jumpscareClip != null && audioSource != null)
        {
            audioSource.PlayOneShot(jumpscareClip);
        }

        yield return StartCoroutine(ShakeCameraRoutine());

        // Restore player control BEFORE starting dialogue so CompanionDialogueManager captures the enabled state
        SetPlayerControl(true);
        SetScreenText(completedMessage);
        SetObjectsActive(exitBlockersToDisable, false);

        if (exitPathRenderers != null && exitPathRenderers.Length > 0)
        {
            StartCoroutine(FadeRenderers(exitPathRenderers, 0f, 1f));
        }

        yield return StartCoroutine(PlayDialogueAndWait(completeDialogueId));

        currentStage = 4;
        isBusy = false;
    }

    private void FocusCameraOnFakePlayer(float speed)
    {
        if (mainCamera == null || fakePlayer == null) return;

        Vector3 targetPoint = fakePlayer.transform.position + Vector3.up * 0.5f;
        Vector3 dir = (targetPoint - mainCamera.transform.position).normalized;
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir);
            mainCamera.transform.rotation = Quaternion.Slerp(mainCamera.transform.rotation, targetRot, Time.deltaTime * speed);
        }
    }

    private IEnumerator ShakeCameraRoutine()
    {
        if (mainCamera == null) yield break;

        Vector3 originalLocalPos = mainCamera.transform.localPosition;
        float elapsed = 0f;

        while (elapsed < jumpscareShakeDuration)
        {
            elapsed += Time.deltaTime;
            float damper = 1f - Mathf.Clamp01(elapsed / jumpscareShakeDuration);
            Vector3 offset = Random.insideUnitSphere * (jumpscareShakeMagnitude * damper);
            mainCamera.transform.localPosition = originalLocalPos + offset;
            yield return null;
        }

        mainCamera.transform.localPosition = originalLocalPos;
    }

    private IEnumerator DropObject(GameObject obj, Vector3 targetPos)
    {
        NavMeshObstacle[] obstacles = obj.GetComponentsInChildren<NavMeshObstacle>(true);
        for (int i = 0; i < obstacles.Length; i++)
        {
            obstacles[i].enabled = false;
        }

        Vector3 startPos = targetPos + Vector3.up * dropHeight;
        obj.transform.position = startPos;

        float elapsed = 0f;
        while (elapsed < dropDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dropDuration);
            obj.transform.position = Vector3.Lerp(startPos, targetPos, t * t);
            yield return null;
        }

        obj.transform.position = targetPos;

        for (int i = 0; i < obstacles.Length; i++)
        {
            obstacles[i].enabled = true;
        }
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

    private void SetObjectColor(GameObject obj, Color color)
    {
        if (obj == null) return;
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material mat = renderers[i].material;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else if (mat.HasProperty("_Color")) mat.color = color;

            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * 2f);
        }
    }

    private void RestoreObjectColors(GameObject obj)
    {
        if (obj == null) return;
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (originalColors.TryGetValue(renderers[i], out SavedMaterialColor saved))
            {
                Material mat = renderers[i].material;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", saved.baseColor);
                else if (mat.HasProperty("_Color")) mat.color = saved.baseColor;

                if (saved.hasEmission && mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", saved.emissionColor);
                }
            }
        }
    }

    private void SetPlayerControl(bool enabledState)
    {
        if (scriptsToDisableDuringCutscene != null)
        {
            for (int i = 0; i < scriptsToDisableDuringCutscene.Length; i++)
            {
                if (scriptsToDisableDuringCutscene[i] != null)
                {
                    scriptsToDisableDuringCutscene[i].enabled = enabledState;
                }
            }
        }

        if (playerTransform != null)
        {
            NavMeshAgent agent = playerTransform.GetComponent<NavMeshAgent>();
            if (agent != null && agent.isOnNavMesh)
            {
                agent.isStopped = !enabledState;
                if (!enabledState) agent.ResetPath();
            }
        }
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

    private void SetActiveButtonCount(int count)
    {
        if (terminalButtons == null) return;
        for (int i = 0; i < terminalButtons.Length; i++)
        {
            if (terminalButtons[i] != null)
            {
                terminalButtons[i].gameObject.SetActive(terminalButtons[i].ButtonNumber <= count);
            }
        }
    }

    private void SetScreenText(string text)
    {
        if (terminalScreenText != null)
        {
            terminalScreenText.text = text;
        }
    }

    private void DisableRenderers(GameObject[] objects)
    {
        if (objects == null) return;
        for (int i = 0; i < objects.Length; i++)
        {
            if (objects[i] == null) continue;
            MeshRenderer rend = objects[i].GetComponent<MeshRenderer>();
            if (rend != null) rend.enabled = false;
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
        currentStage = 0;
        isBusy = false;
        jumpscareTriggered = false;

        if (startCheckpoint != null)
        {
            MeshRenderer rend = startCheckpoint.GetComponent<MeshRenderer>();
            if (rend != null) rend.enabled = false;

            Collider col = startCheckpoint.GetComponent<Collider>();
            if (col != null) col.enabled = false;
        }

        SetScreenText(idleMessage);
        SetActiveButtonCount(0);

        if (stage1Paths != null)
        {
            for (int i = 0; i < stage1Paths.Length; i++)
            {
                if (stage1Paths[i] != null)
                {
                    RestoreObjectColors(stage1Paths[i]);
                    stage1Paths[i].SetActive(false);
                }
            }
        }

        if (stage2Paths != null)
        {
            for (int i = 0; i < stage2Paths.Length; i++)
            {
                if (stage2Paths[i] != null)
                {
                    RestoreObjectColors(stage2Paths[i]);
                    stage2Paths[i].SetActive(false);
                }
            }
        }

        if (stage2GatesGroup != null)
        {
            stage2GatesGroup.transform.position = stage2GatesTargetPos;
            stage2GatesGroup.SetActive(false);
        }

        if (fakePlayer != null)
        {
            fakePlayer.SetActive(true);
            fakePlayer.transform.position = fakePlayerStartPos;
            fakePlayer.transform.rotation = Quaternion.Euler(0f, fakePlayerInitialYRot, 0f);
            RestoreObjectColors(fakePlayer);
        }

        if (stage3PathRenderers != null)
        {
            for (int i = 0; i < stage3PathRenderers.Length; i++)
            {
                if (stage3PathRenderers[i] != null) stage3PathRenderers[i].gameObject.SetActive(false);
            }
        }

        if (exitPathRenderers != null)
        {
            for (int i = 0; i < exitPathRenderers.Length; i++)
            {
                if (exitPathRenderers[i] != null) exitPathRenderers[i].gameObject.SetActive(false);
            }
        }

        DisableRenderers(stage3BlockersToDisable);
        DisableRenderers(exitBlockersToDisable);
        SetObjectsActive(stage3BlockersToDisable, true);
        SetObjectsActive(exitBlockersToDisable, true);
    }
}