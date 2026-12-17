using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

[System.Serializable]
public class QuestCheckpointData
{
    [Tooltip("RoomEntranceDoor'a verdiğin Quest Index ile birebir aynı olmalı (0..9).")]
    public int questIndex;

    [Tooltip("Bu Quest'in ana oda objesi (örn: Quest0, Quest1...).")]
    public GameObject questRoom;

    [Tooltip("Bu oda yüklenirken ekstra açık olması gereken obje varsa (örn: Quest0 için Corridor1).")]
    public GameObject[] extraObjectsToEnable;

    [Tooltip("Bu odanın girişindeki RoomEntranceDoor (Quest0 için boş bırak).")]
    public RoomEntranceDoor entranceDoor;

    [Tooltip("İsteğe bağlı: Boş bırakırsan oyuncu otomatik olarak giriş kapısının 2m önünde doğar.")]
    public Transform customSpawnPoint;

    [Tooltip("Bu odada A/D yan yürüme (Free Roam) açık mı?")]
    public bool enableFreeRoam = true;

    [Tooltip("Bu odaya Continue ile dönüldüğünde çalacak müzik modu.")]
    public MusicMode musicMode = MusicMode.Lab;

    [Tooltip("Bu odaya Continue ile dönüldüğünde silah otomatik elde başlasın mı? (Quest 9 için aç)")]
    public bool giveWeaponOnLoad = false;
}

public class Chapter1Manager : MonoBehaviour
{
    [Header("Player & Weapon References")]
    [SerializeField] private PlayerNavController playerNavController;
    [SerializeField] private PlayerInventoryWeapon playerInventoryWeapon;
    [SerializeField] private WeaponPickup chapterWeaponPickup;

    [Header("Initial Active Objects")]
    [SerializeField] private GameObject[] objectsToEnable;

    [Header("Initial Inactive Objects")]
    [SerializeField] private GameObject[] objectsToDisable;

    [Header("Quest Checkpoints (0 - 9)")]
    [SerializeField] private QuestCheckpointData[] checkpoints;

    private QuestCheckpointData pendingCheckpointToLoad;

    void Awake()
    {
        if (GameSaveManager.ShouldLoadFromSave)
        {
            pendingCheckpointToLoad = FindCheckpoint(GameSaveManager.SavedQuestIndex);
        }

        if (pendingCheckpointToLoad != null)
        {
            ApplyCheckpointSceneState(pendingCheckpointToLoad);
        }
        else
        {
            ApplyDefaultSceneState();
        }
    }

    [System.Obsolete]
    void Start()
    {
        if (pendingCheckpointToLoad != null)
        {
            GameSaveManager.ConsumeLoadFlag();
            ApplyCheckpointRuntimeState(pendingCheckpointToLoad);
            pendingCheckpointToLoad = null;
        }
        else if (!GameSaveManager.HasSave)
        {
            if (playerInventoryWeapon == null && playerNavController != null)
            {
                playerInventoryWeapon = playerNavController.GetComponent<PlayerInventoryWeapon>();
            }

            GameSaveManager.SaveProgress(SceneManager.GetActiveScene().name, 0, playerInventoryWeapon);
        }
    }

    private void ApplyDefaultSceneState()
    {
        if (objectsToEnable != null)
        {
            for (int i = 0; i < objectsToEnable.Length; i++)
            {
                if (objectsToEnable[i] != null) objectsToEnable[i].SetActive(true);
            }
        }

        if (objectsToDisable != null)
        {
            for (int i = 0; i < objectsToDisable.Length; i++)
            {
                if (objectsToDisable[i] != null) objectsToDisable[i].SetActive(false);
            }
        }
    }

