using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.AI;
using TMPro;

public class Quest7Manager : MonoBehaviour
{
    private enum Quest7State
    {
        WaitingToStart,
        Running,
        Dying,
        Completed
    }

    [Serializable]
    public struct LevelConfig
    {
        public string levelName;
        public int safeCheckpointCount;
        public int roundsToComplete;
        public float roundDuration;
    }

    [Header("Player References")]
    [SerializeField] private PlayerNavController playerNavController;
    [SerializeField] private NavMeshAgent playerAgent;
    [SerializeField] private Transform mainCamera;
    [SerializeField] private bool enableFreeRoamDuringQuest = true;

    [Header("Companion Dialogues")]
    [SerializeField] private string level1CompleteDialogueId = "Quest7_Level1Complete";
    [SerializeField] private string level2CompleteDialogueId = "Quest7_Level2Complete";
    [SerializeField] private string completeDialogueId = "Quest7_Complete";

    [Header("Checkpoints & Blockers")]
    [SerializeField] private Transform startCheckpoint;
    [SerializeField] private Transform finalCheckpoint;
    [SerializeField] private Transform restartPoint;
    [SerializeField] private Transform gameCheckpointsParent;
    [SerializeField] private GameObject entryBlocker;
    [SerializeField] private GameObject exitBlocker;
    [SerializeField] private GameObject[] exitPathVisuals;
    [SerializeField] private float startTriggerRadius = 1.6f;
    [SerializeField] private float safeCheckpointRadius = 1.6f;

    [Header("Fake Player & Shooting")]
    [SerializeField] private Transform fakePlayer;
    [SerializeField] private float fakePlayerEyeHeight = 1.4f;
    [SerializeField] private float fakePlayerTurnSpeed = 14f;
    [Tooltip("How long the player stays visible at 0.0 while FakePlayer locks on and fires.")]
    [SerializeField] private float exposureDuration = 0.65f;
    [Tooltip("Generous angle tolerance toward FakePlayer since there is no crosshair.")]
    [SerializeField] private float maxLookAngle = 45f;
    [Tooltip("Maximum camera rotation allowed while visible during the exposure window.")]
    [SerializeField] private float maxHeadMoveAngle = 28f;
    [SerializeField] private float tracerDuration = 0.25f;

    [Header("Levels & Timing")]
    [SerializeField] private LevelConfig[] levels = new LevelConfig[]
    {
        new LevelConfig { levelName = "LEVEL 1", safeCheckpointCount = 5, roundsToComplete = 10, roundDuration = 5f },
        new LevelConfig { levelName = "LEVEL 2", safeCheckpointCount = 3, roundsToComplete = 10, roundDuration = 5f },
        new LevelConfig { levelName = "LEVEL 3", safeCheckpointCount = 1, roundsToComplete = 10, roundDuration = 5f }
    };
    [SerializeField] private float restDurationBetweenLevels = 7f;
    [SerializeField] private float postHitDelay = 0.35f;

    [Header("Visuals & Wall Text")]
    [SerializeField] private TMP_Text timeText;
    [SerializeField] private TMP_Text optionalStatusText;
    [SerializeField] private Color safeCheckpointColor = new Color(0.15f, 0.95f, 0.35f);
    [SerializeField] private Color normalTextColor = new Color(0.15f, 0.95f, 0.25f);
    [SerializeField] private Color urgentTextColor = new Color(1f, 0.25f, 0.2f);
    [SerializeField] private Color restTextColor = new Color(0.25f, 0.85f, 1f);
    [SerializeField] private string idleText = "0";
    [SerializeField] private string winText = "CLEAR";

    [Header("Death Animation")]
    [SerializeField] private float deathCameraDropDistance = 1.25f;
    [SerializeField] private float deathCameraRollAngle = 15f;
    [SerializeField] private float deathAnimDuration = 1.2f;
    [SerializeField] private float respawnPauseDuration = 0.35f;

    [Header("Editor-Only Visuals")]
    [SerializeField] private bool hideStartAndFinalCPRenderers = true;
    [SerializeField] private GameObject[] extraHideRenderersOnStart;

    private class SafePointData
    {
        public Transform transform;
        public MeshRenderer renderer;
        public Material material;
    }

    private Quest7State state = Quest7State.WaitingToStart;
    private readonly List<SafePointData> allGameCheckpoints = new List<SafePointData>();
    private readonly List<SafePointData> activeSafeCheckpoints = new List<SafePointData>();

