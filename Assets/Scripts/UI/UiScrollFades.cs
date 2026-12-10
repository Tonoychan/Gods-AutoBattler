using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Soft fades over the top and bottom edges of a scrolling list, so rows slide out of sight instead of being cut by a
/// hard edge. Each fade shows only when there is more to see in that direction.
/// </summary>
public class UiScrollFades : MonoBehaviour
{
    public ScrollRect scroll;
    public Graphic top, bottom;
    [Tooltip("Seconds to fade an edge in or out.")] public float speed = 0.15f;

    float topA, bottomA;

    void LateUpdate()
    {
        if (scroll == null || scroll.content == null || scroll.viewport == null) return;
        float overflow = scroll.content.rect.height - scroll.viewport.rect.height;
        float pos = scroll.verticalNormalizedPosition;   // 1 = top, 0 = bottom
        bool canUp = overflow > 1f && pos < 0.995f;
        bool canDown = overflow > 1f && pos > 0.005f;
        float step = speed > 0f ? Time.unscaledDeltaTime / speed : 1f;
        topA = Mathf.MoveTowards(topA, canUp ? 1f : 0f, step);
        bottomA = Mathf.MoveTowards(bottomA, canDown ? 1f : 0f, step);
        Set(top, topA);
        Set(bottom, bottomA);
    }

    static void Set(Graphic g, float a)
    {
        if (g == null) return;
        var c = g.color;
        if (!Mathf.Approximately(c.a, a)) { c.a = a; g.color = c; }
    }
}
