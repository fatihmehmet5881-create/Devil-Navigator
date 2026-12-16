using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using TMPro;

public class Quest1Manager : MonoBehaviour
{
    [Header("Checkpoints & Spawn")]
    [SerializeField] private Transform[] checkpoints;
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private Transform respawnPoint;
    [SerializeField] private float checkpointRadius = 1.2f;

    [Header("Rule Settings")]
    [SerializeField] private float requiredWaitTime = 5f;
    [SerializeField] private float entryGracePeriod = 0.25f;
    [SerializeField] private float maxTurnSpeed = 280f;
    [SerializeField] private float subtitleDuration = 2f;

    [Header("Audio & UI")]
    [SerializeField] private AudioSource distractionAudioSource;
    [SerializeField] private AudioClip[] distractionClips;
    [SerializeField] private TextMeshProUGUI subtitleText;

    [Header("Distraction 3D Audio Settings")]
    [SerializeField] private float distractionMinDelay = 0.8f;
    [SerializeField] private float distractionMaxDelay = 2.0f;
    [SerializeField] private float distractionBehindDistance = 1.8f;
    [SerializeField] private float distractionSideOffset = 1.4f;
    [SerializeField] private float distractionHeightOffset = 1.2f;
    [Range(0f, 3f)] [SerializeField] private float distractionVolume = 2.0f;
    [SerializeField] private float distractionMinDistance = 5.0f;
    [SerializeField] private float distractionMaxDistance = 20.0f;

    [Header("Companion Dialogues")]
    [SerializeField] private string failDialogueId = "Quest1_Fail";
    [SerializeField] private string completeDialogueId = "Quest1_Complete";

    [Header("Exit Door")]
    [SerializeField] private RoomExitDoor exitDoor;

    private int currentIndex = 0;
    private float currentTimer = 0f;
    private float smoothedTurnSpeed = 0f;
    private Quaternion lastRotation;
    private bool isWaitingInside = false;
    private bool isCompleted = false;
    private bool isHandlingFail = false;
    private int lastDistractionClipIndex = -1;
    private Coroutine subtitleCoroutine;
    private Coroutine distractionCoroutine;

    void Awake()
    {
        EnsureDistractionAudioSource();
    }

    void Start()
    {
        BindDistractionMixerGroup();
    }

    void OnEnable()
    {
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        EnsureDistractionAudioSource();
        BindDistractionMixerGroup();
        ResetQuestState();
    }

    void OnDisable()
    {
        StopDistractionAudio();
    }

    private void EnsureDistractionAudioSource()
    {
        if (distractionAudioSource == null)
        {
            GameObject emitterObj = new GameObject("Quest1_DistractionEmitter");
            emitterObj.transform.SetParent(transform, false);
            distractionAudioSource = emitterObj.AddComponent<AudioSource>();
        }

        distractionAudioSource.playOnAwake = false;
        distractionAudioSource.loop = false;
        distractionAudioSource.spatialBlend = 1f;
        distractionAudioSource.rolloffMode = AudioRolloffMode.Linear;
        distractionAudioSource.minDistance = distractionMinDistance;
        distractionAudioSource.maxDistance = distractionMaxDistance;
        distractionAudioSource.dopplerLevel = 0f;
        distractionAudioSource.volume = 1f;
    }

    private void BindDistractionMixerGroup()
    {
        if (distractionAudioSource != null && distractionAudioSource.outputAudioMixerGroup == null &&
            SFXManager.Instance != null && SFXManager.Instance.SfxMixerGroup != null)
        {
            distractionAudioSource.outputAudioMixerGroup = SFXManager.Instance.SfxMixerGroup;
        }
    }

    void Update()
    {
        if (isCompleted || isHandlingFail) return;
        if (checkpoints == null || checkpoints.Length == 0 || playerTransform == null) return;

        Transform target = checkpoints[currentIndex];
        if (target == null) return;

        Transform rotSource = cameraTransform != null ? cameraTransform : playerTransform;

        Vector2 playerXZ = new Vector2(playerTransform.position.x, playerTransform.position.z);
        Vector2 targetXZ = new Vector2(target.position.x, target.position.z);
        bool isInside = Vector2.Distance(playerXZ, targetXZ) <= checkpointRadius;

        if (isInside && !isWaitingInside)
        {
            isWaitingInside = true;
            currentTimer = 0f;
            smoothedTurnSpeed = 0f;
            lastRotation = rotSource.rotation;
            ScheduleDistractionSound();
            return;
        }

        if (!isInside && isWaitingInside)
        {
            isWaitingInside = false;
            currentTimer = 0f;
            smoothedTurnSpeed = 0f;
            StopDistractionAudio();
            return;
        }

        if (!isWaitingInside) return;

        currentTimer += Time.deltaTime;

        Quaternion currentRotation = rotSource.rotation;
        float angleDelta = Quaternion.Angle(lastRotation, currentRotation);
        lastRotation = currentRotation;

        if (currentTimer >= entryGracePeriod && Time.deltaTime > 0f)
        {
            float instantSpeed = angleDelta / Time.deltaTime;
            smoothedTurnSpeed = Mathf.Lerp(smoothedTurnSpeed, instantSpeed, Time.deltaTime * 10f);

            if (smoothedTurnSpeed > maxTurnSpeed)
            {
                Debug.LogWarning($"[Quest1] FAIL! Turn speed exceeded limit: {smoothedTurnSpeed:F1}");
                FailAndRespawn();
                return;
            }
        }

        if (currentTimer >= requiredWaitTime)
        {
            CompleteCurrentCheckpoint();
        }
    }

