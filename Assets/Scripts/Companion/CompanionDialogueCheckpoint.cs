using UnityEngine;

public class CompanionDialogueCheckpoint : MonoBehaviour
{
    [SerializeField] private Transform playerTransform;
    [SerializeField] private string dialogueId;
    [SerializeField] private float triggerRadius = 1.6f;
    [SerializeField] private bool triggerOnce = true;

    [Header("Companion Mood (Optional)")]
    [SerializeField] private CompanionCameraController companionCamera;
    [SerializeField] private bool setAngryOnTrigger = false;
    [SerializeField] private bool keepAngryAfterDialogue = true;

    private bool hasTriggered = false;

    [System.Obsolete]
    void Start()
    {
        if (playerTransform == null)
        {
            PlayerNavController p = FindFirstObjectByType<PlayerNavController>();
            if (p != null) playerTransform = p.transform;
        }

        if (companionCamera == null)
        {
            companionCamera = FindFirstObjectByType<CompanionCameraController>();
        }

        MeshRenderer rend = GetComponent<MeshRenderer>();
        if (rend != null) rend.enabled = false;

        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;
    }

    void Update()
    {
        if (hasTriggered && triggerOnce) return;
        if (playerTransform == null || CompanionDialogueManager.Instance == null) return;
        if (CompanionDialogueManager.Instance.IsDialogueActive) return;

        Vector2 playerXZ = new Vector2(playerTransform.position.x, playerTransform.position.z);
        Vector2 cpXZ = new Vector2(transform.position.x, transform.position.z);

        if (Vector2.Distance(playerXZ, cpXZ) <= triggerRadius)
        {
            if (setAngryOnTrigger && companionCamera != null)
            {
                companionCamera.SetAngryMode(true);
            }

            bool started = CompanionDialogueManager.Instance.StartDialogue(dialogueId, () =>
            {
                if (setAngryOnTrigger && !keepAngryAfterDialogue && companionCamera != null)
                {
                    companionCamera.SetAngryMode(false);
                }
            });

            if (started)
            {
                hasTriggered = true;
            }
            else if (setAngryOnTrigger && !keepAngryAfterDialogue && companionCamera != null)
            {
                companionCamera.SetAngryMode(false);
            }
        }
    }

    public void ResetTrigger()
    {
        hasTriggered = false;
    }
}