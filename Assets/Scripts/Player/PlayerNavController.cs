using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

[RequireComponent(typeof(NavMeshAgent))]
public class PlayerNavController : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private bool freeRoam = false;
    [SerializeField] private PlayerCargoController cargoController;

    [Header("Camera Look")]
    [SerializeField] private Transform playerCamera;
    [SerializeField] private float mouseSensitivity = 0.25f;

    private NavMeshAgent agent;
    private float verticalLookRotation = 0f;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.speed = moveSpeed;
        agent.updateRotation = false;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        HandleMouseLook();
        HandleNavMeshMovement();
    }

    void HandleMouseLook()
    {
        if (playerCamera == null || Mouse.current == null) return;

        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        float mouseX = mouseDelta.x * mouseSensitivity;
        float mouseY = mouseDelta.y * mouseSensitivity;

        transform.Rotate(Vector3.up * mouseX);

        verticalLookRotation -= mouseY;
        verticalLookRotation = Mathf.Clamp(verticalLookRotation, -75f, 75f);
        playerCamera.localRotation = Quaternion.Euler(verticalLookRotation, 0f, 0f);
    }

    void HandleNavMeshMovement()
    {
        if (Keyboard.current == null) return;

        float vertical = 0f;
        if (Keyboard.current.wKey.isPressed) vertical += 1f;
        if (Keyboard.current.sKey.isPressed) vertical -= 1f;

        float horizontal = 0f;
        if (Keyboard.current.dKey.isPressed) horizontal += 1f;
        if (Keyboard.current.aKey.isPressed) horizontal -= 1f;

        Vector3 moveDirection;

        if (!freeRoam)
        {
            moveDirection = transform.forward * vertical;
        }
        else
        {
            moveDirection = (transform.forward * vertical + transform.right * horizontal).normalized;
        }

        if (moveDirection.sqrMagnitude > 0.01f)
        {
            float currentSpeed = moveSpeed * (cargoController != null ? cargoController.SpeedMultiplier : 1f);
            agent.Move(moveDirection * currentSpeed * Time.deltaTime);
        }
    }

    public void SetFreeRoam(bool isFree)
    {
        freeRoam = isFree;
    }
}