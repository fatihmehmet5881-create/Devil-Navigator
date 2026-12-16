using System.Collections;
using TMPro;
using UnityEngine;

public enum ChessButtonType
{
    Piece,
    Coordinate,
    Enter,
    Reset
}

public class ChessPanelButton : MonoBehaviour
{
    [SerializeField] private ChessButtonType buttonType;
    [SerializeField] private string pieceCode = "P";
    [SerializeField] private int coordinateIndex = 0;
    [SerializeField] private Renderer buttonRenderer;
    [SerializeField] private TMP_Text buttonLabel;
    [SerializeField] private SpriteRenderer iconRenderer;
    [SerializeField] private float inactiveAlpha = 0.25f;
    [SerializeField] private float pressDepth = 0.08f;
    [SerializeField] private float pressDuration = 0.12f;

    private Material buttonMaterial;
    private Vector3 initialLocalPos;
    private bool initialized = false;
    private bool isInteractable = false;

    public ChessButtonType ButtonType => buttonType;
    public string PieceCode => pieceCode.Trim().ToUpperInvariant();
    public int CoordinateIndex => coordinateIndex;
    public bool IsInteractable => isInteractable;

    void Awake()
    {
        Initialize();
    }

    private void Initialize()
    {
        if (initialized) return;

        initialLocalPos = transform.localPosition;

        if (buttonRenderer == null) buttonRenderer = GetComponent<Renderer>();
        if (buttonLabel == null) buttonLabel = GetComponentInChildren<TMP_Text>(true);
        if (iconRenderer == null) iconRenderer = GetComponentInChildren<SpriteRenderer>(true);

        if (buttonRenderer != null)
        {
            buttonMaterial = buttonRenderer.material;
        }

        initialized = true;
    }

    public void SetInteractable(bool interactable)
    {
        Initialize();
        isInteractable = interactable;
        float alpha = interactable ? 1f : inactiveAlpha;

        if (buttonMaterial != null)
        {
            if (buttonMaterial.HasProperty("_BaseColor"))
            {
                Color c = buttonMaterial.GetColor("_BaseColor");
                c.a = alpha;
                buttonMaterial.SetColor("_BaseColor", c);
            }
            else if (buttonMaterial.HasProperty("_Color"))
            {
                Color c = buttonMaterial.color;
                c.a = alpha;
                buttonMaterial.color = c;
            }
        }

        if (buttonLabel != null)
        {
            Color c = buttonLabel.color;
            c.a = alpha;
            buttonLabel.color = c;
        }

        if (iconRenderer != null)
        {
            Color c = iconRenderer.color;
            c.a = alpha;
            iconRenderer.color = c;
        }
    }

    public void SetLabelText(string text)
    {
        Initialize();
        if (buttonLabel != null)
        {
            buttonLabel.text = text;
        }
    }

    public void SetIcon(Sprite sprite)
    {
        Initialize();
        if (iconRenderer != null)
        {
            iconRenderer.sprite = sprite;
        }
    }

    public void PlayPressAnimation()
    {
        SFXManager.Instance?.PlayButtonPress();
        Initialize();
        StopAllCoroutines();
        StartCoroutine(PressRoutine());
    }

    private IEnumerator PressRoutine()
    {
        Vector3 pressedPos = initialLocalPos - transform.localRotation * Vector3.forward * pressDepth;
        float half = pressDuration * 0.5f;
        float elapsed = 0f;

        while (elapsed < half)
        {
            elapsed += Time.deltaTime;
            transform.localPosition = Vector3.Lerp(initialLocalPos, pressedPos, Mathf.Clamp01(elapsed / half));
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.deltaTime;
            transform.localPosition = Vector3.Lerp(pressedPos, initialLocalPos, Mathf.Clamp01(elapsed / half));
            yield return null;
        }

        transform.localPosition = initialLocalPos;
    }
}