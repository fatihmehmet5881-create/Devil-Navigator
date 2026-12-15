using System.Collections;
using UnityEngine;
using UnityEngine.AI;

[System.Serializable]
public class Quest3PathEvent
{
    public Renderer[] pathsToFadeOut;
    public Renderer[] pathsToFadeIn;
    public GameObject[] blockersToEnable;
    public GameObject[] blockersToDisable;
}

public class Quest3Manager : MonoBehaviour
{
    [Header("Player & Camera")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private PlayerCargoController playerCargoController;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private CompanionCameraController companionCamera;
    [SerializeField] private MonoBehaviour[] scriptsToDisableDuringCutscene;

    [Header("Companion Dialogues")]
    [SerializeField] private string firstDeliveryDialogueId = "Quest3_FirstDelivery";
    [SerializeField] private string firstSabotageDialogueId = "Quest3_Sabotage1";
    [SerializeField] private string secondSabotageDialogueId = "Quest3_Sabotage2";

    [Header("Checkpoints")]
    [SerializeField] private Transform entryCheckpoint;
    [SerializeField] private Transform bridgeCheckpoint;
    [SerializeField] private float checkpointRadius = 1.5f;

    [Header("Cargo Slots")]
    [SerializeField] private CargoSlot[] places1Slots;
    [SerializeField] private CargoSlot[] places2Slots;

    [Header("Sabotage Capsule & Points")]
    [SerializeField] private GameObject saboteurCapsule;
    [SerializeField] private Transform capsuleSpawnPoint;
    [SerializeField] private Transform capsuleStopPoint;
    [SerializeField] private Transform dropZonePoint;
    [SerializeField] private RoomExitDoor exitDoor;
    [SerializeField] private int maxSabotageCount = 2;

    [Header("Cutscene & Beam Settings")]
    [SerializeField] private float cutsceneCargoZOffset = -10f;
    [SerializeField] private float capsuleMoveSpeed = 12f;
    [SerializeField] private float cinematicFov = 35f;
    [SerializeField] private float cameraTransitionDuration = 0.45f;
    [SerializeField] private float aimHoldDuration = 0.35f;
    [SerializeField] private float beamDuration = 0.3f;
    [SerializeField] private float beamWidth = 0.12f;
    [SerializeField] private Color beamColor = Color.red;
    [SerializeField] private float cubeFlightDuration = 0.6f;
    [SerializeField] private float cubeFlightArcHeight = 2.5f;

    [Header("Path Fade Settings")]
    [SerializeField] private float fadeDuration = 1f;

    [Header("4 Path Events")]
    [SerializeField] private Quest3PathEvent event1_EnterRoom;
    [SerializeField] private Quest3PathEvent event2_FirstDeliveryDone;
    [SerializeField] private Quest3PathEvent event3_BridgeSabotage;
    [SerializeField] private Quest3PathEvent event4_FinalDeliveryDone;

    private LineRenderer beamLine;
    private bool entryTriggered = false;
    private bool phase1Completed = false;
    private bool phase2Completed = false;
    private bool dropZonePathOpened = false;
    private bool cutsceneRunning = false;
    private int sabotageCount = 0;

    [System.Obsolete]
    void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (companionCamera == null) companionCamera = FindFirstObjectByType<CompanionCameraController>();
        SetupBeamLine();
    }

    [System.Obsolete]
    void OnEnable()
    {
        StopAllCoroutines();
        if (companionCamera == null) companionCamera = FindFirstObjectByType<CompanionCameraController>();
        if (playerCargoController != null)
        {
            playerCargoController.OnCargoPlaced += HandleCargoPlaced;
        }
        ResetQuestState();
    }

    void OnDisable()
    {
        if (playerCargoController != null)
        {
            playerCargoController.OnCargoPlaced -= HandleCargoPlaced;
        }

        if (companionCamera != null)
        {
            companionCamera.ClearLookTargetOverride();
        }
    }

    void Update()
    {
        if (playerTransform == null || cutsceneRunning) return;

        Vector2 playerXZ = new Vector2(playerTransform.position.x, playerTransform.position.z);

        if (!entryTriggered && entryCheckpoint != null)
        {
            Vector2 entryXZ = new Vector2(entryCheckpoint.position.x, entryCheckpoint.position.z);
            if (Vector2.Distance(playerXZ, entryXZ) <= checkpointRadius)
            {
                entryTriggered = true;
                TriggerPathEvent(event1_EnterRoom);
            }
        }

        if (phase1Completed && !phase2Completed && sabotageCount < maxSabotageCount && bridgeCheckpoint != null)
        {
            CargoItem held = playerCargoController != null ? playerCargoController.HeldCargo : null;
            if (held != null && !held.WasSabotaged)
            {
                Vector2 bridgeXZ = new Vector2(bridgeCheckpoint.position.x, bridgeCheckpoint.position.z);
                if (Vector2.Distance(playerXZ, bridgeXZ) <= checkpointRadius)
                {
                    StartCoroutine(RunSabotageCutscene(held));
                }
            }
        }
    }

