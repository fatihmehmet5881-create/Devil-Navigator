using System.Collections.Generic;
using UnityEngine;

public class EngineVoidEnvironment : MonoBehaviour
{
    private class FloatingDebrisItem
    {
        public Transform transform;
        public float baseY;
        public float bobAmplitude;
        public float bobSpeed;
        public float bobPhase;
        public Vector3 rotationSpeed;
        public bool isPillar;
    }

    [Header("Tracking References")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Part1TrackGenerator trackGenerator;

    [Header("Infinite Void Floor Grid")]
    [SerializeField] private bool createFloorGrid = true;
    [SerializeField] private float floorY = -36f;
    [SerializeField] private float gridSize = 420f;
    [SerializeField] private float gridCellSize = 8f;
    [SerializeField] private Color gridBackgroundColor = new Color(0.02f, 0.03f, 0.06f, 1f);
    [SerializeField] private Color gridLineColor = new Color(0.06f, 0.24f, 0.38f, 1f);
    [Range(1, 8)] [SerializeField] private int gridLineThicknessPx = 3;

    [Header("Floating Debris Cubes")]
    [SerializeField] private int debrisCount = 60;
    [SerializeField] private float trackExclusionRadius = 20f;
    [SerializeField] private float horizontalWrapSpan = 210f;
    [SerializeField] private float minHeight = -28f;
    [SerializeField] private float maxHeight = 38f;
    [SerializeField] private float minScale = 1.8f;
    [SerializeField] private float maxScale = 9.0f;
    [SerializeField] private Color debrisBaseColor = new Color(0.07f, 0.09f, 0.14f, 1f);

    [Header("Distant Glitch Pillars")]
    [SerializeField] private int pillarCount = 20;
    [SerializeField] private Color cyanGlowColor = new Color(0.05f, 0.72f, 1f, 1f);
    [SerializeField] private Color redGlowColor = new Color(1f, 0.14f, 0.22f, 1f);
    [SerializeField] private float pillarEmissionIntensity = 2.6f;

    [Header("Infinite Wrapping")]
    [SerializeField] private float behindRecycleDistance = 65f;
    [SerializeField] private float aheadSpawnDistance = 210f;
    [SerializeField] private int randomSeed = 13547;

    private readonly List<FloatingDebrisItem> floatingItems = new List<FloatingDebrisItem>();
    private readonly List<Object> runtimeAssets = new List<Object>();

    private Transform voidRoot;
    private Transform floorGridTransform;
    private float totalSpanZ;

    [System.Obsolete]
    void Start()
    {
        if (playerTransform == null)
        {
            PlayerNavController player = FindFirstObjectByType<PlayerNavController>();
            if (player != null) playerTransform = player.transform;
        }

        if (trackGenerator == null)
        {
            trackGenerator = FindFirstObjectByType<Part1TrackGenerator>();
        }

        totalSpanZ = Mathf.Max(40f, behindRecycleDistance + aheadSpawnDistance);

        GameObject rootObj = new GameObject("EngineVoidGenerated");
        rootObj.transform.SetParent(transform, false);
        voidRoot = rootObj.transform;

        Random.State previousState = Random.state;
        Random.InitState(randomSeed);

        if (createFloorGrid)
        {
            BuildFloorGrid();
        }

        BuildFloatingDebris();
        BuildGlitchPillars();

        Random.state = previousState;
    }

    void Update()
    {
        Vector3 playerPos = playerTransform != null ? playerTransform.position : Vector3.zero;
        UpdateFloorGridPosition(playerPos.x, playerPos.z);
        UpdateFloatingItems(playerPos);
    }

    void OnDestroy()
    {
        for (int i = 0; i < runtimeAssets.Count; i++)
        {
            if (runtimeAssets[i] != null)
            {
                Destroy(runtimeAssets[i]);
            }
        }
        runtimeAssets.Clear();
    }

    private void BuildFloorGrid()
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "VoidFloorGrid";
        Destroy(quad.GetComponent<Collider>());

        quad.transform.SetParent(voidRoot, false);
        quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        quad.transform.localScale = new Vector3(gridSize, gridSize, 1f);

        Texture2D gridTex = GenerateGridTexture(256, gridLineThicknessPx);
        runtimeAssets.Add(gridTex);

        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlitShader == null) unlitShader = Shader.Find("Unlit/Texture");

