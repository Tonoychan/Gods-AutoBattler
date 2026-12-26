using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builders for the parchment look (ParchmentKit sprites and fonts). Screens rebuilt to the Design sketch use these;
/// the rest still use the Hyper Casual helpers until their turn comes.
/// </summary>
public static partial class HyperCasualKit
{
    enum PFont { Body, Black, Title, TitleOutlined }

    static readonly Color PCream = ParchmentKit.Hex("E8D6BB");

    /// <summary>While a Glass screen is built: PText uses Exo 2 / Noto Sans instead of Lilita One / Nunito (GlassKit).</summary>
    static bool GlassFonts;

    /// <summary>The dark pill the shared HUD parts (trackers, chat ticker) sit on: parchment, or Glass_Pill on a Glass screen.</summary>
    static string HudPill = "Pill_DarkSolid";

    static TMP_FontAsset BlackFont => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/Nunito Black SDF.asset");

    /// <summary>Text in the parchment fonts: Nunito (body, black) or Lilita One (title, outlined white title).</summary>
    static TextMeshProUGUI PText(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, PFont font = PFont.Body)
    {
        var go = NewUI(name, parent);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = GlassFonts ? font switch
        {
            PFont.Title or PFont.TitleOutlined => GlassKit.TitleFont,
            PFont.Black => GlassKit.BoldFont,
            _ => GlassKit.BodyFont,
        } : font switch
        {
            PFont.Title or PFont.TitleOutlined => ParchmentKit.TitleFont,
            PFont.Black => BlackFont,
            _ => ParchmentKit.BodyFont,
        };
        if (font == PFont.TitleOutlined) tmp.fontSharedMaterial = GlassFonts ? GlassKit.TitleShadow : ParchmentKit.TitleOutlined;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        return tmp;
    }

    static TextMeshProUGUI PText(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, PFont font,
                                 Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var t = PText(parent, name, text, size, color, align, font);
        Pin(t.rectTransform, anchor, pos, box);
        return t;
    }

    /// <summary>A parchment sprite (Assets/UI/Parchment/name.png), sliced when it has borders.</summary>
    static Image PImage(Transform parent, string name, string sprite, bool raycast = false)
    {
        var go = NewUI(name, parent);
        var img = AddImage(go, ParchmentKit.S(sprite), true);
        img.raycastTarget = raycast;
        return img;
    }

    static Image PImage(Transform parent, string name, string sprite, Vector2 anchor, Vector2 pos, Vector2 size, bool raycast = false)
    {
        var img = PImage(parent, name, sprite, raycast);
        Pin(img.rectTransform, anchor, pos, size);
        return img;
    }