    private MeshRenderer[] playerCapsuleRenderers;
    private Vector3 savedCameraLocalPos;
    private Quaternion fakePlayerDefaultRot;
    private Coroutine questLoopRoutine;
    private bool isPlayerInvisible = false;
    private float startCooldownTimer = 0f;

    void Start()
    {
        if (playerAgent == null && playerNavController != null)
        {
            playerAgent = playerNavController.GetComponent<NavMeshAgent>();
        }

        if (mainCamera == null && Camera.main != null)
        {
            mainCamera = Camera.main.transform;
        }

        if (mainCamera != null)
        {
            savedCameraLocalPos = mainCamera.localPosition;
        }

        if (fakePlayer != null)
        {
            fakePlayerDefaultRot = fakePlayer.rotation;
        }

        CachePlayerCapsuleRenderers();
        CacheGameCheckpoints();
        HideEditorOnlyVisuals();
        ResetQuestObjectsToIdle();
    }

    private void CachePlayerCapsuleRenderers()
    {
        if (playerNavController == null) return;

        MeshRenderer[] all = playerNavController.GetComponentsInChildren<MeshRenderer>(true);
        List<MeshRenderer> filtered = new List<MeshRenderer>();

        foreach (MeshRenderer mr in all)
        {
            if (mainCamera != null && mr.transform.IsChildOf(mainCamera)) continue;
            filtered.Add(mr);
        }

        playerCapsuleRenderers = filtered.ToArray();
    }

    private void CacheGameCheckpoints()
    {
        allGameCheckpoints.Clear();

        if (gameCheckpointsParent == null)
        {
            Transform cpRoot = transform.Find("CheckPoints");
            if (cpRoot != null) gameCheckpointsParent = cpRoot.Find("GameCheckPoints");
        }

        if (gameCheckpointsParent == null) return;

        for (int i = 0; i < gameCheckpointsParent.childCount; i++)
        {
            Transform child = gameCheckpointsParent.GetChild(i);
            MeshRenderer mr = child.GetComponentInChildren<MeshRenderer>(true);

            SafePointData data = new SafePointData
            {
                transform = child,
                renderer = mr,
                material = mr != null ? mr.material : null
            };

            if (data.renderer != null)
            {
                data.renderer.enabled = false;
            }

            allGameCheckpoints.Add(data);
        }
    }

    private void HideEditorOnlyVisuals()
    {
        DisableMeshRenderers(transform.Find("Blockers"));
        if (entryBlocker != null) DisableMeshRenderers(entryBlocker.transform);
        if (exitBlocker != null) DisableMeshRenderers(exitBlocker.transform);
        DisableMeshRenderers(restartPoint);

        if (hideStartAndFinalCPRenderers)
        {
            DisableMeshRenderers(startCheckpoint);
            DisableMeshRenderers(finalCheckpoint);
        }

        if (extraHideRenderersOnStart != null)
        {
            foreach (GameObject obj in extraHideRenderersOnStart)
            {
                if (obj != null) DisableMeshRenderers(obj.transform);
            }
        }
    }

    private void DisableMeshRenderers(Transform root)
    {
        if (root == null) return;

        MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        foreach (MeshRenderer mr in renderers)
        {
            mr.enabled = false;
        }
    }

    private void ResetQuestObjectsToIdle()
    {
        HideAllSafeCheckpoints();
        SetPlayerInvisible(false);

        if (entryBlocker != null) entryBlocker.SetActive(false);
        if (exitBlocker != null) exitBlocker.SetActive(true);

        if (exitPathVisuals != null)
        {
            foreach (GameObject visual in exitPathVisuals)
            {
                if (visual != null) visual.SetActive(false);
            }
        }

        SetWallText(idleText, normalTextColor);
        SetStatusText(string.Empty);

        if (fakePlayer != null)
        {
            fakePlayer.rotation = fakePlayerDefaultRot;
        }
    }

