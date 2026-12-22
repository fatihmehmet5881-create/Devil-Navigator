using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class RunnerDestructibleObstacle : MonoBehaviour, IShootableTarget
{
    public bool IsIndestructible { get; private set; }
    public int MaxHits { get; private set; }
    public int RemainingHits { get; private set; }
    public bool IsDestroyed { get; private set; }

    public event Action<RunnerDestructibleObstacle> OnDestroyed;

    private GameObject visualRoot;
    private BoxCollider hitCollider;
    private Material coreMat;
    private Material accentMat;
    private Material spentBarMat;
    private Color baseCoreColor;
    private Color baseAccentColor;
    private float baseEmissionIntensity = 2.6f;

    private readonly List<Renderer> hpBarRenderers = new List<Renderer>();
    private readonly List<UnityEngine.Object> runtimeMaterials = new List<UnityEngine.Object>();
    private Vector3 cubeScale;
    private Coroutine hitFlashRoutine;

    public void Initialize(bool indestructible, int hitPoints, Vector3 scale, Color coreColor, Color accentColor, float emissionIntensity)
    {
        IsIndestructible = indestructible;
        MaxHits = indestructible ? -1 : Mathf.Max(1, hitPoints);
        RemainingHits = MaxHits;
        IsDestroyed = false;
        cubeScale = scale;
        baseCoreColor = coreColor;
        baseAccentColor = accentColor;
        baseEmissionIntensity = emissionIntensity;

        // Solid non-trigger collider so PlayerInventoryWeapon raycast hits it
        hitCollider = gameObject.AddComponent<BoxCollider>();
        hitCollider.isTrigger = false;
        hitCollider.size = scale;

        coreMat = CreateMaterial(coreColor, Color.black, 0f, 0.38f, 0.58f);
        accentMat = CreateMaterial(accentColor, accentColor, emissionIntensity, 0.1f, 0.85f);
        spentBarMat = CreateMaterial(new Color(0.08f, 0.09f, 0.12f, 1f), Color.black, 0f, 0.2f, 0.3f);

        BuildVisuals();
    }

    private void BuildVisuals()
    {
        visualRoot = new GameObject("ObstacleVisuals");
        visualRoot.transform.SetParent(transform, false);

        // Main armored cube core
        CreateVisualBox("Core", Vector3.zero, cubeScale, coreMat);

        // Top, middle, bottom glowing neon bands
        float bandThick = 0.16f;
        CreateVisualBox("BandTop", new Vector3(0f, cubeScale.y * 0.46f, 0f), new Vector3(cubeScale.x + 0.08f, bandThick, cubeScale.z + 0.08f), accentMat);
        CreateVisualBox("BandBot", new Vector3(0f, -cubeScale.y * 0.46f, 0f), new Vector3(cubeScale.x + 0.08f, bandThick, cubeScale.z + 0.08f), accentMat);

        // Vertical corner neon pillars
        float cornerX = cubeScale.x * 0.48f;
        float cornerZ = cubeScale.z * 0.48f;
        Vector3 pillarSize = new Vector3(0.14f, cubeScale.y + 0.04f, 0.14f);
        CreateVisualBox("CornerFL", new Vector3(-cornerX, 0f, -cornerZ), pillarSize, accentMat);
        CreateVisualBox("CornerFR", new Vector3(cornerX, 0f, -cornerZ), pillarSize, accentMat);
        CreateVisualBox("CornerBL", new Vector3(-cornerX, 0f, cornerZ), pillarSize, accentMat);
        CreateVisualBox("CornerBR", new Vector3(cornerX, 0f, cornerZ), pillarSize, accentMat);

        float frontZ = -(cubeScale.z * 0.5f + 0.06f);

        if (IsIndestructible)
        {
            // Glowing crimson X emblem on the front face (universal "unbreakable" sign)
            float crossLen = Mathf.Min(cubeScale.x, cubeScale.y) * 0.82f;
            GameObject crossA = CreateVisualBox("IndestructibleX_A", new Vector3(0f, 0f, frontZ), new Vector3(crossLen, 0.24f, 0.1f), accentMat);
            crossA.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            GameObject crossB = CreateVisualBox("IndestructibleX_B", new Vector3(0f, 0f, frontZ), new Vector3(crossLen, 0.24f, 0.1f), accentMat);
            crossB.transform.localRotation = Quaternion.Euler(0f, 0f, -45f);
        }
        else
        {
            // Stacked glowing HP energy bars on the front face (1, 3, or 5 bars)
            hpBarRenderers.Clear();
            float usableHeight = cubeScale.y * 0.64f;
            float barWidth = cubeScale.x * 0.68f;
            float barHeight = MaxHits == 1 ? 0.52f : (MaxHits == 3 ? 0.34f : 0.22f);

            for (int i = 0; i < MaxHits; i++)
            {
                float yPos = MaxHits == 1
                    ? 0f
                    : Mathf.Lerp(-usableHeight * 0.5f, usableHeight * 0.5f, (float)i / (MaxHits - 1));

                GameObject bar = CreateVisualBox($"HPBar_{i}", new Vector3(0f, yPos, frontZ), new Vector3(barWidth, barHeight, 0.1f), accentMat);
                hpBarRenderers.Add(bar.GetComponent<Renderer>());
            }
        }
    }

    public void OnShot(RaycastHit hit, float damage, Vector3 shooterPosition)
    {
        if (IsDestroyed) return;

        if (IsIndestructible)
        {
            SFXManager.Instance?.PlayButtonPress();
            SpawnImpactSparks(hit.point, hit.normal, 4, baseAccentColor);
            TriggerHitFeedback(false);
            return;
        }

        RemainingHits = Mathf.Max(0, RemainingHits - 1);
        UpdateDamageVisuals();
        SpawnImpactSparks(hit.point, hit.normal, 6, baseAccentColor);

        if (RemainingHits <= 0)
        {
            Shatter(hit.point, hit.normal);
        }
        else
        {
            SFXManager.Instance?.PlayCargoDrop();
            TriggerHitFeedback(true);
        }
    }

    private void UpdateDamageVisuals()
    {
        // Turn off top bars as hits are removed
        for (int i = 0; i < hpBarRenderers.Count; i++)
        {
            if (hpBarRenderers[i] != null)
            {
                hpBarRenderers[i].sharedMaterial = (i < RemainingHits) ? accentMat : spentBarMat;
            }
        }

        // Core glows increasingly unstable as HP drops
        if (coreMat != null && MaxHits > 1)
        {
            float damageRatio = 1f - ((float)RemainingHits / MaxHits);
            Color crackedColor = Color.Lerp(baseCoreColor, baseAccentColor * 0.55f, damageRatio);
            if (coreMat.HasProperty("_BaseColor")) coreMat.SetColor("_BaseColor", crackedColor);
            if (coreMat.HasProperty("_Color")) coreMat.SetColor("_Color", crackedColor);
            if (coreMat.HasProperty("_EmissionColor"))
            {
                coreMat.EnableKeyword("_EMISSION");
                coreMat.SetColor("_EmissionColor", baseAccentColor * (damageRatio * 1.1f));
            }
        }
    }

    private void TriggerHitFeedback(bool isDamaged)
    {
        if (hitFlashRoutine != null) StopCoroutine(hitFlashRoutine);
        hitFlashRoutine = StartCoroutine(HitFeedbackRoutine(isDamaged));
    }

    private IEnumerator HitFeedbackRoutine(bool isDamaged)
    {
        if (accentMat != null && accentMat.HasProperty("_EmissionColor"))
        {
            accentMat.SetColor("_EmissionColor", Color.white * (baseEmissionIntensity * 1.6f));
        }

        Vector3 punchScale = isDamaged ? new Vector3(1.07f, 0.93f, 1.07f) : new Vector3(1.02f, 1.02f, 0.98f);
        if (visualRoot != null) visualRoot.transform.localScale = punchScale;

        float elapsed = 0f;
        float dur = 0.09f;
        while (elapsed < dur)
        {
            if (Time.timeScale > 0f && !PauseMenuController.IsPaused)
            {
                elapsed += Time.unscaledDeltaTime;
            }

            float t = Mathf.Clamp01(elapsed / dur);
            if (visualRoot != null)
            {
                visualRoot.transform.localScale = Vector3.Lerp(punchScale, Vector3.one, t);
            }
            yield return null;
        }

        if (visualRoot != null) visualRoot.transform.localScale = Vector3.one;
        if (accentMat != null && accentMat.HasProperty("_EmissionColor"))
        {
            accentMat.SetColor("_EmissionColor", baseAccentColor * baseEmissionIntensity);
        }

        hitFlashRoutine = null;
    }

    private void Shatter(Vector3 hitPoint, Vector3 hitNormal)
    {
        IsDestroyed = true;

        if (hitCollider != null) hitCollider.enabled = false;
        if (hitFlashRoutine != null)
        {
            StopCoroutine(hitFlashRoutine);
            hitFlashRoutine = null;
        }
        if (visualRoot != null) visualRoot.SetActive(false);

        SFXManager.Instance?.PlayObstacleShatter();
        StartCoroutine(ShatterBurstRoutine(hitPoint, hitNormal));

        OnDestroyed?.Invoke(this);
    }

    private IEnumerator ShatterBurstRoutine(Vector3 hitPoint, Vector3 hitNormal)
    {
        const int shardCount = 14;
        Transform[] shards = new Transform[shardCount];
        Vector3[] velocities = new Vector3[shardCount];
        Vector3[] rotSpeeds = new Vector3[shardCount];
        Vector3[] startScales = new Vector3[shardCount];

        Vector3 blastBias = (transform.position - hitPoint).normalized;
        if (blastBias.sqrMagnitude < 0.01f) blastBias = -hitNormal;

        for (int i = 0; i < shardCount; i++)
        {
            GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shard.name = "ObstacleShard";
            Destroy(shard.GetComponent<Collider>());
            shard.transform.SetParent(transform, false);

            Vector3 localOffset = new Vector3(
                UnityEngine.Random.Range(-cubeScale.x * 0.4f, cubeScale.x * 0.4f),
                UnityEngine.Random.Range(-cubeScale.y * 0.4f, cubeScale.y * 0.4f),
                UnityEngine.Random.Range(-cubeScale.z * 0.4f, cubeScale.z * 0.4f)
            );
            shard.transform.localPosition = localOffset;
            shard.transform.localRotation = UnityEngine.Random.rotation;

            float s = UnityEngine.Random.Range(0.28f, 0.62f);
            startScales[i] = new Vector3(s, s * UnityEngine.Random.Range(0.7f, 1.3f), s);
            shard.transform.localScale = startScales[i];

            MeshRenderer rend = shard.GetComponent<MeshRenderer>();
            rend.sharedMaterial = (i % 2 == 0) ? accentMat : coreMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;

            Vector3 dir = (UnityEngine.Random.onUnitSphere + blastBias * 0.85f + Vector3.up * 0.45f).normalized;
            velocities[i] = dir * UnityEngine.Random.Range(5.5f, 12.5f);
            rotSpeeds[i] = UnityEngine.Random.insideUnitSphere * 340f;
            shards[i] = shard.transform;
        }

        float elapsed = 0f;
        float duration = 0.55f;
        while (elapsed < duration)
        {
            float dt = (Time.timeScale > 0f && !PauseMenuController.IsPaused) ? Time.unscaledDeltaTime : 0f;
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / duration);
            float scaleMult = 1f - (t * t);

            for (int i = 0; i < shardCount; i++)
            {
                if (shards[i] == null) continue;
                velocities[i].y -= 18f * dt;
                shards[i].position += velocities[i] * dt;
                shards[i].Rotate(rotSpeeds[i] * dt, Space.Self);
                shards[i].localScale = startScales[i] * scaleMult;
            }

            yield return null;
        }

        for (int i = 0; i < shardCount; i++)
        {
            if (shards[i] != null) Destroy(shards[i].gameObject);
        }
    }

    private void SpawnImpactSparks(Vector3 worldPoint, Vector3 normal, int count, Color color)
    {
        StartCoroutine(SparkBurstRoutine(worldPoint, normal, count));
    }

    private IEnumerator SparkBurstRoutine(Vector3 origin, Vector3 normal, int count)
    {
        Transform[] sparks = new Transform[count];
        Vector3[] vels = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            GameObject sp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(sp.GetComponent<Collider>());
            sp.transform.SetParent(transform, true);
            sp.transform.position = origin;
            sp.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.08f, 0.16f);

            MeshRenderer rend = sp.GetComponent<MeshRenderer>();
            rend.sharedMaterial = accentMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;

            Vector3 dir = (normal + UnityEngine.Random.insideUnitSphere * 0.8f).normalized;
            vels[i] = dir * UnityEngine.Random.Range(4f, 9f);
            sparks[i] = sp.transform;
        }

        float elapsed = 0f;
        float dur = 0.22f;
        while (elapsed < dur)
        {
            float dt = (Time.timeScale > 0f && !PauseMenuController.IsPaused) ? Time.unscaledDeltaTime : 0f;
            elapsed += dt;
            float scale = Mathf.Lerp(1f, 0f, elapsed / dur);

            for (int i = 0; i < count; i++)
            {
                if (sparks[i] == null) continue;
                vels[i].y -= 14f * dt;
                sparks[i].position += vels[i] * dt;
                sparks[i].localScale = Vector3.one * (0.12f * scale);
            }
            yield return null;
        }

        for (int i = 0; i < count; i++)
        {
            if (sparks[i] != null) Destroy(sparks[i].gameObject);
        }
    }

    private GameObject CreateVisualBox(string objName, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = objName;
        Destroy(cube.GetComponent<Collider>());
        cube.transform.SetParent(visualRoot.transform, false);
        cube.transform.localPosition = localPos;
        cube.transform.localRotation = Quaternion.identity;
        cube.transform.localScale = scale;

        MeshRenderer rend = cube.GetComponent<MeshRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;
        return cube;
    }

    private Material CreateMaterial(Color baseColor, Color emissionColor, float emissionIntensity, float metallic, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material mat = new Material(shader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (emissionIntensity > 0.001f && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor * emissionIntensity);
        }

        runtimeMaterials.Add(mat);
        return mat;
    }

    void OnDestroy()
    {
        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null)
            {
                Destroy(runtimeMaterials[i]);
            }
        }
        runtimeMaterials.Clear();
    }
}