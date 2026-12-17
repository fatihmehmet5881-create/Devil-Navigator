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
    private float sensitivityMultiplier = 1f;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.speed = moveSpeed;
        agent.updateRotation = false;

        RefreshSensitivity();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void RefreshSensitivity()
    {
        sensitivityMultiplier = GameSettingsManager.SensitivityMultiplier;
    }

    void Update()
    {
        HandleMouseLook();
        HandleNavMeshMovement();
    }

    void HandleMouseLook()
    {
        if (playerCamera == null || Mouse.current == null) return;
        if (Time.timeScale == 0f || Cursor.lockState != CursorLockMode.Locked) return;

        float effectiveSensitivity = mouseSensitivity * sensitivityMultiplier;
        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        float mouseX = mouseDelta.x * effectiveSensitivity;
        float mouseY = mouseDelta.y * effectiveSensitivity;

        transform.Rotate(Vector3.up * mouseX);

        verticalLookRotation -= mouseY;
        verticalLookRotation = Mathf.Clamp(verticalLookRotation, -75f, 75f);
        playerCamera.localRotation = Quaternion.Euler(verticalLookRotation, 0f, 0f);
    }

    void HandleNavMeshMovement()
    {
        if (Keyboard.current == null || Time.timeScale == 0f) return;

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