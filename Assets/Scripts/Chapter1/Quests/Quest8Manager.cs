using UnityEngine;

public class Quest8Manager : MonoBehaviour
{
    [Header("Quest8 References")]
    [SerializeField] private Quest8FakePlayer fakePlayer;
    [SerializeField] private GameObject exitBlocker;
    [SerializeField] private GameObject[] exitPathVisuals;

    [Header("Editor-Only Visuals")]
    [SerializeField] private GameObject[] extraHideRenderersOnStart;

    private bool questCompleted = false;

    void Start()
    {
        HideEditorOnlyVisuals();

        if (exitBlocker != null)
        {
            exitBlocker.SetActive(true);
        }

        if (exitPathVisuals != null)
        {
            foreach (GameObject visual in exitPathVisuals)
            {
                if (visual != null) visual.SetActive(false);
            }
        }

        if (fakePlayer != null)
        {
            fakePlayer.OnFirstShot += HandleFakePlayerShot;
        }
    }

    void OnDestroy()
    {
        if (fakePlayer != null)
        {
            fakePlayer.OnFirstShot -= HandleFakePlayerShot;
        }
    }

    private void HideEditorOnlyVisuals()
    {
        DisableMeshRenderers(transform.Find("Blockers"));

        if (exitBlocker != null)
        {
            DisableMeshRenderers(exitBlocker.transform);
        }

        if (extraHideRenderersOnStart != null)
        {
            foreach (GameObject obj in extraHideRenderersOnStart)
            {
                if (obj != null) DisableMeshRenderers(obj.transform);
            }
        }
    }

    private void DisableMeshRenderers(Transform root)
    {
        if (root == null) return;

        MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        foreach (MeshRenderer mr in renderers)
        {
            mr.enabled = false;
        }
    }

    private void HandleFakePlayerShot()
    {
        if (questCompleted) return;
        questCompleted = true;

        if (exitBlocker != null)
        {
            exitBlocker.SetActive(false);
        }

        if (exitPathVisuals != null)
        {
            foreach (GameObject visual in exitPathVisuals)
            {
                if (visual != null) visual.SetActive(true);
            }
        }
    }
}