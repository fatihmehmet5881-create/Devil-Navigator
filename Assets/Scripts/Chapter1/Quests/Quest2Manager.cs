using System.Collections;
using UnityEngine;
using UnityEngine.AI;

[System.Serializable]
public class Quest2Stage
{
    public string stageName;
    public Transform checkpoint;

    [Header("Obstacle (Cube or Laser)")]
    public GameObject obstacleObject;
    public bool dropFromAbove = true;

    [Header("Visual Paths (Alpha Fade)")]
    public Renderer[] pathsToFadeOut;
    public Renderer[] pathsToFadeIn;

    [Header("NavMesh Blockers")]
    public GameObject[] blockersToEnable;
    public GameObject[] blockersToDisable;

    [HideInInspector] public Vector3 obstacleTargetPos;
    [HideInInspector] public bool isTriggered;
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
    [SerializeField] private float fadeDuration = 1f;

    [Header("4 Stages")]
    [SerializeField] private Quest2Stage[] stages;

    private bool positionsCached = false;

    void Awake()
    {
        CacheObstaclePositions();
    }

    void OnEnable()
    {
        StopAllCoroutines();
        CacheObstaclePositions();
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
        SetObjectsActive(stage.blockersToEnable, true);
        SetObjectsActive(stage.blockersToDisable, false);

        if (stage.obstacleObject != null)
        {
            stage.obstacleObject.SetActive(true);

            if (stage.dropFromAbove)
            {
                yield return StartCoroutine(DropObject(stage.obstacleObject, stage.obstacleTargetPos));
            }
        }

        if (stage.pathsToFadeOut != null && stage.pathsToFadeOut.Length > 0)
        {
            StartCoroutine(FadeRenderers(stage.pathsToFadeOut, 1f, 0f, true));
        }

        if (stage.pathsToFadeIn != null && stage.pathsToFadeIn.Length > 0)
        {
            StartCoroutine(FadeRenderers(stage.pathsToFadeIn, 0f, 1f, false));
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

        for (int i = 0; i < obstacles.Length; i++)
        {
            obstacles[i].enabled = true;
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
                stages[i].obstacleObject.SetActive(false);
            }

            if (stages[i].pathsToFadeOut != null)
            {
                for (int j = 0; j < stages[i].pathsToFadeOut.Length; j++)
                {
                    if (stages[i].pathsToFadeOut[j] != null)
                    {
                        stages[i].pathsToFadeOut[j].gameObject.SetActive(true);
                        SetAlpha(stages[i].pathsToFadeOut[j], 1f);
                    }
                }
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