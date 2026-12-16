using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Quest9Innocent : MonoBehaviour, IShootableTarget
{
    [Header("Blood Prefabs")]
    [SerializeField] private GameObject bloodDropPrefab;
    [SerializeField] private GameObject bloodPuddlePrefab;
    [SerializeField] private Transform groundReference;

    [Header("Height-Based Range Mapping")]
    [SerializeField] private float kneeHitMaxRange = 2f;
    [SerializeField] private float headHitMaxRange = 5f;
    [SerializeField] private float bloodGravity = 9.81f;
    [SerializeField] private float initialUpwardVelocity = 0.25f;

    [Header("Blood Fountain Timeline")]
    [SerializeField] private float phase1PureMaxDuration = 2f;
    [SerializeField] private float phase2SpreadDuration = 1f;
    [SerializeField] private float phase3DecayRate = 1f;
    [SerializeField] private float phase4MaxDecayMultiplier = 3f;
    [SerializeField] private float dropSpawnInterval = 0.025f;
    [SerializeField] private float horizontalSpreadAngle = 5f;

    [Header("Ground Puddle FPS Optimization (Spatial Grid)")]
    [SerializeField] private float puddleGridCellSize = 0.3f;
    [SerializeField] private int maxPuddlesPerCell = 1;
    [SerializeField] private bool expandExistingPuddleInCell = true;
    [SerializeField] private float puddleGrowthPerDrop = 0.08f;
    [SerializeField] private float maxPuddleScaleMultiplier = 2.2f;
    [SerializeField] private int maxTotalPuddles = 450;
    [SerializeField] private float puddleYOffset = 0.015f;

    [Header("Fall Animation")]
    [SerializeField] private float fallDuration = 0.75f;
    [SerializeField] private float fallAngle = 90f;

    public event Action OnInnocentShot;

    private class ActiveDroplet
    {
        public Transform transform;
        public Vector3 velocity;
    }

    private class PuddleCell
    {
        public readonly List<Transform> puddles = new List<Transform>();
        public Vector3 baseScale;
    }

    private bool hasBeenShot = false;
    private float groundY;
    private Collider targetCollider;
    private Collider[] selfColliders;
    private Transform effectsRoot;
    private Coroutine fountainRoutine;

    private Vector3 initialLocalPos;
    private Quaternion initialLocalRot;
    private bool cachedInitialTransform = false;

    private readonly List<ActiveDroplet> activeDroplets = new List<ActiveDroplet>();
    private readonly Dictionary<Vector2Int, PuddleCell> puddleGrid = new Dictionary<Vector2Int, PuddleCell>();
    private int totalPuddlesSpawned = 0;

    void Awake()
    {
        CacheInitialState();
    }

    private void CacheInitialState()
    {
        if (cachedInitialTransform) return;

        cachedInitialTransform = true;
        initialLocalPos = transform.localPosition;
        initialLocalRot = transform.localRotation;
        targetCollider = GetComponentInChildren<Collider>();
        selfColliders = GetComponentsInChildren<Collider>(true);
        groundY = ResolveGroundY();
    }

    private float ResolveGroundY()
    {
        if (groundReference != null)
        {
            Collider groundCol = groundReference.GetComponent<Collider>();
            if (groundCol != null) return groundCol.bounds.max.y;
            return groundReference.position.y;
        }

        if (targetCollider != null)
        {
            return targetCollider.bounds.min.y;
        }

        return transform.position.y;
    }

    public void OnShot(RaycastHit hit, float damage, Vector3 shooterPosition)
    {
        if (hasBeenShot) return;
        hasBeenShot = true;

        SFXManager.Instance?.PlayBloodSplash();

        CacheInitialState();
        groundY = ResolveGroundY();

        OnInnocentShot?.Invoke();

        Vector3 sprayDir = hit.normal;
        sprayDir.y = 0f;
        if (sprayDir.sqrMagnitude < 0.001f)
        {
            sprayDir = shooterPosition - transform.position;
            sprayDir.y = 0f;
        }
        sprayDir.Normalize();

        float initialMaxRange = CalculateMaxRangeFromHitHeight(hit.point.y);
        fountainRoutine = StartCoroutine(BloodFountainAndFallRoutine(hit.point, sprayDir, initialMaxRange));
    }

    public void ResetInnocent()
    {
        CacheInitialState();

        if (fountainRoutine != null)
        {
            StopCoroutine(fountainRoutine);
            fountainRoutine = null;
        }

        StopAllCoroutines();

        hasBeenShot = false;
        activeDroplets.Clear();
        puddleGrid.Clear();
        totalPuddlesSpawned = 0;

        if (effectsRoot != null)
        {
            Destroy(effectsRoot.gameObject);
            effectsRoot = null;
        }

        transform.localPosition = initialLocalPos;
        transform.localRotation = initialLocalRot;

        if (targetCollider != null)
        {
            targetCollider.enabled = true;
        }
    }

    private float CalculateMaxRangeFromHitHeight(float hitY)
    {
        float minY = groundY;
        float maxY = groundY + 2f;

        if (targetCollider != null)
        {
            minY = targetCollider.bounds.min.y;
            maxY = targetCollider.bounds.max.y;
        }

        float totalHeight = Mathf.Max(0.2f, maxY - minY);
        float normalizedHeight = Mathf.InverseLerp(minY + totalHeight * 0.2f, minY + totalHeight * 0.9f, hitY);
        return Mathf.Lerp(kneeHitMaxRange, headHitMaxRange, normalizedHeight);
    }

    private IEnumerator BloodFountainAndFallRoutine(Vector3 hitPoint, Vector3 sprayDir, float initialMaxRange)
    {
        effectsRoot = new GameObject("Quest9_BloodEffects").transform;
        effectsRoot.SetParent(transform.parent, true);

        float maxRange = initialMaxRange;
        float minRange = initialMaxRange;
        float spawnTimer = 0f;

        float elapsed = 0f;
        while (elapsed < phase1PureMaxDuration)
        {
            elapsed += Time.deltaTime;
            StepSpawning(hitPoint, sprayDir, maxRange, maxRange, ref spawnTimer);
            yield return null;
        }

        float targetMinAfterPhase2 = Mathf.Max(0f, initialMaxRange - 1f);
        elapsed = 0f;
        while (elapsed < phase2SpreadDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / phase2SpreadDuration);
            minRange = Mathf.Lerp(initialMaxRange, targetMinAfterPhase2, t);
            StepSpawning(hitPoint, sprayDir, minRange, maxRange, ref spawnTimer);
            yield return null;
        }

        minRange = targetMinAfterPhase2;

        while (minRange > 0f)
        {
            float delta = phase3DecayRate * Time.deltaTime;
            minRange = Mathf.Max(0f, minRange - delta);
            maxRange = Mathf.Max(0f, maxRange - delta);
            StepSpawning(hitPoint, sprayDir, minRange, maxRange, ref spawnTimer);
            yield return null;
        }

        float fastDecayRate = phase3DecayRate * phase4MaxDecayMultiplier;
        while (maxRange > 0f)
        {
            maxRange = Mathf.Max(0f, maxRange - fastDecayRate * Time.deltaTime);
            StepSpawning(hitPoint, sprayDir, 0f, maxRange, ref spawnTimer);
            yield return null;
        }

        yield return StartCoroutine(FallToGroundRoutine(-sprayDir));
    }

    private void StepSpawning(Vector3 origin, Vector3 sprayDir, float minR, float maxR, ref float timer)
    {
        timer += Time.deltaTime;
        while (timer >= dropSpawnInterval)
        {
            timer -= dropSpawnInterval;
            float chosenRange = UnityEngine.Random.Range(minR, maxR);
            SpawnDroplet(origin, sprayDir, chosenRange);
        }
    }

    private void SpawnDroplet(Vector3 origin, Vector3 sprayDir, float targetRange)
    {
        if (bloodDropPrefab == null) return;

        float h = Mathf.Max(0.05f, origin.y - groundY);
        float g = Mathf.Max(0.1f, bloodGravity);
        float vy0 = initialUpwardVelocity;

        float flightTime = (vy0 + Mathf.Sqrt(vy0 * vy0 + 2f * g * h)) / g;
        float horizontalSpeed = flightTime > 0.001f ? targetRange / flightTime : 0f;

        float yawJitter = UnityEngine.Random.Range(-horizontalSpreadAngle, horizontalSpreadAngle);
        Vector3 dir = Quaternion.Euler(0f, yawJitter, 0f) * sprayDir;

        GameObject dropObj = Instantiate(bloodDropPrefab, origin, Quaternion.identity, effectsRoot);
        Collider dropCol = dropObj.GetComponent<Collider>();
        if (dropCol != null) Destroy(dropCol);

        activeDroplets.Add(new ActiveDroplet
        {
            transform = dropObj.transform,
            velocity = dir * horizontalSpeed + Vector3.up * vy0
        });
    }

    void Update()
    {
        if (activeDroplets.Count == 0) return;

        float dt = Time.deltaTime;
        for (int i = activeDroplets.Count - 1; i >= 0; i--)
        {
            ActiveDroplet drop = activeDroplets[i];
            if (drop.transform == null)
            {
                activeDroplets.RemoveAt(i);
                continue;
            }

            Vector3 prevPos = drop.transform.position;
            drop.velocity.y -= bloodGravity * dt;
            Vector3 nextPos = prevPos + drop.velocity * dt;

            if (drop.velocity.y < 0f && TryHitLandingSurface(prevPos, nextPos, out Vector3 hitSurfacePoint))
            {
                TrySpawnOrExpandPuddle(hitSurfacePoint);
                Destroy(drop.transform.gameObject);
                activeDroplets.RemoveAt(i);
            }
            else if (nextPos.y <= groundY)
            {
                Vector3 landPos = new Vector3(nextPos.x, groundY, nextPos.z);
                TrySpawnOrExpandPuddle(landPos);

                Destroy(drop.transform.gameObject);
                activeDroplets.RemoveAt(i);
            }
            else
            {
                drop.transform.position = nextPos;
            }
        }
    }

    private bool TryHitLandingSurface(Vector3 prevPos, Vector3 nextPos, out Vector3 hitPoint)
    {
        hitPoint = Vector3.zero;

        Vector3 segment = nextPos - prevPos;
        float dist = segment.magnitude;
        if (dist <= 0.0001f) return false;

        RaycastHit[] hits = Physics.RaycastAll(prevPos, segment / dist, dist, ~0, QueryTriggerInteraction.Ignore);
        if (hits.Length == 0) return false;

        float closestDist = float.MaxValue;
        bool found = false;

        foreach (RaycastHit h in hits)
        {
            if (h.collider == null) continue;
            if (IsSelfCollider(h.collider)) continue;
            if (h.collider.GetComponentInParent<PlayerNavController>() != null) continue;
            if (h.normal.y < 0.5f) continue;

            if (h.distance < closestDist)
            {
                closestDist = h.distance;
                hitPoint = h.point;
                found = true;
            }
        }

        return found;
    }

    private bool IsSelfCollider(Collider col)
    {
        if (selfColliders == null) return false;
        for (int i = 0; i < selfColliders.Length; i++)
        {
            if (selfColliders[i] == col) return true;
        }
        return false;
    }

    private void TrySpawnOrExpandPuddle(Vector3 landPos)
    {
        if (bloodPuddlePrefab == null) return;

        float cellSize = Mathf.Max(0.05f, puddleGridCellSize);
        Vector2Int cellKey = new Vector2Int(
            Mathf.FloorToInt(landPos.x / cellSize),
            Mathf.FloorToInt(landPos.z / cellSize)
        );

        if (!puddleGrid.TryGetValue(cellKey, out PuddleCell cell))
        {
            cell = new PuddleCell();
            puddleGrid[cellKey] = cell;
        }

        bool withinTotalCap = maxTotalPuddles <= 0 || totalPuddlesSpawned < maxTotalPuddles;

        if (cell.puddles.Count < maxPuddlesPerCell && withinTotalCap)
        {
            float antiZFightOffset = (totalPuddlesSpawned % 60) * 0.0004f;
            Vector3 spawnPos = new Vector3(landPos.x, landPos.y + puddleYOffset + antiZFightOffset, landPos.z);

            GameObject puddleObj = Instantiate(bloodPuddlePrefab, spawnPos, Quaternion.identity, effectsRoot);
            Collider puddleCol = puddleObj.GetComponent<Collider>();
            if (puddleCol != null) Destroy(puddleCol);

            if (cell.puddles.Count == 0)
            {
                cell.baseScale = puddleObj.transform.localScale;
            }

            cell.puddles.Add(puddleObj.transform);
            totalPuddlesSpawned++;
        }
        else if (expandExistingPuddleInCell && cell.puddles.Count > 0)
        {
            Transform existing = cell.puddles[cell.puddles.Count - 1];
            if (existing == null) return;

            float maxScaleX = cell.baseScale.x * maxPuddleScaleMultiplier;
            float maxScaleZ = cell.baseScale.z * maxPuddleScaleMultiplier;

            Vector3 s = existing.localScale;
            s.x = Mathf.Min(maxScaleX, s.x + cell.baseScale.x * puddleGrowthPerDrop);
            s.z = Mathf.Min(maxScaleZ, s.z + cell.baseScale.z * puddleGrowthPerDrop);
            existing.localScale = s;
        }
    }

    private IEnumerator FallToGroundRoutine(Vector3 fallDirection)
    {
        if (fallDirection.sqrMagnitude < 0.001f) fallDirection = -transform.forward;
        fallDirection.y = 0f;
        fallDirection.Normalize();

        float pivotY = targetCollider != null ? targetCollider.bounds.min.y : groundY;
        Vector3 pivot = new Vector3(transform.position.x, pivotY, transform.position.z);
        Vector3 fallAxis = Vector3.Cross(Vector3.up, fallDirection).normalized;

        float elapsed = 0f;
        float rotatedSoFar = 0f;

        while (elapsed < fallDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fallDuration);
            float targetAngle = fallAngle * (t * t);
            float stepAngle = targetAngle - rotatedSoFar;
            rotatedSoFar = targetAngle;

            transform.RotateAround(pivot, fallAxis, stepAngle);
            yield return null;
        }

        if (targetCollider != null)
        {
            targetCollider.enabled = false;
        }
    }
}