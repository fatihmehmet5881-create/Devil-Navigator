using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class RunnerAmmoPickup : MonoBehaviour
{
    public bool IsCollected { get; private set; }
    public int MagazinesReward { get; private set; } = 1;

    private float rotateSpeed = 115f;
    private float bobAmplitude = 0.22f;
    private float bobSpeed = 3.2f;
    private float bobPhase;
    private Vector3 baseWorldPos;

    private GameObject visualRoot;
    private Material crateMat;
    private Material glowMat;
    private readonly List<UnityEngine.Object> runtimeMaterials = new List<UnityEngine.Object>();

    public void Initialize(Vector3 worldPos, int magazineReward, GameObject optionalCustomPrefab = null)
    {
        baseWorldPos = worldPos;
        transform.position = worldPos;
        MagazinesReward = Mathf.Max(1, magazineReward);
        IsCollected = false;
        bobPhase = Random.Range(0f, Mathf.PI * 2f);

        glowMat = CreateMaterial(new Color(0.18f, 1f, 0.52f, 1f), new Color(0.18f, 1f, 0.52f, 1f), 2.8f, 0.1f, 0.85f);

        if (optionalCustomPrefab != null)
        {
            visualRoot = Instantiate(optionalCustomPrefab, transform);
            visualRoot.transform.localPosition = Vector3.zero;
            visualRoot.transform.localRotation = Quaternion.identity;

            Collider[] cols = visualRoot.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);
        }
        else
        {
            BuildProceduralAmmoCrate();
        }
    }

    private void BuildProceduralAmmoCrate()
    {
        crateMat = CreateMaterial(new Color(0.06f, 0.14f, 0.10f, 1f), Color.black, 0f, 0.45f, 0.65f);
        Material goldMat = CreateMaterial(new Color(1f, 0.82f, 0.18f, 1f), new Color(1f, 0.82f, 0.18f, 1f), 2.4f, 0.2f, 0.85f);

        visualRoot = new GameObject("AmmoCrateVisual");
        visualRoot.transform.SetParent(transform, false);

        // Main compact crate body
        CreateBox("CrateBody", Vector3.zero, new Vector3(0.95f, 0.72f, 0.65f), crateMat);

        // Top & bottom glowing emerald trim
        CreateBox("TrimTop", new Vector3(0f, 0.36f, 0f), new Vector3(1.02f, 0.09f, 0.72f), glowMat);
        CreateBox("TrimBot", new Vector3(0f, -0.36f, 0f), new Vector3(1.02f, 0.09f, 0.72f), glowMat);

        // Glowing golden bullet bars on front and back faces
        for (int side = -1; side <= 1; side += 2)
        {
            float zOff = side * 0.35f;
            CreateBox($"BulletL_{side}", new Vector3(-0.22f, 0f, zOff), new Vector3(0.11f, 0.38f, 0.06f), goldMat);
            CreateBox($"BulletM_{side}", new Vector3(0f, 0f, zOff), new Vector3(0.11f, 0.38f, 0.06f), goldMat);
            CreateBox($"BulletR_{side}", new Vector3(0.22f, 0f, zOff), new Vector3(0.11f, 0.38f, 0.06f), goldMat);
        }

        // Subtle floating halo ring beneath crate
        CreateBox("HaloL", new Vector3(-0.56f, 0f, 0f), new Vector3(0.06f, 0.06f, 0.82f), glowMat);
        CreateBox("HaloR", new Vector3(0.56f, 0f, 0f), new Vector3(0.06f, 0.06f, 0.82f), glowMat);
    }

    void Update()
    {
        if (IsCollected) return;

        float dt = Time.deltaTime;
        transform.Rotate(Vector3.up, rotateSpeed * dt, Space.World);

        Vector3 pos = baseWorldPos;
        pos.y += Mathf.Sin(Time.time * bobSpeed + bobPhase) * bobAmplitude;
        transform.position = pos;
    }

    public bool TryCollect(PlayerInventoryWeapon weapon)
    {
        if (IsCollected) return false;
        IsCollected = true;

        if (weapon != null)
        {
            weapon.AddReserveMagazines(MagazinesReward);
        }

        SFXManager.Instance?.PlayCargoPickup();

        if (visualRoot != null)
        {
            visualRoot.SetActive(false);
        }

        StartCoroutine(CollectBurstRoutine());
        return true;
    }

    private IEnumerator CollectBurstRoutine()
    {
        const int count = 8;
        Transform[] bits = new Transform[count];
        Vector3[] vels = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            GameObject bit = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(bit.GetComponent<Collider>());
            bit.transform.SetParent(transform, true);
            bit.transform.position = transform.position;
            bit.transform.localScale = Vector3.one * 0.16f;

            MeshRenderer rend = bit.GetComponent<MeshRenderer>();
            rend.sharedMaterial = glowMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;

            float angle = (i / (float)count) * Mathf.PI * 2f;
            vels[i] = new Vector3(Mathf.Cos(angle) * 4.5f, Random.Range(2.5f, 5.5f), Mathf.Sin(angle) * 4.5f);
            bits[i] = bit.transform;
        }

        float elapsed = 0f;
        float dur = 0.35f;
        while (elapsed < dur)
        {
            float dt = (Time.timeScale > 0f && !PauseMenuController.IsPaused) ? Time.unscaledDeltaTime : 0f;
            elapsed += dt;
            float scale = Mathf.Lerp(0.16f, 0f, elapsed / dur);

            for (int i = 0; i < count; i++)
            {
                if (bits[i] == null) continue;
                bits[i].position += vels[i] * dt;
                bits[i].localScale = Vector3.one * scale;
            }
            yield return null;
        }

        for (int i = 0; i < count; i++)
        {
            if (bits[i] != null) Destroy(bits[i].gameObject);
        }
    }

    private GameObject CreateBox(string objName, Vector3 localPos, Vector3 scale, Material mat)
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