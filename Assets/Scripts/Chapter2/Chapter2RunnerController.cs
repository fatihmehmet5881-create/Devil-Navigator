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
        RunCompleted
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

    [Header("Part 3 Boss & Glitch Dodge")]
    [SerializeField] private Chapter2BossController bossController;
    [SerializeField] private float glitchDodgeDuration = 0.65f;
    [SerializeField] private float glitchDodgeCooldown = 1.35f;

    [Header("Chapter 2 Ending & Chapter 3 Transition")]
    [SerializeField] private string nextChapterSceneName = "Chapter3";
    [Tooltip("Optional: Assign a custom room prefab. If left empty, a dark labyrinth room is built automatically.")]
    [SerializeField] private GameObject chapter3LandingRoomPrefab;
    [SerializeField] private float finalDropDistance = 32f;
    [SerializeField] private float lookAroundDuration = 4.5f;
    [SerializeField] private float endingFadeOutDuration = 1.5f;

    private float glitchDodgeTimer = 0f;
    private float glitchCooldownTimer = 0f;
    private int savedBossPhase = 1;

    [Header("Corridor Start Jump")]
    [SerializeField] private float corridorJumpDuration = 1.05f;
    [SerializeField] private float corridorJumpArcHeight = 3.2f;
    [SerializeField] private float landingPauseBeforeRun = 0.65f;

    [Header("Difficulty Tier Speeds")]
    [SerializeField] private float easyRunSpeed = 11.5f;
    [SerializeField] private float mediumRunSpeed = 12.6f;
    [SerializeField] private float hardRunSpeed = 13.8f;

    [Header("Automatic Proximity Slow-Mo Zone (Distance Before Split)")]
    [SerializeField] private float slowMoStartDistance = 18f;
    [SerializeField] private float slowMoEndDistance = 2.5f;
    [Range(0.15f, 1f)] [SerializeField] private float easySelectionTimeScale = 0.28f;
    [Range(0.15f, 1f)] [SerializeField] private float mediumSelectionTimeScale = 0.45f;
    [Range(0.15f, 1f)] [SerializeField] private float hardSelectionTimeScale = 0.65f;
    [Range(0f, 0.4f)] [SerializeField] private float slowMoMaxTintAlpha = 0.09f;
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
    private Chapter2PartPhase activePartPhase = Chapter2PartPhase.Part1;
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

    // Checkpoint state (including weapon/ammo snapshot)
    private int currentCheckpointSegmentIndex = 0;
    private float currentCheckpointSpawnDist = 0f;
    private Chapter2PartPhase checkpointPartPhase = Chapter2PartPhase.Part1;
    private int checkpointAmmoInMag = 12;
    private int checkpointReserveMags = 5;
    private float checkpointHealth = 100f;
    private bool checkpointSurvivalMode = true;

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
    private int jumpHintShownCount = 0;
    private int lastJumpHintSegmentIndex = -1;
    private int pathShatteredShownCount = 0;
    private int laneObliteratedShownCount = 0;
    private TMP_Text statusBannerText;
    private TMP_Text tierIndicatorText;
    private CanvasGroup damageFlashGroup;
    private CanvasGroup slowMoTintGroup;
    private Coroutine statusBannerRoutine;
    private Coroutine cameraShakeRoutine;
    private CanvasGroup glitchOverlayGroup;
    private RectTransform[] glitchBars;
    private float glitchFovBoost = 0f;
    private float glitchCameraRoll = 0f;
    private Coroutine glitchVisualRoutine;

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
        if (playerInventoryWeapon != null)
        {
            playerInventoryWeapon.SetAllowCombatWithoutNavController(false);
            playerInventoryWeapon.SetExternalCrosshairHidden(false);
        }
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

        if (bossController == null) bossController = FindFirstObjectByType<Chapter2BossController>();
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

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        Vector3 landingSurfacePos = trackGenerator.InitializeTrackFromLandingPlatform(landingPlatform);
        activePartPhase = trackGenerator.InitialPartPhase;
        currentSegmentIndex = 0;
        distanceAlongSegment = 0f;
        lastPathForward = Vector3.forward;

        currentCheckpointSegmentIndex = 0;
        currentCheckpointSpawnDist = 0f;
        checkpointPartPhase = activePartPhase;

        ApplyPartWeaponState(activePartPhase);
        if (bossController != null)
        {
            bossController.Initialize(playerTransform, () => lastPathForward, () => glitchDodgeTimer > 0f);
            bossController.OnPhaseChanged += HandleBossPhaseChanged;
            bossController.OnPlayerHitByLaser += HandlePlayerHitByBossLaser;
            bossController.OnBossDefeatedAndFloorCollapse += HandleBossDefeatedCollapse;

            if (activePartPhase == Chapter2PartPhase.Part3)
            {
                savedBossPhase = 1;
                bossController.StartBossIntro(1);
            }
        }
        SnapshotCheckpointWeaponState();

        SetRunnerHudVisible(true);
        UpdateTierHUD(activePartPhase, Part1Difficulty.Easy);
        StartCoroutine(CorridorJumpRoutine(landingSurfacePos));
    }

    [System.Obsolete]
    public void ResumeFromSavedCheckpoint(Transform landingPlatform, int savedCheckpointNumber)
    {
        if (state != RunnerState.Inactive) return;

        ResolveReferences();
        if (playerTransform == null || trackGenerator == null || landingPlatform == null) return;

        if (playerCameraTransform != null && baseCameraLocalPos == Vector3.zero)
        {
            baseCameraLocalPos = playerCameraTransform.localPosition;
        }
        if (playerCamera != null)
        {
            baseCameraFov = playerCamera.fieldOfView;
        }
        if (hudRoot == null)
        {
            BuildRunnerHUD();
        }

        CacheFootToPivotOffset();

        if (playerNavController != null) playerNavController.enabled = false;
        if (playerCargoController != null) playerCargoController.SetInputLocked(true);
        if (playerAgent != null)
        {
            if (playerAgent.isOnNavMesh) playerAgent.ResetPath();
            playerAgent.enabled = false;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        trackGenerator.InitializeTrackFromLandingPlatform(landingPlatform);

        // Find the saved checkpoint segment
        GeneratedTrackSegment targetCp = null;
        for (int i = 0; i < trackGenerator.ActiveSegments.Count; i++)
        {
            GeneratedTrackSegment seg = trackGenerator.ActiveSegments[i];
            if (seg.type == Part1SegmentType.Checkpoint)
            {
                if (seg.checkpointNumber <= savedCheckpointNumber)
                {
                    seg.checkpointReached = true;
                }
                if (seg.checkpointNumber == savedCheckpointNumber)
                {
                    targetCp = seg;
                    break;
                }
            }
        }

        if (targetCp == null)
        {
            Debug.LogWarning($"[Chapter2RunnerController] Saved checkpoint #{savedCheckpointNumber} not found in active track.");
            return;
        }

        trackGenerator.CleanupBehindSegment(targetCp.index);

        currentSegmentIndex = targetCp.index;
        distanceAlongSegment = targetCp.checkpointSpawnDist;
        currentCheckpointSegmentIndex = targetCp.index;
        currentCheckpointSpawnDist = targetCp.checkpointSpawnDist;

        activePartPhase = targetCp.nextPartLabel;
        checkpointPartPhase = targetCp.nextPartLabel;

        ApplyPartWeaponState(activePartPhase);
        SnapshotCheckpointWeaponState();

        targetCp.EvaluatePath(distanceAlongSegment, out Vector3 spawnPos, out Vector3 spawnFwd, out _, out float spawnY);
        playerTransform.position = new Vector3(spawnPos.x, spawnY + footToPivotOffset, spawnPos.z);
        currentFootY = spawnY;
        lastPathForward = spawnFwd;
        verticalVelocity = 0f;
        isGrounded = true;
        coyoteTimer = easyCoyoteTime;
        jumpBufferTimer = 0f;

        Quaternion lookRot = Quaternion.LookRotation(spawnFwd, Vector3.up);
        cameraYaw = lookRot.eulerAngles.y;
        cameraPitch = 0f;
        playerTransform.rotation = lookRot;
        if (playerCameraTransform != null) playerCameraTransform.localRotation = Quaternion.identity;

        SetRunnerHudVisible(true);
        UpdateTierHUD(activePartPhase, targetCp.nextTierLabel);

        StartCoroutine(ResumeFromCheckpointRoutine(targetCp));
    }

    private IEnumerator ResumeFromCheckpointRoutine(GeneratedTrackSegment cpSeg)
    {
        state = RunnerState.CheckpointHold;
        yield return new WaitForSeconds(0.85f);
        state = RunnerState.Running;
    }

    private void ApplyPartWeaponState(Chapter2PartPhase phase)
    {
        if (playerInventoryWeapon == null) return;

        bool combatEnabled = (phase == Chapter2PartPhase.Part2 || phase == Chapter2PartPhase.Part3);
        playerInventoryWeapon.SetAllowCombatWithoutNavController(combatEnabled);
        playerInventoryWeapon.SetExternalCrosshairHidden(true);
        playerInventoryWeapon.SetWeaponEquipped(combatEnabled);
    }

    private void SnapshotCheckpointWeaponState()
    {
        if (playerInventoryWeapon == null) return;

        checkpointAmmoInMag = playerInventoryWeapon.CurrentAmmoInMag;
        checkpointReserveMags = playerInventoryWeapon.ReserveMagazines;
        checkpointHealth = playerInventoryWeapon.CurrentHealth;
        checkpointSurvivalMode = playerInventoryWeapon.IsSurvivalMode;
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

        SnapshotCheckpointWeaponState();
        GameSaveManager.SaveProgress(SceneManager.GetActiveScene().name, 0, playerInventoryWeapon);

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
            HandleGlitchDodgeInput();
            if (activePartPhase == Chapter2PartPhase.Part3)
            {
                bool isTalking = CompanionDialogueManager.Instance != null && CompanionDialogueManager.Instance.IsDialogueActive;
                trackGenerator.EnsurePart3InfiniteBuffer(
                    currentSegmentIndex,
                    bossController != null ? bossController.CurrentPhase : 1,
                    isTalking ? 2 : 5,
                    isTalking
                );
                trackGenerator.CleanupBehindSegment(currentSegmentIndex);
            }
            UpdateTrackMovement();
            UpdateForkSelectionAndTraps();
            UpdatePhase3BossTrackBreaking();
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
        playerCameraTransform.localRotation = Quaternion.Euler(cameraPitch, 0f, glitchCameraRoll);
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
                state = RunnerState.RunCompleted;
                ShowStatusBanner("PART 2 COMPLETE", new Color(0.2f, 1f, 0.58f), 3.5f);
                return;
            }

            if (seg.partPhase != activePartPhase)
            {
                activePartPhase = seg.partPhase;
                ApplyPartWeaponState(activePartPhase);
            }

            UpdateTierHUD(seg.partPhase, seg.difficulty);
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

            if (hasGround && currentFootY <= groundY && prevFootY >= groundY - 0.9f)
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

        if (fork.lockedBranch != null)
        {
            // Obstacle check (unbreakable OR not-yet-destroyed breakable cube)
            if (fork.lockedBranch.IsCurrentlyBlocked && distInSeg >= fork.approachEndDist)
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

            // Collectible Ammo Pickup check on the active lane
            RunnerAmmoPickup ammo = fork.lockedBranch.AmmoPickup;
            if (ammo != null && !ammo.IsCollected && Mathf.Abs(distInSeg - fork.lockedBranch.AmmoDistAlongSegment) <= 1.8f)
            {
                if (ammo.TryCollect(playerInventoryWeapon) && activePartPhase == Chapter2PartPhase.Part2)
                {
                    ShowStatusBanner("+1 MAGAZINE", new Color(0.18f, 1f, 0.55f), 1.2f);
                }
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

        // Staggered obstacle cube drops
        int totalDrops = targetFork.scheduledDropOrder.Count;
        while (targetFork.nextScheduledDropIndex < totalDrops)
        {
            bool isLastDrop = (targetFork.nextScheduledDropIndex == totalDrops - 1);
            float triggerDist;

            if (totalDrops == 1 || isLastDrop)
            {
                triggerDist = lastTrapDropDistance;
            }
            else
            {
                float t = (float)targetFork.nextScheduledDropIndex / Mathf.Max(1, totalDrops - 1);
                triggerDist = Mathf.Lerp(firstTrapDropDistance, lastTrapDropDistance + 5.5f, t);
            }

            if (distToSplit <= triggerDist)
            {
                int branchIdx = targetFork.scheduledDropOrder[targetFork.nextScheduledDropIndex];
                targetFork.nextScheduledDropIndex++;

                RunnerPathBranch dropBranch = targetFork.branches[branchIdx];
                if (!dropBranch.IsTrapDropStarted)
                {
                    dropBranch.TriggerTrapDrop(true);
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

        // Automatic proximity slow-mo zone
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
                if (activePartPhase == Chapter2PartPhase.Part1)
                {
                    ShowStatusBanner("PATH BLOCKED — SWITCH LANE!", new Color(1f, 0.25f, 0.28f), 0.9f);
                }
                HideSelectionUI();
            }
            else if (hoveredBranch.SelectionProgress >= 1f)
            {
                targetFork.lockedBranch = hoveredBranch;
                hoveredBranch.LockAsSelected();
                isSlowMoRequested = false;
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
        checkpointPartPhase = seg.nextPartLabel;

        // Snapshot ammo/health at the exact moment of hitting this checkpoint
        SnapshotCheckpointWeaponState();

        SFXManager.Instance?.PlayCheckpointComplete();
        GameSaveManager.SaveProgress(SceneManager.GetActiveScene().name, seg.checkpointNumber, playerInventoryWeapon);
        trackGenerator.CleanupBehindSegment(seg.index);

        if (seg.isFinalRunPlatform)
        {
            state = RunnerState.RunCompleted;
            ShowStatusBanner("PART 2 COMPLETE", new Color(0.2f, 1f, 0.58f), 3.5f);
            return;
        }

        if (seg.nextPartLabel != activePartPhase)
        {
            activePartPhase = seg.nextPartLabel;
            ApplyPartWeaponState(activePartPhase);
            UpdateTierHUD(activePartPhase, seg.nextTierLabel);

            if (activePartPhase == Chapter2PartPhase.Part3)
            {
                savedBossPhase = 1;
                if (bossController != null)
                {
                    bossController.StartBossIntro(1);
                }
            }
        }
        else if (seg.nextTierLabel != seg.difficulty)
        {
            UpdateTierHUD(activePartPhase, seg.nextTierLabel);
        }
        else
        {
            UpdateTierHUD(activePartPhase, seg.difficulty);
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

        // Revert ammo/magazines/health back to the exact checkpoint snapshot
        if (playerInventoryWeapon != null)
        {
            playerInventoryWeapon.RestoreSavedState(
                checkpointAmmoInMag,
                checkpointReserveMags,
                checkpointHealth,
                checkpointSurvivalMode
            );
        }

        activePartPhase = checkpointPartPhase;
        ApplyPartWeaponState(activePartPhase);

        trackGenerator.RebuildFromCheckpoint(currentCheckpointSegmentIndex);
        if (activePartPhase == Chapter2PartPhase.Part3 && bossController != null) bossController.ResetToPhaseCheckpoint(savedBossPhase);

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
            UpdateTierHUD(activePartPhase, tierToShow);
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
            slowMoTintGroup.alpha = Mathf.Lerp(slowMoTintGroup.alpha, slowAmount * slowMoMaxTintAlpha, Time.unscaledDeltaTime * 10f);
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
            float targetFov = baseCameraFov + runBoost + glitchFovBoost - (slowAmount * slowMoFovPull);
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
            if (seg.isBossBreakableRoad && !seg.bossBreakTriggered)
            {
                jumpHintText.gameObject.SetActive(false);
                return;
            }

            float distToEdge = seg.gapStartDist - distanceAlongSegment;
            if (distToEdge <= 11f && distToEdge >= -0.4f)
            {
                if (seg.index == lastJumpHintSegmentIndex)
                {
                    showHint = true;
                }
                else if (jumpHintShownCount < 5)
                {
                    lastJumpHintSegmentIndex = seg.index;
                    jumpHintShownCount++;
                    showHint = true;
                }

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

    private void UpdateTierHUD(Chapter2PartPhase phase, Part1Difficulty diff)
    {
        if (tierIndicatorText != null) tierIndicatorText.gameObject.SetActive(false);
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

        tierIndicatorText = CreateTMP("TierIndicator", hudRoot.transform, "PART 1  |  EASY", 24f, TextAlignmentOptions.TopLeft);
        RectTransform tierRect = tierIndicatorText.rectTransform;
        tierRect.anchorMin = new Vector2(0f, 1f);
        tierRect.anchorMax = new Vector2(0f, 1f);
        tierRect.pivot = new Vector2(0f, 1f);
        tierRect.anchoredPosition = new Vector2(36f, -28f);
        tierRect.sizeDelta = new Vector2(420f, 44f);
        tierIndicatorText.fontStyle = FontStyles.Bold;
        tierIndicatorText.gameObject.SetActive(false);

        crosshairText = CreateTMP("RunnerCrosshair", hudRoot.transform, "+", 38f, TextAlignmentOptions.Center);
        RectTransform cRect = crosshairText.rectTransform;
        cRect.anchorMin = new Vector2(0.5f, 0.5f);
        cRect.anchorMax = new Vector2(0.5f, 0.5f);
        cRect.pivot = new Vector2(0.5f, 0.5f);
        cRect.anchoredPosition = Vector2.zero;
        cRect.sizeDelta = new Vector2(80f, 80f);
        crosshairText.color = Color.white;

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

        statusBannerText = CreateTMP("StatusBanner", hudRoot.transform, "", 38f, TextAlignmentOptions.Center);
        RectTransform sRect = statusBannerText.rectTransform;
        sRect.anchorMin = new Vector2(0.5f, 0.78f);
        sRect.anchorMax = new Vector2(0.5f, 0.78f);
        sRect.pivot = new Vector2(0.5f, 0.5f);
        sRect.anchoredPosition = Vector2.zero;
        sRect.sizeDelta = new Vector2(960f, 80f);
        statusBannerText.fontStyle = FontStyles.Bold;
        statusBannerText.gameObject.SetActive(false);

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

        // Glitch Dodge Overlay (cyan/magenta horizontal tear bars)
        GameObject glitchObj = new GameObject("GlitchDodgeOverlay", typeof(RectTransform));
        glitchObj.transform.SetParent(hudRoot.transform, false);
        RectTransform gRect = glitchObj.GetComponent<RectTransform>();
        gRect.anchorMin = Vector2.zero;
        gRect.anchorMax = Vector2.one;
        gRect.offsetMin = Vector2.zero;
        gRect.offsetMax = Vector2.zero;

        Image gTint = glitchObj.AddComponent<Image>();
        gTint.color = new Color(0.12f, 0.85f, 1f, 0.14f);
        gTint.raycastTarget = false;

        glitchOverlayGroup = glitchObj.AddComponent<CanvasGroup>();
        glitchOverlayGroup.alpha = 0f;
        glitchOverlayGroup.blocksRaycasts = false;

        const int barCount = 6;
        glitchBars = new RectTransform[barCount];
        for (int i = 0; i < barCount; i++)
        {
            GameObject bar = new GameObject($"GlitchBar_{i}", typeof(RectTransform));
            bar.transform.SetParent(glitchObj.transform, false);
            RectTransform bRect = bar.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(0f, 0.5f);
            bRect.anchorMax = new Vector2(1f, 0.5f);
            bRect.sizeDelta = new Vector2(0f, 14f);

            Image bImg = bar.AddComponent<Image>();
            bImg.color = (i % 2 == 0)
                ? new Color(0.1f, 0.95f, 1f, 0.45f)
                : new Color(1f, 0.15f, 0.75f, 0.40f);
            bImg.raycastTarget = false;
            glitchBars[i] = bRect;
        }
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

    private void HandleGlitchDodgeInput()
    {
        if (glitchDodgeTimer > 0f) glitchDodgeTimer -= Time.unscaledDeltaTime;
        if (glitchCooldownTimer > 0f) glitchCooldownTimer -= Time.unscaledDeltaTime;

        if (activePartPhase != Chapter2PartPhase.Part3) return;
        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame && glitchCooldownTimer <= 0f)
        {
            glitchDodgeTimer = glitchDodgeDuration;
            glitchCooldownTimer = glitchDodgeCooldown;
            SFXManager.Instance?.PlayGlitchDodge();
            TriggerCameraShake(0.18f, 0.12f);
            if (glitchVisualRoutine != null) StopCoroutine(glitchVisualRoutine);
            glitchVisualRoutine = StartCoroutine(GlitchDodgeVisualRoutine());
            if (bossController != null && bossController.CurrentPhase == 1)
            {
                ShowStatusBanner("GLITCH DODGE!", new Color(0.2f, 0.95f, 1f), 0.55f);
            }
        }
    }

    private IEnumerator GlitchDodgeVisualRoutine()
    {
        float elapsed = 0f;
        float duration = Mathf.Max(0.15f, glitchDodgeDuration);
        float flickerTimer = 0f;

        while (elapsed < duration)
        {
            if (!PauseMenuController.IsPaused)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                flickerTimer -= dt;

                float t = Mathf.Clamp01(elapsed / duration);
                float intensity = 1f - (t * t);

                glitchFovBoost = 10f * intensity;

                if (flickerTimer <= 0f)
                {
                    flickerTimer = 0.045f;
                    glitchCameraRoll = Random.Range(-4.5f, 4.5f) * intensity;

                    if (glitchOverlayGroup != null)
                    {
                        glitchOverlayGroup.alpha = Random.Range(0.55f, 1f) * intensity;
                    }

                    if (glitchBars != null)
                    {
                        for (int i = 0; i < glitchBars.Length; i++)
                        {
                            if (glitchBars[i] == null) continue;
                            float randY = Random.Range(-500f, 500f);
                            float randH = Random.Range(6f, 28f);
                            glitchBars[i].anchoredPosition = new Vector2(Random.Range(-40f, 40f), randY);
                            glitchBars[i].sizeDelta = new Vector2(0f, randH);
                        }
                    }
                }
            }
            yield return null;
        }

        glitchFovBoost = 0f;
        glitchCameraRoll = 0f;
        if (glitchOverlayGroup != null) glitchOverlayGroup.alpha = 0f;
        glitchVisualRoutine = null;
    }

    private void UpdatePhase3BossTrackBreaking()
    {
        if (activePartPhase != Chapter2PartPhase.Part3 || bossController == null || bossController.CurrentPhase < 3)
        {
            if (bossController != null) bossController.SetPathBreakStance(false);
            return;
        }

        GeneratedTrackSegment seg = trackGenerator.GetSegmentByIndex(currentSegmentIndex);
        GeneratedTrackSegment nextSeg = trackGenerator.GetSegmentByIndex(currentSegmentIndex + 1);

        // 1. Straight Road Break -> Charge then blast dynamic Jump Gap
        GeneratedTrackSegment breakRoad = null;
        float distToGapStart = float.MaxValue;

        if (seg != null && seg.isBossBreakableRoad && !seg.bossBreakTriggered)
        {
            breakRoad = seg;
            distToGapStart = seg.gapStartDist - distanceAlongSegment;
        }
        else if (nextSeg != null && nextSeg.isBossBreakableRoad && !nextSeg.bossBreakTriggered && seg != null)
        {
            breakRoad = nextSeg;
            distToGapStart = (seg.totalLength - distanceAlongSegment) + nextSeg.gapStartDist;
        }

        if (breakRoad != null && distToGapStart <= 40f)
        {
            bossController.SetPathBreakStance(true);

            if (distToGapStart <= 28f)
            {
                breakRoad.bossBreakTriggered = true;
                GeneratedTrackSegment targetRoad = breakRoad;

                bossController.FireTrackBreakLaser(targetRoad.bossBreakTargetWorldPos, () =>
                {
                    if (targetRoad.breakableRoadSectionObj != null)
                    {
                        targetRoad.breakableRoadSectionObj.SetActive(false);
                    }
                    TriggerCameraShake(0.28f, 0.18f);
                    if (pathShatteredShownCount < 3)
                    {
                        pathShatteredShownCount++;
                        ShowStatusBanner("PATH SHATTERED — JUMP!", new Color(1f, 0.18f, 0.22f), 1.3f);
                    }
                });
            }
            return;
        }

        bossController.SetPathBreakStance(false);

        // 2. Phase 3 Fork Lane Destruction (charges then obliterates lane)
        GeneratedTrackSegment targetFork = null;
        float distToSplit = float.MaxValue;

        if (seg != null && seg.isFork && !seg.bossForkBreakTriggered && distanceAlongSegment < seg.approachEndDist)
        {
            targetFork = seg;
            distToSplit = seg.approachEndDist - distanceAlongSegment;
        }
        else if (nextSeg != null && nextSeg.isFork && !nextSeg.bossForkBreakTriggered && seg != null)
        {
            targetFork = nextSeg;
            distToSplit = (seg.totalLength - distanceAlongSegment) + nextSeg.approachEndDist;
        }

        if (targetFork != null && distToSplit <= 32f)
        {
            targetFork.bossForkBreakTriggered = true;

            int safeCount = 0;
            for (int i = 0; i < targetFork.branches.Count; i++)
            {
                if (targetFork.branches[i].IsSafe && !targetFork.branches[i].IsCrushed) safeCount++;
            }

            RunnerPathBranch victim = null;
            for (int i = 0; i < targetFork.branches.Count; i++)
            {
                RunnerPathBranch b = targetFork.branches[i];
                if (b.IsCrushed || b.IsLocked) continue;

                if (safeCount >= 2 && b.IsSafe)
                {
                    victim = b;
                    break;
                }
                if (!b.IsSafe && victim == null)
                {
                    victim = b;
                }
            }

            if (victim != null)
            {
                Vector3 fwd = targetFork.startHeading * Vector3.forward;
                Vector3 right = targetFork.startHeading * Vector3.right;
                float midDist = (targetFork.laneStartDist + targetFork.laneEndDist) * 0.5f;
                Vector3 blastPos = targetFork.startPos + fwd * midDist + right * victim.LocalLaneX + Vector3.up * victim.PeakLocalY;

                RunnerPathBranch branchToDestroy = victim;
                bossController.FireTrackBreakLaser(blastPos, () =>
                {
                    if (branchToDestroy != null) branchToDestroy.DestroyBranchByBossLaser();
                    TriggerCameraShake(0.22f, 0.14f);
                    if (laneObliteratedShownCount < 3)
                    {
                        laneObliteratedShownCount++;
                        ShowStatusBanner("LANE OBLITERATED!", new Color(1f, 0.18f, 0.22f), 1.1f);
                    }
                });
            }
        }
    }

    private void HandleBossPhaseChanged(int newPhase)
    {
        savedBossPhase = newPhase;
        SnapshotCheckpointWeaponState();
        SFXManager.Instance?.PlayCheckpointComplete();
        trackGenerator.ClearSegmentsAheadOf(currentSegmentIndex);
    }

    private void HandlePlayerHitByBossLaser()
    {
        if (state == RunnerState.Running)
        {
            StartCoroutine(DeathAndRespawnRoutine("VAPORIZED BY COMPANION — RESETTING"));
        }
    }

    private void HandleBossDefeatedCollapse()
    {
        state = RunnerState.RunCompleted;
        StartCoroutine(FinalCollapseDropRoutine());
    }

    private IEnumerator FinalCollapseDropRoutine()
    {
        if (bossController != null) bossController.StopBoss();
        if (playerInventoryWeapon != null) playerInventoryWeapon.SetWeaponEquipped(false);
        SetRunnerHudVisible(false);

        TriggerCameraShake(0.8f, 0.25f);

        float startY = playerTransform.position.y;
        float floorY = startY - Mathf.Max(15f, finalDropDistance);
        float targetPivotY = floorY + footToPivotOffset;

        // 1. Spawn Chapter 3 landing room directly beneath the player
        Vector3 roomPos = new Vector3(playerTransform.position.x, floorY, playerTransform.position.z);
        Quaternion roomRot = Quaternion.LookRotation(lastPathForward, Vector3.up);
        SpawnChapter3LandingRoom(roomPos, roomRot);

        // 2. Fall down into the room
        float fallSpeed = 0f;
        while (playerTransform.position.y > targetPivotY)
        {
            fallSpeed += 26f * Time.deltaTime;
            Vector3 pos = playerTransform.position;
            pos.y = Mathf.Max(targetPivotY, pos.y - fallSpeed * Time.deltaTime);
            playerTransform.position = pos;
            yield return null;
        }

        // 3. Heavy landing impact + camera crouch/recovery animation
        SFXManager.Instance?.PlayCubeDrop();
        TriggerCameraShake(0.45f, 0.32f);

        if (playerCameraTransform != null)
        {
            Vector3 impactedPos = baseCameraLocalPos + Vector3.down * 0.75f;
            float dipElapsed = 0f;
            while (dipElapsed < 0.16f)
            {
                dipElapsed += Time.deltaTime;
                playerCameraTransform.localPosition = Vector3.Lerp(baseCameraLocalPos, impactedPos, dipElapsed / 0.16f);
                yield return null;
            }

            yield return new WaitForSeconds(0.35f);

            float standElapsed = 0f;
            while (standElapsed < 0.85f)
            {
                standElapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, standElapsed / 0.85f);
                playerCameraTransform.localPosition = Vector3.Lerp(impactedPos, baseCameraLocalPos, t);
                yield return null;
            }
            playerCameraTransform.localPosition = baseCameraLocalPos;
        }

        // 4. Give the player time to look around the dark room
        yield return new WaitForSeconds(Mathf.Max(1f, lookAroundDuration));

        // 5. Fade screen to black and load Chapter 3
        yield return StartCoroutine(FadeOutAndLoadSceneRoutine(nextChapterSceneName));
    }

    private void SpawnChapter3LandingRoom(Vector3 floorCenter, Quaternion rot)
    {
        if (chapter3LandingRoomPrefab != null)
        {
            Instantiate(chapter3LandingRoomPrefab, floorCenter, rot);
            return;
        }

        // Procedural dark eerie labyrinth room fallback
        GameObject room = new GameObject("Chapter3_LandingRoom");
        room.transform.position = floorCenter;
        room.transform.rotation = rot;

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");

        Material wallMat = new Material(lit);
        if (wallMat.HasProperty("_BaseColor")) wallMat.SetColor("_BaseColor", new Color(0.06f, 0.06f, 0.08f, 1f));
        if (wallMat.HasProperty("_Smoothness")) wallMat.SetFloat("_Smoothness", 0.15f);

        Material floorMat = new Material(lit);
        if (floorMat.HasProperty("_BaseColor")) floorMat.SetColor("_BaseColor", new Color(0.04f, 0.04f, 0.05f, 1f));
        if (floorMat.HasProperty("_Smoothness")) floorMat.SetFloat("_Smoothness", 0.25f);

        void MakeBox(string n, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = n;
            c.transform.SetParent(room.transform, false);
            c.transform.localPosition = localPos;
            c.transform.localScale = scale;
            c.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // Floor, 3 solid walls, and a dark labyrinth corridor opening ahead
        MakeBox("Floor", new Vector3(0f, -0.5f, 4f), new Vector3(14f, 1f, 22f), floorMat);
        MakeBox("BackWall", new Vector3(0f, 3.5f, -7f), new Vector3(14f, 8f, 1f), wallMat);
        MakeBox("LeftWall", new Vector3(-7f, 3.5f, 4f), new Vector3(1f, 8f, 22f), wallMat);
        MakeBox("RightWall", new Vector3(7f, 3.5f, 4f), new Vector3(1f, 8f, 22f), wallMat);

        // Front wall split with a dark doorway leading into the labyrinth
        MakeBox("FrontWallL", new Vector3(-4.5f, 3.5f, 10f), new Vector3(5f, 8f, 1f), wallMat);
        MakeBox("FrontWallR", new Vector3(4.5f, 3.5f, 10f), new Vector3(5f, 8f, 1f), wallMat);
        MakeBox("FrontWallTop", new Vector3(0f, 6f, 10f), new Vector3(4f, 3f, 1f), wallMat);

        // Dim eerie overhead point light
        GameObject lightObj = new GameObject("RoomDimLight");
        lightObj.transform.SetParent(room.transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 5.2f, 2f);
        Light pt = lightObj.AddComponent<Light>();
        pt.type = LightType.Point;
        pt.color = new Color(0.75f, 0.18f, 0.22f);
        pt.intensity = 12f;
        pt.range = 18f;
    }

    private IEnumerator FadeOutAndLoadSceneRoutine(string sceneName)
    {
        GameObject fadeCanvasObj = new GameObject("Chapter2EndingFadeCanvas");
        Canvas canvas = fadeCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        GameObject imgObj = new GameObject("FadeImage", typeof(RectTransform));
        imgObj.transform.SetParent(fadeCanvasObj.transform, false);
        RectTransform rect = imgObj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image img = imgObj.AddComponent<Image>();
        img.color = Color.black;

        CanvasGroup cg = imgObj.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.blocksRaycasts = true;

        float elapsed = 0f;
        float dur = Mathf.Max(0.1f, endingFadeOutDuration);
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            cg.alpha = Mathf.Clamp01(elapsed / dur);
            yield return null;
        }
        cg.alpha = 1f;

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName);
        if (asyncLoad != null)
        {
            while (!asyncLoad.isDone)
            {
                yield return null;
            }
        }
    }
}