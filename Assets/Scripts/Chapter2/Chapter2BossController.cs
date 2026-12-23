using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using TMPro;

public class Chapter2BossController : MonoBehaviour
{
    public enum BossState
    {
        Inactive,
        IntroApproaching,
        CombatActive,
        DefeatedSequence
    }

    [Header("Boss Health & Phases")]
    [SerializeField] private float maxHealth = 900f;
    [SerializeField] private float phase1AttackInterval = 6.5f;
    [SerializeField] private float phase2AttackInterval = 4.8f;
    [SerializeField] private float phase3AttackInterval = 3.8f;
    [SerializeField] private float phase1VulnerableDuration = 3.0f;
    [SerializeField] private float phase2VulnerableDuration = 1.8f;
    [SerializeField] private float phase3VulnerableDuration = 1.2f;
    [SerializeField] private float laserChargeDuration = 1.15f;

    [Header("Positioning Relative to Player")]
    [SerializeField] private Vector3 combatLocalOffset = new Vector3(0f, 7.2f, 22.0f);
    [SerializeField] private Vector3 pathBreakLocalOffset = new Vector3(0f, 4.2f, 23.5f);
    [SerializeField] private float followSmoothSpeed = 6.5f;

    [Header("Phase Laser Colors")]
    [SerializeField] private Color phase1Color = new Color(1f, 0.36f, 0.08f, 1f);     // Orange-Red
    [SerializeField] private Color phase2Color = new Color(0.85f, 0.05f, 0.12f, 1f);  // Deep Crimson
    [SerializeField] private Color phase3Color = new Color(0.68f, 0.14f, 1f, 1f);     // Purple
    [SerializeField] private Color deathBeamColor = new Color(0.42f, 0.04f, 0.78f, 1f); // Dark Purple
    [SerializeField] private Color trackBreakLaserColor = new Color(0.95f, 0.04f, 0.12f, 1f); // Deep Crimson
    [SerializeField] private float trackBreakChargeDuration = 0.85f;

    [Header("Companion Head & Shield")]
    [SerializeField] private GameObject companionHeadPrefab;
    [SerializeField] private Vector3 headLocalOffset = new Vector3(0f, 3.1f, 0f);
    [SerializeField] private Vector3 headLocalEuler = Vector3.zero;
    [SerializeField] private float headScale = 1.6f;
    [SerializeField] private float shieldRadius = 2.4f;
    [SerializeField] private Color shieldFlashColor = new Color(0.25f, 0.82f, 1f, 0.42f);
    [SerializeField] private float shieldFlashDuration = 0.35f;

    public BossState State { get; private set; } = BossState.Inactive;
    public int CurrentPhase { get; private set; } = 1;
    public bool IsVulnerable { get; private set; } = false;
    public bool IsInPathBreakStance { get; private set; } = false;

    public event Action<int> OnPhaseChanged;
    public event Action OnPlayerHitByLaser;
    public event Action OnBossDefeatedAndFloorCollapse;

    private Transform playerTransform;
    private Func<Vector3> getPathForwardFunc;
    private Func<bool> isPlayerDodgingFunc;

    private float currentHealth;
    private float attackTimer;
    private float vulnerableTimer;
    private float currentArmorOpenValue = 0f;

    // Visuals
    private GameObject bossRoot;
    private Transform coreTransform;
    private Transform armorRingRoot;
    private readonly List<Transform> armorPlates = new List<Transform>();
    private readonly List<Vector3> closedPlateOffsets = new List<Vector3>();
    private readonly List<Vector3> openPlateOffsets = new List<Vector3>();
    private BossWeakPointCore weakPointCore;
    private LineRenderer laserLine;
    private Material laserMat;
    private Material coreEyeMat;
    private Material armorMat;
    private Material armorAccentMat;
    private readonly List<Material> headGlowMaterials = new List<Material>();
    private Material headLedMaterial;
    private float headLedTimer = 0f;
    private readonly List<UnityEngine.Object> runtimeAssets = new List<UnityEngine.Object>();

    // HUD
    private GameObject bossHudCanvas;
    private Image healthFillImage;
    private TMP_Text bossTitleText;
    private TMP_Text vulnerableHintText;
    private TMP_Text bossDialogueText;
    private GameObject bossDialoguePanel;

    private Coroutine activeSequenceRoutine;
    private Coroutine activeLaserRoutine;
    private Coroutine activeTrackBreakRoutine;
    private Coroutine coreFlashRoutine;

    public void Initialize(Transform player, Func<Vector3> pathForwardProvider, Func<bool> playerDodgingProvider)
    {
        playerTransform = player;
        getPathForwardFunc = pathForwardProvider;
        isPlayerDodgingFunc = playerDodgingProvider;

        if (bossRoot == null)
        {
            BuildBossVisuals();
        }

        if (bossHudCanvas == null)
        {
            BuildBossHUD();
        }

        bossRoot.SetActive(false);
        bossHudCanvas.SetActive(false);
    }