    void Update()
    {
        if (startCooldownTimer > 0f)
        {
            startCooldownTimer -= Time.deltaTime;
        }

        if (state == Quest7State.WaitingToStart && startCooldownTimer <= 0f)
        {
            if (CompanionDialogueManager.Instance == null || !CompanionDialogueManager.Instance.IsDialogueActive)
            {
                CheckStartTrigger();
            }
        }
        else if (state == Quest7State.Running && isPlayerInvisible && fakePlayer != null)
        {
            // While player is invisible, FakePlayer stays looking forward
            fakePlayer.rotation = Quaternion.Slerp(fakePlayer.rotation, fakePlayerDefaultRot, Time.deltaTime * 4f);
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

    private void CheckStartTrigger()
    {
        if (startCheckpoint == null || playerNavController == null) return;

        if (GetXZDistance(playerNavController.transform.position, startCheckpoint.position) <= startTriggerRadius)
        {
            BeginQuest();
        }
    }

    private void BeginQuest()
    {
        state = Quest7State.Running;

        SyncedMusicPlayer.Instance?.SetMusicMode(MusicMode.Action);

        if (entryBlocker != null) entryBlocker.SetActive(true);
        if (exitBlocker != null) exitBlocker.SetActive(true);

        if (enableFreeRoamDuringQuest && playerNavController != null)
        {
            playerNavController.SetFreeRoam(true);
        }

        if (questLoopRoutine != null) StopCoroutine(questLoopRoutine);
        questLoopRoutine = StartCoroutine(QuestLoopRoutine());
    }

    private IEnumerator QuestLoopRoutine()
    {
        for (int levelIndex = 0; levelIndex < levels.Length; levelIndex++)
        {
            LevelConfig level = levels[levelIndex];

            for (int round = 1; round <= level.roundsToComplete; round++)
            {
                SetStatusText($"{level.levelName}  ({round}/{level.roundsToComplete})");

                // 1. Player becomes invisible and random safe checkpoints appear
                SetPlayerInvisible(true);
                SelectRandomSafeCheckpoints(level.safeCheckpointCount);

                // 2. Countdown from roundDuration (e.g. 5.0) down to 0.0
                float remaining = level.roundDuration;
                while (remaining > 0f)
                {
                    Color textColor = remaining <= 1.5f ? urgentTextColor : normalTextColor;
                    SetWallText(FormatSeconds(remaining), textColor);

                    remaining -= Time.deltaTime;
                    yield return null;
                }

                SetWallText("0.0", urgentTextColor);

                // 3. Player becomes visible; must be on a safe CP, facing FakePlayer, and keeping head steady
                SetPlayerInvisible(false);

                bool roundFailed = false;
                string failReason = string.Empty;

                Vector3 revealLookDir = mainCamera != null ? mainCamera.forward : playerNavController.transform.forward;
                Vector3 prevLookDir = revealLookDir;
                float accumulatedHeadTurn = 0f;

                float exposeElapsed = 0f;
                while (exposeElapsed < exposureDuration)
                {
                    exposeElapsed += Time.deltaTime;

                    RotateFakePlayerTowardPlayer();

                    if (!IsPlayerInActiveSafeCheckpoint())
                    {
                        roundFailed = true;
                        failReason = "Not inside a safe checkpoint.";
                    }
                    else if (!IsPlayerLookingAtFakePlayer())
                    {
                        roundFailed = true;
                        failReason = "Not looking toward FakePlayer.";
                    }
                    else if (mainCamera != null)
                    {
                        Vector3 currentLookDir = mainCamera.forward;
                        accumulatedHeadTurn += Vector3.Angle(prevLookDir, currentLookDir);
                        prevLookDir = currentLookDir;

                        float totalDrift = Vector3.Angle(revealLookDir, currentLookDir);
                        if (accumulatedHeadTurn > maxHeadMoveAngle || totalDrift > maxHeadMoveAngle)
                        {
                            roundFailed = true;
                            failReason = "Moved head too much while visible.";
                        }
                    }

                    yield return null;
                }

                // 4. FakePlayer fires raycast shot
                FireFakePlayerShot(roundFailed);

                if (roundFailed)
                {
                    Debug.Log($"[Quest7] Player died: {failReason}");
                    HideAllSafeCheckpoints();
                    questLoopRoutine = null;
                    StartCoroutine(DeathAndResetRoutine());
                    yield break;
                }

                // 5. Valid hit: player goes invisible again and old safe CPs disappear
                SetPlayerInvisible(true);
                HideAllSafeCheckpoints();

                yield return new WaitForSeconds(postHitDelay);

                if (round < level.roundsToComplete)
                {
                    SFXManager.Instance?.PlayRangeStep();
                }
            }

            // Between-level dialogue followed by the 7-second rest period
            if (levelIndex < levels.Length - 1)
            {
                SetPlayerInvisible(true);
                HideAllSafeCheckpoints();
                SetStatusText($"REST - NEXT: {levels[levelIndex + 1].levelName}");
                SetWallText(FormatSeconds(restDurationBetweenLevels), restTextColor);
                SFXManager.Instance?.PlayQuizCorrect();

                string stageDialogueId = levelIndex == 0
                    ? level1CompleteDialogueId
                    : (levelIndex == 1 ? level2CompleteDialogueId : string.Empty);

                yield return StartCoroutine(PlayDialogueAndWait(stageDialogueId));

                if (restDurationBetweenLevels > 0f)
                {
                    float restRemaining = restDurationBetweenLevels;
                    while (restRemaining > 0f)
                    {
                        SetWallText(FormatSeconds(restRemaining), restTextColor);
                        restRemaining -= Time.deltaTime;
                        yield return null;
                    }
                }
            }
        }

        CompleteQuest();
        yield return StartCoroutine(PlayDialogueAndWait(completeDialogueId));
    }

    private void CompleteQuest()
    {
        state = Quest7State.Completed;
        questLoopRoutine = null;

        SFXManager.Instance?.PlayQuizCorrect();
        SyncedMusicPlayer.Instance?.SetMusicMode(MusicMode.Tension);

        HideAllSafeCheckpoints();
        SetPlayerInvisible(false);

        if (exitBlocker != null) exitBlocker.SetActive(false);

        if (exitPathVisuals != null)
        {
            foreach (GameObject visual in exitPathVisuals)
            {
                if (visual != null) visual.SetActive(true);
            }
        }

        SetWallText(winText, normalTextColor);
        SetStatusText("COMPLETED");
    }

    private IEnumerator DeathAndResetRoutine()
    {
        state = Quest7State.Dying;

        SyncedMusicPlayer.Instance?.SetMusicMode(MusicMode.Lab);

        if (playerNavController != null) playerNavController.enabled = false;
        if (playerAgent != null) playerAgent.enabled = false;

        // Hide player's capsule during death animation
        SetPlayerInvisible(true);

        if (mainCamera != null)
        {
            Vector3 startPos = mainCamera.localPosition;
            Vector3 endPos = savedCameraLocalPos - Vector3.up * deathCameraDropDistance;

            Quaternion startRot = mainCamera.localRotation;
            Vector3 startEuler = startRot.eulerAngles;
            Quaternion endRot = Quaternion.Euler(startEuler.x, startEuler.y, deathCameraRollAngle);

            float elapsed = 0f;
            while (elapsed < deathAnimDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / deathAnimDuration);
                float smooth = t * t * (3f - 2f * t);

                mainCamera.localPosition = Vector3.Lerp(startPos, endPos, smooth);
                mainCamera.localRotation = Quaternion.Slerp(startRot, endRot, smooth);
                yield return null;
            }
        }

        yield return new WaitForSeconds(respawnPauseDuration);

        // Restore camera transform
        if (mainCamera != null)
        {
            mainCamera.localPosition = savedCameraLocalPos;
            mainCamera.localRotation = Quaternion.identity;
        }

        // Teleport player to RestartPoint
        if (playerNavController != null && restartPoint != null)
        {
            playerNavController.transform.position = restartPoint.position;
            playerNavController.transform.rotation = restartPoint.rotation;
        }

        if (playerAgent != null)
        {
            playerAgent.enabled = true;
            if (restartPoint != null)
            {
                playerAgent.Warp(restartPoint.position);
            }
        }

        ResetQuestObjectsToIdle();

        if (playerNavController != null) playerNavController.enabled = true;

        startCooldownTimer = 0.5f;
        state = Quest7State.WaitingToStart;
    }

    private void SelectRandomSafeCheckpoints(int count)
    {
        HideAllSafeCheckpoints();
        if (allGameCheckpoints.Count == 0) return;

        List<int> indices = new List<int>(allGameCheckpoints.Count);
        for (int i = 0; i < allGameCheckpoints.Count; i++)
        {
            indices.Add(i);
        }

        // Fisher-Yates shuffle for uniform random selection
        for (int i = indices.Count - 1; i > 0; i--)
        {
            int swapIndex = UnityEngine.Random.Range(0, i + 1);
            int temp = indices[i];
            indices[i] = indices[swapIndex];
            indices[swapIndex] = temp;
        }

        int pickCount = Mathf.Clamp(count, 1, allGameCheckpoints.Count);
        for (int i = 0; i < pickCount; i++)
        {
            SafePointData point = allGameCheckpoints[indices[i]];
            if (point.material != null)
            {
                if (point.material.HasProperty("_BaseColor")) point.material.SetColor("_BaseColor", safeCheckpointColor);
                if (point.material.HasProperty("_Color")) point.material.SetColor("_Color", safeCheckpointColor);
            }

            if (point.renderer != null)
            {
                point.renderer.enabled = true;
            }

            activeSafeCheckpoints.Add(point);
        }
    }

    private void HideAllSafeCheckpoints()
    {
        activeSafeCheckpoints.Clear();

        foreach (SafePointData point in allGameCheckpoints)
        {
            if (point.renderer != null)
            {
                point.renderer.enabled = false;
            }
        }
    }

    private bool IsPlayerInActiveSafeCheckpoint()
    {
        if (playerNavController == null) return false;
        Vector3 playerPos = playerNavController.transform.position;

        foreach (SafePointData point in activeSafeCheckpoints)
        {
            if (point.transform == null) continue;
            if (GetXZDistance(playerPos, point.transform.position) <= safeCheckpointRadius)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsPlayerLookingAtFakePlayer()
    {
        if (fakePlayer == null || mainCamera == null) return true;

        Vector3 targetPos = fakePlayer.position + Vector3.up * fakePlayerEyeHeight;
        Vector3 toFakePlayer = (targetPos - mainCamera.position).normalized;
        float angle = Vector3.Angle(mainCamera.forward, toFakePlayer);

        return angle <= maxLookAngle;
    }

    private void RotateFakePlayerTowardPlayer()
    {
        if (fakePlayer == null || playerNavController == null) return;

        Vector3 dir = playerNavController.transform.position - fakePlayer.position;
        dir.y = 0f;

        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir);
            fakePlayer.rotation = Quaternion.Slerp(fakePlayer.rotation, targetRot, Time.deltaTime * fakePlayerTurnSpeed);
        }
    }

    private void FireFakePlayerShot(bool isLethal)
    {
        if (fakePlayer == null || playerNavController == null) return;

        SFXManager.Instance?.PlayLaserPistol();

        Vector3 origin = fakePlayer.position + Vector3.up * fakePlayerEyeHeight;
        Vector3 targetPos = mainCamera != null
            ? mainCamera.position - Vector3.up * 0.2f
            : playerNavController.transform.position + Vector3.up * 1.2f;

        Vector3 dir = (targetPos - origin).normalized;
        float maxDist = Vector3.Distance(origin, targetPos) + 2f;

        Vector3 rayStart = origin + dir * 0.6f;
        Vector3 hitPoint = targetPos;

        if (Physics.Raycast(rayStart, dir, out RaycastHit hit, maxDist, ~0, QueryTriggerInteraction.Ignore))
        {
            hitPoint = hit.point;
        }

        Color beamColor = isLethal ? new Color(1f, 0.15f, 0.15f) : new Color(1f, 0.92f, 0.25f);
        StartCoroutine(ShowTracerRoutine(rayStart, hitPoint, beamColor));
    }

    private IEnumerator ShowTracerRoutine(Vector3 start, Vector3 end, Color color)
    {
        GameObject tracerObj = new GameObject("FakePlayerTracer");
        LineRenderer lr = tracerObj.AddComponent<LineRenderer>();

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        Material mat = new Material(shader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);

        lr.material = mat;
        lr.positionCount = 2;
        lr.startWidth = 0.08f;
        lr.endWidth = 0.04f;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);

        yield return new WaitForSeconds(tracerDuration);

        Destroy(mat);
        Destroy(tracerObj);
    }

    private void SetPlayerInvisible(bool invisible)
    {
        isPlayerInvisible = invisible;

        if (playerCapsuleRenderers == null) return;
        foreach (MeshRenderer mr in playerCapsuleRenderers)
        {
            if (mr != null) mr.enabled = !invisible;
        }
    }

    private void SetWallText(string value, Color color)
    {
        if (timeText == null) return;
        timeText.text = value;
        timeText.color = color;
    }

    private void SetStatusText(string value)
    {
        if (optionalStatusText == null) return;
        optionalStatusText.text = value;
    }

    private string FormatSeconds(float seconds)
    {
        float clamped = Mathf.Max(0f, seconds);
        return clamped.ToString("0.0", CultureInfo.InvariantCulture);
    }

    private float GetXZDistance(Vector3 a, Vector3 b)
    {
        return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }
}