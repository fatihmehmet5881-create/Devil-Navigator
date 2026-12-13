using UnityEngine;

public class CargoSlot : MonoBehaviour
{
    [SerializeField] private CargoSize acceptedSize;
    [SerializeField] private Transform snapPoint;
    [SerializeField] private bool isActiveSlot = true;

    private CargoItem placedCargo;

    public CargoSize AcceptedSize => acceptedSize;
    public bool IsOccupied => placedCargo != null;
    public bool IsActiveSlot => isActiveSlot;
    public CargoItem PlacedCargo => placedCargo;

    public void SetSlotActive(bool active)
    {
        isActiveSlot = active;
    }

    public bool CanAccept(CargoItem item)
    {
        if (!isActiveSlot || IsOccupied || item == null) return false;
        return item.Size == acceptedSize;
    }

    public void PlaceCargo(CargoItem item)
    {
        placedCargo = item;
        item.SetHeldState(false);
        item.AssignSlot(this);

        if (snapPoint != null)
        {
            item.transform.position = snapPoint.position;
            item.transform.rotation = snapPoint.rotation;
        }
        else
        {
            item.transform.rotation = transform.rotation;
            Vector3 pos = transform.position;
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                pos.y = col.bounds.max.y + item.GetHalfHeight();
            }
            else
            {
                pos.y = transform.position.y + (transform.localScale.y * 0.5f) + item.GetHalfHeight();
            }
            item.transform.position = pos;
        }
    }

    public void ClearSlot()
    {
        placedCargo = null;
    }
}