using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps a full-screen UI layer clear of phone notches, punch-holes and rounded corners (Screen.safeArea) without
/// shrinking its background: children pinned to an edge (back buttons, titles, coin pills, HUD corners) move in by
/// that edge's inset; children stretched over the whole layer (backgrounds, glows) stay full-bleed, and stretched
/// sub-layers that hold their own children (e.g. the campaign's area select) are handled the same way inside.
/// Re-applies when the safe area changes (turning the phone flips the notch to the other side).
/// </summary>
[DisallowMultipleComponent]
public class SafeAreaLayout : MonoBehaviour
{
    /// <summary>Editor testing: pretend the screen has this inset (left, bottom, right, top in pixels).</summary>
    public static Vector4 DebugInset;

    struct Base { public RectTransform rt; public Vector2 pos, offMin, offMax; public Vector4 edges; }   // edges: 1 = that screen edge (l, b, r, t) applies

    readonly List<Base> items = new List<Base>();
    Rect lastSafe;
    Vector2Int lastScreen;
    Vector4 lastDebug;
    Canvas canvas;

    /// <summary>Adds (or refreshes) the layout on a full-screen layer, after its children are built.</summary>
    public static SafeAreaLayout Apply(RectTransform layer)
    {
        if (!layer.TryGetComponent<SafeAreaLayout>(out var s)) s = layer.gameObject.AddComponent<SafeAreaLayout>();
        s.Capture();
        return s;
    }

    void Capture()
    {
        // put everything back where it was built before taking a new snapshot
        foreach (var b in items) Restore(b);
        items.Clear();
        Collect((RectTransform)transform, 0, Vector4.one);
        lastScreen = default;   // force an apply
        Refresh();
    }

    static bool Stretched(RectTransform rt) => rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one;

    // a full-screen dim or picture behind a popup stays edge to edge
    static bool IsBackdrop(RectTransform rt) => rt.offsetMin == Vector2.zero && rt.offsetMax == Vector2.zero && rt.TryGetComponent<UnityEngine.UI.Image>(out _);

    void Collect(RectTransform layer, int depth, Vector4 edges)
    {
        foreach (RectTransform c in layer)
        {
            if (Stretched(c))
            {
                // a screen (top level): go inside, so its own backdrop stays full-bleed
                if (depth == 0 && c.childCount > 0 && !c.TryGetComponent<SafeAreaLayout>(out _)) Collect(c, depth + 1, edges);
                // a panel inside a screen: inset it as one block, so its children keep their places relative
                // to each other (moving them one by one slid edge-pinned columns under their neighbours)
                else if (depth > 0 && c.childCount > 0 && !IsBackdrop(c))
                    items.Add(new Base { rt = c, pos = c.anchoredPosition, offMin = c.offsetMin, offMax = c.offsetMax, edges = edges });
                continue;
            }
            // a bar's own art stretched across the screen (bottom bar, header strip) stays edge to edge: only what
            // sits on it moves in (insetting the strip itself showed the game behind it past a notch)
            bool across = (c.anchorMin.x <= 0.001f && c.anchorMax.x >= 0.999f) || (c.anchorMin.y <= 0.001f && c.anchorMax.y >= 0.999f);
            if (across && c.TryGetComponent<UnityEngine.UI.Image>(out _))
            {
                // what sits on it only clears the screen edges the strip itself touches (a full-height column pinned
                // right must not shrink its content by the left notch)
                var touch = new Vector4(c.anchorMin.x <= 0.001f ? 1 : 0, c.anchorMin.y <= 0.001f ? 1 : 0, c.anchorMax.x >= 0.999f ? 1 : 0, c.anchorMax.y >= 0.999f ? 1 : 0);
                if (c.childCount > 0) Collect(c, depth + 1, Vector4.Scale(edges, touch));
                continue;
            }
            bool pinned = c.anchorMax.x <= 0.001f || c.anchorMin.x >= 0.999f || c.anchorMax.y <= 0.001f || c.anchorMin.y >= 0.999f
                          || (c.anchorMin.x <= 0.001f && c.anchorMax.x >= 0.999f) || (c.anchorMin.y <= 0.001f && c.anchorMax.y >= 0.999f);
            if (pinned) items.Add(new Base { rt = c, pos = c.anchoredPosition, offMin = c.offsetMin, offMax = c.offsetMax, edges = edges });
        }
    }

    static void Restore(Base b)
    {
        if (b.rt == null) return;
        b.rt.offsetMin = b.offMin;
        b.rt.offsetMax = b.offMax;
    }

    void LateUpdate() => Refresh();

    void Refresh()
    {
        var safe = Screen.safeArea;
        var size = new Vector2Int(Screen.width, Screen.height);
        if (safe == lastSafe && size == lastScreen && DebugInset == lastDebug) return;
        lastSafe = safe;
        lastScreen = size;
        lastDebug = DebugInset;

        if (canvas == null) canvas = GetComponentInParent<Canvas>()?.rootCanvas;
        float scale = canvas != null ? canvas.scaleFactor : 1f;
        // insets in canvas units
        float L = (safe.xMin + DebugInset.x) / scale, B = (safe.yMin + DebugInset.y) / scale;
        float R = (size.x - safe.xMax + DebugInset.z) / scale, T = (size.y - safe.yMax + DebugInset.w) / scale;

        foreach (var it in items)
        {
            if (it.rt == null) continue;
            Vector2 min = it.offMin, max = it.offMax;
            float l = L * it.edges.x, b = B * it.edges.y, r = R * it.edges.z, t = T * it.edges.w;
            var a0 = it.rt.anchorMin;
            var a1 = it.rt.anchorMax;
            // horizontal: pinned left, pinned right, or stretched across (inset both ends)
            if (a1.x <= 0.001f) { min.x += l; max.x += l; }
            else if (a0.x >= 0.999f) { min.x -= r; max.x -= r; }
            else if (a0.x <= 0.001f && a1.x >= 0.999f) { min.x += l; max.x -= r; }
            // vertical
            if (a1.y <= 0.001f) { min.y += b; max.y += b; }
            else if (a0.y >= 0.999f) { min.y -= t; max.y -= t; }
            else if (a0.y <= 0.001f && a1.y >= 0.999f) { min.y += b; max.y -= t; }
            it.rt.offsetMin = min;
            it.rt.offsetMax = max;
        }
    }
}