    public void StartBossIntro(int startPhase = 1)
    {
        if (bossRoot == null) return;

        StopAllBossCoroutines();

        CurrentPhase = Mathf.Clamp(startPhase, 1, 3);
        currentHealth = GetPhaseStartHealth(CurrentPhase);
        IsVulnerable = false;
        IsInPathBreakStance = false;

        bossRoot.SetActive(true);
        bossHudCanvas.SetActive(true);
        SyncedMusicPlayer.Instance?.SetMusicMode(MusicMode.BossPhase3);
        UpdatePhaseVisualColors();
        RefreshBossHUD();

        if (startPhase == 1)
        {
            activeSequenceRoutine = StartCoroutine(IntroSequenceRoutine());
        }
        else
        {
            State = BossState.CombatActive;
            PositionImmediatelyAtCombatOffset();
            SetArmorOpenAmount(0f);
            attackTimer = 2.0f;
            if (bossDialoguePanel != null) bossDialoguePanel.SetActive(false);
        }
    }

    public void ResetToPhaseCheckpoint(int phase)
    {
        StopAllBossCoroutines();
        if (laserLine != null) laserLine.enabled = false;

        CurrentPhase = Mathf.Clamp(phase, 1, 3);
        currentHealth = GetPhaseStartHealth(CurrentPhase);
        IsVulnerable = false;
        IsInPathBreakStance = false;
        State = BossState.CombatActive;

        if (coreTransform != null) coreTransform.localScale = Vector3.one * 1.75f;
        UpdatePhaseVisualColors();
        SetArmorOpenAmount(0f);
        PositionImmediatelyAtCombatOffset();
        RefreshBossHUD();
        attackTimer = 2.4f;
    }

    public void SetPathBreakStance(bool active)
    {
        IsInPathBreakStance = active;
    }

    public void FireTrackBreakLaser(Vector3 targetWorldPoint, Action onImpact = null)
    {
        if (State != BossState.CombatActive || laserLine == null)
        {
            onImpact?.Invoke();
            return;
        }

        // Cancel any ongoing player-targeting laser so two beams never overlap
        if (activeLaserRoutine != null)
        {
            StopCoroutine(activeLaserRoutine);
            activeLaserRoutine = null;
        }

        if (activeTrackBreakRoutine != null)
        {
            StopCoroutine(activeTrackBreakRoutine);
            activeTrackBreakRoutine = null;
        }

        activeTrackBreakRoutine = StartCoroutine(TrackBreakLaserRoutine(targetWorldPoint, onImpact));
    }

    public void StopBoss()
    {
        StopAllBossCoroutines();
        State = BossState.Inactive;
        IsVulnerable = false;
        if (laserLine != null) laserLine.enabled = false;
        if (bossRoot != null) bossRoot.SetActive(false);
        if (bossHudCanvas != null) bossHudCanvas.SetActive(false);
    }

    private void StopAllBossCoroutines()
    {
        if (activeSequenceRoutine != null) { StopCoroutine(activeSequenceRoutine); activeSequenceRoutine = null; }
        if (activeLaserRoutine != null) { StopCoroutine(activeLaserRoutine); activeLaserRoutine = null; }
        if (activeTrackBreakRoutine != null) { StopCoroutine(activeTrackBreakRoutine); activeTrackBreakRoutine = null; }
        if (coreFlashRoutine != null) { StopCoroutine(coreFlashRoutine); coreFlashRoutine = null; }
        StopAllCoroutines();
    }

    private IEnumerator IntroSequenceRoutine()
    {
        State = BossState.IntroApproaching;
        SFXManager.Instance?.PlayCubeDrop();

        SetArmorOpenAmount(2.8f); // Armor plates start scattered wide
        CompanionDialogueManager.Instance?.StartAutoDialogue("Ch2_Part3Intro", 1.8f, true);

        // Stage 1: Swoop past player's right shoulder from behind into front view
        float elapsed = 0f;
        const float sweepDuration = 2.0f;
        while (elapsed < sweepDuration)
        {
            if (Time.timeScale > 0f && !PauseMenuController.IsPaused)
                elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / sweepDuration);
            float smooth = Mathf.SmoothStep(0f, 1f, t);

            Vector3 fwd = GetForward();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            Vector3 p0 = playerTransform.position - fwd * 12f + right * 4.5f + Vector3.up * 3.5f;
            Vector3 p1 = playerTransform.position + fwd * 4f + right * 7.5f + Vector3.up * 6.5f;
            Vector3 p2 = playerTransform.position + fwd * 15f + Vector3.up * 5.8f;

            Vector3 pos = Mathf.Pow(1f - smooth, 2f) * p0
                        + 2f * (1f - smooth) * smooth * p1
                        + Mathf.Pow(smooth, 2f) * p2;

            bossRoot.transform.position = pos;
            bossRoot.transform.LookAt(playerTransform.position + Vector3.up * 1.4f);
            yield return null;
        }

        // Stage 2: Magnetically lock armor plates while pulling back to combat offset
        SFXManager.Instance?.PlayCubeDrop();
        elapsed = 0f;
        const float assembleDuration = 1.6f;
        while (elapsed < assembleDuration)
        {
            if (Time.timeScale > 0f && !PauseMenuController.IsPaused)
                elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / assembleDuration);
            float smooth = Mathf.SmoothStep(0f, 1f, t);

            Vector3 closeHover = playerTransform.position + GetForward() * 15f + Vector3.up * 5.8f;
            Vector3 combatPos = GetDesiredBossWorldPos();

