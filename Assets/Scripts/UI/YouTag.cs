using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The "YOU" marker on the Trimurti tower, Moksha Patam's board and the Relic Labyrinth's map: the Speech Bubble pack's
/// rounded bubble (UiTheme.bubbleFill / bubbleOutline), dark ink in a gold outline, its tail pointing at the player's
/// spot, bobbing a little. A child of what it marks, so it moves with it; taps go through it.
/// </summary>
public class YouTag : MonoBehaviour
{
    public enum Points { Right, Down }

    static readonly Color Ink = new Color32(0x3B, 0x2A, 0x1E, 0xFF), Gold = new Color32(0xF2, 0xA6, 0x23, 0xFF);
    const float W = 74f, H = 42f, Corner = 12f;   // the bubble; Corner: its rounded corner in px (the sprites' 348 px border)

    Points points;
    Vector2 at;

    /// <param name="at">Where it sits: Right = its tip this far left of the parent's left edge (middle); Down = its tip this
    /// far above the parent's top edge (centre).</param>
    public static YouTag Make(Transform parent, TMP_FontAsset font, Points points, Vector2 at)
    {
        var rt = UiKit.Make("YouTag", parent);
        rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        bool right = points == Points.Right;
        rt.anchorMin = rt.anchorMax = right ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 1f);
        rt.pivot = right ? new Vector2(1f, 0.5f) : new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(W, H);
        // the tail: a gold square turned 45°, an ink one inside it; half of each hides under the bubble
        Vector2 tipAnchor = right ? new Vector2(1f, 0.5f) : new Vector2(0.5f, 0f);
        Square(rt, "TailRim", tipAnchor, 22f, Gold);
        Square(rt, "Tail", tipAnchor, 15f, Ink);
        var theme = UiTheme.Instance;
        Layer(rt, "Fill", theme != null ? theme.bubbleFill : null, Ink);
        Layer(rt, "Outline", theme != null ? theme.bubbleOutline : null, Gold);
        var t = UiKit.Make("Text", rt).gameObject.AddComponent<TextMeshProUGUI>();
        UiKit.Stretch((RectTransform)t.transform, 4, 2, 4, 2);
        if (font != null) { t.font = font; t.fontSharedMaterial = font.material; }
        t.text = "YOU"; t.fontSize = 20; t.color = Color.white; t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        var tag = rt.gameObject.AddComponent<YouTag>();
        tag.points = points;
        tag.at = at;
        tag.Update();
        return tag;
    }

    static void Square(RectTransform parent, string name, Vector2 anchor, float size, Color color)
    {
        var s = UiKit.Make(name, parent);
        s.anchorMin = s.anchorMax = anchor;
        s.anchoredPosition = Vector2.zero;
        s.sizeDelta = new Vector2(size, size);
        s.localEulerAngles = new Vector3(0f, 0f, 45f);
        var img = s.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    static void Layer(RectTransform parent, string name, Sprite sprite, Color color)
    {
        var l = UiKit.Make(name, parent);
        UiKit.Stretch(l);
        var img = l.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        img.pixelsPerUnitMultiplier = 348f / Corner;
        img.color = color;
        img.raycastTarget = false;
    }

    void Update()
    {
        float bob = Mathf.Sin(Time.unscaledTime * 3f) * 4f;   // towards what it points at and back
        var rt = (RectTransform)transform;
        rt.anchoredPosition = points == Points.Right ? new Vector2(at.x - 14f + bob, at.y) : new Vector2(at.x, at.y + 14f + bob);
    }
}
