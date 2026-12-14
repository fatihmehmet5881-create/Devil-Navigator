using UnityEngine;

public class CompanionDialogueCheckpoint : MonoBehaviour
{
    [SerializeField] private Transform playerTransform;
    [SerializeField] private string dialogueId;
    [SerializeField] private float triggerRadius = 1.6f;
    [SerializeField] private bool triggerOnce = true;

    private bool hasTriggered = false;

    [System.Obsolete]
    void Start()
    {
        if (playerTransform == null)
        {
            PlayerNavController p = FindFirstObjectByType<PlayerNavController>();
            if (p != null) playerTransform = p.transform;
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
            if (CompanionDialogueManager.Instance.StartDialogue(dialogueId))
            {
                hasTriggered = true;
            }
        }
    }

    public void ResetTrigger()
    {
        hasTriggered = false;
    }
}