            bossRoot.transform.position = Vector3.Lerp(closeHover, combatPos, smooth);
            SetArmorOpenAmount(Mathf.Lerp(2.8f, 0f, smooth));
            bossRoot.transform.LookAt(playerTransform.position + Vector3.up * 1.4f);
            yield return null;
        }

        SetArmorOpenAmount(0f);
        State = BossState.CombatActive;
        attackTimer = 2.0f;
        activeSequenceRoutine = null;
    }

    void Update()
    {
        if (State == BossState.Inactive || PauseMenuController.IsPaused || playerTransform == null) return;
        UpdateHeadStatusLed();

        if (armorRingRoot != null)
        {
            float spinSpeed = IsVulnerable ? 120f : (CurrentPhase == 3 ? 85f : 42f);
            armorRingRoot.Rotate(Vector3.forward, spinSpeed * Time.deltaTime, Space.Self);
        }

        if (State != BossState.CombatActive) return;

        Vector3 desiredPos = GetDesiredBossWorldPos();
        desiredPos.y += Mathf.Sin(Time.time * 2.2f) * 0.45f;
        bossRoot.transform.position = Vector3.Lerp(bossRoot.transform.position, desiredPos, Time.deltaTime * followSmoothSpeed);
        bossRoot.transform.LookAt(playerTransform.position + Vector3.up * 1.3f);

        if (IsVulnerable)
        {
            vulnerableTimer -= Time.deltaTime;
            SetArmorOpenAmount(Mathf.Lerp(currentArmorOpenValue, 1f, Time.deltaTime * 8f));

            if (vulnerableTimer <= 0f)
            {
                IsVulnerable = false;
                attackTimer = GetAttackIntervalForPhase(CurrentPhase);
                RefreshBossHUD();
            }
        }
        else
        {
            SetArmorOpenAmount(Mathf.Lerp(currentArmorOpenValue, 0f, Time.deltaTime * 8f));

            bool isTalking = CompanionDialogueManager.Instance != null && CompanionDialogueManager.Instance.IsDialogueActive;
            if (!isTalking && activeLaserRoutine == null && activeTrackBreakRoutine == null)
            {
                attackTimer -= Time.deltaTime;
                if (attackTimer <= 0f)
                {
                    activeLaserRoutine = StartCoroutine(LaserAttackRoutine());
                }
            }
        }
    }

    private IEnumerator LaserAttackRoutine()
    {
        Color phaseCol = GetPhaseColor(CurrentPhase);
        SetLaserColor(phaseCol);

        // 1. Telegraph / Charge thin targeting beam (unscaled time so slow-mo doesn't desync dodge timing)
        SFXManager.Instance?.PlayBossLaserCharge();
        laserLine.enabled = true;

        float elapsed = 0f;
        while (elapsed < laserChargeDuration)
        {
            if (Time.timeScale > 0f && !PauseMenuController.IsPaused)
            {
                elapsed += Time.unscaledDeltaTime;
            }

            float t = Mathf.Clamp01(elapsed / laserChargeDuration);
            float pulse = Mathf.Lerp(0.05f, 0.14f, t) * (0.8f + 0.4f * Mathf.Sin(Time.unscaledTime * 32f));
            laserLine.startWidth = pulse;
            laserLine.endWidth = pulse;
            laserLine.SetPosition(0, coreTransform.position);
            laserLine.SetPosition(1, playerTransform.position + Vector3.up * 1.15f);
            yield return null;
        }

        // 2. Fire thick main laser beam
        SFXManager.Instance?.PlayBossLaserFire();
        laserLine.startWidth = 0.65f;
        laserLine.endWidth = 0.85f;
        laserLine.SetPosition(0, coreTransform.position);
        laserLine.SetPosition(1, playerTransform.position + Vector3.up * 1.15f);

        bool dodged = isPlayerDodgingFunc != null && isPlayerDodgingFunc();
        if (!dodged)
        {
            OnPlayerHitByLaser?.Invoke();
        }

        float fireHold = 0.24f;
        while (fireHold > 0f)
        {
            if (Time.timeScale > 0f && !PauseMenuController.IsPaused)
            {
                fireHold -= Time.unscaledDeltaTime;
            }
            laserLine.SetPosition(0, coreTransform.position);
            laserLine.SetPosition(1, playerTransform.position + Vector3.up * 1.15f);
            yield return null;
        }

        laserLine.enabled = false;
        activeLaserRoutine = null;

        // 3. Open armor plates so player can shoot the exposed core
        if (State == BossState.CombatActive)
        {
            IsVulnerable = true;
            vulnerableTimer = GetVulnerableDurationForPhase(CurrentPhase);
            RefreshBossHUD();
        }
    }

    private IEnumerator TrackBreakLaserRoutine(Vector3 targetPoint, Action onImpact)
    {
        SetLaserColor(trackBreakLaserColor);
        laserLine.enabled = true;
        SFXManager.Instance?.PlayBossLaserCharge();

        // 1. Charge phase: thin pulsing crimson beam locking onto the road/lane
        float elapsed = 0f;
        while (elapsed < trackBreakChargeDuration)
        {
            if (Time.timeScale > 0f && !PauseMenuController.IsPaused)
            {
                elapsed += Time.deltaTime;
            }

            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, trackBreakChargeDuration));
            float pulse = Mathf.Lerp(0.06f, 0.22f, t) * (0.8f + 0.35f * Mathf.Sin(Time.unscaledTime * 36f));
            laserLine.startWidth = pulse;
            laserLine.endWidth = pulse * 1.4f;
            laserLine.SetPosition(0, coreTransform.position);
            laserLine.SetPosition(1, targetPoint);
            yield return null;
        }

        // 2. Impact blast: thick crimson beam + destroy the road/lane right on impact
        SFXManager.Instance?.PlayBossTrackBreak();
        onImpact?.Invoke();

        laserLine.startWidth = 0.85f;
        laserLine.endWidth = 1.35f;

        float hold = 0.32f;
        while (hold > 0f)
        {
            if (Time.timeScale > 0f && !PauseMenuController.IsPaused)
            {
                hold -= Time.unscaledDeltaTime;
            }
            laserLine.SetPosition(0, coreTransform.position);
            laserLine.SetPosition(1, targetPoint);
            yield return null;
        }

        laserLine.enabled = false;
        activeTrackBreakRoutine = null;

        // Give the player a brief breather before the next lethal laser can start
        attackTimer = Mathf.Max(attackTimer, 1.6f);
    }

    public void ApplyCoreDamage(float damage)
    {
        if (State != BossState.CombatActive || !IsVulnerable) return;

        currentHealth = Mathf.Max(0f, currentHealth - damage);
        SFXManager.Instance?.PlayCargoDrop();

        if (coreFlashRoutine != null) StopCoroutine(coreFlashRoutine);
        coreFlashRoutine = StartCoroutine(CoreHitFlashRoutine());

        RefreshBossHUD();

        float phase2Threshold = maxHealth * (2f / 3f);
        float phase3Threshold = maxHealth * (1f / 3f);

        if (currentHealth <= 0f)
        {
            StartCoroutine(DefeatedSequenceRoutine());
        }
        else if (CurrentPhase == 1 && currentHealth <= phase2Threshold)
        {
            CurrentPhase = 2;
            IsVulnerable = false;
            attackTimer = 2.4f;
            UpdatePhaseVisualColors();
            RefreshBossHUD();
            OnPhaseChanged?.Invoke(2);
            CompanionDialogueManager.Instance?.StartAutoDialogue("Ch2_Phase2", 2.0f, true);
        }
        else if (CurrentPhase == 2 && currentHealth <= phase3Threshold)
        {
            CurrentPhase = 3;
            IsVulnerable = false;
            attackTimer = 2.2f;
            UpdatePhaseVisualColors();
            RefreshBossHUD();
            OnPhaseChanged?.Invoke(3);
            CompanionDialogueManager.Instance?.StartAutoDialogue("Ch2_Phase3", 2.0f, true);
        }
    }

    private IEnumerator CoreHitFlashRoutine()
    {
        if (coreEyeMat != null && coreEyeMat.HasProperty("_EmissionColor"))
        {
            coreEyeMat.SetColor("_EmissionColor", Color.white * 5f);
        }
        if (coreTransform != null) coreTransform.localScale = Vector3.one * 2.1f;

        yield return new WaitForSecondsRealtime(0.08f);

        if (coreTransform != null) coreTransform.localScale = Vector3.one * 1.75f;
        UpdatePhaseVisualColors();
        coreFlashRoutine = null;
    }

    private IEnumerator DefeatedSequenceRoutine()
    {
        State = BossState.DefeatedSequence;
        IsVulnerable = false;
        if (activeLaserRoutine != null) { StopCoroutine(activeLaserRoutine); activeLaserRoutine = null; }
        if (activeTrackBreakRoutine != null) { StopCoroutine(activeTrackBreakRoutine); activeTrackBreakRoutine = null; }
        RefreshBossHUD();

        CompanionDialogueManager.Instance?.StartAutoDialogue("Ch2_BossDefeated", 2.2f, true);
        SFXManager.Instance?.PlayBossOverloadDeath();
        SetLaserColor(deathBeamColor);
        laserLine.enabled = true;

        float elapsed = 0f;
        const float overloadDuration = 2.4f;
        while (elapsed < overloadDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / overloadDuration);

            Vector3 desired = GetDesiredBossWorldPos() + UnityEngine.Random.insideUnitSphere * (0.45f * t);
            bossRoot.transform.position = desired;
            bossRoot.transform.LookAt(playerTransform.position);

            laserLine.startWidth = Mathf.Lerp(0.25f, 1.8f, t);
            laserLine.endWidth = Mathf.Lerp(0.4f, 2.6f, t);
            Vector3 missTarget = playerTransform.position + GetForward() * 6f + Vector3.down * 2.5f + UnityEngine.Random.insideUnitSphere * 1.2f;
            laserLine.SetPosition(0, coreTransform.position);
            laserLine.SetPosition(1, missTarget);
            yield return null;
        }

        SFXManager.Instance?.PlayCubeDrop();
        laserLine.enabled = false;
        if (bossDialoguePanel != null) bossDialoguePanel.SetActive(false);

        OnBossDefeatedAndFloorCollapse?.Invoke();
    }

    private Vector3 GetDesiredBossWorldPos()
    {
        Vector3 fwd = GetForward();
        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
        Vector3 offset = IsInPathBreakStance ? pathBreakLocalOffset : combatLocalOffset;
        return playerTransform.position + fwd * offset.z + right * offset.x + Vector3.up * offset.y;
    }

    private void PositionImmediatelyAtCombatOffset()
    {
        if (bossRoot != null && playerTransform != null)
        {
            bossRoot.transform.position = GetDesiredBossWorldPos();
            bossRoot.transform.LookAt(playerTransform.position + Vector3.up * 1.3f);
        }
    }

    private Vector3 GetForward()
    {
        Vector3 f = getPathForwardFunc != null ? getPathForwardFunc() : Vector3.forward;
        f.y = 0f;
        return f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;
    }

    private float GetPhaseStartHealth(int phase)
    {
        if (phase == 2) return maxHealth * (2f / 3f);
        if (phase == 3) return maxHealth * (1f / 3f);
        return maxHealth;
    }

    private float GetAttackIntervalForPhase(int phase)
    {
        if (phase == 2) return phase2AttackInterval;
        if (phase == 3) return phase3AttackInterval;
        return phase1AttackInterval;
    }

    private float GetVulnerableDurationForPhase(int phase)
    {
        if (phase == 2) return phase2VulnerableDuration;
        if (phase == 3) return phase3VulnerableDuration;
        return phase1VulnerableDuration;
    }

    private Color GetPhaseColor(int phase)
    {
        if (phase == 2) return phase2Color;
        if (phase == 3) return phase3Color;
        return phase1Color;
    }

    private void SetArmorOpenAmount(float openAmount)
    {
        currentArmorOpenValue = openAmount;
        for (int i = 0; i < armorPlates.Count; i++)
        {
            if (armorPlates[i] == null) continue;
            armorPlates[i].localPosition = Vector3.LerpUnclamped(closedPlateOffsets[i], openPlateOffsets[i], openAmount);
        }
    }

    private void UpdatePhaseVisualColors()
    {
        Color c = GetPhaseColor(CurrentPhase);
        if (coreEyeMat != null)
        {
            if (coreEyeMat.HasProperty("_BaseColor")) coreEyeMat.SetColor("_BaseColor", c);
            if (coreEyeMat.HasProperty("_EmissionColor")) coreEyeMat.SetColor("_EmissionColor", c * 3.2f);
        }
        if (armorAccentMat != null)
        {
            if (armorAccentMat.HasProperty("_BaseColor")) armorAccentMat.SetColor("_BaseColor", c);
            if (armorAccentMat.HasProperty("_EmissionColor")) armorAccentMat.SetColor("_EmissionColor", c * 2.5f);
        }
        if (healthFillImage != null) healthFillImage.color = c;
        Color headEmission = Color.Lerp(Color.white, c, 0.55f) * 0.05f;
        for (int i = 0; i < headGlowMaterials.Count; i++)
        {
            if (headGlowMaterials[i] != null && headGlowMaterials[i].HasProperty("_EmissionColor"))
            {
                headGlowMaterials[i].SetColor("_EmissionColor", headEmission);
            }
        }
    }

    private void UpdateHeadStatusLed()
    {
        if (headLedMaterial == null) return;

        Color activeColor = State == BossState.DefeatedSequence ? deathBeamColor : GetPhaseColor(CurrentPhase);
        float interval = CurrentPhase == 1 ? 0.38f : (CurrentPhase == 2 ? 0.22f : 0.12f);

        headLedTimer += Time.unscaledDeltaTime;
        float brightness = (Mathf.FloorToInt(headLedTimer / interval) % 2 == 0) ? 1f : 0f;

        Color baseColor = Color.Lerp(activeColor * 0.12f, activeColor, brightness);
        Color emissionColor = activeColor * (3.8f * brightness);

        if (headLedMaterial.HasProperty("_BaseColor")) headLedMaterial.SetColor("_BaseColor", baseColor);
        if (headLedMaterial.HasProperty("_Color")) headLedMaterial.SetColor("_Color", baseColor);
        if (headLedMaterial.HasProperty("_EmissionColor")) headLedMaterial.SetColor("_EmissionColor", emissionColor);
    }

    private void SetLaserColor(Color c)
    {
        if (laserMat == null) return;
        if (laserMat.HasProperty("_BaseColor")) laserMat.SetColor("_BaseColor", c);
        if (laserMat.HasProperty("_Color")) laserMat.SetColor("_Color", c);
    }

    private void ShowDialogue(string text)
    {
        if (bossDialoguePanel != null) bossDialoguePanel.SetActive(true);
        if (bossDialogueText != null) bossDialogueText.text = text;
    }

    private void RefreshBossHUD()
    {
        if (healthFillImage != null)
        {
            float ratio = maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;
            healthFillImage.rectTransform.anchorMax = new Vector2(ratio, 1f);
        }
        if (bossTitleText != null)
        {
            bossTitleText.text = $"COMPANION ENGINE  —  PHASE {CurrentPhase}";
        }
        if (vulnerableHintText != null)
        {
            vulnerableHintText.gameObject.SetActive(IsVulnerable && CurrentPhase == 1);
        }
    }

    private void BuildBossVisuals()
    {
        bossRoot = new GameObject("Chapter2_CompanionBoss");
        bossRoot.transform.SetParent(transform, false);

        armorMat = CreateLitMat(new Color(0.08f, 0.09f, 0.13f, 1f), Color.black, 0f);
        armorAccentMat = CreateLitMat(phase1Color, phase1Color, 2.5f);
        coreEyeMat = CreateLitMat(phase1Color, phase1Color, 3.2f);

        // 1. Original Camera Core (Shootable Weak Point)
        GameObject coreObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        coreObj.name = "BossWeakPointCore";
        coreObj.transform.SetParent(bossRoot.transform, false);
        coreObj.transform.localScale = Vector3.one * 1.75f;
        coreObj.GetComponent<MeshRenderer>().sharedMaterial = coreEyeMat;
        coreTransform = coreObj.transform;

        weakPointCore = coreObj.AddComponent<BossWeakPointCore>();
        weakPointCore.Initialize(this);

        // 2. Orbiting Armor Plates (assembled from Engine Void debris)
        GameObject ringObj = new GameObject("ArmorChassisRing");
        ringObj.transform.SetParent(bossRoot.transform, false);
        armorRingRoot = ringObj.transform;

        const int plateCount = 6;
        for (int i = 0; i < plateCount; i++)
        {
            float angle = (i / (float)plateCount) * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);

            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = $"ArmorPlate_{i}";
            Destroy(plate.GetComponent<Collider>());
            plate.transform.SetParent(armorRingRoot, false);
            plate.transform.localScale = new Vector3(1.15f, 1.85f, 1.35f);
            plate.transform.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg);

            MeshRenderer pr = plate.GetComponent<MeshRenderer>();
            pr.sharedMaterial = armorMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;

            GameObject trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(trim.GetComponent<Collider>());
            trim.transform.SetParent(plate.transform, false);
            trim.transform.localPosition = new Vector3(0f, 0f, -0.52f);
            trim.transform.localScale = new Vector3(0.95f, 0.2f, 0.15f);
            trim.GetComponent<MeshRenderer>().sharedMaterial = armorAccentMat;

            armorPlates.Add(plate.transform);
            closedPlateOffsets.Add(dir * 1.45f + Vector3.forward * 0.25f);
            openPlateOffsets.Add(dir * 3.1f + Vector3.back * 0.4f);
        }

        // 3. Laser LineRenderer
        GameObject laserObj = new GameObject("BossLaserBeam");
        laserObj.transform.SetParent(bossRoot.transform, false);
        laserLine = laserObj.AddComponent<LineRenderer>();
        laserLine.positionCount = 2;
        laserLine.useWorldSpace = true;
        laserLine.enabled = false;

        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlit == null) unlit = Shader.Find("Sprites/Default");
        laserMat = new Material(unlit);
        runtimeAssets.Add(laserMat);
        laserLine.material = laserMat;

        // 4. Companion Camera Head + Connector Neck + Invisible Energy Shield
        BuildCompanionHeadAndShield();
    }

    private void BuildBossHUD()
    {
        bossHudCanvas = new GameObject("BossHUDCanvas");
        Canvas canvas = bossHudCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 65;

        CanvasScaler scaler = bossHudCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Top Boss Health Bar Background
        GameObject barBg = new GameObject("BossHealthBarBG", typeof(RectTransform));
        barBg.transform.SetParent(bossHudCanvas.transform, false);
        RectTransform bgRect = barBg.GetComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0.5f, 1f);
        bgRect.anchorMax = new Vector2(0.5f, 1f);
        bgRect.pivot = new Vector2(0.5f, 1f);
        bgRect.anchoredPosition = new Vector2(0f, -54f);
        bgRect.sizeDelta = new Vector2(660f, 26f);
        barBg.AddComponent<Image>().color = new Color(0.06f, 0.07f, 0.11f, 0.88f);

        // Padded Fill Area (allows clean 0..1 anchorMax scaling without needing a Sprite)
        GameObject fillArea = new GameObject("FillArea", typeof(RectTransform));
        fillArea.transform.SetParent(barBg.transform, false);
        RectTransform areaRect = fillArea.GetComponent<RectTransform>();
        areaRect.anchorMin = Vector2.zero;
        areaRect.anchorMax = Vector2.one;
        areaRect.offsetMin = new Vector2(3f, 3f);
        areaRect.offsetMax = new Vector2(-3f, -3f);

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform));
        fillObj.transform.SetParent(fillArea.transform, false);
        RectTransform fRect = fillObj.GetComponent<RectTransform>();
        fRect.anchorMin = Vector2.zero;
        fRect.anchorMax = Vector2.one;
        fRect.offsetMin = Vector2.zero;
        fRect.offsetMax = Vector2.zero;
        healthFillImage = fillObj.AddComponent<Image>();

        // 2 Phase Divider Ticks (splitting bar into 3 thirds)
        for (int i = 1; i <= 2; i++)
        {
            GameObject tick = new GameObject($"PhaseTick_{i}", typeof(RectTransform));
            tick.transform.SetParent(barBg.transform, false);
            RectTransform tRect = tick.GetComponent<RectTransform>();
            float normX = i / 3f;
            tRect.anchorMin = new Vector2(normX, 0f);
            tRect.anchorMax = new Vector2(normX, 1f);
            tRect.sizeDelta = new Vector2(4f, 0f);
            tick.AddComponent<Image>().color = Color.black;
        }

        bossTitleText = CreateTMP("BossTitle", bossHudCanvas.transform, "COMPANION ENGINE — PHASE 1", 22f, new Vector2(0f, -22f), new Vector2(660f, 30f));
        bossTitleText.fontStyle = FontStyles.Bold;

        vulnerableHintText = CreateTMP("VulnerableHint", bossHudCanvas.transform, "CORE EXPOSED — SHOOT NOW!", 24f, new Vector2(0f, -88f), new Vector2(560f, 32f));
        vulnerableHintText.color = new Color(1f, 0.92f, 0.25f);
        vulnerableHintText.fontStyle = FontStyles.Bold;
        vulnerableHintText.gameObject.SetActive(false);

        // Dialogue Box at bottom-center
        bossDialoguePanel = new GameObject("BossDialoguePanel", typeof(RectTransform));
        bossDialoguePanel.transform.SetParent(bossHudCanvas.transform, false);
        RectTransform dRect = bossDialoguePanel.GetComponent<RectTransform>();
        dRect.anchorMin = new Vector2(0.5f, 0f);
        dRect.anchorMax = new Vector2(0.5f, 0f);
        dRect.pivot = new Vector2(0.5f, 0f);
        dRect.anchoredPosition = new Vector2(0f, 130f);
        dRect.sizeDelta = new Vector2(980f, 74f);
        bossDialoguePanel.AddComponent<Image>().color = new Color(0.05f, 0.06f, 0.1f, 0.85f);

        GameObject dTextObj = new GameObject("DialogueText", typeof(RectTransform));
        dTextObj.transform.SetParent(bossDialoguePanel.transform, false);
        RectTransform dtRect = dTextObj.GetComponent<RectTransform>();
        dtRect.anchorMin = Vector2.zero;
        dtRect.anchorMax = Vector2.one;
        dtRect.offsetMin = new Vector2(20f, 8f);
        dtRect.offsetMax = new Vector2(-20f, -8f);
        bossDialogueText = dTextObj.AddComponent<TextMeshProUGUI>();
        bossDialogueText.fontSize = 24f;
        bossDialogueText.alignment = TextAlignmentOptions.Center;
        bossDialogueText.color = Color.white;
        bossDialoguePanel.SetActive(false);
    }

    private TMP_Text CreateTMP(string name, Transform parent, string text, float size, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = new Vector2(0.5f, 1f);
        r.anchorMax = new Vector2(0.5f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = anchoredPos;
        r.sizeDelta = sizeDelta;
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private Material CreateLitMat(Color baseCol, Color emCol, float emIntensity)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        Material m = new Material(s);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
        if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
        if (emIntensity > 0.001f && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emCol * emIntensity);
        }
        runtimeAssets.Add(m);
        return m;
    }

    void OnDestroy()
    {
        if (bossHudCanvas != null) Destroy(bossHudCanvas);
        for (int i = 0; i < runtimeAssets.Count; i++)
        {
            if (runtimeAssets[i] != null) Destroy(runtimeAssets[i]);
        }
    }

    private void BuildCompanionHeadAndShield()
    {
        // 1. Structural neck & glowing conduit visibly connecting the upper head to the lower weapon core
        float neckHeight = Mathf.Max(0.8f, headLocalOffset.y);
        Vector3 neckMid = headLocalOffset * 0.5f;

        GameObject neckMain = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        neckMain.name = "HeadConnectorNeck";
        Destroy(neckMain.GetComponent<Collider>());
        neckMain.transform.SetParent(bossRoot.transform, false);
        neckMain.transform.localPosition = neckMid;
        neckMain.transform.localScale = new Vector3(0.55f, neckHeight * 0.5f, 0.55f);
        MeshRenderer neckRend = neckMain.GetComponent<MeshRenderer>();
        neckRend.sharedMaterial = armorMat;
        neckRend.shadowCastingMode = ShadowCastingMode.Off;

        // Side glowing support struts
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject strut = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strut.name = side < 0 ? "NeckStrutL" : "NeckStrutR";
            Destroy(strut.GetComponent<Collider>());
            strut.transform.SetParent(bossRoot.transform, false);
            strut.transform.localPosition = neckMid + new Vector3(side * 0.48f, 0f, 0f);
            strut.transform.localScale = new Vector3(0.14f, neckHeight * 0.85f, 0.14f);
            MeshRenderer sRend = strut.GetComponent<MeshRenderer>();
            sRend.sharedMaterial = armorAccentMat;
            sRend.shadowCastingMode = ShadowCastingMode.Off;
        }

        // 2. Upper Companion Camera Head Mount
        GameObject headMount = new GameObject("CompanionHeadMount");
        headMount.transform.SetParent(bossRoot.transform, false);
        headMount.transform.localPosition = headLocalOffset;
        headMount.transform.localRotation = Quaternion.Euler(headLocalEuler);
        headMount.transform.localScale = Vector3.one * headScale;

        if (companionHeadPrefab != null)
        {
            GameObject headVisual = Instantiate(companionHeadPrefab, headMount.transform);
            headVisual.name = "CompanionCameraModel";
            headVisual.transform.localPosition = Vector3.zero;
            headVisual.transform.localRotation = Quaternion.identity;
            headVisual.transform.localScale = Vector3.one;

            // Grab the Companion Camera's status LED before stripping Chapter 1 scripts
            CompanionCameraController camCtrl = headVisual.GetComponentInChildren<CompanionCameraController>(true);
            MeshRenderer ledRend = camCtrl != null ? camCtrl.LedRenderer : null;
            headLedMaterial = null;
            if (ledRend != null)
            {
                headLedMaterial = ledRend.material;
                headLedMaterial.EnableKeyword("_EMISSION");
                headLedMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                runtimeAssets.Add(headLedMaterial);
            }

            // Strip Chapter 1 scripts and colliders so it acts purely as the boss's head visual
            MonoBehaviour[] scripts = headVisual.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < scripts.Length; i++) Destroy(scripts[i]);

            Collider[] cols = headVisual.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);

            // Apply subtle phase-tinted emission directly to the camera model so it's clearly visible in the dark void
            headGlowMaterials.Clear();
            Color initEmission = Color.Lerp(Color.white, GetPhaseColor(CurrentPhase), 0.55f) * 0.45f;
            Renderer[] headRenderers = headVisual.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < headRenderers.Length; i++)
            {
                if (headRenderers[i] == ledRend) continue; // Keep LED controlled by UpdateHeadStatusLed()

                Material[] mats = headRenderers[i].materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null) continue;
                    if (mats[m].HasProperty("_EmissionColor"))
                    {
                        mats[m].EnableKeyword("_EMISSION");
                        mats[m].SetColor("_EmissionColor", initEmission);
                        headGlowMaterials.Add(mats[m]);
                    }
                    runtimeAssets.Add(mats[m]);
                }
            }
        }
        else
        {
            // Fallback placeholder if prefab is not yet assigned in Inspector
            GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fallback.name = "CompanionHeadFallback";
            Destroy(fallback.GetComponent<Collider>());
            fallback.transform.SetParent(headMount.transform, false);
            fallback.transform.localScale = new Vector3(1.1f, 0.7f, 1.3f);
            fallback.GetComponent<MeshRenderer>().sharedMaterial = armorMat;
        }

        // 3. Invisible Protective Energy Shield around the Companion Head
        GameObject shieldObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shieldObj.name = "CompanionHeadShield";
        shieldObj.transform.SetParent(bossRoot.transform, false);
        shieldObj.transform.localPosition = headLocalOffset;
        shieldObj.transform.localScale = Vector3.one * shieldRadius;

        Material shieldMat = CreateTransparentShieldMat(shieldFlashColor);
        MeshRenderer shieldRend = shieldObj.GetComponent<MeshRenderer>();
        shieldRend.sharedMaterial = shieldMat;
        shieldRend.shadowCastingMode = ShadowCastingMode.Off;
        shieldRend.receiveShadows = false;
        shieldRend.enabled = false; // Completely invisible until shot!

        BossHeadShield shieldComp = shieldObj.AddComponent<BossHeadShield>();
        shieldComp.Initialize(shieldRend, shieldMat, shieldFlashColor, shieldFlashDuration);
    }

    private Material CreateTransparentShieldMat(Color color)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");

        Material mat = new Material(s);
        mat.SetOverrideTag("RenderType", "Transparent");
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);     // Alpha
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;

        Color c = color;
        c.a = 0f;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);

        runtimeAssets.Add(mat);
        return mat;
    }

    private class BossHeadShield : MonoBehaviour, IShootableTarget
    {
        private MeshRenderer shieldRenderer;
        private Material shieldMaterial;
        private Color baseColor;
        private float flashDuration;
        private Coroutine flashRoutine;

        public void Initialize(MeshRenderer rend, Material mat, Color flashCol, float duration)
        {
            shieldRenderer = rend;
            shieldMaterial = mat;
            baseColor = flashCol;
            flashDuration = Mathf.Max(0.08f, duration);
        }

        public void OnShot(RaycastHit hit, float damage, Vector3 shooterPosition)
        {
            SFXManager.Instance?.PlayBossShieldDeflect();

            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(FlashRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            if (shieldRenderer != null) shieldRenderer.enabled = true;

            float elapsed = 0f;
            while (elapsed < flashDuration)
            {
                if (Time.timeScale > 0f && !PauseMenuController.IsPaused)
                {
                    elapsed += Time.unscaledDeltaTime;
                }

                float t = Mathf.Clamp01(elapsed / flashDuration);
                Color c = baseColor;
                c.a = Mathf.Lerp(baseColor.a, 0f, t * t);

                if (shieldMaterial != null)
                {
                    if (shieldMaterial.HasProperty("_BaseColor")) shieldMaterial.SetColor("_BaseColor", c);
                    if (shieldMaterial.HasProperty("_Color")) shieldMaterial.SetColor("_Color", c);
                }
                yield return null;
            }

            if (shieldRenderer != null) shieldRenderer.enabled = false;
            flashRoutine = null;
        }
    }

    private class BossWeakPointCore : MonoBehaviour, IShootableTarget
    {
        private Chapter2BossController boss;
        public void Initialize(Chapter2BossController owner) => boss = owner;
        public void OnShot(RaycastHit hit, float damage, Vector3 shooterPosition)
        {
            if (boss != null) boss.ApplyCoreDamage(damage);
        }
    }
}