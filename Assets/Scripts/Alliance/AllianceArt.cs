using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>Alliance emblems (an icon on a coloured shield) and member faces, drawn in code.</summary>
public static class AllianceArt
{
    public static readonly string[] EmblemNames = { "Sun", "Lotus", "Swords", "Shield", "Vajra", "Eye", "Helmet", "Heart" };
    public static Sprite EmblemIcon(int i) => (i % EmblemNames.Length) switch
    {
        0 => HudIcons.Sun,
        1 => HudIcons.Clover,
        2 => HudIcons.Swords,
        3 => HudIcons.Shield,
        4 => HudIcons.Bolt,
        5 => HudIcons.Eye,
        6 => HudIcons.Helmet,
        _ => HudIcons.Heart,
    };

    public static readonly string[] ColorNames = { "Saffron", "Royal blue", "Emerald", "Crimson", "Violet", "Gold" };
    static readonly Color[] Colors =
    {
        new Color(0.88f, 0.47f, 0.16f), new Color(0.24f, 0.39f, 0.84f), new Color(0.18f, 0.6f, 0.36f),
        new Color(0.78f, 0.2f, 0.29f), new Color(0.48f, 0.29f, 0.84f), new Color(0.85f, 0.64f, 0.23f),
    };
    public static Color ColorOf(int i) => Colors[Mathf.Abs(i) % Colors.Length];

    static Sprite shield;
    /// <summary>A white heraldic shield, lighter at the top with a pale rim, tinted by the Image colour.</summary>
    public static Sprite Shield
    {
        get
        {
            if (shield != null) return shield;
            const int W = 128, H = 144;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "Shield", wrapMode = TextureWrapMode.Clamp };
            // outline (x, y from the top, 0..1): the same shape as the design's clip-path
            var poly = new[] { new Vector2(0.5f, 0f), new Vector2(1f, 0.16f), new Vector2(1f, 0.62f), new Vector2(0.5f, 1f), new Vector2(0f, 0.62f), new Vector2(0f, 0.16f) };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var p = new Vector2((x + 0.5f) / W, 1f - (y + 0.5f) / H);
                    float d = Edge(p, poly) * W;       // px inside the outline (negative = outside)
                    float a = Mathf.Clamp01(d + 0.5f);
                    float shade = Mathf.Lerp(1f, 0.62f, p.y);
                    float rim = Mathf.Clamp01(1f - (d - 3f) / 2f);   // a light rim 3-5px in
                    float v = Mathf.Lerp(shade, 1f, rim * 0.6f);
                    tex.SetPixel(x, y, new Color(v, v, v, a));
                }
            tex.Apply();
            shield = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100);
            shield.name = "Shield";
            return shield;
        }
    }

    // signed distance (in 0..1 units) to the nearest edge of a convex polygon, positive inside
    static float Edge(Vector2 p, Vector2[] poly)
    {
        float best = float.MaxValue;
        bool inside = true;
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 a = poly[i], b = poly[(i + 1) % poly.Length];
            var e = b - a;
            float cross = e.x * (p.y - a.y) - e.y * (p.x - a.x);
            if (cross < 0f) inside = false;     // the outline runs clockwise in y-down space
            float t = Mathf.Clamp01(Vector2.Dot(p - a, e) / e.sqrMagnitude);
            best = Mathf.Min(best, Vector2.Distance(p, a + e * t));
        }
        return inside ? best : -best;
    }

    /// <summary>An emblem: the alliance's icon on its coloured shield. Returns the shield and icon images.</summary>
    public static (Image shield, Image icon) Emblem(RectTransform parent, Vector2 anchor, Vector2 pos, float width)
    {
        var rt = At(UiKit.Make("Emblem", parent), anchor, pos, new Vector2(width, width * 1.125f));
        var bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = Shield;
        bg.raycastTarget = false;
        var icon = SummonArt.Deco(rt, "Icon", HudIcons.Sun, new Color(1f, 0.97f, 0.86f), new Vector2(width * 0.5f, width * 0.5f), new Vector2(0f, width * 0.04f));
        return (bg, icon);
    }

    public static void SetEmblem((Image shield, Image icon) e, int emblem, int color)
    {
        e.shield.color = ColorOf(color);
        e.icon.sprite = EmblemIcon(emblem);
    }

    /// <summary>A round hero face with a coloured ring. Returns the face image (set its sprite later).</summary>
    public static Image Face(RectTransform parent, Vector2 anchor, Vector2 pos, float size, Color ring, out Image ringImg)
    {
        var r = At(UiKit.Make("Face", parent), anchor, pos, new Vector2(size, size));
        ringImg = r.gameObject.AddComponent<Image>();
        ringImg.sprite = SummonArt.Circle;
        ringImg.color = ring;
        ringImg.raycastTarget = false;
        var hole = At(UiKit.Make("Mask", r), Center, Vector2.zero, new Vector2(size - 6f, size - 6f));
        var holeImg = hole.gameObject.AddComponent<Image>();
        holeImg.sprite = SummonArt.Circle;
        holeImg.color = new Color(0.23f, 0.13f, 0.5f);
        holeImg.raycastTarget = false;
        hole.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var f = At(UiKit.Make("Img", hole), Top, Vector2.zero, new Vector2(size * 1.1f, size * 1.1f));
        var img = f.gameObject.AddComponent<Image>();
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    public static Sprite FaceOf(string hero)
    {
        var cat = GameCatalog.Instance;
        var h = cat != null ? cat.heroes.Find(x => x != null && x.name == hero) : null;
        return h != null ? h.FaceSprite : null;
    }
}
