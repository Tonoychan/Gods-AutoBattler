using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pictures the summon screen draws in code: round buttons, pills, a chevron, the portal's swirl / glow / rings,
/// sparkles and the placeholder background. Each is made once and cached.
/// </summary>
public static class SummonArt
{
    static Sprite circle, ring, pill, chevron, glow, swirl, streaks, runeRing, sparkle, background, fadeUp;

    /// <summary>Opaque at the bottom, fading to clear at the top (behind controls over a busy picture).</summary>
    public static Sprite FadeUp
    {
        get
        {
            if (fadeUp != null) return fadeUp;
            var tex = new Texture2D(4, 64, TextureFormat.RGBA32, false) { name = "FadeUp", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            {
                float a = 1f - y / 63f;
                a = a * a * (3f - 2f * a);
                for (int x = 0; x < 4; x++) tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            tex.Apply();
            fadeUp = Sprite.Create(tex, new Rect(0, 0, 4, 64), new Vector2(0.5f, 0.5f), 100);
            fadeUp.name = "FadeUp";
            return fadeUp;
        }
    }

    /// <summary>A filled circle with a soft edge.</summary>
    public static Sprite Circle => circle != null ? circle : circle = Draw("Circle", 128, (x, y) =>
    {
        float r = Mathf.Sqrt(x * x + y * y);
        return new Color(1, 1, 1, Mathf.Clamp01((1f - r) / 0.03f));
    });

    /// <summary>A thin ring (for outlines).</summary>
    public static Sprite Ring => ring != null ? ring : ring = Draw("Ring", 128, (x, y) =>
    {
        float r = Mathf.Sqrt(x * x + y * y);
        float a = Mathf.Clamp01((1f - r) / 0.025f) * Mathf.Clamp01((r - 0.92f) / 0.025f);
        return new Color(1, 1, 1, a);
    });

    /// <summary>A rounded pill: slice it to any width.</summary>
    public static Sprite Pill
    {
        get
        {
            if (pill != null) return pill;
            const int size = 64;
            var tex = Texture(size, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                float fill = Mathf.Clamp01((1f - r) / 0.04f);
                float rim = Mathf.Clamp01((r - 0.9f) / 0.04f) * fill;
                // dark fill with a gold rim
                var c = Color.Lerp(new Color(0.08f, 0.04f, 0.18f, 0.82f), new Color(1f, 0.82f, 0.48f, 0.55f), rim);
                c.a *= fill;
                return c;
            });
            pill = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect,
                                 new Vector4(31, 31, 31, 31));
            pill.name = "Pill";
            return pill;
        }
    }

    static Sprite softPill, softFrame;

    /// <summary>A plain white rounded rectangle (sliced) for tinted chips, tabs and cards.</summary>
    public static Sprite SoftPill => softPill != null ? softPill : softPill = RoundRect("SoftPill", false);

    /// <summary>Just the 3px outline of <see cref="SoftPill"/>, for a coloured border on top of a fill.</summary>
    public static Sprite SoftFrame => softFrame != null ? softFrame : softFrame = RoundRect("SoftFrame", true);

