using UnityEngine;
using UnityEngine.AI;

public class PlayerFootstepAudio : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerNavController playerNavController;
    [SerializeField] private NavMeshAgent playerAgent;

    [Header("Footstep Clips")]
    [SerializeField] private AudioClip[] footstepClips;

    [Header("Step Settings")]
    [Tooltip("Horizontal distance in meters required between consecutive footsteps.")]
    [SerializeField] private float stepDistance = 1.85f;
    [Tooltip("Minimum horizontal speed to count as walking.")]
    [SerializeField] private float minMoveSpeedThreshold = 0.2f;
    [Tooltip("Single-frame jumps larger than this are treated as teleports/warps and ignored.")]
    [SerializeField] private float maxSingleFrameStep = 1.5f;
    [Tooltip("Time standing still before priming the next step for quick response.")]
    [SerializeField] private float idleResetTime = 0.18f;

    [Header("Volume & Pitch")]
    [Range(0f, 1f)] [SerializeField] private float baseVolume = 0.55f;
    [Range(0f, 0.25f)] [SerializeField] private float volumeJitter = 0.07f;
    [Range(0f, 0.25f)] [SerializeField] private float pitchJitter = 0.08f;

    private AudioSource footstepSource;
    private Vector3 lastPosition;
    private float distanceAccumulator;
    private float idleTimer;
    private int lastClipIndex = -1;

    void Awake()
    {
        if (playerNavController == null)
        {
            playerNavController = GetComponent<PlayerNavController>();
        }

        if (playerAgent == null)
        {
            playerAgent = GetComponent<NavMeshAgent>();
        }

        footstepSource = gameObject.AddComponent<AudioSource>();
        footstepSource.playOnAwake = false;
        footstepSource.loop = false;
        footstepSource.spatialBlend = 0f;

        lastPosition = transform.position;
        PrimeFirstStep();
    }

    void Start()
    {
        BindMixerGroup();
    }

    void OnEnable()
    {
        lastPosition = transform.position;
        PrimeFirstStep();
    }

    void Update()
    {
        Vector3 currentPosition = transform.position;

        if (!CanPlayFootsteps() || Time.deltaTime <= 0f)
        {
            lastPosition = currentPosition;
            PrimeFirstStep();
            return;
        }

        Vector2 deltaXZ = new Vector2(currentPosition.x - lastPosition.x, currentPosition.z - lastPosition.z);
        float movedDistance = deltaXZ.magnitude;
        lastPosition = currentPosition;

        // Ignore Warp() or respawn teleports
        if (movedDistance > maxSingleFrameStep)
        {
            PrimeFirstStep();
            return;
        }

        float horizontalSpeed = movedDistance / Time.deltaTime;
        if (horizontalSpeed < minMoveSpeedThreshold)
        {
            idleTimer += Time.deltaTime;
            if (idleTimer >= idleResetTime)
            {
                PrimeFirstStep();
            }
            return;
        }

        idleTimer = 0f;
        distanceAccumulator += movedDistance;

        float requiredDistance = Mathf.Max(0.2f, stepDistance);
        if (distanceAccumulator >= requiredDistance)
        {
            distanceAccumulator -= requiredDistance;
            if (distanceAccumulator >= requiredDistance)
            {
                distanceAccumulator = 0f;
            }

            PlayRandomFootstep();
        }
    }

    private bool CanPlayFootsteps()
    {
        if (footstepClips == null || footstepClips.Length == 0) return false;
        if (playerNavController != null && !playerNavController.enabled) return false;
        if (playerAgent != null && !playerAgent.enabled) return false;
        if (CompanionDialogueManager.Instance != null && CompanionDialogueManager.Instance.IsDialogueActive) return false;
        return true;
    }

    private void PrimeFirstStep()
    {
        // Start partway through a stride so the first step plays shortly after walking begins
        distanceAccumulator = Mathf.Max(0.2f, stepDistance) * 0.65f;
    }

    private void PlayRandomFootstep()
    {
        if (footstepSource == null || footstepClips == null || footstepClips.Length == 0) return;

        BindMixerGroup();

        int index = Random.Range(0, footstepClips.Length);
        if (footstepClips.Length > 1 && index == lastClipIndex)
        {
            index = (index + 1) % footstepClips.Length;
        }
        lastClipIndex = index;

        AudioClip clip = footstepClips[index];
        if (clip == null) return;

        footstepSource.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        float vol = Mathf.Clamp01(baseVolume + Random.Range(-volumeJitter, volumeJitter));
        footstepSource.PlayOneShot(clip, vol);
    }

    private void BindMixerGroup()
    {
        if (footstepSource != null && footstepSource.outputAudioMixerGroup == null &&
            SFXManager.Instance != null && SFXManager.Instance.SfxMixerGroup != null)
        {
            footstepSource.outputAudioMixerGroup = SFXManager.Instance.SfxMixerGroup;
        }
    }
}