using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

[System.Serializable]
public class Quest2Stage
{
    public string stageName;
    public Transform checkpoint;

    [Header("Obstacle (Cube or Laser)")]
    public GameObject obstacleObject;
    public bool dropFromAbove = true;

    [Header("Companion Dialogue")]
    public string dialogueId;

    [Header("Visual Paths (Alpha Fade)")]
    public Renderer[] pathsToFadeOut;
    public Renderer[] pathsToFadeIn;

    [Header("NavMesh Blockers")]
    public GameObject[] blockersToEnable;
    public GameObject[] blockersToDisable;

    [HideInInspector] public Vector3 obstacleTargetPos;
    [HideInInspector] public bool isTriggered;
    [HideInInspector] public bool hasPlayedDialogue;
}

public class Quest2Manager : MonoBehaviour
{
    [Header("Player & Settings")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Transform respawnPoint;
    [SerializeField] private float checkpointRadius = 1.5f;

    [Header("Animation Settings")]
    [SerializeField] private float dropHeight = 10f;
    [SerializeField] private float dropDuration = 0.45f;
    [SerializeField] private float fadeDuration = 1.25f;
    [SerializeField] private float obstacleFadeInDuration = 0.5f;
    [SerializeField] private bool fadeInNonDroppingObstacles = true;

    [Header("Dialogue Settings")]
    [SerializeField] private bool playStageDialoguesOnlyOnce = true;

    [Header("4 Stages")]
    [SerializeField] private Quest2Stage[] stages;

    private class MaterialState
    {
        public Material material;
        public bool hasBaseColor;
        public Color originalBaseColor;
        public bool hasColor;
        public Color originalColor;
        public bool hasEmission;
        public Color originalEmissionColor;
        public bool wasOpaque;
        public int originalRenderQueue;
    }

    private bool positionsCached = false;
    private readonly Dictionary<Renderer, MaterialState> materialCache = new Dictionary<Renderer, MaterialState>();

    void Awake()
    {
        CacheObstaclePositions();
        CacheAllMaterials();
    }

    void OnEnable()
    {
        StopAllCoroutines();
        CacheObstaclePositions();
        CacheAllMaterials();
        ResetQuestState();
    }

    private void CacheObstaclePositions()
    {
        if (positionsCached || stages == null) return;

        for (int i = 0; i < stages.Length; i++)
        {
            if (stages[i].obstacleObject != null)
            {
                stages[i].obstacleTargetPos = stages[i].obstacleObject.transform.position;
            }
        }

        positionsCached = true;
    }

    private void CacheAllMaterials()
    {
        if (stages == null) return;

        for (int i = 0; i < stages.Length; i++)
        {
            CacheRendererArray(stages[i].pathsToFadeOut);
            CacheRendererArray(stages[i].pathsToFadeIn);

            if (stages[i].obstacleObject != null)
            {
                CacheRendererArray(stages[i].obstacleObject.GetComponentsInChildren<Renderer>(true));
            }
        }
    }

    private void CacheRendererArray(Renderer[] renderers)
    {
        if (renderers == null) return;

        for (int i = 0; i < renderers.Length; i++)
        {
            CacheRenderer(renderers[i]);
        }
    }

    private MaterialState CacheRenderer(Renderer rend)
    {
        if (rend == null) return null;
        if (materialCache.TryGetValue(rend, out MaterialState existing)) return existing;

        Material mat = rend.material;
        MaterialState state = new MaterialState
        {
            material = mat,
            hasBaseColor = mat.HasProperty("_BaseColor"),
            originalBaseColor = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white,
            hasColor = mat.HasProperty("_Color"),
            originalColor = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white,
            hasEmission = mat.HasProperty("_EmissionColor") && mat.IsKeywordEnabled("_EMISSION"),
            originalEmissionColor = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black,
            wasOpaque = !mat.HasProperty("_Surface") || mat.GetFloat("_Surface") < 0.5f,
            originalRenderQueue = mat.renderQueue
        };

        materialCache[rend] = state;
        return state;
    }

    void Update()
    {
        if (playerTransform == null || stages == null) return;

        Vector2 playerXZ = new Vector2(playerTransform.position.x, playerTransform.position.z);

        for (int i = 0; i < stages.Length; i++)
        {
            Quest2Stage stage = stages[i];
            if (stage.isTriggered || stage.checkpoint == null) continue;

            if (i > 0 && !stages[i - 1].isTriggered) break;

            Vector2 cpXZ = new Vector2(stage.checkpoint.position.x, stage.checkpoint.position.z);
            if (Vector2.Distance(playerXZ, cpXZ) <= checkpointRadius)
            {
                stage.isTriggered = true;
                StartCoroutine(ExecuteStage(stage));
            }
        }
    }

    private IEnumerator ExecuteStage(Quest2Stage stage)
    {
        // Block the old forward path immediately
        SetObjectsActive(stage.blockersToEnable, true);

        // 1. Drop cubes OR smoothly fade in lasers (0 -> 255 in 0.5s)
        if (stage.obstacleObject != null)
        {
            if (stage.dropFromAbove)
            {
                stage.obstacleObject.SetActive(true);
                yield return StartCoroutine(DropObject(stage.obstacleObject, stage.obstacleTargetPos));
            }
            else if (fadeInNonDroppingObstacles)
            {
                Renderer[] obstacleRenderers = stage.obstacleObject.GetComponentsInChildren<Renderer>(true);
                ApplyNormalizedAlpha(obstacleRenderers, 0f, false);
                stage.obstacleObject.SetActive(true);
                yield return StartCoroutine(FadeRenderers(obstacleRenderers, 0f, 1f, false, obstacleFadeInDuration));
            }
            else
            {
                stage.obstacleObject.SetActive(true);
            }
        }

        // 2. Play stage dialogue and wait until it finishes
        bool shouldPlayDialogue =
            !string.IsNullOrWhiteSpace(stage.dialogueId) &&
            CompanionDialogueManager.Instance != null &&
            (!playStageDialoguesOnlyOnce || !stage.hasPlayedDialogue);

        if (shouldPlayDialogue)
        {
            while (CompanionDialogueManager.Instance.IsDialogueActive)
            {
                yield return null;
            }

            bool dialogueDone = false;
            bool started = CompanionDialogueManager.Instance.StartDialogue(stage.dialogueId, () => dialogueDone = true);
            if (started)
            {
                stage.hasPlayedDialogue = true;
                yield return new WaitUntil(() => dialogueDone);
            }
        }

        // 3. After dialogue finishes: lift side blocker and smoothly fade NavMesh paths
        SetObjectsActive(stage.blockersToDisable, false);

        if (stage.pathsToFadeOut != null && stage.pathsToFadeOut.Length > 0)
        {
            StartCoroutine(FadeRenderers(stage.pathsToFadeOut, 1f, 0f, true, fadeDuration));
        }

        if (stage.pathsToFadeIn != null && stage.pathsToFadeIn.Length > 0)
        {
            StartCoroutine(FadeRenderers(stage.pathsToFadeIn, 0f, 1f, false, fadeDuration));
        }
    }

    private IEnumerator DropObject(GameObject obj, Vector3 targetPos)
    {
        NavMeshObstacle[] obstacles = obj.GetComponentsInChildren<NavMeshObstacle>();
        for (int i = 0; i < obstacles.Length; i++)
        {
            obstacles[i].enabled = false;
        }

        Vector3 startPos = targetPos + Vector3.up * dropHeight;
        obj.transform.position = startPos;

        float elapsed = 0f;
        while (elapsed < dropDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dropDuration);
            obj.transform.position = Vector3.Lerp(startPos, targetPos, t * t);
            yield return null;
        }

        obj.transform.position = targetPos;
        SFXManager.Instance?.PlayCubeDrop();

        for (int i = 0; i < obstacles.Length; i++)
        {
            obstacles[i].enabled = true;
        }
    }