    private void HandleCargoPlaced(CargoSlot slot, CargoItem item)
    {
        if (!phase1Completed && IsSlotInArray(slot, places1Slots))
        {
            if (AreAllSlotsOccupied(places1Slots))
            {
                phase1Completed = true;
                SetSlotsActive(places1Slots, false);
                SetSlotsActive(places2Slots, true);
                TriggerPathEvent(event2_FirstDeliveryDone);

                if (!string.IsNullOrWhiteSpace(firstDeliveryDialogueId))
                {
                    StartCoroutine(PlayDialogueWhenReady(firstDeliveryDialogueId));
                }
            }
        }
        else if (phase1Completed && !phase2Completed && IsSlotInArray(slot, places2Slots))
        {
            item.SetLocked(true);

            if (AreAllSlotsOccupied(places2Slots))
            {
                phase2Completed = true;
                TriggerPathEvent(event4_FinalDeliveryDone);
            }
        }
    }

    private IEnumerator PlayDialogueWhenReady(string dialogueId)
    {
        if (CompanionDialogueManager.Instance == null || string.IsNullOrWhiteSpace(dialogueId)) yield break;

        while (CompanionDialogueManager.Instance.IsDialogueActive)
        {
            yield return null;
        }

        CompanionDialogueManager.Instance.StartDialogue(dialogueId);
    }

    private IEnumerator RunSabotageCutscene(CargoItem targetCargo)
    {
        cutsceneRunning = true;
        sabotageCount++;
        targetCargo.MarkSabotaged();

        SetPlayerControl(false);
        if (playerCargoController != null)
        {
            playerCargoController.SetTemporaryZOffset(cutsceneCargoZOffset);
        }

        Transform camTransform = mainCamera != null ? mainCamera.transform : null;
        Quaternion originalLocalRot = camTransform != null ? camTransform.localRotation : Quaternion.identity;
        float originalFov = mainCamera != null ? mainCamera.fieldOfView : 60f;

        if (exitDoor != null) exitDoor.OpenDoor();

        if (saboteurCapsule != null && capsuleSpawnPoint != null && capsuleStopPoint != null)
        {
            saboteurCapsule.transform.position = capsuleSpawnPoint.position;
            saboteurCapsule.SetActive(true);

            if (companionCamera != null)
            {
                companionCamera.SetLookTargetOverride(saboteurCapsule.transform, Vector3.up * 0.5f);
            }

            while (Vector3.Distance(saboteurCapsule.transform.position, capsuleStopPoint.position) > 0.05f)
            {
                saboteurCapsule.transform.position = Vector3.MoveTowards(
                    saboteurCapsule.transform.position,
                    capsuleStopPoint.position,
                    capsuleMoveSpeed * Time.deltaTime
                );

                Vector3 lookDir = capsuleStopPoint.position - saboteurCapsule.transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.001f)
                {
                    saboteurCapsule.transform.rotation = Quaternion.LookRotation(lookDir);
                }

                FocusCameraOnTarget(camTransform, saboteurCapsule.transform.position + Vector3.up * 0.5f, cinematicFov);
                yield return null;
            }

            if (exitDoor != null) exitDoor.CloseDoor();

            float holdElapsed = 0f;
            while (holdElapsed < aimHoldDuration)
            {
                holdElapsed += Time.deltaTime;

                Vector3 toPlayer = playerTransform.position - saboteurCapsule.transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.001f)
                {
                    saboteurCapsule.transform.rotation = Quaternion.Slerp(
                        saboteurCapsule.transform.rotation,
                        Quaternion.LookRotation(toPlayer),
                        Time.deltaTime * 12f
                    );
                }

                FocusCameraOnTarget(camTransform, saboteurCapsule.transform.position + Vector3.up * 0.5f, cinematicFov);
                yield return null;
            }

            if (beamLine != null)
            {
                beamLine.enabled = true;
                beamLine.SetPosition(0, saboteurCapsule.transform.position + Vector3.up * 0.5f);
                beamLine.SetPosition(1, targetCargo.transform.position);
            }

