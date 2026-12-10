using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>Small helpers to build uGUI from code in the game's style (panels, buttons, texts, layout rows).</summary>
public class UiKit
{
    public static readonly Color Gold = new Color(1f, 0.85f, 0.29f);
    public static readonly Color Muted = new Color(0.72f, 0.68f, 0.86f);
    public static readonly Color HeaderColor = new Color(1f, 0.89f, 0.48f);

    public readonly UiTheme theme;
    public UiKit(UiTheme theme) { this.theme = theme; }

    /// <summary>True while a text field has the keyboard (keyboard shortcuts should stand down).</summary>
    public static bool Typing
    {
        get
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            var go = es != null ? es.currentSelectedGameObject : null;
            return go != null && go.TryGetComponent<TMP_InputField>(out var f) && f.isFocused;
        }
    }

    public Sprite Panel => theme != null ? theme.panelSprite : null;
    public Sprite Violet => theme != null ? theme.violetSprite : null;
    public Sprite Orange => theme != null ? theme.orangeSprite : null;
    public Sprite Green => theme != null ? theme.greenSprite : null;
    public Sprite Blue => theme != null ? theme.blueSprite : null;

    public static RectTransform Make(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static void Stretch(RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    /// <summary>Anchored to the top-left corner of the parent, at (x, y) from that corner, with a fixed size.</summary>
    public static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    /// <summary>Like Place, but stretches to <paramref name="right"/> from the right edge, so it grows on wide screens.</summary>
    public static void PlaceWide(RectTransform rt, float x, float y, float right, float h)
    {
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(0, 1);
        rt.offsetMin = new Vector2(x, -y - h);
        rt.offsetMax = new Vector2(-right, -y);
    }

    public static Image Img(RectTransform rt, Sprite sprite, Color color)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        if (sprite != null) img.type = Image.Type.Sliced;
        return img;
    }

    public TMP_Text Text(RectTransform parent, string text, float size, Color color, TextAlignmentOptions align, bool title = false)
    {
        var rt = Make("Text", parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        var font = theme != null ? (title && theme.titleFont != null ? theme.titleFont : theme.bodyFont) : null;
        if (font != null) t.font = font;
        var mat = theme != null ? (title && theme.titleFont != null ? theme.titleMaterial : theme.bodyMaterial) : null;
        if (mat != null && font != null) t.fontSharedMaterial = mat;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.richText = true;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    public Button Btn(RectTransform parent, string label, Sprite sprite, UnityAction onClick, float height, float fontSize)
    {
        var rt = Make("Button", parent);
        var img = Img(rt, sprite, Color.white);
        var b = rt.gameObject.AddComponent<UiButton>();
        b.targetGraphic = img;
        var colors = b.colors;
        colors.disabledColor = new Color(0.45f, 0.45f, 0.5f, 0.75f);   // clearly greyed out, not just a shade darker
        // instant state colours: screens that rebuild their lists every second would otherwise show each new button
        // fading from the normal colour to its real state (disabled / highlighted), a constant two-colour flicker
        colors.fadeDuration = 0f;
        b.colors = colors;
        if (onClick != null) b.onClick.AddListener(onClick);
        rt.gameObject.AddComponent<UiButtonFx>();
        Height(rt, height);
        var t = Text(rt, label, fontSize, Color.white, TextAlignmentOptions.Center);
        Stretch(t.rectTransform, 12, 4, 12, 8);
        b.SetLabel(t);
        return b;
    }

    public void Header(RectTransform parent, string text, float size = 18)
    {
        var t = Text(parent, text, size, HeaderColor, TextAlignmentOptions.Left);
        t.characterSpacing = 6;
        Height(t.rectTransform, size + 8);
    }

    public static RectTransform Row(RectTransform parent, float height, float spacing = 8)
    {
        var rt = Make("Row", parent);
        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        Height(rt, height);
        Layout(rt.gameObject).flexibleHeight = 0;     // a row never grows taller than asked
        return rt;
    }

    public static RectTransform Column(RectTransform parent, float spacing = 8)
    {
        var rt = Make("Column", parent);
        var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.childControlHeight = v.childControlWidth = true;
        v.childForceExpandHeight = false;
        v.childForceExpandWidth = true;
        return rt;
    }

    public static LayoutElement Layout(GameObject go)
    {
        var le = go.GetComponent<LayoutElement>();
        return le != null ? le : go.AddComponent<LayoutElement>();
    }

    public static void Height(RectTransform rt, float h) { var le = Layout(rt.gameObject); le.preferredHeight = le.minHeight = h; }
    public static void Width(GameObject go, float w) { var le = Layout(go); le.preferredWidth = le.minWidth = w; }
    public static void Flex(GameObject go, float w = 1) => Layout(go).flexibleWidth = w;

    public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

    /// <summary>Full-screen dim layer that closes on click, with a centered window inside. Returns the window.</summary>
    public RectTransform Popup(RectTransform canvasRoot, string name, Vector2 size, UnityAction onClose, out GameObject overlay)
    {
        var o = Make(name, canvasRoot);
        Stretch(o);
        var dim = Img(o, null, new Color(0f, 0.06f, 0.08f, 0.78f));
        var dimBtn = o.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.targetGraphic = dim;
        if (onClose != null) dimBtn.onClick.AddListener(onClose);
        overlay = o.gameObject;

        var win = Make("Window", o);
        win.anchorMin = win.anchorMax = new Vector2(0.5f, 0.5f);
        win.sizeDelta = size;
        Img(win, Panel, Color.white);
        win.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;   // clicks inside don't close
        return win;
    }

    /// <summary>A vertical scroll area filling its parent; returns the content to add items to.</summary>
    public static RectTransform ScrollArea(RectTransform parent, bool horizontal, out ScrollRect scroll)
    {
        var area = Make("Scroll", parent);
        Stretch(area);
        scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = horizontal;
        scroll.vertical = !horizontal;
        scroll.scrollSensitivity = 45;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var viewport = Make("Viewport", area);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        Img(viewport, null, new Color(0, 0, 0, 0.001f));
        var content = Make("Content", viewport);
        if (horizontal)
        {
            content.anchorMin = new Vector2(0, 0);
            content.anchorMax = new Vector2(0, 1);
            content.pivot = new Vector2(0, 0.5f);
        }
        else
        {
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
        }
        content.sizeDelta = Vector2.zero;
        scroll.viewport = viewport;
        scroll.content = content;
        return content;
    }
}
