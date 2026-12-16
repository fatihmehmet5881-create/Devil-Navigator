using System.Collections;
using UnityEngine;

public enum InteractableKind
{
    Ladder,
    TroopButton
}

public class Quest6Interactable : MonoBehaviour
{
    [Header("Interactable Type")]
    [SerializeField] private InteractableKind kind = InteractableKind.TroopButton;

    [Header("Button Settings")]
    [SerializeField] private LaneSide lane = LaneSide.Left;
    [SerializeField] private TroopType troopType = TroopType.Warrior;
    [SerializeField] private int elixirCost = 2;
    [SerializeField] private float unaffordableAlpha = 0.35f;
    [SerializeField] private float affordableAlpha = 1f;

    public InteractableKind Kind => kind;
    public LaneSide Lane => lane;
    public TroopType TroopType => troopType;
    public int ElixirCost => elixirCost;

    private Renderer[] childRenderers;
    private Vector3 originalScale;
    private Coroutine pressRoutine;

    void Awake()
    {
        childRenderers = GetComponentsInChildren<Renderer>();
        originalScale = transform.localScale;
    }

    public void SetAffordable(bool canAfford)
    {
        if (kind != InteractableKind.TroopButton || childRenderers == null) return;

        float targetAlpha = canAfford ? affordableAlpha : unaffordableAlpha;

        foreach (Renderer rend in childRenderers)
        {
            if (rend == null) continue;

            if (rend is SpriteRenderer sr)
            {
                Color c = sr.color;
                c.a = targetAlpha;
                sr.color = c;
            }
            else
            {
                Material mat = rend.material;
                if (mat.HasProperty("_BaseColor"))
                {
                    Color c = mat.GetColor("_BaseColor");
                    c.a = targetAlpha;
                    mat.SetColor("_BaseColor", c);
                }
                if (mat.HasProperty("_Color"))
                {
                    Color c = mat.GetColor("_Color");
                    c.a = targetAlpha;
                    mat.SetColor("_Color", c);
                }
            }
        }
    }

    public void PlayPressFeedback()
    {
        SFXManager.Instance?.PlayButtonPress();
        if (pressRoutine != null) StopCoroutine(pressRoutine);
        pressRoutine = StartCoroutine(PressPunchRoutine());
    }

    private IEnumerator PressPunchRoutine()
    {
        Vector3 pressed = originalScale * 0.88f;
        float t = 0f;
        while (t < 0.06f)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.Lerp(originalScale, pressed, t / 0.06f);
            yield return null;
        }
        t = 0f;
        while (t < 0.1f)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.Lerp(pressed, originalScale, t / 0.1f);
            yield return null;
        }
        transform.localScale = originalScale;
    }
}