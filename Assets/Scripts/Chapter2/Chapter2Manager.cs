using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Chapter2Manager : MonoBehaviour
{
    [Header("Player & Weapon References")]
    [SerializeField] private PlayerNavController playerNavController;
    [SerializeField] private PlayerInventoryWeapon playerInventoryWeapon;
    [SerializeField] private WeaponPickup weaponPrefab;

    [Header("Chapter 2 Start State")]
    [Tooltip("Keep OFF if the weapon starts holstered in Part 1 and unlocks in Part 2.")]
    [SerializeField] private bool equipWeaponOnStart = false;
    [SerializeField] private int editorTestReserveMagazines = 3;

    [Header("Fade In Settings")]
    [SerializeField] private float fadeInDuration = 0.55f;

    private GameObject fadeCanvasObj;
    private CanvasGroup fadeCanvasGroup;

    void Awake()
    {
        CreateBlackScreenOverlay();
    }

    [System.Obsolete]
    void Start()
    {
        Time.timeScale = 1f;

        if (playerNavController == null)
        {
            playerNavController = FindFirstObjectByType<PlayerNavController>();
        }

        if (playerInventoryWeapon == null && playerNavController != null)
        {
            playerInventoryWeapon = playerNavController.GetComponent<PlayerInventoryWeapon>();
        }

        InitializePlayerWeaponAndState();
        StartCoroutine(FadeInRoutine());
    }

    [System.Obsolete]
    private void InitializePlayerWeaponAndState()
    {
        if (playerInventoryWeapon == null) return;

        if (!playerInventoryWeapon.HasWeapon && weaponPrefab != null)
        {
            WeaponPickup weaponInstance = Instantiate(weaponPrefab);
            playerInventoryWeapon.ForceAcquireWeapon(weaponInstance, equipWeaponOnStart);
        }

        if (GameSaveManager.ShouldLoadFromSave)
        {
            int savedCheckpoint = GameSaveManager.SavedQuestIndex;
            GameSaveManager.ConsumeLoadFlag();

            if (GameSaveManager.HasSavedPlayerState)
            {
                playerInventoryWeapon.RestoreSavedState(
                    GameSaveManager.SavedAmmoInMag,
                    GameSaveManager.SavedReserveMags,
                    GameSaveManager.SavedHealth,
                    GameSaveManager.SavedSurvivalMode
                );
            }

            if (savedCheckpoint > 0)
            {
                Chapter2RunnerController runner = FindFirstObjectByType<Chapter2RunnerController>();
                CorridorJumpTrigger jumpTrigger = FindFirstObjectByType<CorridorJumpTrigger>();
                if (runner != null && jumpTrigger != null && jumpTrigger.LandingPlatform != null)
                {
                    jumpTrigger.DisableTrigger();
                    runner.ResumeFromSavedCheckpoint(jumpTrigger.LandingPlatform, savedCheckpoint);
                }
            }
        }
        else
        {
            // Direct playtest in Unity Editor or fresh Chapter 2 entry
            playerInventoryWeapon.EndChapter1AndEnableSurvivalMode(editorTestReserveMagazines);

            if (!GameSaveManager.HasSave)
            {
                GameSaveManager.SaveProgress(SceneManager.GetActiveScene().name, 0, playerInventoryWeapon);
            }
        }
    }

    private void CreateBlackScreenOverlay()
    {
        fadeCanvasObj = new GameObject("Chapter2FadeInCanvas");
        Canvas canvas = fadeCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        GameObject imgObj = new GameObject("FadeImage", typeof(RectTransform));
        imgObj.transform.SetParent(fadeCanvasObj.transform, false);

        RectTransform rect = imgObj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image img = imgObj.AddComponent<Image>();
        img.color = Color.black;

        fadeCanvasGroup = imgObj.AddComponent<CanvasGroup>();
        fadeCanvasGroup.alpha = 1f;
        fadeCanvasGroup.blocksRaycasts = true;
    }

    private IEnumerator FadeInRoutine()
    {
        yield return null;

        float elapsed = 0f;
        float duration = Mathf.Max(0.05f, fadeInDuration);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            if (fadeCanvasGroup != null)
            {
                fadeCanvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / duration);
            }
            yield return null;
        }

        if (fadeCanvasObj != null)
        {
            Destroy(fadeCanvasObj);
        }
    }
}