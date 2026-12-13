using UnityEngine;

public class Chapter1Manager : MonoBehaviour
{
    [Header("Initial Active Objects")]
    [SerializeField] private GameObject[] objectsToEnable;

    [Header("Initial Inactive Objects")]
    [SerializeField] private GameObject[] objectsToDisable;

    void Awake()
    {
        if(objectsToEnable != null) for(int i = 0; i < objectsToEnable.Length; i++) if(objectsToEnable[i] != null) objectsToEnable[i].SetActive(true);
        if(objectsToDisable != null) for(int i = 0; i < objectsToDisable.Length; i++) if(objectsToDisable[i] != null) objectsToDisable[i].SetActive(false);
    }
}