using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

public class Quest9Manager : MonoBehaviour
{
    private enum Quest9State
    {
        WaitingForCircleStart,
        WaitingForShot,
        FakeEscapeOpen,
        WaitingForCircleReturn,
        RedPathRevealing,
        InnocentKilledResetting,
        Completed
    }

    [Header("Player References")]
    [SerializeField] private PlayerNavController playerNavController;
    [SerializeField] private NavMeshAgent playerAgent;
    [SerializeField] private PlayerInventoryWeapon playerWeapon;
    [SerializeField] private Transform playerCameraTransform;
    [SerializeField] private CompanionCameraController companionCamera;

    [Header("Companion Dialogues")]
    [SerializeField] private string killOrderDialogueId = "Quest9_KillOrder";
    [SerializeField] private string glitchSpottedDialogueId = "Quest9_GlitchSpotted";
    [SerializeField] private string trapDialogueId = "Quest9_Trap";
    [SerializeField] private float glitchLookAngle = 45f;
    [SerializeField] private float glitchCheckDelayAfterShot = 0.35f;

    [Header("Checkpoints & Respawn")]
    [SerializeField] private Transform circleCheckpoint;
    [SerializeField] private Transform blueTrapCheckpoint;
    [SerializeField] private Transform restartPoint;
    [SerializeField] private float circleTriggerRadius = 1.6f;
    [SerializeField] private float trapTriggerRadius = 1.6f;

    [Header("Innocent Target")]
    [SerializeField] private Quest9Innocent innocentTarget;
    [SerializeField] private float innocentKillRestartDelay = 3f;
    [SerializeField] private float innocentFailSoundDelay = 0.35f;

    [Header("Blue Path & Blockers")]
    [SerializeField] private GameObject initialBlueBlocker;
    [SerializeField] private GameObject blueTrapBlocker;
    [SerializeField] private GameObject[] blueContinuePathVisuals; // Blue path pieces after the circle
    [SerializeField] private GameObject blueTrapHideVisual; // Single piece hidden when the trap triggers

    [Header("Red Escape Path & Secret Gate")]
    [SerializeField] private GameObject redPathBlocker;
    [SerializeField] private GameObject[] redPathVisualRoots; // Drag Navmesh/Visual/Red here
    [SerializeField] private GameObject[] gateAndShadowObjects; // Gate, Shadow, Shadow (1), Shadow (2)
    [SerializeField] private float redPathFadeDuration = 8f;
    [SerializeField] private float redBlockerOpenDelay = 5f;

    [Header("Optional Warning Text")]
    [SerializeField] private GameObject optionalWarningText;
    [SerializeField] private bool hideWarningTextUntilTrap = true;

    [Header("Editor-Only Visuals")]
    [SerializeField] private GameObject[] extraHideRenderersOnStart;

    private class RedMatEntry
    {
        public Renderer renderer;
        public Material material;
        public Color originalColor;
        public bool wasOpaque;
    }

    private Quest9State state = Quest9State.WaitingForCircleStart;
    private readonly List<RedMatEntry> redMatEntries = new List<RedMatEntry>();
    private Coroutine redRevealRoutine;
    private Coroutine resetRoutine;
    private float circleCooldownTimer = 0f;
    private bool hasSpottedGlitchPath = false;
    private float glitchLookDelayTimer = 0f;

    [System.Obsolete]
    void Start()
    {
        if (playerAgent == null && playerNavController != null)
        {
            playerAgent = playerNavController.GetComponent<NavMeshAgent>();
        }

        if (playerWeapon == null && playerNavController != null)
        {
            playerWeapon = playerNavController.GetComponent<PlayerInventoryWeapon>();
        }

        if (playerCameraTransform == null && Camera.main != null)
        {
            playerCameraTransform = Camera.main.transform;
        }

        if (companionCamera == null)
        {
            companionCamera = FindFirstObjectByType<CompanionCameraController>();
        }

        if (playerWeapon != null)
        {
            playerWeapon.OnWeaponFired += HandleWeaponFired;
        }

        if (innocentTarget != null)
        {
            innocentTarget.OnInnocentShot += HandleInnocentShot;
        }

        CacheRedPathMaterials();
        HideEditorOnlyVisuals();
        ResetQuestToInitialState();
    }