            CargoItem releasedCargo = playerCargoController != null ? playerCargoController.ForceReleaseCargo() : targetCargo;
            Coroutine flightCoroutine = StartCoroutine(FlyCargoToDropZone(releasedCargo));

            if (!dropZonePathOpened)
            {
                dropZonePathOpened = true;
                TriggerPathEvent(event3_BridgeSabotage);
            }

            float beamElapsed = 0f;
            while (beamElapsed < beamDuration)
            {
                beamElapsed += Time.deltaTime;
                if (beamLine != null && releasedCargo != null)
                {
                    beamLine.SetPosition(0, saboteurCapsule.transform.position + Vector3.up * 0.5f);
                    beamLine.SetPosition(1, releasedCargo.transform.position);
                }
                yield return null;
            }

            if (beamLine != null) beamLine.enabled = false;

            if (exitDoor != null) exitDoor.OpenDoor();

            while (Vector3.Distance(saboteurCapsule.transform.position, capsuleSpawnPoint.position) > 0.05f)
            {
                saboteurCapsule.transform.position = Vector3.MoveTowards(
                    saboteurCapsule.transform.position,
                    capsuleSpawnPoint.position,
                    capsuleMoveSpeed * Time.deltaTime
                );

                Vector3 backDir = capsuleSpawnPoint.position - saboteurCapsule.transform.position;
                backDir.y = 0f;
                if (backDir.sqrMagnitude > 0.001f)
                {
                    saboteurCapsule.transform.rotation = Quaternion.LookRotation(backDir);
                }

                yield return null;
            }

            saboteurCapsule.SetActive(false);
            if (exitDoor != null) exitDoor.CloseDoor();

            if (companionCamera != null)
            {
                companionCamera.ClearLookTargetOverride();
            }

