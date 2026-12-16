using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(MeshRenderer))]
[RequireComponent(typeof(NavMeshObstacle))]
public class RoomExitDoor : MonoBehaviour
{
    [Header("Next Areas To Enable")]
    [SerializeField] private GameObject nextRoom;
    [SerializeField] private GameObject nextCorridor;

    private BoxCollider doorCollider;
    private MeshRenderer doorRenderer;
    private NavMeshObstacle doorObstacle;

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

    private void EnableNextAreas()
    {
        if (nextRoom != null && !nextRoom.activeSelf) nextRoom.SetActive(true);
        if (nextCorridor != null && !nextCorridor.activeSelf) nextCorridor.SetActive(true);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        EnableNextAreas();
    }

    public void OpenDoor()
    {
        CacheComponents();
        doorCollider.isTrigger = true;
        doorRenderer.enabled = false;
        doorObstacle.enabled = false;

        SFXManager.Instance?.PlayDoorSlide();
        EnableNextAreas();
    }

    public void CloseDoor(bool playSound = true)
    {
        CacheComponents();
        doorCollider.isTrigger = false;
        doorRenderer.enabled = true;
        doorObstacle.enabled = true;

        if (playSound) SFXManager.Instance?.PlayDoorSlide();
    }
}