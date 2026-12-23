using System;
using System.Collections.Generic;
using UnityEngine;

public class CompanionCameraController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Transform lookAtPoint; // Optional lens/pivot child for the player to look at

    [Header("Z-Axis Follow Settings")]
    [SerializeField] private float maxZDistance = 5f;
    [SerializeField] private float followSpeed = 6f;

    [Header("Ceiling Rail (Y-Axis) Settings")]
    [SerializeField] private string ceilingNameKeyword = "Ceiling";
    [SerializeField] private float ceilingMountOffset = 0.35f; // How far below the ceiling the camera hangs
    [SerializeField] private float ceilingAdjustSpeed = 8f;
    [SerializeField] private bool useCeilingRaycastFallback = true;
    [SerializeField] private LayerMask ceilingRaycastMask = ~0;

    [Header("Wall / Door Skip Settings")]
    [SerializeField] private float obstacleCheckRadius = 0.45f;
    [SerializeField] private float blockSkipZ = 2f;
    [SerializeField] private float blockSkipCooldown = 0.2f;
    [SerializeField] private LayerMask obstacleMask = ~0;

    [Header("Visual Rotation")]
    [SerializeField] private bool rotateTowardsPlayer = true;
    [SerializeField] private float rotateSpeed = 6f;

    [Header("Status LED")]
    [SerializeField] private MeshRenderer ledRenderer;
    [SerializeField] private bool isAngryMode = false;
    [SerializeField] private Color normalLedColor = new Color(0.15f, 1f, 0.3f);
    [SerializeField] private Color angryLedColor = new Color(1f, 0.12f, 0.12f);
    [SerializeField] private float ledEmissionIntensity = 3.5f;
    [SerializeField] private float normalBlinkInterval = 0.75f;
    [SerializeField] private float angryBlinkInterval = 0.22f;
    [SerializeField] private bool smoothPulse = false;

    public Transform LookTarget => lookAtPoint != null ? lookAtPoint : transform;
    public bool IsAngryMode => isAngryMode;
    public MeshRenderer LedRenderer => ledRenderer;

    private float lockedX;
    private float targetCeilingY;
    private bool hasCeilingY = false;
    private float skipCooldownTimer = 0f;
    private Collider[] selfColliders;
    private readonly List<MeshRenderer> ceilingRenderers = new List<MeshRenderer>();

    private Material ledMaterial;
    private float ledTimer = 0f;

    private Transform overrideLookTarget;
    private Vector3 overrideLookOffset = Vector3.zero;

    void Awake()
    {
        lockedX = transform.position.x;
        selfColliders = GetComponentsInChildren<Collider>(true);
        InitLedMaterial();
    }

    private void InitLedMaterial()
    {
        if (ledRenderer == null) return;

        ledMaterial = ledRenderer.material;
        ledMaterial.EnableKeyword("_EMISSION");
        ledMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
    }

    [Obsolete]
    void Start()
    {
        if (playerTransform == null)
        {
            PlayerNavController p = FindFirstObjectByType<PlayerNavController>();
            if (p != null) playerTransform = p.transform;
        }

        CacheCeilings();

        if (TryGetCeilingYAt(transform.position.x, transform.position.z, out float initialY))
        {
            targetCeilingY = initialY - ceilingMountOffset;
            hasCeilingY = true;
            Vector3 p = transform.position;
            p.y = targetCeilingY;
            transform.position = p;
        }

        UpdateStatusLed();
    }

    public void SetAngryMode(bool angry)
    {
        isAngryMode = angry;
        ledTimer = 0f;
        UpdateStatusLed();
    }

    public void SetLookTargetOverride(Transform target, Vector3 offset = default)
    {
        overrideLookTarget = target;
        overrideLookOffset = offset;
    }

    public void ClearLookTargetOverride()
    {
        overrideLookTarget = null;
        overrideLookOffset = Vector3.zero;
    }

    [Obsolete]
    public void CacheCeilings()
    {
        ceilingRenderers.Clear();
        MeshRenderer[] allRenderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (MeshRenderer mr in allRenderers)
        {
            if (mr == null) continue;
            if (!string.IsNullOrEmpty(ceilingNameKeyword) &&
                mr.gameObject.name.IndexOf(ceilingNameKeyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ceilingRenderers.Add(mr);
            }
        }
    }

    void Update()
    {
        if (skipCooldownTimer > 0f)
        {
            skipCooldownTimer -= Time.deltaTime;
        }

        Vector3 pos = transform.position;
        pos.x = lockedX;

        // 1. Follow player on Z axis when distance > 5 units (runs even during dialogue)
        if (playerTransform != null)
        {
            float zDiff = playerTransform.position.z - pos.z;
            if (Mathf.Abs(zDiff) > maxZDistance)
            {
                float targetZ = playerTransform.position.z - Mathf.Sign(zDiff) * maxZDistance;
                pos.z = Mathf.MoveTowards(pos.z, targetZ, followSpeed * Time.deltaTime);
            }
        }

        // 2. If entering any solid block/wall/door, skip +2 units in +Z
        if (skipCooldownTimer <= 0f && IsInsideObstacle(pos))
        {
            pos.z += blockSkipZ;
            skipCooldownTimer = blockSkipCooldown;
        }

        // 3. Stick to the ceiling of whichever room/corridor we are currently in
        if (TryGetCeilingYAt(pos.x, pos.z, out float ceilY))
        {
            targetCeilingY = ceilY - ceilingMountOffset;
            hasCeilingY = true;
        }

        if (hasCeilingY)
        {
            pos.y = Mathf.MoveTowards(pos.y, targetCeilingY, ceilingAdjustSpeed * Time.deltaTime);
        }

        transform.position = pos;

        // 4. Aim the companion camera model toward override target (or player by default)
        if (rotateTowardsPlayer)
        {
            Transform activeTarget = overrideLookTarget != null ? overrideLookTarget : playerTransform;
            Vector3 lookOffset = overrideLookTarget != null ? overrideLookOffset : Vector3.up * 1.4f;

            if (activeTarget != null)
            {
                Vector3 dir = (activeTarget.position + lookOffset) - transform.position;
                if (dir.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * rotateSpeed);
                }
            }
        }

        // 5. Blink the status LED (green in normal mode, fast red in angry mode)
        UpdateStatusLed();
    }

    private void UpdateStatusLed()
    {
        if (ledMaterial == null) return;

        Color activeColor = isAngryMode ? angryLedColor : normalLedColor;
        float interval = Mathf.Max(0.05f, isAngryMode ? angryBlinkInterval : normalBlinkInterval);

        ledTimer += Time.deltaTime;

        float brightness;
        if (smoothPulse)
        {
            brightness = 0.5f + 0.5f * Mathf.Sin((ledTimer / interval) * Mathf.PI);
        }
        else
        {
            // Crisp security-camera on/off blink
            brightness = (Mathf.FloorToInt(ledTimer / interval) % 2 == 0) ? 1f : 0f;
        }

        Color baseColor = Color.Lerp(activeColor * 0.12f, activeColor, brightness);
        Color emissionColor = activeColor * (ledEmissionIntensity * brightness);

        if (ledMaterial.HasProperty("_BaseColor")) ledMaterial.SetColor("_BaseColor", baseColor);
        if (ledMaterial.HasProperty("_Color")) ledMaterial.SetColor("_Color", baseColor);
        if (ledMaterial.HasProperty("_EmissionColor")) ledMaterial.SetColor("_EmissionColor", emissionColor);
    }

    private bool TryGetCeilingYAt(float x, float z, out float ceilingY)
    {
        ceilingY = 0f;
        float bestDistSqr = float.MaxValue;
        bool found = false;

        for (int i = 0; i < ceilingRenderers.Count; i++)
        {
            MeshRenderer mr = ceilingRenderers[i];
            if (mr == null || !mr.gameObject.activeInHierarchy || !mr.enabled) continue;

            Bounds b = mr.bounds;
            if (x >= b.min.x - 0.1f && x <= b.max.x + 0.1f &&
                z >= b.min.z - 0.1f && z <= b.max.z + 0.1f)
            {
                float dx = x - b.center.x;
                float dz = z - b.center.z;
                float dSqr = dx * dx + dz * dz;

                if (dSqr < bestDistSqr)
                {
                    bestDistSqr = dSqr;
                    ceilingY = b.min.y;
                    found = true;
                }
            }
        }

        if (found) return true;

        if (useCeilingRaycastFallback)
        {
            Ray upRay = new Ray(new Vector3(x, transform.position.y - 0.5f, z), Vector3.up);
            if (Physics.Raycast(upRay, out RaycastHit hit, 30f, ceilingRaycastMask, QueryTriggerInteraction.Ignore))
            {
                if (!IsSelfCollider(hit.collider) && hit.collider.GetComponentInParent<PlayerNavController>() == null)
                {
                    ceilingY = hit.point.y;
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsInsideObstacle(Vector3 checkPos)
    {
        Collider[] hits = Physics.OverlapSphere(checkPos, obstacleCheckRadius, obstacleMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i];
            if (col == null) continue;
            if (IsSelfCollider(col)) continue;
            if (col.GetComponentInParent<PlayerNavController>() != null) continue;

            string objName = col.gameObject.name;
            if (objName.IndexOf(ceilingNameKeyword, StringComparison.OrdinalIgnoreCase) >= 0) continue;
            if (objName.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0) continue;

            return true;
        }

        return false;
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
}