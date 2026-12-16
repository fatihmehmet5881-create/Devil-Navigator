using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

public class PlayerCargoController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private NavMeshAgent playerAgent;

    [Header("Interaction Settings")]
    [SerializeField] private Key interactKey = Key.E;
    [SerializeField] private float interactDistance = 8f;
    [SerializeField] private Vector3 holdOffset = new Vector3(0f, -0.3f, 2.2f);
    [SerializeField] private float holdFollowSpeed = 15f;

    private CargoItem heldCargo;
    private float baseAgentSpeed;
    private bool inputLocked = false;

    public CargoItem HeldCargo => heldCargo;
    public float SpeedMultiplier => heldCargo != null ? heldCargo.GetSpeedMultiplier() : 1f;
    public event Action<CargoSlot, CargoItem> OnCargoPlaced;

    private Vector3 savedHoldOffset;
    private bool hasSavedOffset = false;

    void Awake()
    {
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (playerAgent == null)
        {
            playerAgent = GetComponent<NavMeshAgent>();
        }

        if (playerAgent != null)
        {
            baseAgentSpeed = playerAgent.speed;
        }
    }

    void Update()
    {
        if (heldCargo != null && cameraTransform != null)
        {
            Vector3 targetPos = cameraTransform.TransformPoint(holdOffset);
            heldCargo.transform.position = Vector3.Lerp(heldCargo.transform.position, targetPos, Time.deltaTime * holdFollowSpeed);
            heldCargo.transform.rotation = Quaternion.Lerp(heldCargo.transform.rotation, cameraTransform.rotation, Time.deltaTime * holdFollowSpeed);
        }

        if (inputLocked) return;

        if (Keyboard.current != null && Keyboard.current[interactKey].wasPressedThisFrame)
        {
            if (heldCargo == null)
            {
                TryPickUp();
            }
            else
            {
                TryPlace();
            }
        }
    }

    private void TryPickUp()
    {
        if (cameraTransform == null) return;

        Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            CargoItem item = hit.collider.GetComponentInParent<CargoItem>();
            if (item != null && !item.IsLocked)
            {
                heldCargo = item;
                heldCargo.SetHeldState(true);
                ApplySpeedMultiplier();
                SFXManager.Instance?.PlayCargoPickup();
            }
        }
    }

    private void TryPlace()
    {
        if (cameraTransform == null || heldCargo == null) return;

        Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            CargoSlot slot = hit.collider.GetComponentInParent<CargoSlot>();
            if (slot != null && slot.CanAccept(heldCargo))
            {
                CargoItem placedItem = heldCargo;
                heldCargo = null;
                slot.PlaceCargo(placedItem);
                ApplySpeedMultiplier();
                SFXManager.Instance?.PlayCargoDrop();
                OnCargoPlaced?.Invoke(slot, placedItem);
            }
        }
    }

    public CargoItem ForceReleaseCargo()
    {
        if (heldCargo == null) return null;

        CargoItem released = heldCargo;
        heldCargo = null;
        ApplySpeedMultiplier();
        return released;
    }

    public void SetInputLocked(bool locked)
    {
        inputLocked = locked;
    }

    public void SetTemporaryZOffset(float zOffset)
    {
        if (!hasSavedOffset)
        {
            savedHoldOffset = holdOffset;
            hasSavedOffset = true;
        }

        holdOffset.z = zOffset;
    }

    public void RestoreHoldOffset()
    {
        if (hasSavedOffset)
        {
            holdOffset = savedHoldOffset;
            hasSavedOffset = false;
        }
    }

    private void ApplySpeedMultiplier()
    {
        if (playerAgent != null)
        {
            playerAgent.speed = baseAgentSpeed * SpeedMultiplier;
        }
    }
}