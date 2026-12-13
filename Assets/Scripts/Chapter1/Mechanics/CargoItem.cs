using UnityEngine;

public enum CargoSize
{
    Size3x3,
    Size4x4,
    Size5x5
}

public class CargoItem : MonoBehaviour
{
    [SerializeField] private CargoSize cargoSize;

    private Collider itemCollider;
    private bool isLocked = false;
    private bool wasSabotaged = false;
    private CargoSlot currentSlot;

    public CargoSize Size => cargoSize;
    public bool IsLocked => isLocked;
    public bool WasSabotaged => wasSabotaged;
    public CargoSlot CurrentSlot => currentSlot;

    void Awake()
    {
        itemCollider = GetComponent<Collider>();
    }

    public float GetSpeedMultiplier()
    {
        switch (cargoSize)
        {
            case CargoSize.Size3x3: return 0.75f;
            case CargoSize.Size4x4: return 0.5f;
            case CargoSize.Size5x5: return 1f / 3f;
            default: return 1f;
        }
    }

    public void SetHeldState(bool held)
    {
        if (itemCollider != null)
        {
            itemCollider.enabled = !held;
        }

        if (held && currentSlot != null)
        {
            currentSlot.ClearSlot();
            currentSlot = null;
        }
    }

    public void SetLocked(bool locked)
    {
        isLocked = locked;
    }

    public void MarkSabotaged()
    {
        wasSabotaged = true;
    }

    public void ResetSabotaged()
    {
        wasSabotaged = false;
    }

    public void AssignSlot(CargoSlot slot)
    {
        currentSlot = slot;
    }

    public float GetHalfHeight()
    {
        Renderer rend = GetComponent<Renderer>();
        if (rend != null) return rend.bounds.extents.y;
        return transform.localScale.y * 0.5f;
    }
}