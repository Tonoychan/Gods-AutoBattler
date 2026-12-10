using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A soft repeating pulse: the object grows and fades out, then starts again (a "you are here" ring on a map).
/// Uses unscaled time so it keeps going while the game is paused.
/// </summary>
public class UiPulse : MonoBehaviour
{
    [Tooltip("Seconds per pulse.")] public float period = 1.4f;
    [Tooltip("Scale at the end of a pulse (it starts at 1).")] public float grow = 1.45f;
    [Tooltip("Alpha at the start of a pulse (it fades to 0).")] public float startAlpha = 0.8f;

    Graphic graphic;
    float t;

    void Awake() => graphic = GetComponent<Graphic>();

    void Update()
    {
        t = (t + Time.unscaledDeltaTime / Mathf.Max(0.05f, period)) % 1f;
        float e = 1f - (1f - t) * (1f - t);   // ease-out growth
        transform.localScale = Vector3.one * Mathf.Lerp(1f, grow, e);
        if (graphic != null)
        {
            var c = graphic.color;
            c.a = Mathf.Lerp(startAlpha, 0f, t);
            graphic.color = c;
        }
    }
}