    static Sprite RoundRect(string name, bool outlineOnly)
    {
        const int size = 64;
        const float radius = 24f, edge = 3f;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // distance from the rounded-rect border, in pixels
                float cx = Mathf.Max(Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - radius), 0f);
                float cy = Mathf.Max(Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - radius), 0f);
                float d = radius - Mathf.Sqrt(cx * cx + cy * cy);          // > 0 inside
                float a = Mathf.Clamp01(d + 0.5f);
                if (outlineOnly) a *= Mathf.Clamp01(edge + 0.5f - d);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect,
                              new Vector4(radius, radius, radius, radius));
        s.name = name;
        return s;
    }

    /// <summary>A "&lt;" chevron.</summary>
    public static Sprite Chevron => chevron != null ? chevron : chevron = Draw("Chevron", 96, (x, y) =>
    {
        // two thick strokes meeting at the left
        float d = Mathf.Min(Segment(x, y, 0.3f, 0.6f, -0.3f, 0f), Segment(x, y, -0.3f, 0f, 0.3f, -0.6f));
        return new Color(1, 1, 1, Mathf.Clamp01((0.13f - d) / 0.03f));
    });

    /// <summary>A soft round glow (brightest in the middle).</summary>
    public static Sprite Glow => glow != null ? glow : glow = Draw("Glow", 128, (x, y) =>
    {
        float r = Mathf.Sqrt(x * x + y * y);
        float a = Mathf.Clamp01(1f - r);
        return new Color(1, 1, 1, a * a);
    });

    /// <summary>The portal's spiral: violet, pink and gold arms winding into a bright centre.</summary>
    public static Sprite Swirl => swirl != null ? swirl : swirl = Draw("Swirl", 256, (x, y) =>
    {
        float r = Mathf.Sqrt(x * x + y * y);
        if (r > 1f) return Color.clear;
        float a = Mathf.Atan2(y, x);
        float arms = Mathf.Sin(a * 3f + r * 9f) * 0.5f + 0.5f;            // three spiral arms
        float hue = Mathf.Sin(a * 2f - r * 4f) * 0.5f + 0.5f;
        var deep = new Color(0.22f, 0.07f, 0.48f);
        var violet = new Color(0.69f, 0.42f, 1f);
        var pink = new Color(1f, 0.54f, 0.85f);
        var gold = new Color(1f, 0.82f, 0.48f);
        var c = Color.Lerp(deep, Color.Lerp(violet, hue > 0.7f ? gold : pink, hue), arms);
        c = Color.Lerp(Color.white, c, Mathf.Clamp01(r / 0.35f));                 // bright core
        c.a = Mathf.Clamp01((1f - r) / 0.12f);
        return c;
    });

    /// <summary>Thin white streaks for the counter-turning layer.</summary>
    public static Sprite Streaks => streaks != null ? streaks : streaks = Draw("Streaks", 256, (x, y) =>
    {
        float r = Mathf.Sqrt(x * x + y * y);
        if (r > 1f || r < 0.15f) return Color.clear;
        float a = Mathf.Atan2(y, x);
        float s = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a * 4f - r * 6f)), 12f);
        return new Color(1f, 0.92f, 1f, s * Mathf.Clamp01((1f - r) / 0.2f) * 0.8f);
    });

    /// <summary>A dashed gold ring of runes for the slow outer circle.</summary>
    public static Sprite RuneRing => runeRing != null ? runeRing : runeRing = Draw("RuneRing", 256, (x, y) =>
    {
        float r = Mathf.Sqrt(x * x + y * y);
        float band = Mathf.Clamp01((1f - r) / 0.015f) * Mathf.Clamp01((r - 0.975f) / 0.015f);
        float a = Mathf.Atan2(y, x);
        float dash = Mathf.Sin(a * 48f) > 0f ? 1f : 0f;
        // small rune dots on an inner circle
        float dots = Mathf.Sin(a * 12f) > 0.92f ? Mathf.Clamp01((0.92f - r) / 0.02f) * Mathf.Clamp01((r - 0.88f) / 0.02f) : 0f;
        return new Color(1f, 0.85f, 0.5f, Mathf.Max(band * dash, dots));
    });

    /// <summary>A four-pointed sparkle.</summary>
    public static Sprite Sparkle => sparkle != null ? sparkle : sparkle = Draw("Sparkle", 64, (x, y) =>
    {
        float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
        float star = Mathf.Clamp01(1f - (ax * 6f + ay) ) + Mathf.Clamp01(1f - (ay * 6f + ax));
        float core = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) * 3f);
        return new Color(1, 1, 1, Mathf.Clamp01(star + core));
    });

    /// <summary>Placeholder background (until a painted one is set on the banner): a night sky over a violet courtyard.</summary>
    public static Sprite Background
    {
        get
        {
            if (background != null) return background;
            const int w = 480, h = 270;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "SummonBackground", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            var top = new Color(0.10f, 0.06f, 0.24f);
            var mid = new Color(0.20f, 0.13f, 0.42f);
            var low = new Color(0.29f, 0.16f, 0.48f);
            var floor = new Color(0.14f, 0.07f, 0.25f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = 1f - (y + 0.5f) / h;          // 0 at the top
                    var c = v < 0.48f ? Color.Lerp(top, mid, v / 0.48f) : v < 0.7f ? Color.Lerp(mid, low, (v - 0.48f) / 0.22f)
                                                                         : Color.Lerp(low, floor, (v - 0.7f) / 0.3f);
                    // a soft violet glow behind the portal
                    float dx = (x - w * 0.5f) / (w * 0.35f), dy = (y - h * 0.55f) / (h * 0.45f);
                    c = Color.Lerp(c, new Color(0.45f, 0.25f, 0.7f), Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)) * 0.45f);
                    // a few stars in the sky
                    if (v < 0.45f && Hash(x, y) > 0.996f) c = Color.Lerp(c, Color.white, 0.45f + Hash(y, x) * 0.4f);
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            background = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100);
            background.name = "SummonBackground";
            return background;
        }
    }

    /// <summary>An Image with no raycast, for decoration.</summary>
    public static Image Deco(RectTransform parent, string name, Sprite sprite, Color color, Vector2 size, Vector2 pos)
    {
        var rt = UiKit.Make(name, parent);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // ================================================================ helpers

    static float Hash(int x, int y)
    {
        uint n = (uint)(x * 374761393 + y * 668265263);
        n = (n ^ (n >> 13)) * 1274126177;
        return (n & 0xffff) / 65535f;
    }

    static float Segment(float px, float py, float ax, float ay, float bx, float by)
    {
        float vx = bx - ax, vy = by - ay;
        float t = Mathf.Clamp01(((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy));
        float dx = px - (ax + vx * t), dy = py - (ay + vy * t);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    static Texture2D Texture(int size, System.Func<float, float, Color> f)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = f((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Sprite Draw(string name, int size, System.Func<float, float, Color> f)
    {
        var tex = Texture(size, f);
        tex.name = name;
        var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        s.name = name;
        return s;
    }
}

/// <summary>
/// The summon portal (a stand-in for a real VFX): a spinning swirl, a counter-turning layer of streaks, a pulsing
/// core, a gold rim, a slow rune ring and sparkles drifting up, with a glow on the floor below it.
/// It sits closed (just a faint glow) until <see cref="Open"/>; <see cref="Burst"/> flares it.
/// When <see cref="heightOfParent"/> is set, it sizes itself to that fraction of its parent's height (so it stays
/// on the altar of a background that is scaled to fit the screen).
/// </summary>
public class SummonPortal : PortalFx
{
    const float BaseSize = 450f;


    RectTransform body, swirl, streaks, runes, core, glow;
    Image coreImg, glowImg, floorImg, rimImg, runesImg, swirlImg, streaksImg;
    readonly RectTransform[] sparks = new RectTransform[14];
    readonly Image[] sparkImgs = new Image[14];
    readonly float[] sparkSeed = new float[14];
    float burst, open, openTarget;

    public override bool IsOpen => openTarget > 0f;

    public static SummonPortal Create(RectTransform parent)
    {
        var rt = UiKit.Make("Portal", parent);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(BaseSize, BaseSize);
        var p = rt.gameObject.AddComponent<SummonPortal>();
        p.Build(rt);
        return p;
    }

    void Build(RectTransform rt)
    {
        const float size = BaseSize;
        glowImg = SummonArt.Deco(rt, "Glow", SummonArt.Glow, Color.clear, Vector2.one * size * 1.9f, Vector2.zero);
        glow = glowImg.rectTransform;
        floorImg = SummonArt.Deco(rt, "Floor", SummonArt.Glow, Color.clear, new Vector2(size * 1.4f, size * 0.25f), new Vector2(0f, -size * 0.68f));
        body = UiKit.Make("Body", rt);
        body.anchorMin = body.anchorMax = new Vector2(0.5f, 0.5f);
        body.sizeDelta = Vector2.one * size;
        runesImg = SummonArt.Deco(body, "Runes", SummonArt.RuneRing, Color.white, Vector2.one * size * 1.45f, Vector2.zero);
        runes = runesImg.rectTransform;
        swirlImg = SummonArt.Deco(body, "Swirl", SummonArt.Swirl, Color.white, Vector2.one * size, Vector2.zero);
        swirl = swirlImg.rectTransform;
        streaksImg = SummonArt.Deco(body, "Streaks", SummonArt.Streaks, Color.white, Vector2.one * size * 0.8f, Vector2.zero);
        streaks = streaksImg.rectTransform;
        coreImg = SummonArt.Deco(body, "Core", SummonArt.Glow, Color.white, Vector2.one * size * 0.42f, Vector2.zero);
        core = coreImg.rectTransform;
        rimImg = SummonArt.Deco(body, "Rim", SummonArt.Ring, Color.white, Vector2.one * size * 1.13f, Vector2.zero);
        for (int i = 0; i < sparks.Length; i++)
        {
            sparkImgs[i] = SummonArt.Deco(rt, "Spark", SummonArt.Sparkle, Color.clear, Vector2.one * 22f, Vector2.zero);
            sparks[i] = sparkImgs[i].rectTransform;
            sparkSeed[i] = Random.value;
        }
        body.localScale = Vector3.zero;
    }

    /// <summary>Opens the portal (it grows out of the altar's glow).</summary>
    public override void Open() => openTarget = 1f;

    /// <summary>Closes it back down to the faint glow.</summary>
    public override void Close() => openTarget = 0f;

    /// <summary>A bright flare (when a summon starts).</summary>
    public override void Burst() => burst = 1f;

    void Update()
    {
        FitToParent(BaseSize);

        float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
        open = Mathf.MoveTowards(open, openTarget, dt * (openTarget > open ? 1.8f : 1.2f));
        burst = Mathf.Max(0f, burst - dt * 1.2f);
        float o = EaseOutBack(open);

        float spin = 1f + burst * 5f + (1f - open) * 3f;
        swirl.localRotation = Quaternion.Euler(0, 0, -t * 60f * spin);
        streaks.localRotation = Quaternion.Euler(0, 0, t * 120f * spin);
        runes.localRotation = Quaternion.Euler(0, 0, t * 6f);
        body.localScale = Vector3.one * o;
        body.gameObject.SetActive(open > 0.001f);

        float pulse = Mathf.Sin(t * 2.8f) * 0.5f + 0.5f;
        core.localScale = Vector3.one * (0.9f + pulse * 0.18f + burst * 0.8f);
        coreImg.color = new Color(1f, 0.95f, 1f, (0.75f + pulse * 0.2f) * open);
        swirlImg.color = new Color(1f, 1f, 1f, open);
        streaksImg.color = new Color(1f, 1f, 1f, open);
        rimImg.color = new Color(1f, 0.82f, 0.48f, 0.9f * open);
        runesImg.color = new Color(1f, 1f, 1f, 0.55f * open);

        // closed: a faint glow over the altar, breathing; open: the full glow
        float idle = 0.12f + pulse * 0.06f;
        glow.localScale = Vector3.one * (0.6f + 0.4f * open + pulse * 0.05f + burst * 0.35f);
        glowImg.color = new Color(0.69f, 0.42f, 1f, Mathf.Lerp(idle, 0.45f + pulse * 0.15f, open) + burst * 0.4f);
        floorImg.color = new Color(0.69f, 0.42f, 1f, Mathf.Lerp(idle * 1.5f, 0.55f, open) + burst * 0.3f);

        // sparkles drift up out of the portal and fade (a few even while it's closed)
        for (int i = 0; i < sparks.Length; i++)
        {
            float life = Mathf.Repeat(t * 0.35f + sparkSeed[i], 1f);
            float x = (Mathf.Sin(sparkSeed[i] * 40f) * 0.45f + Mathf.Sin(t + i) * 0.04f) * BaseSize;
            float y = Mathf.Lerp(-BaseSize * 0.55f, BaseSize * 0.85f, life);
            sparks[i].anchoredPosition = new Vector2(x, y);
            sparks[i].localScale = Vector3.one * (0.6f + Mathf.Sin(t * 6f + i) * 0.25f);
            var c = i % 3 == 0 ? new Color(1f, 0.85f, 0.5f) : new Color(0.9f, 0.75f, 1f);
            c.a = Mathf.Sin(life * Mathf.PI) * 0.9f * Mathf.Lerp(i % 3 == 0 ? 0.6f : 0f, 1f, open);
            sparkImgs[i].color = c;
        }
    }
}