    void OnDestroy()
    {
        if (playerWeapon != null)
        {
            playerWeapon.OnWeaponFired -= HandleWeaponFired;
        }

        if (innocentTarget != null)
        {
            innocentTarget.OnInnocentShot -= HandleInnocentShot;
        }
    }

    private void CacheRedPathMaterials()
    {
        redMatEntries.Clear();
        if (redPathVisualRoots == null) return;

        foreach (GameObject root in redPathVisualRoots)
        {
            if (root == null) continue;

            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            foreach (MeshRenderer mr in renderers)
            {
                Material mat = mr.material;
                Color origColor = Color.red;
                if (mat.HasProperty("_BaseColor")) origColor = mat.GetColor("_BaseColor");
                else if (mat.HasProperty("_Color")) origColor = mat.GetColor("_Color");

                bool isOpaque = !mat.HasProperty("_Surface") || mat.GetFloat("_Surface") < 0.5f;

                redMatEntries.Add(new RedMatEntry
                {
                    renderer = mr,
                    material = mat,
                    originalColor = origColor,
                    wasOpaque = isOpaque
                });
            }
        }
    }

    private void HideEditorOnlyVisuals()
    {
        DisableMeshRenderers(transform.Find("Blockers"));
        DisableMeshRenderers(transform.Find("CheckPoints"));
        DisableMeshRenderers(restartPoint);

        if (initialBlueBlocker != null) DisableMeshRenderers(initialBlueBlocker.transform);
        if (blueTrapBlocker != null) DisableMeshRenderers(blueTrapBlocker.transform);
        if (redPathBlocker != null) DisableMeshRenderers(redPathBlocker.transform);
        DisableMeshRenderers(circleCheckpoint);
        DisableMeshRenderers(blueTrapCheckpoint);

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

    private void ResetQuestToInitialState()
    {
        if (redRevealRoutine != null)
        {
            StopCoroutine(redRevealRoutine);
            redRevealRoutine = null;
        }

        if (companionCamera != null)
        {
            companionCamera.SetAngryMode(false);
        }

        hasSpottedGlitchPath = false;
        glitchLookDelayTimer = 0f;

        if (innocentTarget != null)
        {
            innocentTarget.ResetInnocent();
            innocentTarget.gameObject.SetActive(false);
        }

        if (initialBlueBlocker != null) initialBlueBlocker.SetActive(true);
        if (blueTrapBlocker != null) blueTrapBlocker.SetActive(false);
        if (redPathBlocker != null) redPathBlocker.SetActive(true);

        if (blueContinuePathVisuals != null)
        {
            foreach (GameObject visual in blueContinuePathVisuals)
            {
                if (visual != null) visual.SetActive(false);
            }
        }

        if (blueTrapHideVisual != null)
        {
            blueTrapHideVisual.SetActive(false);
        }

        if (gateAndShadowObjects != null)
        {
            foreach (GameObject obj in gateAndShadowObjects)
            {
                if (obj != null) obj.SetActive(true);
            }
        }

        if (optionalWarningText != null && hideWarningTextUntilTrap)
        {
            optionalWarningText.SetActive(false);
        }

        SetRedPathAlpha(0f, false);

        state = Quest9State.WaitingForCircleStart;
    }

    void Update()
    {
        if (circleCooldownTimer > 0f)
        {
            circleCooldownTimer -= Time.deltaTime;
        }

        if (glitchLookDelayTimer > 0f)
        {
            glitchLookDelayTimer -= Time.deltaTime;
        }

        if (playerNavController == null) return;
        if (CompanionDialogueManager.Instance != null && CompanionDialogueManager.Instance.IsDialogueActive) return;

        Vector3 playerPos = playerNavController.transform.position;

        switch (state)
        {
            case Quest9State.WaitingForCircleStart:
                if (circleCooldownTimer <= 0f && circleCheckpoint != null &&
                    GetXZDistance(playerPos, circleCheckpoint.position) <= circleTriggerRadius)
                {
                    StartInnocentPhase();
                }
                break;

            case Quest9State.FakeEscapeOpen:
                if (!hasSpottedGlitchPath && glitchLookDelayTimer <= 0f && IsLookingTowardsPlusZ())
                {
                    hasSpottedGlitchPath = true;
                    StartCoroutine(PlayDialogueRoutine(glitchSpottedDialogueId, false));
                }

                if (blueTrapCheckpoint != null &&
                    GetXZDistance(playerPos, blueTrapCheckpoint.position) <= trapTriggerRadius)
                {
                    TriggerBluePathTrap();
                }
                break;

            case Quest9State.WaitingForCircleReturn:
                if (circleCheckpoint != null &&
                    GetXZDistance(playerPos, circleCheckpoint.position) <= circleTriggerRadius)
                {
                    StartRedPathReveal();
                }
                break;
        }
    }

    private bool IsLookingTowardsPlusZ()
    {
        if (playerCameraTransform == null) return false;

        Vector3 flatForward = playerCameraTransform.forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.001f) return false;

        flatForward.Normalize();
        return Vector3.Angle(flatForward, Vector3.forward) <= glitchLookAngle;
    }

