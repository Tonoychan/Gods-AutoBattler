using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A sliced bar: stretches its fill child from the left edge to <see cref="Value"/> of the width.
/// The track's and fill's rounded ends are scaled to the bar's height (whatever size the bar is drawn at), and the
/// fill never gets narrower than it is tall, so a nearly empty bar shows a round dot instead of a squashed sliver.
/// In play mode the fill slides (ease-out) when its value changes while it is on screen. When the bar appears (a
/// window opens, a row is made, a hidden bar is shown again) it shows its value straight away, including a value
/// the screen sets in the first moments after opening: the user wants motion for changes, not for opening a window.
/// <see cref="SetInstant"/> skips the slide for a bar something else is animating.
/// </summary>
[ExecuteAlways]
public class UiProgressBar : MonoBehaviour
{
    [SerializeField] RectTransform fill;
    [SerializeField, Range(0f, 1f)] float value = 0.5f;
    [Tooltip("Off: the fill jumps straight to each value.")]
    [SerializeField] bool animate = true;
    [Tooltip("Seconds to fill the whole bar; smaller changes take less (but never under minSeconds).")]
    [SerializeField] float fullSeconds = 1.2f, minSeconds = 0.45f;
    [Tooltip("For this long after the bar appears, a new value is shown at once (the screen filling itself in).")]
    [SerializeField] float settleSeconds = 0.25f;

    // what the fill shows right now, and the slide towards 'value'
    float shown, from, t, duration, appearedAt = -1f;
    bool moving;

    /// <summary>The bar's value (0..1). Setting it slides the fill there in play mode.</summary>
    public float Value
    {
        get => value;
        set
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, this.value) && (moving || Mathf.Approximately(shown, value))) return;
            this.value = value;
            if (Animating && !JustAppeared) SlideFrom(shown);
            else { shown = value; Apply(); }
        }
    }

    /// <summary>Sets the value with no slide (for a bar another script is already animating).</summary>
    public void SetInstant(float v)
    {
        value = Mathf.Clamp01(v);
        shown = value;
        moving = false;
        Apply();
    }

    /// <summary>Slides from one value to another even if the bar has just appeared (a real gain shown on a fresh
    /// screen, e.g. XP earned in the battle that just ended).</summary>
    public void SlideBetween(float start, float end)
    {
        value = Mathf.Clamp01(end);
        if (!Animating) { SetInstant(value); return; }
        SlideFrom(Mathf.Clamp01(start));
    }

    /// <summary>Tints the fill (e.g. red for a boss, green for progress).</summary>
    public void SetColor(Color c) { if (fill != null && fill.TryGetComponent<Image>(out var img)) img.color = c; }

    bool Animating => animate && Application.isPlaying && isActiveAndEnabled;
    bool JustAppeared => Time.unscaledTime - appearedAt < settleSeconds;

    void OnEnable()
    {
        // appearing: show the value as it is, no fill-up
        appearedAt = Time.unscaledTime;
        moving = false;
        shown = value;
        Apply();
    }

    void OnValidate() { shown = value; Apply(); }
    void OnRectTransformDimensionsChange() => Apply();

    void SlideFrom(float start)
    {
        from = start;
        shown = start;
        t = 0f;
        duration = Mathf.Max(minSeconds, fullSeconds * Mathf.Abs(value - start));
        moving = true;
        Apply();
    }

    void Update()
    {
        if (!moving) return;
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / duration);
        float e = 1f - (1f - k) * (1f - k) * (1f - k);   // ease-out: quick start, gentle landing
        shown = Mathf.Lerp(from, value, e);
        if (k >= 1f) { shown = value; moving = false; }
        Apply();
    }

    void Apply()
    {
        if (fill == null) return;
        var track = (RectTransform)transform;
        FitEnds(GetComponent<Image>(), track.rect.height);

        // the inset the fill keeps from the track edges (offsetMin.x is the left one, set by the builder)
        float inset = Mathf.Max(0f, fill.offsetMin.x);
        float inner = track.rect.width - inset * 2f, h = track.rect.height - inset * 2f;
        fill.anchorMin = new Vector2(0f, fill.anchorMin.y);
        fill.anchorMax = new Vector2(shown, fill.anchorMax.y);
        // never thinner than a circle: widen the fill past its anchor while value is tiny
        float w = inner * shown;
        fill.offsetMax = new Vector2(-inset + Mathf.Max(0f, Mathf.Min(h, inner) - w), fill.offsetMax.y);
        fill.gameObject.SetActive(shown > 0.001f);
        FitEnds(fill.GetComponent<Image>(), h);
    }

    /// <summary>Scales a sliced image's corners so its whole sprite height maps onto 'height' (round ends, no squash).</summary>
    static void FitEnds(Image img, float height)
    {
        if (img == null || img.sprite == null || img.type != Image.Type.Sliced || height < 1f) return;
        float m = img.sprite.rect.height / height * (100f / img.sprite.pixelsPerUnit);
        if (Mathf.Abs(img.pixelsPerUnitMultiplier - m) > 0.001f) img.pixelsPerUnitMultiplier = m;
    }
}
