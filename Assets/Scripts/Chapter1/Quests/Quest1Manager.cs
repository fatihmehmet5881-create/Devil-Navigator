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
    private Coroutine subtitleCoroutine;

    void OnEnable()
    {
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
        ResetQuestState();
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
            PlayDistractionSound();
            return;
        }

        if (!isInside && isWaitingInside)
        {
            isWaitingInside = false;
            currentTimer = 0f;
            smoothedTurnSpeed = 0f;
            if (distractionAudioSource != null) distractionAudioSource.Stop();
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

            Debug.Log($"Instant: {instantSpeed:F1} | Smoothed: {smoothedTurnSpeed:F1} / Limit: {maxTurnSpeed}");

            if (smoothedTurnSpeed > maxTurnSpeed)
            {
                Debug.LogWarning($"FAIL! Turn speed exceeded limit: {smoothedTurnSpeed:F1}");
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
        if (distractionAudioSource != null) distractionAudioSource.Stop();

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
        if (distractionAudioSource != null) distractionAudioSource.Stop();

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

    private void PlayDistractionSound()
    {
        if (distractionAudioSource == null || distractionClips == null || distractionClips.Length == 0) return;

        AudioClip clip = distractionClips[Random.Range(0, distractionClips.Length)];
        distractionAudioSource.clip = clip;
        distractionAudioSource.Play();
    }
}