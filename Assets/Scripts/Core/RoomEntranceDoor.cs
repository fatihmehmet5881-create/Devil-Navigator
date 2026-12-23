using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(MeshRenderer))]
[RequireComponent(typeof(NavMeshObstacle))]
public class RoomEntranceDoor : MonoBehaviour
{
    [Header("Auto-Save Settings")]
    [Tooltip("Quest index for the room this door leads into (1 for Quest1, 2 for Quest2...).")]
    [SerializeField] private int questIndex = 1;
    [SerializeField] private bool autoSaveOnEnter = true;

    [Header("Room Exit Door")]
    [SerializeField] private RoomExitDoor roomExitDoor;

    [Header("Previous Areas To Disable")]
    [SerializeField] private GameObject previousRoom;
    [SerializeField] private GameObject previousCorridor;

    [Header("Push Settings")]
    [SerializeField] private float pushDistance = 2f;

    private BoxCollider doorCollider;
    private MeshRenderer doorRenderer;
    private NavMeshObstacle doorObstacle;
    private bool hasTriggered = false;

    void Awake()
    {
        CacheComponents();
    }

    private void CacheComponents()
    {
        if (doorCollider == null) doorCollider = GetComponent<BoxCollider>();
        if (doorRenderer == null) doorRenderer = GetComponent<MeshRenderer>();
        if (doorObstacle == null) doorObstacle = GetComponent<NavMeshObstacle>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasTriggered || !other.CompareTag("Player")) return;
        hasTriggered = true;

        CacheComponents();

        NavMeshAgent agent = other.GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            agent.Move(Vector3.forward * pushDistance);
        }

        doorCollider.isTrigger = false;
        doorRenderer.enabled = true;
        doorObstacle.enabled = true;

        SFXManager.Instance?.PlayDoorSlide();
        if (roomExitDoor != null) roomExitDoor.CloseDoor(false);
        if (previousRoom != null) previousRoom.SetActive(false);
        if (previousCorridor != null) previousCorridor.SetActive(false);

        if (autoSaveOnEnter)
        {
            PlayerInventoryWeapon inv = other.GetComponent<PlayerInventoryWeapon>();
            GameSaveManager.SaveProgress(SceneManager.GetActiveScene().name, questIndex, inv);
        }
    }

    public void LockDoorForCheckpointLoad()
    {
        hasTriggered = true;
        CacheComponents();

        doorCollider.isTrigger = false;
        doorRenderer.enabled = true;
        doorObstacle.enabled = true;

        if (roomExitDoor != null) roomExitDoor.CloseDoor(false);
        if (previousRoom != null) previousRoom.SetActive(false);
        if (previousCorridor != null) previousCorridor.SetActive(false);
    }

    public Vector3 GetAutoSpawnPosition()
    {
        float offset = Mathf.Max(pushDistance, 2f);
        return transform.position + Vector3.forward * offset;
    }
}