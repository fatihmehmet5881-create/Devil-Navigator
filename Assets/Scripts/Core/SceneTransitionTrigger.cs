using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(BoxCollider))]
public class SceneTransitionTrigger : MonoBehaviour
{
    [Header("Target Scene")]
    [SerializeField] private string targetSceneName = "Chapter2";
    [SerializeField] private int targetCheckpointIndex = 0;
    [SerializeField] private float fadeOutDuration = 0.5f;

    [Header("Chapter Progression")]
    [Tooltip("Switches weapon from infinite Chapter 1 reserves to limited survival magazines during transition.")]
    [SerializeField] private bool enableSurvivalModeOnTransition = true;
    [SerializeField] private int startingReserveMagazines = 3;
    [SerializeField] private bool preserveMusicPlaybackTime = true;

    [Header("Editor Visuals")]
    [SerializeField] private bool hideRendererOnStart = true;

    private bool hasTriggered = false;
    private CanvasGroup fadeCanvasGroup;

    void Awake()
    {
        BoxCollider col = GetComponent<BoxCollider>();
        col.isTrigger = true;

        if (hideRendererOnStart)
        {
            MeshRenderer rend = GetComponent<MeshRenderer>();
            if (rend != null) rend.enabled = false;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasTriggered || !other.CompareTag("Player")) return;
        hasTriggered = true;

        PlayerInventoryWeapon playerWeapon = other.GetComponent<PlayerInventoryWeapon>();
        StartCoroutine(TransitionRoutine(playerWeapon));
    }

    private IEnumerator TransitionRoutine(PlayerInventoryWeapon playerWeapon)
    {
        EnsureFadeOverlay();
        fadeCanvasGroup.blocksRaycasts = true;

        float elapsed = 0f;
        float duration = Mathf.Max(0.05f, fadeOutDuration);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            fadeCanvasGroup.alpha = Mathf.Clamp01(elapsed / duration);
            yield return null;
        }

        fadeCanvasGroup.alpha = 1f;

        if (enableSurvivalModeOnTransition && playerWeapon != null)
        {
            playerWeapon.EndChapter1AndEnableSurvivalMode(startingReserveMagazines);
        }

        GameSaveManager.SaveProgress(targetSceneName, targetCheckpointIndex, playerWeapon);
        GameSaveManager.PrepareContinue();

        if (preserveMusicPlaybackTime && SyncedMusicPlayer.Instance != null)
        {
            SyncedMusicPlayer.Instance.CaptureMusicStateForTransition();
        }

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(targetSceneName);
        if (asyncLoad != null)
        {
            while (!asyncLoad.isDone)
            {
                yield return null;
            }
        }
    }

    private void EnsureFadeOverlay()
    {
        if (fadeCanvasGroup != null) return;

        GameObject fadeCanvasObj = new GameObject("SceneTransitionFadeCanvas");
        Canvas canvas = fadeCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;
        fadeCanvasObj.AddComponent<GraphicRaycaster>();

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
        fadeCanvasGroup.alpha = 0f;
        fadeCanvasGroup.blocksRaycasts = false;
    }
}