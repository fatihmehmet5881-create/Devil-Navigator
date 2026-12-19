using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class Chapter2RunnerController : MonoBehaviour
{
    private enum RunnerState
    {
        Inactive,
        CorridorJumping,
        CheckpointHold,
        Running,
        Respawning,
        Part1Completed
    }

    [Header("Player References")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Transform playerCameraTransform;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private PlayerNavController playerNavController;
    [SerializeField] private NavMeshAgent playerAgent;
    [SerializeField] private PlayerCargoController playerCargoController;
    [SerializeField] private PlayerInventoryWeapon playerInventoryWeapon;

    [Header("Track Generator")]
    [SerializeField] private Part1TrackGenerator trackGenerator;

    [Header("Corridor Start Jump")]
    [SerializeField] private float corridorJumpDuration = 1.05f;
    [SerializeField] private float corridorJumpArcHeight = 3.2f;
    [SerializeField] private float landingPauseBeforeRun = 0.65f;

    [Header("Difficulty Tier Speeds")]
    [SerializeField] private float easyRunSpeed = 11.5f;
    [SerializeField] private float mediumRunSpeed = 12.6f;
    [SerializeField] private float hardRunSpeed = 13.8f;

    [Header("Automatic Proximity Slow-Mo Zone (Distance Before Split)")]
    [Tooltip("Distance before the fork split where time automatically slows down regardless of look direction.")]
    [SerializeField] private float slowMoStartDistance = 18f;
    [Tooltip("Distance before the fork split where time automatically returns to normal if no branch was locked.")]
    [SerializeField] private float slowMoEndDistance = 2.5f;
    [Range(0.15f, 1f)] [SerializeField] private float easySelectionTimeScale = 0.28f;
    [Range(0.15f, 1f)] [SerializeField] private float mediumSelectionTimeScale = 0.45f;
    [Range(0.15f, 1f)] [SerializeField] private float hardSelectionTimeScale = 0.65f;
    [SerializeField] private float timeScaleTransitionSpeed = 14f;

    [Header("Jump Physics & Difficulty Timing")]
    [SerializeField] private float jumpVelocity = 10.8f;
    [SerializeField] private float gravity = 25f;
    [SerializeField] private float easyCoyoteTime = 0.16f;
    [SerializeField] private float mediumCoyoteTime = 0.12f;
    [SerializeField] private float hardCoyoteTime = 0.06f;
    [SerializeField] private float jumpBufferTime = 0.15f;
    [SerializeField] private float fallKillDepth = 7.0f;

    [Header("Path Selection & Fake-Out Traps")]
    [SerializeField] private float selectionFillDuration = 0.7f;
    [SerializeField] private float selectionDrainRate = 2.6f;
    [SerializeField] private float raycastMaxDistance = 115f;
    [Range(0.2f, 0.85f)] [SerializeField] private float fakeOutTriggerProgress = 0.40f;
    [SerializeField] private float firstTrapDropDistance = 26f;
    [SerializeField] private float lastTrapDropDistance = 11.5f;

    [Header("Camera Look & Feel")]
    [SerializeField] private float mouseSensitivity = 0.25f;
    [SerializeField] private float runningFovBoost = 6f;
    [SerializeField] private float slowMoFovPull = 5.5f;
    [SerializeField] private float headBobAmplitude = 0.055f;
    [SerializeField] private float headBobFrequency = 11.5f;

    private RunnerState state = RunnerState.Inactive;
    private float footToPivotOffset = 1f;
    private Vector3 baseCameraLocalPos;
    private float baseCameraFov = 60f;
    private float cameraYaw = 0f;
    private float cameraPitch = 0f;
    private float headBobTimer = 0f;

    // Segment cursor
    private int currentSegmentIndex = 0;
    private float distanceAlongSegment = 0f;
    private Vector3 lastPathForward = Vector3.forward;

    // Physics / Jump state
    private float currentFootY;
    private float verticalVelocity;
    private bool isGrounded = true;
    private float coyoteTimer = 0f;
    private float jumpBufferTimer = 0f;

    // Checkpoint state
    private int currentCheckpointSegmentIndex = 0;
    private float currentCheckpointSpawnDist = 0f;

    // Slow-motion state
    private float currentTimeScale = 1f;
    private bool isSlowMoRequested = false;
    private float activeSlowMoTargetScale = 0.28f;

    // Runner HUD elements
    private GameObject hudRoot;
    private TMP_Text crosshairText;
    private GameObject selectionBarRoot;
    private Image selectionBarFill;
    private TMP_Text jumpHintText;
    private TMP_Text statusBannerText;
    private TMP_Text tierIndicatorText;
    private CanvasGroup damageFlashGroup;
    private CanvasGroup slowMoTintGroup;
    private Coroutine statusBannerRoutine;
    private Coroutine cameraShakeRoutine;

    [System.Obsolete]
    void Start()
    {
        ResolveReferences();

        if (playerCameraTransform != null)
        {
            baseCameraLocalPos = playerCameraTransform.localPosition;
        }

        if (playerCamera != null)
        {
            baseCameraFov = playerCamera.fieldOfView;
        }

        BuildRunnerHUD();
        SetRunnerHudVisible(false);
    }

    void OnDisable()
    {
        RestoreNormalTimeScale();
    }

    void OnDestroy()
    {
        RestoreNormalTimeScale();
        if (hudRoot != null) Destroy(hudRoot);
    }

    [System.Obsolete]
    private void ResolveReferences()
    {
        if (playerNavController == null) playerNavController = FindFirstObjectByType<PlayerNavController>();
        if (playerTransform == null && playerNavController != null) playerTransform = playerNavController.transform;
        if (playerAgent == null && playerTransform != null) playerAgent = playerTransform.GetComponent<NavMeshAgent>();
        if (playerCargoController == null && playerTransform != null) playerCargoController = playerTransform.GetComponent<PlayerCargoController>();
        if (playerInventoryWeapon == null && playerTransform != null) playerInventoryWeapon = playerTransform.GetComponent<PlayerInventoryWeapon>();

        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCameraTransform == null && playerCamera != null) playerCameraTransform = playerCamera.transform;

        if (trackGenerator == null) trackGenerator = FindFirstObjectByType<Part1TrackGenerator>();
    }

    [System.Obsolete]
    public void StartRunFromCorridorJump(Transform landingPlatform)
    {
        if (state != RunnerState.Inactive) return;

        ResolveReferences();
        if (playerTransform == null || trackGenerator == null || landingPlatform == null) return;

        CacheFootToPivotOffset();
        SyncCameraAnglesFromCurrentTransform();

        if (playerNavController != null) playerNavController.enabled = false;
        if (playerCargoController != null) playerCargoController.SetInputLocked(true);
        if (playerAgent != null)
        {
            if (playerAgent.isOnNavMesh) playerAgent.ResetPath();
            playerAgent.enabled = false;
        }

        if (playerInventoryWeapon != null && playerInventoryWeapon.IsWeaponEquipped)
        {
            playerInventoryWeapon.SetWeaponEquipped(false);
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        Vector3 landingSurfacePos = trackGenerator.InitializeTrackFromLandingPlatform(landingPlatform);
        currentSegmentIndex = 0;
        distanceAlongSegment = 0f;
        lastPathForward = Vector3.forward;

        currentCheckpointSegmentIndex = 0;
        currentCheckpointSpawnDist = 0f;

        SetRunnerHudVisible(true);
        UpdateTierHUD(Part1Difficulty.Easy);
        StartCoroutine(CorridorJumpRoutine(landingSurfacePos));
    }

    private void CacheFootToPivotOffset()
    {
        Collider col = playerTransform.GetComponent<Collider>();
        if (col != null)
        {
            footToPivotOffset = Mathf.Max(0f, playerTransform.position.y - col.bounds.min.y);
            return;
        }

        if (playerAgent != null)
        {
            footToPivotOffset = Mathf.Max(0f, playerAgent.baseOffset);
            return;
        }

        footToPivotOffset = 1f;
    }

    private void SyncCameraAnglesFromCurrentTransform()
    {
        cameraYaw = playerTransform.eulerAngles.y;

        if (playerCameraTransform != null)
        {
            float rawPitch = playerCameraTransform.localEulerAngles.x;
            if (rawPitch > 180f) rawPitch -= 360f;
            cameraPitch = Mathf.Clamp(rawPitch, -75f, 75f);
        }
    }

    private IEnumerator CorridorJumpRoutine(Vector3 landingFootPos)
    {
        state = RunnerState.CorridorJumping;

        Vector3 startPivotPos = playerTransform.position;
        Vector3 targetPivotPos = landingFootPos + Vector3.up * footToPivotOffset;

        SFXManager.Instance?.PlayRangeStep();

        float elapsed = 0f;
        float duration = Mathf.Max(0.2f, corridorJumpDuration);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            Vector3 pos = Vector3.Lerp(startPivotPos, targetPivotPos, t);
            pos.y += Mathf.Sin(t * Mathf.PI) * corridorJumpArcHeight;
            playerTransform.position = pos;

            yield return null;
        }

        playerTransform.position = targetPivotPos;
        currentFootY = landingFootPos.y;
        verticalVelocity = 0f;
        isGrounded = true;

        SFXManager.Instance?.PlayCubeDrop();
        TriggerCameraShake(0.22f, 0.14f);

        GameSaveManager.SaveProgress(SceneManager.GetActiveScene().name, 0, playerInventoryWeapon);
        ShowStatusBanner("PART 1 — EASY", new Color(0.18f, 0.92f, 1f), 1.8f);

        state = RunnerState.CheckpointHold;
        yield return new WaitForSeconds(landingPauseBeforeRun);

        state = RunnerState.Running;
    }

    void Update()
    {
        if (state == RunnerState.Inactive) return;
        if (PauseMenuController.IsPaused) return;

        HandleMouseLook();

        if (state == RunnerState.Running)
        {
            isSlowMoRequested = false;

            HandleJumpInputBuffer();
            UpdateTrackMovement();
            UpdateForkSelectionAndTraps();
            UpdateJumpHintUI();
        }
        else
        {
            isSlowMoRequested = false;
            HideSelectionUI();
            if (jumpHintText != null) jumpHintText.gameObject.SetActive(false);
        }

        UpdateTimeScaleSmoothly();
        UpdateCameraFeel();
    }

    private void HandleMouseLook()
    {
        if (playerCameraTransform == null || Mouse.current == null) return;
        if (Cursor.lockState != CursorLockMode.Locked) return;

        float sens = mouseSensitivity * GameSettingsManager.SensitivityMultiplier;
        Vector2 delta = Mouse.current.delta.ReadValue();

        cameraYaw += delta.x * sens;
        cameraPitch -= delta.y * sens;
        cameraPitch = Mathf.Clamp(cameraPitch, -75f, 75f);

        playerTransform.rotation = Quaternion.Euler(0f, cameraYaw, 0f);
        playerCameraTransform.localRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
    }

    private void HandleJumpInputBuffer()
    {
        if (jumpBufferTimer > 0f)
        {
            jumpBufferTimer -= Time.unscaledDeltaTime;
        }

        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            jumpBufferTimer = jumpBufferTime;
        }
    }

    private void UpdateTrackMovement()
    {
        GeneratedTrackSegment seg = trackGenerator.GetSegmentByIndex(currentSegmentIndex);
        if (seg == null) return;

        float dt = Time.deltaTime;
        float speed = GetRunSpeedForDifficulty(seg.difficulty);
        float activeCoyote = GetCoyoteTimeForDifficulty(seg.difficulty);

        distanceAlongSegment += speed * dt;

        while (seg != null && distanceAlongSegment >= seg.totalLength)
        {
            if (seg.isFork && !seg.passedMerge)
            {
                seg.passedMerge = true;
                if (seg.lockedBranch != null) seg.lockedBranch.FadeBackToBlue(0.65f);
            }

            distanceAlongSegment -= seg.totalLength;
            currentSegmentIndex++;
            seg = trackGenerator.GetSegmentByIndex(currentSegmentIndex);

            if (seg == null)
            {
                state = RunnerState.Part1Completed;
                ShowStatusBanner("PART 1 COMPLETE", new Color(0.2f, 1f, 0.58f), 3.5f);
                return;
            }

            UpdateTierHUD(seg.difficulty);
        }

        seg.EvaluatePath(distanceAlongSegment, out Vector3 pathPos, out Vector3 pathForward, out bool hasGround, out float groundY);

        float pathYawDelta = Vector3.SignedAngle(lastPathForward, pathForward, Vector3.up);
        if (Mathf.Abs(pathYawDelta) > 0.001f && Mathf.Abs(pathYawDelta) < 45f)
        {
            cameraYaw += pathYawDelta;
            playerTransform.rotation = Quaternion.Euler(0f, cameraYaw, 0f);
        }
        lastPathForward = pathForward;

        if (isGrounded)
        {
            if (hasGround)
            {
                currentFootY = groundY;
                coyoteTimer = activeCoyote;
            }
            else
            {
                isGrounded = false;
            }
        }
        else
        {
            if (coyoteTimer > 0f) coyoteTimer -= dt;
        }

        if (jumpBufferTimer > 0f && (isGrounded || coyoteTimer > 0f))
        {
            isGrounded = false;
            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
            verticalVelocity = jumpVelocity;
            SFXManager.Instance?.PlayRangeStep();
        }

        if (!isGrounded)
        {
            float prevFootY = currentFootY;
            verticalVelocity -= gravity * dt;
            currentFootY += verticalVelocity * dt;

            if (verticalVelocity <= 0f && hasGround && prevFootY >= groundY - 0.65f && currentFootY <= groundY)
            {
                currentFootY = groundY;
                verticalVelocity = 0f;
                isGrounded = true;
                TriggerCameraShake(0.14f, 0.08f);
            }
        }

        playerTransform.position = new Vector3(pathPos.x, currentFootY + footToPivotOffset, pathPos.z);

        if (currentFootY < seg.minGroundY - fallKillDepth)
        {
            StartCoroutine(DeathAndRespawnRoutine("SIGNAL LOST — RESETTING"));
            return;
        }

        if (seg.isFork)
        {
            HandleForkTraversal(seg, distanceAlongSegment);
        }

        if (seg.type == Part1SegmentType.Checkpoint && !seg.checkpointReached && distanceAlongSegment >= seg.checkpointSpawnDist)
        {
            HandleCheckpointReached(seg);
        }
    }

    private void HandleForkTraversal(GeneratedTrackSegment fork, float distInSeg)
    {
        if (distInSeg >= fork.approachEndDist && fork.lockedBranch == null)
        {
            RunnerPathBranch bestCandidate = fork.fallbackWrongBranch;
            float bestProgress = -1f;

            for (int i = 0; i < fork.branches.Count; i++)
            {
                RunnerPathBranch b = fork.branches[i];
                if (!b.IsCrushed && b.SelectionProgress > bestProgress && b.SelectionProgress > 0.05f)
                {
                    bestProgress = b.SelectionProgress;
                    bestCandidate = b;
                }
            }

            if (bestCandidate != null)
            {
                fork.lockedBranch = bestCandidate;
                bestCandidate.LockAsSelected();
            }
        }

        if (fork.lockedBranch != null && !fork.lockedBranch.IsSafe && distInSeg >= fork.approachEndDist)
        {
            if (!fork.lockedBranch.IsTrapDropStarted)
            {
                fork.lockedBranch.TriggerTrapDrop(true);
            }

            if (distInSeg >= fork.lockedBranch.TrapDistAlongSegment - 1.6f)
            {
                StartCoroutine(DeathAndRespawnRoutine("PATH OBSTRUCTED — TERMINATED"));
                return;
            }
        }

        if (!fork.passedMerge && distInSeg >= fork.mergeEndDist)
        {
            fork.passedMerge = true;
            if (fork.lockedBranch != null)
            {
                fork.lockedBranch.FadeBackToBlue(0.65f);
            }
        }
    }

    private void UpdateForkSelectionAndTraps()
    {
        GeneratedTrackSegment seg = trackGenerator.GetSegmentByIndex(currentSegmentIndex);
        if (seg == null)
        {
            HideSelectionUI();
            return;
        }

        GeneratedTrackSegment targetFork = null;
        float distToSplit = float.MaxValue;

        if (seg.isFork && distanceAlongSegment <= seg.laneStartDist)
        {
            targetFork = seg;
            distToSplit = seg.approachEndDist - distanceAlongSegment;
        }
        else
        {
            GeneratedTrackSegment nextSeg = trackGenerator.GetSegmentByIndex(currentSegmentIndex + 1);
            if (nextSeg != null && nextSeg.isFork)
            {
                float distIntoNextSplit = (seg.totalLength - distanceAlongSegment) + nextSeg.approachEndDist;
                if (distIntoNextSplit <= nextSeg.approachEndDist + 8f)
                {
                    targetFork = nextSeg;
                    distToSplit = distIntoNextSplit;
                }
            }
        }

        if (targetFork == null)
        {
            HideSelectionUI();
            return;
        }

        // Staggered trap cube drops across wrong lanes
        int totalWrong = targetFork.scheduledWrongOrder.Count;
        while (targetFork.nextScheduledDropIndex < totalWrong)
        {
            bool isLastWrong = (targetFork.nextScheduledDropIndex == totalWrong - 1);
            float triggerDist;

            if (totalWrong == 1 || isLastWrong)
            {
                triggerDist = lastTrapDropDistance;
            }
            else
            {
                float t = (float)targetFork.nextScheduledDropIndex / Mathf.Max(1, totalWrong - 1);
                triggerDist = Mathf.Lerp(firstTrapDropDistance, lastTrapDropDistance + 5.5f, t);
            }

            if (distToSplit <= triggerDist)
            {
                int branchIdx = targetFork.scheduledWrongOrder[targetFork.nextScheduledDropIndex];
                targetFork.nextScheduledDropIndex++;

                RunnerPathBranch wrongBranch = targetFork.branches[branchIdx];
                if (!wrongBranch.IsTrapDropStarted)
                {
                    wrongBranch.TriggerTrapDrop(true);
                    TriggerCameraShake(0.14f, 0.08f);
                }
            }
            else
            {
                break;
            }
        }

        if (targetFork.lockedBranch != null)
        {
            HideSelectionUI();
            return;
        }

        // Automatic proximity slow-mo zone: activates when approaching the split and ends before reaching the hub
        float startDist = Mathf.Max(slowMoStartDistance, slowMoEndDistance + 1f);
        if (distToSplit <= startDist && distToSplit > slowMoEndDistance)
        {
            isSlowMoRequested = true;
            activeSlowMoTargetScale = GetSlowMoScaleForDifficulty(targetFork.difficulty);
        }

        RunnerPathBranch hoveredBranch = RaycastBranchForFork(targetFork);

        if (hoveredBranch != null && !hoveredBranch.IsCrushed)
        {
            float fillStep = Time.unscaledDeltaTime / Mathf.Max(0.05f, selectionFillDuration);
            float newProgress = hoveredBranch.SelectionProgress + fillStep;
            hoveredBranch.SetSelectionProgress(newProgress);

            if (!hoveredBranch.IsSafe && !hoveredBranch.IsTrapDropStarted && hoveredBranch.SelectionProgress >= fakeOutTriggerProgress)
            {
                hoveredBranch.TriggerTrapDrop(true);
                TriggerCameraShake(0.22f, 0.14f);
                ShowStatusBanner("PATH BLOCKED — SWITCH LANE!", new Color(1f, 0.25f, 0.28f), 0.9f);
                HideSelectionUI();
            }
            else if (hoveredBranch.SelectionProgress >= 1f)
            {
                targetFork.lockedBranch = hoveredBranch;
                hoveredBranch.LockAsSelected();
                isSlowMoRequested = false; // Immediately restore normal speed once decision is locked
                SFXManager.Instance?.PlayCheckpointComplete();
                HideSelectionUI();
            }
            else
            {
                ShowSelectionUI(hoveredBranch.SelectionProgress);
            }
        }
        else
        {
            HideSelectionUI();
        }

        float drainStep = Time.unscaledDeltaTime * selectionDrainRate;
        for (int i = 0; i < targetFork.branches.Count; i++)
        {
            RunnerPathBranch branch = targetFork.branches[i];
            if (branch == hoveredBranch || branch.IsLocked || branch.IsCrushed) continue;

            if (branch.SelectionProgress > 0f)
            {
                branch.SetSelectionProgress(branch.SelectionProgress - drainStep);
            }
        }
    }

    private RunnerPathBranch RaycastBranchForFork(GeneratedTrackSegment fork)
    {
        if (playerCameraTransform == null) return null;

        Ray ray = new Ray(playerCameraTransform.position, playerCameraTransform.forward);
        RaycastHit[] hits = Physics.RaycastAll(ray, raycastMaxDistance, ~0, QueryTriggerInteraction.Collide);

        RunnerPathBranch closest = null;
        float closestDist = float.MaxValue;

        for (int i = 0; i < hits.Length; i++)
        {
            RunnerPathBranch branch = hits[i].collider.GetComponentInParent<RunnerPathBranch>();
            if (branch == null || branch.SegmentIndex != fork.index) continue;

            if (hits[i].distance < closestDist)
            {
                closestDist = hits[i].distance;
                closest = branch;
            }
        }

        return closest;
    }

    private void HandleCheckpointReached(GeneratedTrackSegment seg)
    {
        seg.checkpointReached = true;
        currentCheckpointSegmentIndex = seg.index;
        currentCheckpointSpawnDist = seg.checkpointSpawnDist;

        SFXManager.Instance?.PlayCheckpointComplete();
        GameSaveManager.SaveProgress(SceneManager.GetActiveScene().name, seg.checkpointNumber, playerInventoryWeapon);
        trackGenerator.CleanupBehindSegment(seg.index);

        if (seg.isFinalPart1Platform)
        {
            state = RunnerState.Part1Completed;
            ShowStatusBanner("PART 1 COMPLETE", new Color(0.2f, 1f, 0.58f), 3.5f);
        }
        else if (seg.nextTierLabel != seg.difficulty)
        {
            UpdateTierHUD(seg.nextTierLabel);
            string tierMsg = $"CHECKPOINT {seg.checkpointNumber} — {seg.nextTierLabel.ToString().ToUpperInvariant()} MODE";
            ShowStatusBanner(tierMsg, GetTierColor(seg.nextTierLabel), 2.2f);
        }
        else
        {
            UpdateTierHUD(seg.difficulty);
            ShowStatusBanner($"CHECKPOINT {seg.checkpointNumber} SAVED", new Color(0.18f, 1f, 0.55f), 1.8f);
        }
    }

    private IEnumerator DeathAndRespawnRoutine(string failMessage)
    {
        if (state == RunnerState.Respawning) yield break;
        state = RunnerState.Respawning;

        RestoreNormalTimeScale();
        HideSelectionUI();
        if (jumpHintText != null) jumpHintText.gameObject.SetActive(false);

        SFXManager.Instance?.PlayQuizWrong();
        TriggerCameraShake(0.32f, 0.22f);
        ShowStatusBanner(failMessage, new Color(1f, 0.22f, 0.25f), 1.15f);

        float elapsed = 0f;
        while (elapsed < 0.28f)
        {
            elapsed += Time.unscaledDeltaTime;
            if (damageFlashGroup != null)
            {
                damageFlashGroup.alpha = Mathf.Lerp(0f, 0.85f, elapsed / 0.28f);
            }
            yield return null;
        }

        trackGenerator.RebuildFromCheckpoint(currentCheckpointSegmentIndex);

        currentSegmentIndex = currentCheckpointSegmentIndex;
        distanceAlongSegment = currentCheckpointSpawnDist;

        GeneratedTrackSegment cpSeg = trackGenerator.GetSegmentByIndex(currentSegmentIndex);
        if (cpSeg != null)
        {
            cpSeg.EvaluatePath(distanceAlongSegment, out Vector3 spawnPos, out Vector3 spawnFwd, out _, out float spawnY);
            playerTransform.position = new Vector3(spawnPos.x, spawnY + footToPivotOffset, spawnPos.z);
            currentFootY = spawnY;
            lastPathForward = spawnFwd;

            Quaternion lookRot = Quaternion.LookRotation(spawnFwd, Vector3.up);
            cameraYaw = lookRot.eulerAngles.y;
            cameraPitch = 0f;
            playerTransform.rotation = lookRot;
            if (playerCameraTransform != null) playerCameraTransform.localRotation = Quaternion.identity;

            Part1Difficulty tierToShow = cpSeg.type == Part1SegmentType.Checkpoint ? cpSeg.nextTierLabel : cpSeg.difficulty;
            UpdateTierHUD(tierToShow);
        }

        verticalVelocity = 0f;
        isGrounded = true;
        coyoteTimer = easyCoyoteTime;
        jumpBufferTimer = 0f;

        elapsed = 0f;
        while (elapsed < 0.35f)
        {
            elapsed += Time.unscaledDeltaTime;
            if (damageFlashGroup != null)
            {
                damageFlashGroup.alpha = Mathf.Lerp(0.85f, 0f, elapsed / 0.35f);
            }
            yield return null;
        }

        if (damageFlashGroup != null) damageFlashGroup.alpha = 0f;

        state = RunnerState.CheckpointHold;
        yield return new WaitForSeconds(0.55f);

        state = RunnerState.Running;
    }

    private void UpdateTimeScaleSmoothly()
    {
        float targetScale = isSlowMoRequested ? activeSlowMoTargetScale : 1f;
        currentTimeScale = Mathf.MoveTowards(currentTimeScale, targetScale, Time.unscaledDeltaTime * timeScaleTransitionSpeed);

        Time.timeScale = currentTimeScale;
        Time.fixedDeltaTime = 0.02f * currentTimeScale;

        if (slowMoTintGroup != null)
        {
            float slowAmount = Mathf.InverseLerp(1f, 0.25f, currentTimeScale);
            slowMoTintGroup.alpha = Mathf.Lerp(slowMoTintGroup.alpha, slowAmount * 0.22f, Time.unscaledDeltaTime * 10f);
        }
    }

    private void RestoreNormalTimeScale()
    {
        currentTimeScale = 1f;
        isSlowMoRequested = false;

        if (slowMoTintGroup != null) slowMoTintGroup.alpha = 0f;

        if (!PauseMenuController.IsPaused)
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
        }
    }

    private void UpdateCameraFeel()
    {
        if (playerCamera != null)
        {
            float slowAmount = Mathf.InverseLerp(1f, 0.25f, currentTimeScale);
            float runBoost = state == RunnerState.Running ? runningFovBoost : 0f;
            float targetFov = baseCameraFov + runBoost - (slowAmount * slowMoFovPull);
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, Time.unscaledDeltaTime * 8f);
        }

        if (playerCameraTransform != null && cameraShakeRoutine == null)
        {
            if (state == RunnerState.Running && isGrounded)
            {
                headBobTimer += Time.deltaTime * headBobFrequency;
                float bobY = Mathf.Sin(headBobTimer) * headBobAmplitude;
                playerCameraTransform.localPosition = Vector3.Lerp(
                    playerCameraTransform.localPosition,
                    baseCameraLocalPos + Vector3.up * bobY,
                    Time.deltaTime * 14f
                );
            }
            else
            {
                playerCameraTransform.localPosition = Vector3.Lerp(
                    playerCameraTransform.localPosition,
                    baseCameraLocalPos,
                    Time.unscaledDeltaTime * 10f
                );
            }
        }
    }

    private void UpdateJumpHintUI()
    {
        if (jumpHintText == null) return;

        GeneratedTrackSegment seg = trackGenerator.GetSegmentByIndex(currentSegmentIndex);
        bool showHint = false;
        bool isDropJump = false;

        if (seg != null && (seg.type == Part1SegmentType.JumpGap || seg.type == Part1SegmentType.DropJump))
        {
            float distToEdge = seg.gapStartDist - distanceAlongSegment;
            if (distToEdge <= 11f && distToEdge >= -0.4f)
            {
                showHint = true;
                isDropJump = seg.type == Part1SegmentType.DropJump;
            }
        }

        jumpHintText.gameObject.SetActive(showHint);
        if (showHint)
        {
            jumpHintText.text = isDropJump ? "[SPACE] LEAP AT EDGE!" : "[SPACE] JUMP";
            float pulse = 0.94f + 0.12f * Mathf.Sin(Time.unscaledTime * 10f);
            jumpHintText.rectTransform.localScale = Vector3.one * pulse;
        }
    }

    private float GetRunSpeedForDifficulty(Part1Difficulty diff)
    {
        switch (diff)
        {
            case Part1Difficulty.Medium: return mediumRunSpeed;
            case Part1Difficulty.Hard: return hardRunSpeed;
            default: return easyRunSpeed;
        }
    }

    private float GetSlowMoScaleForDifficulty(Part1Difficulty diff)
    {
        switch (diff)
        {
            case Part1Difficulty.Medium: return mediumSelectionTimeScale;
            case Part1Difficulty.Hard: return hardSelectionTimeScale;
            default: return easySelectionTimeScale;
        }
    }

    private float GetCoyoteTimeForDifficulty(Part1Difficulty diff)
    {
        switch (diff)
        {
            case Part1Difficulty.Medium: return mediumCoyoteTime;
            case Part1Difficulty.Hard: return hardCoyoteTime;
            default: return easyCoyoteTime;
        }
    }

    private Color GetTierColor(Part1Difficulty diff)
    {
        switch (diff)
        {
            case Part1Difficulty.Medium: return new Color(0.68f, 0.48f, 1f);
            case Part1Difficulty.Hard: return new Color(1f, 0.36f, 0.18f);
            default: return new Color(0.18f, 0.92f, 1f);
        }
    }

    private void UpdateTierHUD(Part1Difficulty diff)
    {
        if (tierIndicatorText == null) return;
        tierIndicatorText.text = $"PART 1  |  {diff.ToString().ToUpperInvariant()}";
        tierIndicatorText.color = GetTierColor(diff);
    }

    private void TriggerCameraShake(float duration, float magnitude)
    {
        if (playerCameraTransform == null) return;
        if (cameraShakeRoutine != null) StopCoroutine(cameraShakeRoutine);
        cameraShakeRoutine = StartCoroutine(CameraShakeRoutine(duration, magnitude));
    }

    private IEnumerator CameraShakeRoutine(float duration, float magnitude)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float damper = 1f - Mathf.Clamp01(elapsed / duration);
            playerCameraTransform.localPosition = baseCameraLocalPos + Random.insideUnitSphere * (magnitude * damper);
            yield return null;
        }

        playerCameraTransform.localPosition = baseCameraLocalPos;
        cameraShakeRoutine = null;
    }

    private void ShowSelectionUI(float normalizedProgress)
    {
        if (selectionBarRoot != null) selectionBarRoot.SetActive(true);
        if (selectionBarFill != null)
        {
            selectionBarFill.fillAmount = Mathf.Clamp01(normalizedProgress);
            selectionBarFill.color = Color.Lerp(new Color(0.15f, 0.72f, 1f), new Color(0.15f, 1f, 0.45f), normalizedProgress);
        }

        if (crosshairText != null)
        {
            crosshairText.color = Color.Lerp(Color.white, new Color(0.15f, 1f, 0.45f), normalizedProgress);
            crosshairText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.3f, normalizedProgress);
        }
    }

    private void HideSelectionUI()
    {
        if (selectionBarRoot != null) selectionBarRoot.SetActive(false);
        if (crosshairText != null)
        {
            crosshairText.color = Color.white;
            crosshairText.rectTransform.localScale = Vector3.one;
        }
    }

    private void ShowStatusBanner(string message, Color color, float duration)
    {
        if (statusBannerText == null) return;
        if (statusBannerRoutine != null) StopCoroutine(statusBannerRoutine);
        statusBannerRoutine = StartCoroutine(StatusBannerRoutine(message, color, duration));
    }

    private IEnumerator StatusBannerRoutine(string message, Color color, float duration)
    {
        statusBannerText.text = message;
        statusBannerText.color = color;
        statusBannerText.gameObject.SetActive(true);

        yield return new WaitForSecondsRealtime(duration);

        statusBannerText.gameObject.SetActive(false);
        statusBannerRoutine = null;
    }

    private void SetRunnerHudVisible(bool visible)
    {
        if (hudRoot != null) hudRoot.SetActive(visible);
    }

    private void BuildRunnerHUD()
    {
        hudRoot = new GameObject("Chapter2RunnerHUD");
        Canvas canvas = hudRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;

        CanvasScaler scaler = hudRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 0. Subtle Cyan Slow-Mo Tint Overlay
        GameObject tintObj = new GameObject("SlowMoTint", typeof(RectTransform));
        tintObj.transform.SetParent(hudRoot.transform, false);
        RectTransform tRect = tintObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;
        Image tintImg = tintObj.AddComponent<Image>();
        tintImg.color = new Color(0.05f, 0.72f, 1f, 1f);
        tintImg.raycastTarget = false;
        slowMoTintGroup = tintObj.AddComponent<CanvasGroup>();
        slowMoTintGroup.alpha = 0f;
        slowMoTintGroup.blocksRaycasts = false;

        // 1. Top-Left Difficulty Tier Indicator
        tierIndicatorText = CreateTMP("TierIndicator", hudRoot.transform, "PART 1  |  EASY", 24f, TextAlignmentOptions.TopLeft);
        RectTransform tierRect = tierIndicatorText.rectTransform;
        tierRect.anchorMin = new Vector2(0f, 1f);
        tierRect.anchorMax = new Vector2(0f, 1f);
        tierRect.pivot = new Vector2(0f, 1f);
        tierRect.anchoredPosition = new Vector2(36f, -28f);
        tierRect.sizeDelta = new Vector2(420f, 44f);
        tierIndicatorText.fontStyle = FontStyles.Bold;

        // 2. Center Crosshair
        crosshairText = CreateTMP("RunnerCrosshair", hudRoot.transform, "+", 38f, TextAlignmentOptions.Center);
        RectTransform cRect = crosshairText.rectTransform;
        cRect.anchorMin = new Vector2(0.5f, 0.5f);
        cRect.anchorMax = new Vector2(0.5f, 0.5f);
        cRect.pivot = new Vector2(0.5f, 0.5f);
        cRect.anchoredPosition = Vector2.zero;
        cRect.sizeDelta = new Vector2(80f, 80f);
        crosshairText.color = Color.white;

        // 3. Selection Fill Bar under Crosshair
        selectionBarRoot = new GameObject("SelectionBar", typeof(RectTransform));
        selectionBarRoot.transform.SetParent(hudRoot.transform, false);
        RectTransform barRect = selectionBarRoot.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0.5f, 0.5f);
        barRect.anchorMax = new Vector2(0.5f, 0.5f);
        barRect.pivot = new Vector2(0.5f, 0.5f);
        barRect.anchoredPosition = new Vector2(0f, -44f);
        barRect.sizeDelta = new Vector2(148f, 12f);

        Image barBg = selectionBarRoot.AddComponent<Image>();
        barBg.color = new Color(0.06f, 0.08f, 0.12f, 0.85f);

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform));
        fillObj.transform.SetParent(selectionBarRoot.transform, false);
        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(2f, 2f);
        fillRect.offsetMax = new Vector2(-2f, -2f);

        selectionBarFill = fillObj.AddComponent<Image>();
        selectionBarFill.type = Image.Type.Filled;
        selectionBarFill.fillMethod = Image.FillMethod.Horizontal;
        selectionBarFill.fillAmount = 0f;
        selectionBarRoot.SetActive(false);

        // 4. Jump Hint
        jumpHintText = CreateTMP("JumpHint", hudRoot.transform, "[SPACE] JUMP", 34f, TextAlignmentOptions.Center);
        RectTransform jRect = jumpHintText.rectTransform;
        jRect.anchorMin = new Vector2(0.5f, 0.24f);
        jRect.anchorMax = new Vector2(0.5f, 0.24f);
        jRect.pivot = new Vector2(0.5f, 0.5f);
        jRect.anchoredPosition = Vector2.zero;
        jRect.sizeDelta = new Vector2(560f, 70f);
        jumpHintText.color = new Color(1f, 0.85f, 0.2f, 1f);
        jumpHintText.fontStyle = FontStyles.Bold;
        jumpHintText.gameObject.SetActive(false);

        // 5. Status Banner
        statusBannerText = CreateTMP("StatusBanner", hudRoot.transform, "", 38f, TextAlignmentOptions.Center);
        RectTransform sRect = statusBannerText.rectTransform;
        sRect.anchorMin = new Vector2(0.5f, 0.78f);
        sRect.anchorMax = new Vector2(0.5f, 0.78f);
        sRect.pivot = new Vector2(0.5f, 0.5f);
        sRect.anchoredPosition = Vector2.zero;
        sRect.sizeDelta = new Vector2(960f, 80f);
        statusBannerText.fontStyle = FontStyles.Bold;
        statusBannerText.gameObject.SetActive(false);

        // 6. Red Damage / Respawn Flash
        GameObject flashObj = new GameObject("DamageFlash", typeof(RectTransform));
        flashObj.transform.SetParent(hudRoot.transform, false);
        RectTransform fRect = flashObj.GetComponent<RectTransform>();
        fRect.anchorMin = Vector2.zero;
        fRect.anchorMax = Vector2.one;
        fRect.offsetMin = Vector2.zero;
        fRect.offsetMax = Vector2.zero;

        Image flashImg = flashObj.AddComponent<Image>();
        flashImg.color = new Color(0.85f, 0.06f, 0.1f, 1f);
        flashImg.raycastTarget = false;

        damageFlashGroup = flashObj.AddComponent<CanvasGroup>();
        damageFlashGroup.alpha = 0f;
        damageFlashGroup.blocksRaycasts = false;
    }

    private TMP_Text CreateTMP(string name, Transform parent, string text, float fontSize, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }
}