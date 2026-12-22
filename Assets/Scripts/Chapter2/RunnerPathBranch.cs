using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RunnerPathBranch : MonoBehaviour
{
    public int SegmentIndex { get; private set; }
    public int BranchIndex { get; private set; }
    public float LocalLaneX { get; private set; }
    public float PeakLocalY { get; private set; }
    public float TrapDistAlongSegment { get; private set; }
    public bool IsSafe { get; private set; }
    public bool HasDestructibleObstacle { get; private set; }
    public bool IsLocked { get; private set; }
    public bool IsCrushed { get; private set; }
    public bool IsTrapDropStarted { get; private set; }
    public float SelectionProgress { get; private set; }

    public RunnerDestructibleObstacle Obstacle => obstacleComponent;
    public RunnerAmmoPickup AmmoPickup => ammoPickupComponent;
    public float AmmoDistAlongSegment { get; private set; }

    public bool IsCurrentlyBlocked =>
        !IsSafe || (HasDestructibleObstacle && obstacleComponent != null && !obstacleComponent.IsDestroyed);

    private readonly List<Material> stripMaterials = new List<Material>();
    private GameObject trapCube;
    private RunnerDestructibleObstacle obstacleComponent;
    private RunnerAmmoPickup ammoPickupComponent;
    private Vector3 trapTargetWorldPos;
    private float trapDropHeight;
    private float trapDropDuration;

    private Color normalBlueColor;
    private Color selectedGreenColor;
    private Color crushedRedColor;
    private float emissionIntensity;

    private Coroutine activeColorRoutine;

    public void Initialize(
        int segmentIndex,
        int branchIndex,
        float localLaneX,
        float peakLocalY,
        float trapDistAlongSegment,
        bool isSafe,
        bool hasDestructibleObstacle,
        List<Renderer> navStripRenderers,
        GameObject trapCubeObj,
        RunnerDestructibleObstacle destructibleObstacle,
        Vector3 trapTargetPos,
        float dropHeight,
        float dropDuration,
        Color blueColor,
        Color greenColor,
        Color redColor,
        float emission,
        RunnerAmmoPickup ammoPickup = null,
        float ammoDist = 0f)
    {
        SegmentIndex = segmentIndex;
        BranchIndex = branchIndex;
        LocalLaneX = localLaneX;
        PeakLocalY = peakLocalY;
        TrapDistAlongSegment = trapDistAlongSegment;
        IsSafe = isSafe;
        HasDestructibleObstacle = hasDestructibleObstacle;
        IsLocked = false;
        IsCrushed = false;
        IsTrapDropStarted = false;
        SelectionProgress = 0f;

        trapCube = trapCubeObj;
        obstacleComponent = destructibleObstacle;
        ammoPickupComponent = ammoPickup;
        AmmoDistAlongSegment = ammoDist;
        trapTargetWorldPos = trapTargetPos;
        trapDropHeight = dropHeight;
        trapDropDuration = dropDuration;

        normalBlueColor = blueColor;
        selectedGreenColor = greenColor;
        crushedRedColor = redColor;
        emissionIntensity = emission;

        stripMaterials.Clear();
        if (navStripRenderers != null)
        {
            for (int i = 0; i < navStripRenderers.Count; i++)
            {
                if (navStripRenderers[i] != null)
                {
                    stripMaterials.Add(navStripRenderers[i].material);
                }
            }
        }

        if (trapCube != null)
        {
            trapCube.SetActive(false);
        }

        ApplyStripColor(normalBlueColor);
    }

    public void SetSelectionProgress(float progress)
    {
        if (IsLocked || IsCrushed) return;

        SelectionProgress = Mathf.Clamp01(progress);
        Color blended = Color.Lerp(normalBlueColor, selectedGreenColor, SelectionProgress);
        ApplyStripColor(blended);
    }

    public void LockAsSelected()
    {
        IsLocked = true;
        SelectionProgress = 1f;

        if (!IsCrushed)
        {
            ApplyStripColor(selectedGreenColor);
        }
    }

    public void FadeBackToBlue(float duration = 0.65f)
    {
        if (IsCrushed) return;

        if (activeColorRoutine != null) StopCoroutine(activeColorRoutine);
        activeColorRoutine = StartCoroutine(FadeColorRoutine(selectedGreenColor, normalBlueColor, duration));
    }

    public void TriggerTrapDrop(bool playSound = true)
    {
        if (IsTrapDropStarted) return;
        if (IsSafe && !HasDestructibleObstacle) return;

        IsTrapDropStarted = true;

        // Indestructible wrong lanes become red & unselectable; destructible lanes stay selectable so the player can shoot & pass!
        if (!IsSafe)
        {
            IsCrushed = true;
            SelectionProgress = 0f;
            ApplyStripColor(crushedRedColor);
        }

        if (trapCube != null)
        {
            StartCoroutine(DropTrapCubeRoutine(playSound));
        }
    }

    public void DestroyBranchByBossLaser()
    {
        if (IsCrushed) return;

        IsCrushed = true;
        IsTrapDropStarted = true;
        SelectionProgress = 0f;

        if (trapCube != null) trapCube.SetActive(false);
        if (ammoPickupComponent != null) ammoPickupComponent.gameObject.SetActive(false);

        Renderer[] rends = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            rends[i].enabled = false;
        }

        Collider[] cols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            cols[i].enabled = false;
        }
    }

    private IEnumerator DropTrapCubeRoutine(bool playSound)
    {
        Vector3 startPos = trapTargetWorldPos + Vector3.up * trapDropHeight;
        trapCube.transform.position = startPos;
        trapCube.SetActive(true);

        float elapsed = 0f;
        float duration = Mathf.Max(0.08f, trapDropDuration);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            trapCube.transform.position = Vector3.Lerp(startPos, trapTargetWorldPos, t * t);
            yield return null;
        }

        trapCube.transform.position = trapTargetWorldPos;

        if (playSound)
        {
            SFXManager.Instance?.PlayCubeDrop();
        }
    }

    private IEnumerator FadeColorRoutine(Color from, Color to, float duration)
    {
        float elapsed = 0f;
        float dur = Mathf.Max(0.05f, duration);

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            ApplyStripColor(Color.Lerp(from, to, t));
            yield return null;
        }

        ApplyStripColor(to);
        activeColorRoutine = null;
    }

    private void ApplyStripColor(Color c)
    {
        for (int i = 0; i < stripMaterials.Count; i++)
        {
            Material mat = stripMaterials[i];
            if (mat == null) continue;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", c * emissionIntensity);
            }
        }
    }

    void OnDestroy()
    {
        for (int i = 0; i < stripMaterials.Count; i++)
        {
            if (stripMaterials[i] != null)
            {
                Destroy(stripMaterials[i]);
            }
        }
        stripMaterials.Clear();
    }
}