    /// <summary>A sprite button (teal, gold, square...) with an outlined Lilita label sitting above its bottom shadow.</summary>
    static (Button button, TextMeshProUGUI label) PButton(Transform parent, string name, string sprite, string text, float fontSize,
                                                          Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var img = PImage(parent, name, sprite, anchor, pos, size, true);
        var label = PText(img.transform, "Label", text, fontSize, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        float shadow = img.sprite != null ? img.sprite.border.y - img.sprite.border.w : 0f;
        Stretch(label.rectTransform, 12, 0, 12, shadow + 4);
        var b = PTap(img.gameObject, img, label);
        return (b, label);
    }

    /// <summary>The parchment button feel: a small grow and a darker tint on hover, darker still when pressed.</summary>
    static UiButton PTap(GameObject go, Graphic target, TMP_Text label = null, float hover = 1.02f)
    {
        var b = AddButton(go, target, label);
        var c = b.colors;
        c.highlightedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        c.pressedColor = new Color(0.74f, 0.74f, 0.74f, 1f);
        c.selectedColor = Color.white;   // no tint left behind after a click
        c.fadeDuration = 0.06f;
        b.colors = c;
        go.GetComponent<UiButtonFx>().HoverScale = hover;
        return b;
    }

    /// <summary>The white Arrow shape, tinted and turned (0 = left, 90 = down, 180 = right, -90 = up).</summary>
    static Image PArrow(Transform parent, string name, Color color, float angle, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var img = PImage(parent, name, "Arrow", anchor, pos, size);
        var rt = img.rectTransform;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos + new Vector2((0.5f - anchor.x) * size.x, (0.5f - anchor.y) * size.y);
        img.color = color;
        img.preserveAspect = true;
        img.rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
        return img;
    }

    /// <summary>A full-screen root on the brown frame colour, blocking clicks behind it.</summary>
    static GameObject PRoot(string name)
    {
        var root = NewUI(name);
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        root.AddComponent<Image>().color = ParchmentKit.Frame;
        return root;
    }

    /// <summary>The top bar: teal back arrow and an outlined title.</summary>
    static (Button back, TextMeshProUGUI title) PHeader(Transform root, string title)
    {
        var arrow = PImage(root, "Back", "BackArrow", TL, new Vector2(30f, -22f), new Vector2(93f, 72f), true);
        arrow.preserveAspect = true;
        var back = PTap(arrow.gameObject, arrow, null, 1.06f);
        var t = PText(root, "Title", title, 56, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined, TL, new Vector2(156f, -22f), new Vector2(760f, 76f));
        return (back, t);
    }

    /// <summary>A flat colour block (a tinted near-white sprite, so the colour comes out as given).</summary>
    static Image PSolid(Transform parent, string name, Color color)
    {
        var img = PImage(parent, name, "Card");
        img.type = Image.Type.Simple;
        img.sprite = null;
        img.color = color;
        return img;
    }

    /// <summary>The green "+" at the right end of a coin or gem pill: opens the Store on that tab (<see cref="StoreLink"/>).
    /// Leave 66 px on the pill's right for it.</summary>
    static Button PStorePlus(Transform pill, bool coins, string name = "More")
    {
        (var b, _) = PButton(pill, name, "Bar_Fill_Green", "+", 40, MR, new Vector2(-8f, 0f), new Vector2(48f, 48f));
        b.gameObject.AddComponent<StoreLink>().coins = coins;
        return b;
    }

    /// <summary>The red notification dot (a true circle at any size).</summary>
    static GameObject PDot(Transform parent, Vector2 anchor, Vector2 pos, float size)
    {
        var img = PImage(parent, "Dot", "Badge", anchor, pos, new Vector2(size, size));
        img.type = Image.Type.Simple;   // the whole 48 px sprite scaled: its round shape stays round
        img.preserveAspect = true;
        return img.gameObject;
    }

    /// <summary>A sliced bar (dark track, coloured fill) with a UiProgressBar on it.</summary>
    const string BubbleDir = "Assets/Speech Bubble/Sprites/Basic/";

    /// <summary>
    /// A speech bubble from the Speech Bubble pack: its rounded fill with the outline on top, and a diamond tail
    /// under the middle (half tucked behind the body). Returns the body; children go on it.
    /// </summary>
    static RectTransform Bubble(Transform parent, string name, Vector2 size, Color fill, Color edge, float corner = 20f)
    {
        var fillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BubbleDir + "basic_fill.png");
        var lineSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BubbleDir + "basic_outline.png");
        float ppu = fillSprite != null ? fillSprite.border.x / corner : 1f;
        Image Part(Transform p, string n, Sprite s, Color c)
        {
            var go = NewUI(n, p);
            var img = go.AddComponent<Image>();
            img.sprite = s;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppu;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }
        var body = NewUI(name, parent);
        var rt = (RectTransform)body.transform;
        rt.sizeDelta = size;
        // the tail: an outlined diamond, drawn first so the body covers its top half
        var tailEdge = Part(body.transform, "TailEdge", fillSprite, edge);
        var tail = Part(body.transform, "Tail", fillSprite, fill);
        foreach (var (img, d) in new[] { (tailEdge, 30f), (tail, 22f) })
        {
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(d, d);
            r.anchoredPosition = new Vector2(0f, 2f);
            r.localRotation = Quaternion.Euler(0f, 0f, 45f);
            img.pixelsPerUnitMultiplier = ppu * 4f;
            img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        }
        tail.rectTransform.anchoredPosition = new Vector2(0f, 4f);
        var bodyFill = Part(body.transform, "Fill", fillSprite, fill);
        Stretch(bodyFill.rectTransform, 0, 0, 0, 0);
        bodyFill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        var line = Part(body.transform, "Outline", lineSprite, edge);
        Stretch(line.rectTransform, 0, 0, 0, 0);
        line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        return rt;
    }

    /// <summary>A callout bubble (hidden) on the given root; CalloutView.Say places it next to a button.</summary>
    static CalloutView PCallout(Transform root)
    {
        // corner 48: big enough that the pack's rounded corner (~28) and outline (~3) read at this size.
        // The sprite has an empty border (~16 at this corner size): the drawn edge sits that far inside the rect.
        var fill = ParchmentKit.Hex("2E2118");
        var edge = ParchmentKit.Hex("C9A97E");
        var callout = Bubble(root, "Callout", new Vector2(400f, 96f), fill, edge, 48f);
        callout.anchorMin = callout.anchorMax = new Vector2(0.5f, 1f);
        var v = callout.gameObject.AddComponent<CalloutView>();
        var hl = callout.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.padding = new RectOffset(46, 46, 28, 30);
        hl.childControlWidth = hl.childControlHeight = true;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        var fit = callout.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        v.message = PText(callout.transform, "Text", "Message", 28, Color.white, TextAlignmentOptions.Center, PFont.Black);
        // the pointer: a solid diamond. Its outline goes behind the bubble, its fill over the bubble's outline,
        // so the bubble's edge opens where the pointer joins it.
        foreach (var n in new[] { "TailEdge", "Tail" }) Object.DestroyImmediate(callout.Find(n).gameObject);
        RectTransform Diamond(string n, float size, Color c)
        {
            var pivot = NewUI(n + "Pivot", callout);
            var prt = (RectTransform)pivot.transform;
            prt.sizeDelta = Vector2.zero;
            pivot.AddComponent<LayoutElement>().ignoreLayout = true;
            var d = NewUI(n, prt);
            var img = d.AddComponent<Image>();   // no sprite: a plain square
            img.color = c;
            img.raycastTarget = false;
            var drt = img.rectTransform;
            drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.sizeDelta = new Vector2(size, size);
            drt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            return prt;
        }
        v.tailBack = Diamond("TailEdge", 28f, edge);
        v.tailBack.SetAsFirstSibling();
        v.tail = Diamond("Tail", 20f, fill);
        v.tail.SetSiblingIndex(callout.Find("Outline").GetSiblingIndex() + 1);
        callout.gameObject.SetActive(false);
        return v;
    }

    static UiProgressBar PBar(Transform parent, string name, string fill, float inset)
    {
        var track = PImage(parent, name, "Bar_Track");
        var f = PImage(track.transform, "Fill", fill);
        var frt = f.rectTransform;
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = new Vector2(0.5f, 1f);
        frt.offsetMin = new Vector2(inset, inset);
        frt.offsetMax = new Vector2(-inset, -inset);
        var bar = track.gameObject.AddComponent<UiProgressBar>();
        var so = new SerializedObject(bar);
        so.FindProperty("fill").objectReferenceValue = frt;
        so.ApplyModifiedPropertiesWithoutUndo();
        return bar;
    }

    /// <summary>A child stretched across its parent's width, pinned to the top (top = distance from the top edge).</summary>
    static RectTransform TopStrip(RectTransform rt, float left, float top, float right, float height)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(left, -top - height);
        rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    static RectTransform BottomStrip(RectTransform rt, float left, float bottom, float right, float height)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, bottom + height);
        return rt;
    }

    /// <summary>A rounded clip area (stencil mask in the Card shape) inset inside a framed box.</summary>
    static RectTransform PClip(Transform parent, string name, float inset, float radius)
    {
        var img = PImage(parent, name, "Card");
        Stretch(img.rectTransform, inset, inset, inset, inset);
        CornerRadius(img, radius);
        img.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        return img.rectTransform;
    }
}