    private void CompleteCurrentCheckpoint()
    {
        isWaitingInside = false;
        smoothedTurnSpeed = 0f;
        StopDistractionAudio();

        SFXManager.Instance?.PlayCheckpointComplete();

        checkpoints[currentIndex].gameObject.SetActive(false);
        currentIndex++;

        if (currentIndex >= checkpoints.Length)
        {
            isCompleted = true;
            if (exitDoor != null) exitDoor.OpenDoor();

            if (!string.IsNullOrWhiteSpace(completeDialogueId) && CompanionDialogueManager.Instance != null)
            {
                CompanionDialogueManager.Instance.StartDialogue(completeDialogueId);
            }
            return;
        }

        checkpoints[currentIndex].gameObject.SetActive(true);
    }

    private void FailAndRespawn()
    {
        if (isHandlingFail) return;

        isHandlingFail = true;
        isWaitingInside = false;
        smoothedTurnSpeed = 0f;
        StopDistractionAudio();

        bool dialogueStarted =
            !string.IsNullOrWhiteSpace(failDialogueId) &&
            CompanionDialogueManager.Instance != null &&
            CompanionDialogueManager.Instance.StartDialogue(failDialogueId, ExecuteRespawnAndReset);

        if (!dialogueStarted)
        {
            ExecuteRespawnAndReset();

            if (subtitleText != null)
            {
                if (subtitleCoroutine != null) StopCoroutine(subtitleCoroutine);
                subtitleCoroutine = StartCoroutine(ShowFailSubtitle());
            }
        }
    }

    private void ExecuteRespawnAndReset()
    {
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

    private IEnumerator ShowFailSubtitle()
    {
        subtitleText.text = "Don't be too curious.";
        yield return new WaitForSeconds(subtitleDuration);
        subtitleText.text = "";
    }

    private void ResetQuestState()
    {
        currentIndex = 0;
        currentTimer = 0f;
        smoothedTurnSpeed = 0f;
        isWaitingInside = false;
        isCompleted = false;
        isHandlingFail = false;

        StopDistractionAudio();

        if (exitDoor != null) exitDoor.CloseDoor(false);

        if (checkpoints == null) return;

        for (int i = 0; i < checkpoints.Length; i++)
        {
            if (checkpoints[i] != null)
            {
                checkpoints[i].gameObject.SetActive(i == 0);
            }
        }
    }

    private void ScheduleDistractionSound()
    {
        StopDistractionAudio();
        if (distractionClips == null || distractionClips.Length == 0) return;

        distractionCoroutine = StartCoroutine(PlayDelayedDistractionRoutine());
    }

    private IEnumerator PlayDelayedDistractionRoutine()
    {
        float maxAllowed = Mathf.Max(0.2f, requiredWaitTime - 0.6f);
        float minD = Mathf.Clamp(distractionMinDelay, 0.1f, maxAllowed);
        float maxD = Mathf.Clamp(distractionMaxDelay, minD, maxAllowed);
        float delay = Random.Range(minD, maxD);

        yield return new WaitForSeconds(delay);

        if (!isWaitingInside || isCompleted || isHandlingFail)
        {
            distractionCoroutine = null;
            yield break;
        }

        PlayDistractionSoundBehindPlayer();
        distractionCoroutine = null;
    }

    private void PlayDistractionSoundBehindPlayer()
    {
        EnsureDistractionAudioSource();
        BindDistractionMixerGroup();

        if (distractionAudioSource == null || distractionClips == null || distractionClips.Length == 0) return;

        Transform refTransform = cameraTransform != null ? cameraTransform : playerTransform;
        if (refTransform != null)
        {
            Vector3 flatForward = refTransform.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = playerTransform != null ? playerTransform.forward : Vector3.forward;
            flatForward.Normalize();

            Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward).normalized;
            float sideSign = Random.value < 0.5f ? -1f : 1f;

            Vector3 basePos = playerTransform != null ? playerTransform.position : refTransform.position;
            Vector3 emitterPos = basePos
                - flatForward * distractionBehindDistance
                + flatRight * (sideSign * distractionSideOffset)
                + Vector3.up * distractionHeightOffset;

            distractionAudioSource.transform.position = emitterPos;
        }

        int index = Random.Range(0, distractionClips.Length);
        if (distractionClips.Length > 1 && index == lastDistractionClipIndex)
        {
            index = (index + 1) % distractionClips.Length;
        }
        lastDistractionClipIndex = index;

        AudioClip clip = distractionClips[index];
        if (clip == null) return;

        distractionAudioSource.volume = 1f;
        distractionAudioSource.minDistance = distractionMinDistance;
        distractionAudioSource.maxDistance = distractionMaxDistance;
        distractionAudioSource.PlayOneShot(clip, distractionVolume);
    }

    private void StopDistractionAudio()
    {
        if (distractionCoroutine != null)
        {
            StopCoroutine(distractionCoroutine);
            distractionCoroutine = null;
        }

        if (distractionAudioSource != null && distractionAudioSource.isPlaying)
        {
            distractionAudioSource.Stop();
        }
    }
}