    private IEnumerator PlayDialogueRoutine(string dialogueId, bool temporaryAngryMode)
    {
        if (string.IsNullOrWhiteSpace(dialogueId) || CompanionDialogueManager.Instance == null)
        {
            yield break;
        }

        while (CompanionDialogueManager.Instance.IsDialogueActive)
        {
            yield return null;
        }

        if (temporaryAngryMode && companionCamera != null)
        {
            companionCamera.SetAngryMode(true);
        }

        bool done = false;
        bool started = CompanionDialogueManager.Instance.StartDialogue(dialogueId, () => done = true);
        if (started)
        {
            yield return new WaitUntil(() => done);
        }

        if (temporaryAngryMode && companionCamera != null)
        {
            companionCamera.SetAngryMode(false);
        }
    }

    private void StartInnocentPhase()
    {
        state = Quest9State.WaitingForShot;

        if (innocentTarget != null)
        {
            innocentTarget.gameObject.SetActive(true);
        }

        StartCoroutine(PlayDialogueRoutine(killOrderDialogueId, false));
    }

    private void HandleWeaponFired(IShootableTarget hitTarget)
    {
        if (state != Quest9State.WaitingForShot) return;

        // If the player hit the innocent target, HandleInnocentShot handles the failure
        if (innocentTarget != null && ReferenceEquals(hitTarget, innocentTarget))
        {
            return;
        }

        // Player fired elsewhere: system glitches and opens the blue path ahead
        state = Quest9State.FakeEscapeOpen;
        hasSpottedGlitchPath = false;
        glitchLookDelayTimer = glitchCheckDelayAfterShot;

        if (initialBlueBlocker != null)
        {
            initialBlueBlocker.SetActive(false);
        }

        if (blueContinuePathVisuals != null)
        {
            foreach (GameObject visual in blueContinuePathVisuals)
            {
                if (visual != null) visual.SetActive(true);
            }
        }

        if (blueTrapHideVisual != null)
        {
            blueTrapHideVisual.SetActive(true);
        }
    }

    private void TriggerBluePathTrap()
    {
        state = Quest9State.WaitingForCircleReturn;

        if (blueTrapBlocker != null)
        {
            blueTrapBlocker.SetActive(true);
        }

        if (blueTrapHideVisual != null)
        {
            blueTrapHideVisual.SetActive(false);
        }

        if (optionalWarningText != null)
        {
            optionalWarningText.SetActive(true);
        }

        // Companion briefly turns angry (red LED) during this warning, then returns to green
        StartCoroutine(PlayDialogueRoutine(trapDialogueId, true));
    }

    private void StartRedPathReveal()
    {
        state = Quest9State.RedPathRevealing;
        redRevealRoutine = StartCoroutine(RevealRedPathRoutine());
    }

