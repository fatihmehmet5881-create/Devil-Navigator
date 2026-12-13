using UnityEngine;

public class DoorOpenCheckpoint : MonoBehaviour
{
    [SerializeField] private Transform playerTransform;
    [SerializeField] private RoomExitDoor exitDoor;
    [SerializeField] private float triggerRadius = 1.5f;

    private bool isOpened = false;

    void OnEnable()
    {
        isOpened = false;

        MeshRenderer rend = GetComponent<MeshRenderer>();
        if (rend != null) rend.enabled = false;

        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;

        if (exitDoor != null) exitDoor.CloseDoor();
    }

    void Update()
    {
        if (isOpened || playerTransform == null || exitDoor == null) return;

        Vector2 playerXZ = new Vector2(playerTransform.position.x, playerTransform.position.z);
        Vector2 cpXZ = new Vector2(transform.position.x, transform.position.z);

        if (Vector2.Distance(playerXZ, cpXZ) <= triggerRadius)
        {
            isOpened = true;
            exitDoor.OpenDoor();
        }
    }
}