    private void ApplyCheckpointSceneState(QuestCheckpointData target)
    {
        HashSet<GameObject> targetObjects = new HashSet<GameObject>();
        if (target.questRoom != null) targetObjects.Add(target.questRoom);
        if (target.extraObjectsToEnable != null)
        {
            for (int i = 0; i < target.extraObjectsToEnable.Length; i++)
            {
                if (target.extraObjectsToEnable[i] != null) targetObjects.Add(target.extraObjectsToEnable[i]);
            }
        }

        HashSet<GameObject> otherCheckpointObjects = new HashSet<GameObject>();
        if (checkpoints != null)
        {
            for (int i = 0; i < checkpoints.Length; i++)
            {
                QuestCheckpointData cp = checkpoints[i];
                if (cp == null || cp == target) continue;

                if (cp.questRoom != null && !targetObjects.Contains(cp.questRoom))
                    otherCheckpointObjects.Add(cp.questRoom);

                if (cp.extraObjectsToEnable != null)
                {
                    for (int j = 0; j < cp.extraObjectsToEnable.Length; j++)
                    {
                        GameObject extra = cp.extraObjectsToEnable[j];
                        if (extra != null && !targetObjects.Contains(extra))
                            otherCheckpointObjects.Add(extra);
                    }
                }
            }
        }

        if (objectsToEnable != null)
        {
            for (int i = 0; i < objectsToEnable.Length; i++)
            {
                GameObject obj = objectsToEnable[i];
                if (obj != null && !otherCheckpointObjects.Contains(obj))
                {
                    obj.SetActive(true);
                }
            }
        }

        if (objectsToDisable != null)
        {
            for (int i = 0; i < objectsToDisable.Length; i++)
            {
                GameObject obj = objectsToDisable[i];
                if (obj != null && !targetObjects.Contains(obj))
                {
                    obj.SetActive(false);
                }
            }
        }

        foreach (GameObject obj in otherCheckpointObjects)
        {
            if (obj != null) obj.SetActive(false);
        }

        foreach (GameObject obj in targetObjects)
        {
            if (obj != null) obj.SetActive(true);
        }
    }

    [System.Obsolete]
    private void ApplyCheckpointRuntimeState(QuestCheckpointData target)
    {
        // 1. Giris kapisini sessizce kilitle
        if (target.entranceDoor != null)
        {
            target.entranceDoor.LockDoorForCheckpointLoad();
        }

        // 2. Oyuncuyu hedef konuma isinla
        if (playerNavController == null)
        {
            playerNavController = FindFirstObjectByType<PlayerNavController>();
        }

        if (playerNavController != null)
        {
            bool hasTargetPosition = false;
            Vector3 desiredPosition = playerNavController.transform.position;
            Quaternion desiredRotation = playerNavController.transform.rotation;

            if (target.customSpawnPoint != null)
            {
                desiredPosition = target.customSpawnPoint.position;
                desiredRotation = target.customSpawnPoint.rotation;
                hasTargetPosition = true;
            }
            else if (target.entranceDoor != null)
            {
                desiredPosition = target.entranceDoor.GetAutoSpawnPosition();
                desiredRotation = Quaternion.LookRotation(Vector3.forward);
                hasTargetPosition = true;
            }

            if (hasTargetPosition)
            {
                Vector3 finalPosition = desiredPosition;
                if (NavMesh.SamplePosition(desiredPosition, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                {
                    finalPosition = hit.position;
                }

                NavMeshAgent agent = playerNavController.GetComponent<NavMeshAgent>();
                if (agent != null && agent.enabled)
                {
                    agent.Warp(finalPosition);
                }
                else
                {
                    playerNavController.transform.position = finalPosition;
                }

                playerNavController.transform.rotation = desiredRotation;
            }

            playerNavController.SetFreeRoam(target.enableFreeRoam);
        }

        // 3. O odanin muzik modunu baslat
        if (SyncedMusicPlayer.Instance != null)
        {
            SyncedMusicPlayer.Instance.SetMusicMode(target.musicMode);
        }

        // 4. Silahi ve kayitli mermi/sarjor/can durumunu birebir geri yukle
        if (playerInventoryWeapon == null && playerNavController != null)
        {
            playerInventoryWeapon = playerNavController.GetComponent<PlayerInventoryWeapon>();
        }

        if (playerInventoryWeapon != null)
        {
            bool shouldGiveWeapon = target.giveWeaponOnLoad ||
                                    (GameSaveManager.HasSavedPlayerState && GameSaveManager.SavedHasWeapon);

            if (shouldGiveWeapon && chapterWeaponPickup != null)
            {
                playerInventoryWeapon.ForceAcquireWeapon(chapterWeaponPickup, true);
            }

            if (GameSaveManager.HasSavedPlayerState)
            {
                playerInventoryWeapon.RestoreSavedState(
                    GameSaveManager.SavedAmmoInMag,
                    GameSaveManager.SavedReserveMags,
                    GameSaveManager.SavedHealth,
                    GameSaveManager.SavedSurvivalMode
                );
            }
        }
    }

    private QuestCheckpointData FindCheckpoint(int questIndex)
    {
        if (checkpoints == null) return null;

        for (int i = 0; i < checkpoints.Length; i++)
        {
            if (checkpoints[i] != null && checkpoints[i].questIndex == questIndex)
            {
                return checkpoints[i];
            }
        }

        return null;
    }
}