    private IEnumerator RevealRedPathRoutine()
    {
        SetRedPathAlpha(0f, true);

        float totalDuration = Mathf.Max(redPathFadeDuration, redBlockerOpenDelay);
        float elapsed = 0f;
        bool secretPathOpened = false;

        while (elapsed < totalDuration)
        {
            elapsed += Time.deltaTime;

            float fadeT = redPathFadeDuration > 0.001f ? Mathf.Clamp01(elapsed / redPathFadeDuration) : 1f;
            SetRedPathAlpha(fadeT, true);

            if (!secretPathOpened && elapsed >= redBlockerOpenDelay)
            {
                secretPathOpened = true;
                OpenSecretRedGate();
            }

            yield return null;
        }

        if (!secretPathOpened)
        {
            OpenSecretRedGate();
        }

        FinalizeRedPathOpaque();
        redRevealRoutine = null;
        state = Quest9State.Completed;
    }

    private void OpenSecretRedGate()
    {
        if (redPathBlocker != null)
        {
            redPathBlocker.SetActive(false);
        }

        if (gateAndShadowObjects != null)
        {
            foreach (GameObject obj in gateAndShadowObjects)
            {
                if (obj != null) obj.SetActive(false);
            }
        }
    }

    private void HandleInnocentShot()
    {
        if (state == Quest9State.WaitingForCircleStart || state == Quest9State.InnocentKilledResetting)
        {
            return;
        }

        if (redRevealRoutine != null)
        {
            StopCoroutine(redRevealRoutine);
            redRevealRoutine = null;
        }

        if (resetRoutine != null)
        {
            StopCoroutine(resetRoutine);
        }

        resetRoutine = StartCoroutine(InnocentKilledResetRoutine());
    }

    private IEnumerator InnocentKilledResetRoutine()
    {
        state = Quest9State.InnocentKilledResetting;

        float soundDelay = Mathf.Clamp(innocentFailSoundDelay, 0f, innocentKillRestartDelay);
        if (soundDelay > 0f)
        {
            yield return new WaitForSeconds(soundDelay);
        }

        SFXManager.Instance?.PlayInnocentFail();

        float remainingDelay = innocentKillRestartDelay - soundDelay;
        if (remainingDelay > 0f)
        {
            yield return new WaitForSeconds(remainingDelay);
        }

        // Teleport player back to RestartPoint and reset the entire quest
        if (playerNavController != null) playerNavController.enabled = false;
        if (playerAgent != null) playerAgent.enabled = false;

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

        ResetQuestToInitialState();

        if (playerNavController != null) playerNavController.enabled = true;

        circleCooldownTimer = 0.5f;
        resetRoutine = null;
    }

    private void SetRedPathAlpha(float normalizedAlpha, bool renderersVisible)
    {
        foreach (RedMatEntry entry in redMatEntries)
        {
            if (entry.renderer == null || entry.material == null) continue;

            entry.renderer.enabled = renderersVisible;
            MakeMaterialTransparent(entry.material);

            Color c = entry.originalColor;
            c.a = entry.originalColor.a * Mathf.Clamp01(normalizedAlpha);

            if (entry.material.HasProperty("_BaseColor")) entry.material.SetColor("_BaseColor", c);
            if (entry.material.HasProperty("_Color")) entry.material.SetColor("_Color", c);
        }
    }

    private void FinalizeRedPathOpaque()
    {
        foreach (RedMatEntry entry in redMatEntries)
        {
            if (entry.renderer == null || entry.material == null) continue;

            entry.renderer.enabled = true;

            if (entry.wasOpaque)
            {
                MakeMaterialOpaque(entry.material);
            }

            if (entry.material.HasProperty("_BaseColor")) entry.material.SetColor("_BaseColor", entry.originalColor);
            if (entry.material.HasProperty("_Color")) entry.material.SetColor("_Color", entry.originalColor);
        }
    }

    private void MakeMaterialTransparent(Material mat)
    {
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);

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

        mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Geometry;
    }

    private float GetXZDistance(Vector3 a, Vector3 b)
    {
        return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }
}