    private IEnumerator FadeRenderers(Renderer[] renderers, float startAlpha, float endAlpha, bool disableAtEnd, float duration)
    {
        if (renderers == null || renderers.Length == 0) yield break;

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].gameObject.SetActive(true);
            }
        }

        ApplyNormalizedAlpha(renderers, startAlpha, false);

        float dur = Mathf.Max(0.01f, duration);
        float elapsed = 0f;

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float alpha = Mathf.Lerp(startAlpha, endAlpha, t);
            ApplyNormalizedAlpha(renderers, alpha, false);
            yield return null;
        }

        bool finalizeOpaque = !disableAtEnd && endAlpha >= 0.999f;
        ApplyNormalizedAlpha(renderers, endAlpha, finalizeOpaque);

        if (disableAtEnd)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].gameObject.SetActive(false);
            }
        }
    }

    private void ApplyNormalizedAlpha(Renderer[] renderers, float normalizedAlpha, bool restoreOpaqueIfOriginal)
    {
        if (renderers == null) return;

        float clamped = Mathf.Clamp01(normalizedAlpha);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer rend = renderers[i];
            if (rend == null) continue;

            MaterialState state = CacheRenderer(rend);
            if (state == null || state.material == null) continue;

            if (restoreOpaqueIfOriginal && state.wasOpaque && clamped >= 0.999f)
            {
                MakeMaterialOpaque(state);
            }
            else
            {
                MakeMaterialTransparent(state.material);
            }

            if (state.hasBaseColor)
            {
                Color c = state.originalBaseColor;
                c.a = state.originalBaseColor.a * clamped;
                state.material.SetColor("_BaseColor", c);
            }

            if (state.hasColor)
            {
                Color c = state.originalColor;
                c.a = state.originalColor.a * clamped;
                state.material.SetColor("_Color", c);
            }

            if (state.hasEmission)
            {
                state.material.SetColor("_EmissionColor", state.originalEmissionColor * clamped);
            }
        }
    }

    private void MakeMaterialTransparent(Material mat)
    {
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_SrcBlendAlpha")) mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
        if (mat.HasProperty("_DstBlendAlpha")) mat.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
    }

    private void MakeMaterialOpaque(MaterialState state)
    {
        Material mat = state.material;
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.One);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.Zero);
        if (mat.HasProperty("_SrcBlendAlpha")) mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
        if (mat.HasProperty("_DstBlendAlpha")) mat.SetInt("_DstBlendAlpha", (int)BlendMode.Zero);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 1);

        mat.SetOverrideTag("RenderType", "Opaque");
        mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = state.originalRenderQueue;
    }

    private void SetObjectsActive(GameObject[] objects, bool state)
    {
        if (objects == null) return;
        for (int i = 0; i < objects.Length; i++)
        {
            if (objects[i] != null) objects[i].SetActive(state);
        }
    }

    public void RespawnPlayer()
    {
        StopAllCoroutines();

        if (playerTransform != null && respawnPoint != null)
        {
            NavMeshAgent agent = playerTransform.GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                if (agent.isOnNavMesh) agent.ResetPath();
                agent.Warp(respawnPoint.position);
            }
            else
            {
                playerTransform.position = respawnPoint.position;
            }

            playerTransform.rotation = respawnPoint.rotation;
        }

        ResetQuestState();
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

    private void ResetQuestState()
    {
        if (stages == null) return;

        for (int i = 0; i < stages.Length; i++)
        {
            stages[i].isTriggered = false;

            if (stages[i].checkpoint != null)
            {
                MeshRenderer cpRenderer = stages[i].checkpoint.GetComponent<MeshRenderer>();
                if (cpRenderer != null) cpRenderer.enabled = false;

                Collider cpCollider = stages[i].checkpoint.GetComponent<Collider>();
                if (cpCollider != null) cpCollider.enabled = false;
            }

            if (stages[i].obstacleObject != null)
            {
                stages[i].obstacleObject.transform.position = stages[i].obstacleTargetPos;
                ApplyNormalizedAlpha(stages[i].obstacleObject.GetComponentsInChildren<Renderer>(true), 1f, true);
                stages[i].obstacleObject.SetActive(false);
            }

            if (stages[i].pathsToFadeOut != null)
            {
                for (int j = 0; j < stages[i].pathsToFadeOut.Length; j++)
                {
                    if (stages[i].pathsToFadeOut[j] != null)
                    {
                        stages[i].pathsToFadeOut[j].gameObject.SetActive(true);
                    }
                }
                ApplyNormalizedAlpha(stages[i].pathsToFadeOut, 1f, true);
            }

            DisableRenderers(stages[i].blockersToEnable);
            DisableRenderers(stages[i].blockersToDisable);

            SetObjectsActive(stages[i].blockersToEnable, false);
            SetObjectsActive(stages[i].blockersToDisable, true);
        }

        for (int i = 0; i < stages.Length; i++)
        {
            if (stages[i].pathsToFadeIn != null)
            {
                for (int j = 0; j < stages[i].pathsToFadeIn.Length; j++)
                {
                    if (stages[i].pathsToFadeIn[j] != null)
                    {
                        stages[i].pathsToFadeIn[j].gameObject.SetActive(false);
                    }
                }
            }
        }
    }
}