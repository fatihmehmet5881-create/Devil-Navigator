using UnityEngine;

public class WeaponPickup : MonoBehaviour
{
    [Header("Weapon References")]
    [SerializeField] private Transform muzzlePoint;

    [Header("Optional Hold Override")]
    [SerializeField] private bool useCustomHoldTransform = false;
    [SerializeField] private Vector3 customLocalPosition = new Vector3(0.32f, -0.26f, 0.58f);
    [SerializeField] private Vector3 customLocalEuler = Vector3.zero;

    public bool IsPickedUp { get; private set; }
    public Transform MuzzlePoint => muzzlePoint;
    public bool UseCustomHoldTransform => useCustomHoldTransform;
    public Vector3 CustomLocalPosition => customLocalPosition;
    public Vector3 CustomLocalEuler => customLocalEuler;

    public void OnPickedUp()
    {
        IsPickedUp = true;

        // Disable colliders and rigidbody so the held weapon never blocks raycasts or physics
        Collider[] cols = GetComponentsInChildren<Collider>(true);
        foreach (Collider c in cols)
        {
            c.enabled = false;
        }

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }
    }
}