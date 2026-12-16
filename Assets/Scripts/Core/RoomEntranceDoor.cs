using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(MeshRenderer))]
[RequireComponent(typeof(NavMeshObstacle))]
public class RoomEntranceDoor : MonoBehaviour
{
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

    void Awake()
    {
        doorCollider = GetComponent<BoxCollider>();
        doorRenderer = GetComponent<MeshRenderer>();
        doorObstacle = GetComponent<NavMeshObstacle>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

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
    }
}