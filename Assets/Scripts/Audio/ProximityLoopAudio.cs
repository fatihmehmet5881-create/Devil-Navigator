using UnityEngine;

public class ProximityLoopAudio : MonoBehaviour
{
    [Header("Audio")]
    [SerializeField] private AudioClip loopClip;
    [Range(0f, 1f)] [SerializeField] private float maxVolume = 0.7f;
    [SerializeField] private bool randomizeStartTime = true;

    [Header("Distance Settings")]
    [Tooltip("Audio plays at full volume within this distance.")]
    [SerializeField] private float minDistance = 1.5f;
    [Tooltip("Audio fades out completely beyond this distance.")]
    [SerializeField] private float maxDistance = 12f;

    [Header("Visibility Check")]
    [Tooltip("Keep ON if this object hides by disabling its Renderer instead of SetActive(false).")]
    [SerializeField] private bool followRendererEnabled = true;

    private AudioSource emitterSource;
    private Transform emitterTransform;
    private Transform listenerTransform;
    private Collider cachedCollider;
    private Renderer cachedRenderer;

    void Awake()
    {
        cachedCollider = GetComponent<Collider>();
        cachedRenderer = GetComponent<Renderer>();

        GameObject emitterObj = new GameObject("ProximityAudioEmitter");
        emitterObj.transform.SetParent(transform, false);
        emitterTransform = emitterObj.transform;

        emitterSource = emitterObj.AddComponent<AudioSource>();
        emitterSource.clip = loopClip;
        emitterSource.loop = true;
        emitterSource.playOnAwake = false;
        emitterSource.spatialBlend = 1f; // Full 3D spatialization (direction + distance rolloff)
        emitterSource.rolloffMode = AudioRolloffMode.Linear;
        emitterSource.minDistance = minDistance;
        emitterSource.maxDistance = maxDistance;
        emitterSource.dopplerLevel = 0f;
        emitterSource.volume = maxVolume;
    }

    [System.Obsolete]
    void Start()
    {
        if (SFXManager.Instance != null && SFXManager.Instance.SfxMixerGroup != null)
        {
            emitterSource.outputAudioMixerGroup = SFXManager.Instance.SfxMixerGroup;
        }

        ResolveListener();
    }

    void OnEnable()
    {
        if (emitterSource == null || loopClip == null) return;

        emitterSource.clip = loopClip;
        if (randomizeStartTime && loopClip.length > 0.1f)
        {
            emitterSource.time = Random.Range(0f, loopClip.length);
        }

        if (!followRendererEnabled || cachedRenderer == null || cachedRenderer.enabled)
        {
            emitterSource.Play();
        }
    }

    void OnDisable()
    {
        if (emitterSource != null && emitterSource.isPlaying)
        {
            emitterSource.Stop();
        }
    }

    [System.Obsolete]
    void Update()
    {
        if (emitterSource == null || loopClip == null) return;

        // Sync playback with renderer visibility if enabled
        if (followRendererEnabled && cachedRenderer != null)
        {
            if (!cachedRenderer.enabled)
            {
                if (emitterSource.isPlaying) emitterSource.Stop();
                return;
            }
            else if (!emitterSource.isPlaying)
            {
                emitterSource.Play();
            }
        }

        // Allow live Inspector adjustments during Play mode
        emitterSource.volume = maxVolume;
        emitterSource.minDistance = Mathf.Max(0.1f, minDistance);
        emitterSource.maxDistance = Mathf.Max(emitterSource.minDistance + 0.1f, maxDistance);

        if (listenerTransform == null) ResolveListener();
        if (listenerTransform == null) return;

        // Move the audio emitter to the closest point on the collider to the listener
        Vector3 targetPoint = transform.position;
        if (CanUseClosestPoint())
        {
            targetPoint = cachedCollider.ClosestPoint(listenerTransform.position);
        }

        emitterTransform.position = targetPoint;
    }

    private bool CanUseClosestPoint()
    {
        if (cachedCollider == null || !cachedCollider.enabled) return false;
        if (cachedCollider is BoxCollider || cachedCollider is SphereCollider || cachedCollider is CapsuleCollider)
            return true;
        if (cachedCollider is MeshCollider mc && mc.convex)
            return true;
        return false;
    }

    [System.Obsolete]
    private void ResolveListener()
    {
        AudioListener listener = FindFirstObjectByType<AudioListener>();
        if (listener != null)
        {
            listenerTransform = listener.transform;
        }
        else if (Camera.main != null)
        {
            listenerTransform = Camera.main.transform;
        }
    }
}