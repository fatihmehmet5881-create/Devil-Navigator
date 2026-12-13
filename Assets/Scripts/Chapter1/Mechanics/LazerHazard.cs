using UnityEngine;

public class LaserHazard : MonoBehaviour
{
    [SerializeField] private Quest2Manager quest2Manager;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        if (quest2Manager != null)
        {
            quest2Manager.RespawnPlayer();
        }
    }
}