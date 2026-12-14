using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Small shared pieces for the Heroes and Skills screens (same violet / gold look as the Summon and Backpack screens):
/// placement helpers, rounded panels, chips, skill gems and the skill-effect text.
/// </summary>
public static class CollectionUi
{
    public static readonly Color Lilac = HyperColors.Muted;            // secondary text (name kept from the violet theme)
    public static readonly Color TitleGold = HyperColors.Title;
    public static readonly Color Gold = new Color(1f, 0.8f, 0.25f);
    public static readonly Color Ink = new Color(0.03f, 0.16f, 0.2f);
    public static readonly Color PanelFill = new Color(0.03f, 0.14f, 0.18f, 0.55f);
    /// <summary>Solid card colour on a panel (was violet).</summary>
    public static readonly Color CardFill = new Color(0.16f, 0.42f, 0.46f);
    public static readonly Color CardDim = new Color(0.07f, 0.22f, 0.26f);
    public static readonly Color ScreenBg = HyperColors.ScreenBg;

    /// <summary>Anchors one point of the parent (anchor), pivots on the same point, then offsets and sizes.</summary>
    public static RectTransform At(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static readonly Vector2 TopLeft = new Vector2(0f, 1f), TopRight = new Vector2(1f, 1f), Center = new Vector2(0.5f, 0.5f),
                                   BottomLeft = new Vector2(0f, 0f), BottomRight = new Vector2(1f, 0f), Bottom = new Vector2(0.5f, 0f), Top = new Vector2(0.5f, 1f);

    /// <summary>A rounded (sliced) image filling the rect; <paramref name="radius"/> in canvas px.</summary>
    public static Image Rounded(RectTransform rt, Color color, float radius = 24f)
    {
        var img = rt.GetComponent<Image>() ?? rt.gameObject.AddComponent<Image>();
        img.sprite = SummonArt.SoftPill;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 24f / Mathf.Max(1f, radius);
        img.color = color;
        return img;
    }

    /// <summary>A coloured outline on top of a rounded fill.</summary>
    public static Image Frame(RectTransform rt, Color color, float radius = 24f)
    {
        var f = UiKit.Make("Frame", rt);
        UiKit.Stretch(f);
        var img = f.gameObject.AddComponent<Image>();
        img.sprite = SummonArt.SoftFrame;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 24f / Mathf.Max(1f, radius);
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    public static Button Clickable(RectTransform rt, UnityAction onClick, float hover = 1.06f)
    {
        var img = rt.GetComponent<Image>();
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var colors = b.colors;
        colors.fadeDuration = 0f;   // instant: lists rebuilt every second would otherwise flicker as each card fades in
        b.colors = colors;
        b.onClick.AddListener(onClick);
        rt.gameObject.AddComponent<UiButtonFx>().HoverScale = hover;
        return b;
    }

    /// <summary>The orange back button (Hyper Casual), top-left.</summary>
    public static void BackButton(RectTransform parent, UnityAction onClick)
    {
        var t = UiTheme.Instance;
        var b = At(UiKit.Make("Back", parent), TopLeft, new Vector2(36f, -28f), new Vector2(96f, 96f));
        var img = b.gameObject.AddComponent<Image>();
        img.sprite = t.orangeSprite;
        img.type = Image.Type.Sliced;
        Clickable(b, onClick);
        var icon = At(UiKit.Make("Icon", b), Center, new Vector2(-2f, 3f), new Vector2(52f, 52f));
        var ii = icon.gameObject.AddComponent<Image>();
        ii.sprite = t.backIcon;
        ii.preserveAspect = true;
        ii.raycastTarget = false;
    }

    /// <summary>A Hyper Casual panel (teal, yellow border) filling <paramref name="rt"/>.</summary>
    public static Image Panel(RectTransform rt, bool soft = false)
    {
        var img = rt.GetComponent<Image>() ?? rt.gameObject.AddComponent<Image>();
        img.sprite = soft ? UiTheme.Instance.softPanelSprite : UiTheme.Instance.panelSprite;
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        return img;
    }

    /// <summary>A light list-row / card surface (Hyper Casual row sprite).</summary>
    public static Image Card(RectTransform rt, bool dim = false)
    {
        var img = rt.GetComponent<Image>() ?? rt.gameObject.AddComponent<Image>();
        img.sprite = UiTheme.Instance.rowSprite;
        img.type = Image.Type.Sliced;
        img.color = dim ? new Color(0.62f, 0.68f, 0.7f) : Color.white;
        return img;
    }

    public static TMP_Text ScreenTitle(UiKit ui, RectTransform parent, string text)
    {
        var t = ui.Text(parent, text, 64, TitleGold, TextAlignmentOptions.Left, true);
        At(t.rectTransform, TopLeft, new Vector2(156f, -34f), new Vector2(600f, 84f));
        t.enableAutoSizing = true;
        t.fontSizeMin = 32;
        t.fontSizeMax = 64;
        return t;
    }

    /// <summary>A pill button whose colours are set later with <see cref="StyleChip"/>.</summary>
    public static (Image bg, TMP_Text label) Chip(UiKit ui, RectTransform parent, string text, float width, float height, UnityAction onClick)
    {
        var rt = UiKit.Make(text, parent);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = width;
        le.preferredHeight = height;
        rt.sizeDelta = new Vector2(width, height);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UiTheme.Instance.blueSprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 64f / Mathf.Max(32f, height);
        Clickable(rt, onClick);
        var t = ui.Text(rt, text, height * 0.42f, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(t.rectTransform, 0, 0, 0, 2);
        return (img, t);
    }

    public static void StyleChip((Image bg, TMP_Text label) chip, bool on)
    {
        var t = UiTheme.Instance;
        chip.bg.sprite = on ? t.yellowSprite : t.blueSprite;
        chip.bg.color = Color.white;
        chip.label.color = Color.white;
    }

    /// <summary>A solid button with a dark or light label (orange = main action, violet = secondary).</summary>
    public static Button ActionButton(UiKit ui, RectTransform parent, string text, bool main, UnityAction onClick, float fontSize = 24f)
    {
        var b = ui.Btn(parent, text, main ? ui.Orange : UiTheme.Instance.blueSprite, onClick, 64, fontSize);
        var label = b.GetComponentInChildren<TMP_Text>();
        label.color = Color.white;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14;
        label.fontSizeMax = fontSize;
        return b;
    }


    static Sprite star;
    /// <summary>A white five-pointed star (the fonts have no ★ glyph).</summary>
    public static Sprite Star
    {
        get
        {
            if (star != null) return star;
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Star", wrapMode = TextureWrapMode.Clamp };
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI / 5f, r = i % 2 == 0 ? 0.5f : 0.21f;
                pts[i] = new Vector2(0.5f + Mathf.Cos(a) * r, 0.47f + Mathf.Sin(a) * r);
            }
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < 4; sy++)
                        for (int sx = 0; sx < 4; sx++)
                            if (Inside(pts, new Vector2((x + (sx + 0.5f) / 4f) / N, (y + (sy + 0.5f) / 4f) / N))) hits++;
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(hits * 255 / 16));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return star = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    static bool Inside(Vector2[] poly, Vector2 p)
    {
        bool c = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
        return c;
    }

    /// <summary>A row of <paramref name="total"/> stars, the first <paramref name="filled"/> in gold.</summary>
    public static RectTransform Stars(RectTransform parent, int filled, int total, float size)
    {
        var row = UiKit.Make("Stars", parent);
        row.sizeDelta = new Vector2(total * size + (total - 1) * 4f, size);
        for (int i = 0; i < total; i++)
        {
            var s = At(UiKit.Make("Star" + i, row), new Vector2(0f, 0.5f), new Vector2(i * (size + 4f), 0f), new Vector2(size, size));
            var img = s.gameObject.AddComponent<Image>();
            img.sprite = Star;
            img.raycastTarget = false;
            img.color = i < filled ? Gold : new Color(1f, 1f, 1f, 0.22f);
        }
        return row;
    }

    // ================================================================ skills

    public static Color TypeColor(SkillDefinition s) =>
        s != null && s.category == SkillCategory.Unique ? Gold : FightTestController.TypeColor(s != null ? s.type : SkillType.None);

    public static string TypeName(SkillDefinition s) =>
        s == null ? "" : s.category == SkillCategory.Unique ? "Signature" : s.type.ToString();

    /// <summary>
    /// When the skill fires. Level 1 uses the authored line ("35% chance after a normal attack").
    /// A higher level uses the scaled trigger, the same chance combat rolls.
    /// </summary>
    public static string Trigger(SkillDefinition s)
    {
        if (s == null) return "";
        if (SkillScaler.IsScaled(s)) return s.trigger != null ? s.trigger.Describe() : "";
        if (UsesScaledText(s))
        {
            var scaled = SkillScaler.ForPlayer(s);
            return scaled != null && scaled.trigger != null ? scaled.trigger.Describe() : "";
        }
        var d = s.description;
        if (string.IsNullOrEmpty(d)) return s.trigger != null ? s.trigger.Describe() : "";
        int colon = d.IndexOf(':');
        return colon > 0 && colon <= 70 ? d.Substring(0, colon) : (s.trigger != null ? s.trigger.Describe() : "");
    }

    /// <summary>
    /// The effect the player reads. Level 1 is the authored text after the colon.
    /// A higher level is built from the scaled skill, so damage, heals and buff sizes match the fight.
    /// </summary>
    public static string Effect(SkillDefinition s)
    {
        if (s == null) return "";
        if (SkillScaler.IsScaled(s)) return ScaledEffect(s);
        if (UsesScaledText(s)) return ScaledEffect(SkillScaler.ForPlayer(s));
        var d = s.description;
        if (string.IsNullOrEmpty(d)) return s.Summary();
        int colon = d.IndexOf(':');
        if (colon <= 0 || colon > 70) return d;
        var rest = d.Substring(colon + 1).Trim();
        return rest.Length > 0 ? char.ToUpper(rest[0]) + rest.Substring(1) : d;
    }

    /// <summary>Equip skills the player has raised past level 1. The catalog asset's description string is still the level-1 text.</summary>
    static bool UsesScaledText(SkillDefinition s) =>
        s.category != SkillCategory.Unique && PlayerHeroes.Current.SkillLevel(s.name) > 1;

    /// <summary>Effect box for a skill <see cref="SkillScaler"/> already scaled. Numbers come from the fields combat uses.</summary>
    static string ScaledEffect(SkillDefinition s)
    {
        if (s == null) return "";
        var sb = new StringBuilder();
        if (s.targeting != null) sb.Append("Targets ").Append(s.targeting.Describe()).Append('.');
        if (s.actions != null)
        {
            foreach (var a in s.actions)
            {
                if (a == null) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(a.Describe());
                if (a is ApplyEffectAction apply && apply.effect != null)
                    AppendEffectNumbers(sb, apply.effect);
            }
        }
        if (s.passiveEffect != null)
        {
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(s.passiveEffect.DisplayName);
            AppendEffectNumbers(sb, s.passiveEffect);
        }
        return sb.Length > 0 ? sb.ToString() : s.Summary();
    }

    static void AppendEffectNumbers(StringBuilder sb, StatusEffectDefinition effect)
    {
        if (effect.components != null)
        {
            foreach (var c in effect.components)
            {
                if (c == null) continue;
                sb.Append("\n• ").Append(c.Describe());
            }
        }
        if (effect.maxStacks > 1) sb.Append("\n• Stacks up to ").Append(effect.maxStacks);
    }

    /// <summary>A diamond gem in the skill's colour with its initial (skills have no art yet), or its icon.</summary>
    public static RectTransform Gem(UiKit ui, RectTransform parent, SkillDefinition s, float size)
    {
        var holder = UiKit.Make("Gem", parent);
        holder.sizeDelta = new Vector2(size, size);
        var img = holder.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        img.preserveAspect = true;
        if (s != null && s.icon != null) { img.sprite = s.icon; return holder; }
        img.sprite = GachaCards.GemSprite;
        img.color = TypeColor(s);
        if (s != null && s.category == SkillCategory.Unique)
        {
            var st = At(UiKit.Make("Star", holder), Center, Vector2.zero, new Vector2(size * 0.42f, size * 0.42f));
            var si = st.gameObject.AddComponent<Image>();
            si.sprite = Star;
            si.color = Color.white;
            si.raycastTarget = false;
            return holder;
        }
        var initial = ui.Text(holder, s == null ? "+" : s.DisplayName.Substring(0, 1),
                              size * 0.42f, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(initial.rectTransform);
        if (holder.gameObject.activeInHierarchy) initial.outlineWidth = 0.22f;
        if (holder.gameObject.activeInHierarchy) initial.outlineColor = Ink;
        return holder;
    }


    /// <summary>Greys out a gem (or any small group of graphics) for things you don't have yet.</summary>
    public static void Dim(RectTransform rt)
    {
        foreach (var g in rt.GetComponentsInChildren<Graphic>(true))
            g.color = new Color(g.color.r * 0.38f, g.color.g * 0.36f, g.color.b * 0.5f, g.color.a);
    }

    /// <summary>The Skill-effect box: a gold header strip and the effect text, filling <paramref name="parent"/>.</summary>
    public static TMP_Text EffectBox(UiKit ui, RectTransform parent)
    {
        Rounded(parent, new Color(0f, 0f, 0f, 0.3f), 16f);
        var head = UiKit.Make("Header", parent);
        head.anchorMin = new Vector2(0f, 1f);
        head.anchorMax = new Vector2(1f, 1f);
        head.pivot = new Vector2(0.5f, 1f);
        head.sizeDelta = new Vector2(0f, 44f);
        Rounded(head, new Color(1f, 0.82f, 0.48f, 0.2f), 16f);
        var ht = ui.Text(head, "Skill effect", 22, TitleGold, TextAlignmentOptions.Center, true);
        UiKit.Stretch(ht.rectTransform, 0, 0, 0, 3);
        var body = ui.Text(parent, "", 23, new Color(0.95f, 0.92f, 1f), TextAlignmentOptions.TopLeft);
        UiKit.Stretch(body.rectTransform, 20, 58, 20, 14);
        body.textWrappingMode = TextWrappingModes.Normal;
        body.lineSpacing = 8f;
        return body;
    }
}