        Material gridMat = new Material(unlitShader);
        if (gridMat.HasProperty("_BaseMap")) gridMat.SetTexture("_BaseMap", gridTex);
        if (gridMat.HasProperty("_MainTex")) gridMat.SetTexture("_MainTex", gridTex);
        if (gridMat.HasProperty("_BaseColor")) gridMat.SetColor("_BaseColor", Color.white);

        float repeats = gridSize / Mathf.Max(0.5f, gridCellSize);
        Vector2 tiling = new Vector2(repeats, repeats);
        if (gridMat.HasProperty("_BaseMap")) gridMat.SetTextureScale("_BaseMap", tiling);
        if (gridMat.HasProperty("_MainTex")) gridMat.SetTextureScale("_MainTex", tiling);

        runtimeAssets.Add(gridMat);

        MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = gridMat;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        floorGridTransform = quad.transform;
    }

    private Texture2D GenerateGridTexture(int size, int thickness)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 8;

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            bool isLineY = y < thickness;
            for (int x = 0; x < size; x++)
            {
                bool isLineX = x < thickness;
                pixels[y * size + x] = (isLineX || isLineY) ? gridLineColor : gridBackgroundColor;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private void BuildFloatingDebris()
    {
        if (debrisCount <= 0) return;

        Material debrisMat = CreateLitMaterial(debrisBaseColor, Color.black, 0f, 0.35f, 0.55f);
        Vector3 startPos = playerTransform != null ? playerTransform.position : Vector3.zero;
        float halfSpanX = horizontalWrapSpan * 0.5f;

        for (int i = 0; i < debrisCount; i++)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = $"VoidDebris_{i:00}";
            Destroy(cube.GetComponent<Collider>());

            cube.transform.SetParent(voidRoot, false);

            float x = startPos.x + Random.Range(-halfSpanX, halfSpanX);
            float y = Random.Range(minHeight, maxHeight);
            float z = startPos.z + Random.Range(-behindRecycleDistance, aheadSpawnDistance);

            Vector3 spawnPos = EnsureOutsideTrack(new Vector3(x, y, z), false);
            cube.transform.position = spawnPos;
            cube.transform.rotation = Random.rotation;

            float sx = Random.Range(minScale, maxScale);
            float sy = Random.Range(minScale, maxScale);
            float sz = Random.Range(minScale, maxScale);
            cube.transform.localScale = new Vector3(sx, sy, sz);

            MeshRenderer rend = cube.GetComponent<MeshRenderer>();
            rend.sharedMaterial = debrisMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;

            floatingItems.Add(new FloatingDebrisItem
            {
                transform = cube.transform,
                baseY = spawnPos.y,
                bobAmplitude = Random.Range(0.4f, 1.8f),
                bobSpeed = Random.Range(0.25f, 0.85f),
                bobPhase = Random.Range(0f, Mathf.PI * 2f),
                rotationSpeed = new Vector3(
                    Random.Range(-7f, 7f),
                    Random.Range(-9f, 9f),
                    Random.Range(-7f, 7f)
                ),
                isPillar = false
            });
        }
    }

    private void BuildGlitchPillars()
    {
        if (pillarCount <= 0) return;

        Material cyanMat = CreateLitMaterial(cyanGlowColor, cyanGlowColor, pillarEmissionIntensity, 0.1f, 0.8f);
        Material redMat = CreateLitMaterial(redGlowColor, redGlowColor, pillarEmissionIntensity, 0.1f, 0.8f);
        Vector3 startPos = playerTransform != null ? playerTransform.position : Vector3.zero;
        float halfSpanX = horizontalWrapSpan * 0.5f;

        for (int i = 0; i < pillarCount; i++)
        {
            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pillar.name = $"VoidPillar_{i:00}";
            Destroy(pillar.GetComponent<Collider>());

            pillar.transform.SetParent(voidRoot, false);

            float sideSign = (i % 2 == 0) ? -1f : 1f;
            float x = startPos.x + sideSign * Random.Range(32f, halfSpanX);
            float y = Random.Range(floorY + 12f, maxHeight * 0.6f);
            float z = startPos.z + Random.Range(-behindRecycleDistance, aheadSpawnDistance);

            Vector3 spawnPos = EnsureOutsideTrack(new Vector3(x, y, z), true);
            pillar.transform.position = spawnPos;

            float thickness = Random.Range(0.25f, 0.85f);
            float height = Random.Range(24f, 75f);
            pillar.transform.localScale = new Vector3(thickness, height, thickness);

            bool isRed = Random.value < 0.35f;
            MeshRenderer rend = pillar.GetComponent<MeshRenderer>();
            rend.sharedMaterial = isRed ? redMat : cyanMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;

            floatingItems.Add(new FloatingDebrisItem
            {
                transform = pillar.transform,
                baseY = spawnPos.y,
                bobAmplitude = Random.Range(0.3f, 1.2f),
                bobSpeed = Random.Range(0.15f, 0.45f),
                bobPhase = Random.Range(0f, Mathf.PI * 2f),
                rotationSpeed = Vector3.zero,
                isPillar = true
            });
        }
    }

    private Vector3 EnsureOutsideTrack(Vector3 pos, bool isPillar)
    {
        if (Mathf.Abs(pos.x) < trackExclusionRadius && pos.y > -16f && pos.y < 22f)
        {
            if (isPillar)
            {
                pos.x = (pos.x >= 0f ? 1f : -1f) * (trackExclusionRadius + 16f);
            }
            else
            {
                pos.y = pos.y >= 0f ? Random.Range(24f, maxHeight) : Random.Range(minHeight, -18f);
            }
        }

        return pos;
    }

    private Material CreateLitMaterial(Color baseColor, Color emissionColor, float emissionIntensity, float metallic, float smoothness)
    {
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");

        Material mat = new Material(litShader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (emissionIntensity > 0.001f && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor * emissionIntensity);
        }

        runtimeAssets.Add(mat);
        return mat;
    }

    private void UpdateFloorGridPosition(float playerX, float playerZ)
    {
        if (floorGridTransform == null) return;

        float cell = Mathf.Max(0.5f, gridCellSize);
        float snappedX = Mathf.Floor(playerX / cell) * cell;
        float snappedZ = Mathf.Floor(playerZ / cell) * cell;
        floorGridTransform.position = new Vector3(snappedX, floorY, snappedZ);
    }

    private void UpdateFloatingItems(Vector3 playerPos)
    {
        float time = Time.time;
        float dt = Time.deltaTime;
        float halfSpanX = horizontalWrapSpan * 0.5f;

        float minX = playerPos.x - halfSpanX;
        float maxX = playerPos.x + halfSpanX;
        float minZ = playerPos.z - behindRecycleDistance;
        float maxZ = playerPos.z + aheadSpawnDistance;

        for (int i = 0; i < floatingItems.Count; i++)
        {
            FloatingDebrisItem item = floatingItems[i];
            if (item.transform == null) continue;

            Vector3 pos = item.transform.position;
            bool wrapped = false;

            while (pos.x < minX) { pos.x += horizontalWrapSpan; wrapped = true; }
            while (pos.x > maxX) { pos.x -= horizontalWrapSpan; wrapped = true; }
            while (pos.z < minZ) { pos.z += totalSpanZ; wrapped = true; }
            while (pos.z > maxZ) { pos.z -= totalSpanZ; wrapped = true; }

            pos.y = item.baseY + Mathf.Sin(time * item.bobSpeed + item.bobPhase) * item.bobAmplitude;

            // Keep floating void props strictly clear of any active 3D track platforms
            if (trackGenerator != null && trackGenerator.IsInitialized)
            {
                bool blocked = trackGenerator.IsPointNearTrack(pos, item.isPillar ? 24f : trackExclusionRadius);
                if (blocked)
                {
                    if (item.isPillar)
                    {
                        pos.x += (pos.x >= playerPos.x ? 28f : -28f);
                    }
                    else
                    {
                        item.baseY = item.baseY >= playerPos.y ? Mathf.Max(playerPos.y + 24f, maxHeight - 4f) : Mathf.Min(playerPos.y - 22f, minHeight + 4f);
                        pos.y = item.baseY;
                    }
                }
            }
            else if (wrapped)
            {
                pos = EnsureOutsideTrack(pos, item.isPillar);
                item.baseY = pos.y;
            }

            item.transform.position = pos;

            if (item.rotationSpeed.sqrMagnitude > 0.001f)
            {
                item.transform.Rotate(item.rotationSpeed * dt, Space.Self);
            }
        }
    }
}