            yield return flightCoroutine;
        }

        if (camTransform != null && mainCamera != null)
        {
            Quaternion startLocalRot = camTransform.localRotation;
            float startFov = mainCamera.fieldOfView;
            float elapsed = 0f;

            while (elapsed < cameraTransitionDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / cameraTransitionDuration);
                camTransform.localRotation = Quaternion.Slerp(startLocalRot, originalLocalRot, t);
                mainCamera.fieldOfView = Mathf.Lerp(startFov, originalFov, t);
                yield return null;
            }

            camTransform.localRotation = originalLocalRot;
            mainCamera.fieldOfView = originalFov;
        }

        if (playerCargoController != null)
        {
            playerCargoController.RestoreHoldOffset();
        }

        SetPlayerControl(true);

        // Play sabotage reaction dialogue after the saboteur has left and FOV is restored
        string sabotageDialogueId = sabotageCount == 1 ? firstSabotageDialogueId : secondSabotageDialogueId;
        if (!string.IsNullOrWhiteSpace(sabotageDialogueId) && CompanionDialogueManager.Instance != null)
        {
            while (CompanionDialogueManager.Instance.IsDialogueActive)
            {
                yield return null;
            }

            bool dialogueDone = false;
            bool started = CompanionDialogueManager.Instance.StartDialogue(sabotageDialogueId, () => dialogueDone = true);
            if (started)
            {
                yield return new WaitUntil(() => dialogueDone);
            }
        }

        cutsceneRunning = false;
    }

    private void FocusCameraOnTarget(Transform camTransform, Vector3 targetPos, float targetFov)
    {
        if (camTransform == null || mainCamera == null) return;

        Vector3 dir = (targetPos - camTransform.position).normalized;
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir);
            camTransform.rotation = Quaternion.Slerp(camTransform.rotation, targetRot, Time.deltaTime * 8f);
        }

        mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, targetFov, Time.deltaTime * 6f);
    }

    private IEnumerator FlyCargoToDropZone(CargoItem cargo)
    {
        if (cargo == null || dropZonePoint == null) yield break;

        Vector3 startPos = cargo.transform.position;
        Vector3 endPos = dropZonePoint.position;
        endPos.y += cargo.GetHalfHeight();

        float elapsed = 0f;
        while (elapsed < cubeFlightDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / cubeFlightDuration);

            Vector3 pos = Vector3.Lerp(startPos, endPos, t);
            pos.y += Mathf.Sin(t * Mathf.PI) * cubeFlightArcHeight;

            cargo.transform.position = pos;
            cargo.transform.Rotate(Vector3.one * (180f * Time.deltaTime));
            yield return null;
        }

        cargo.transform.position = endPos;
        cargo.transform.rotation = Quaternion.identity;
        cargo.SetHeldState(false);
    }

    private void SetPlayerControl(bool enabledState)
    {
        if (playerCargoController != null)
        {
            playerCargoController.SetInputLocked(!enabledState);
        }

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

    private void TriggerPathEvent(Quest3PathEvent pathEvent)
    {
        if (pathEvent == null) return;

        SetObjectsActive(pathEvent.blockersToEnable, true);
        SetObjectsActive(pathEvent.blockersToDisable, false);

        if (pathEvent.pathsToFadeOut != null && pathEvent.pathsToFadeOut.Length > 0)
        {
            StartCoroutine(FadeRenderers(pathEvent.pathsToFadeOut, 1f, 0f, true));
        }

        if (pathEvent.pathsToFadeIn != null && pathEvent.pathsToFadeIn.Length > 0)
        {
            StartCoroutine(FadeRenderers(pathEvent.pathsToFadeIn, 0f, 1f, false));
        }
    }

    private IEnumerator FadeRenderers(Renderer[] renderers, float startAlpha, float endAlpha, bool disableAtEnd)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].gameObject.SetActive(true);
                SetAlpha(renderers[i], startAlpha);
            }
        }

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(startAlpha, endAlpha, Mathf.Clamp01(elapsed / fadeDuration));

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
                if (disableAtEnd) renderers[i].gameObject.SetActive(false);
            }
        }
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

    private void SetupBeamLine()
    {
        beamLine = GetComponent<LineRenderer>();
        if (beamLine == null)
        {
            beamLine = gameObject.AddComponent<LineRenderer>();
        }

        beamLine.positionCount = 2;
        beamLine.startWidth = beamWidth;
        beamLine.endWidth = beamWidth;
        beamLine.useWorldSpace = true;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            Material mat = new Material(shader);
            mat.color = beamColor;
            beamLine.material = mat;
        }

        beamLine.startColor = beamColor;
        beamLine.endColor = beamColor;
        beamLine.enabled = false;
    }

    private void ResetQuestState()
    {
        entryTriggered = false;
        phase1Completed = false;
        phase2Completed = false;
        dropZonePathOpened = false;
        cutsceneRunning = false;
        sabotageCount = 0;

        if (companionCamera != null) companionCamera.ClearLookTargetOverride();

        HideCheckpointVisual(entryCheckpoint);
        HideCheckpointVisual(bridgeCheckpoint);

        if (saboteurCapsule != null) saboteurCapsule.SetActive(false);
        if (beamLine != null) beamLine.enabled = false;

        SetSlotsActive(places1Slots, true);
        SetSlotsActive(places2Slots, false);

        ResetPathEvent(event1_EnterRoom);
        ResetPathEvent(event2_FirstDeliveryDone);
        ResetPathEvent(event3_BridgeSabotage);
        ResetPathEvent(event4_FinalDeliveryDone);

        if (playerCargoController != null)
        {
            playerCargoController.RestoreHoldOffset();
        }
    }

    private void ResetPathEvent(Quest3PathEvent pathEvent)
    {
        if (pathEvent == null) return;

        DisableRenderers(pathEvent.blockersToEnable);
        DisableRenderers(pathEvent.blockersToDisable);

        SetObjectsActive(pathEvent.blockersToEnable, false);
        SetObjectsActive(pathEvent.blockersToDisable, true);

        if (pathEvent.pathsToFadeIn != null)
        {
            for (int i = 0; i < pathEvent.pathsToFadeIn.Length; i++)
            {
                if (pathEvent.pathsToFadeIn[i] != null)
                {
                    pathEvent.pathsToFadeIn[i].gameObject.SetActive(false);
                }
            }
        }
    }

    private void HideCheckpointVisual(Transform cp)
    {
        if (cp == null) return;

        MeshRenderer rend = cp.GetComponent<MeshRenderer>();
        if (rend != null) rend.enabled = false;

        Collider col = cp.GetComponent<Collider>();
        if (col != null) col.enabled = false;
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

    private bool IsSlotInArray(CargoSlot target, CargoSlot[] slots)
    {
        if (slots == null) return false;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == target) return true;
        }
        return false;
    }

    private bool AreAllSlotsOccupied(CargoSlot[] slots)
    {
        if (slots == null || slots.Length == 0) return false;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null || !slots[i].IsOccupied) return false;
        }
        return true;
    }

    private void SetSlotsActive(CargoSlot[] slots, bool active)
    {
        if (slots == null) return;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null) slots[i].SetSlotActive(active);
        }
    }
}