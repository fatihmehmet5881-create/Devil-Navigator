using System.Collections;
using UnityEngine;

public class TerminalButton : MonoBehaviour
{
    [SerializeField] private int buttonNumber = 1;
    [SerializeField] private float pressDepth = 0.08f;
    [SerializeField] private float pressDuration = 0.12f;

    private Vector3 initialLocalPos;
    private bool posCached = false;

    public int ButtonNumber => buttonNumber;

    void Awake()
    {
        CachePos();
    }

    private void CachePos()
    {
        if (posCached) return;
        initialLocalPos = transform.localPosition;
        posCached = true;
    }

    public void PlayPressAnimation()
    {
        SFXManager.Instance?.PlayButtonPress();
        CachePos();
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