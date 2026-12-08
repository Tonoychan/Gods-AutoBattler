using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Simple white line icons for the Town HUD, drawn in code (the fonts have no symbols and there's no icon art yet).
/// Each icon is lines and circles on a 24x24 grid, stroked with round ends; tint the Image to colour it.
/// Replace with real icon art later.
/// </summary>
public static class HudIcons
{
    const int Size = 96;
    const float Stroke = 2.1f;   // in grid units

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Bolt => Get("bolt");
    public static Sprite Settings => Get("gear");
    public static Sprite Store => Get("store");
    public static Sprite Swords => Get("swords");
    public static Sprite Heroes => Get("heroes");
    public static Sprite Skills => Get("skills");
    public static Sprite Backpack => Get("backpack");
    public static Sprite Lineup => Get("lineup");
    public static Sprite Lock => Get("lock");
    public static Sprite Check => Get("check");
    public static Sprite Clock => Get("clock");
    public static Sprite Arrow => Get("arrow");
    public static Sprite Enter => Get("enter");
    public static Sprite Up => Get("up");
    public static Sprite Heart => Get("heart");
    public static Sprite Shield => Get("shield");
    public static Sprite Helmet => Get("helmet");
    public static Sprite Eye => Get("eye");
    public static Sprite Clover => Get("clover");
    public static Sprite Sun => Get("sun");

    static Sprite coin;
    /// <summary>A gold coin (shaded disc with a darker rim).</summary>
    public static Sprite Coin
    {
        get
        {
            if (coin != null) return coin;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "Coin", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[Size * Size];
            var light = new Color(1f, 0.95f, 0.69f);
            var mid = new Color(0.96f, 0.72f, 0.18f);
            var dark = new Color(0.62f, 0.38f, 0.04f);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size);
                    float d = Vector2.Distance(p, new Vector2(0.5f, 0.5f));
                    float a = Mathf.Clamp01((0.49f - d) * Size);
                    float shade = Vector2.Distance(p, new Vector2(0.36f, 0.66f)) / 0.62f;
                    var c = Color.Lerp(light, mid, Mathf.Clamp01(shade * 1.4f));
                    if (d > 0.4f) c = dark;                                        // rim
                    else if (Mathf.Abs(d - 0.3f) < 0.025f) c = Color.Lerp(c, dark, 0.45f);   // inner ring
                    c.a = a;
                    px[y * Size + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply();
            return coin = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    public static Sprite Get(string name)
    {
        if (cache.TryGetValue(name, out var s) && s != null) return s;
        var lines = new List<Vector2[]>();
        Build(name, lines);
        return cache[name] = Render(name, lines);
    }

    // ================================================================ shapes (24x24, y down like SVG)

    static void Build(string name, List<Vector2[]> l)
    {
        switch (name)
        {
            case "bolt":
                l.Add(P(13, 2, 4, 14, 11, 14, 10, 22, 19, 10, 12, 10, 13, 2));
                break;
            case "gear":
                l.Add(Circle(12, 12, 3));
                var gear = new List<Vector2>();
                for (int t = 0; t < 8; t++)
                {
                    float a = t * 45f;
                    foreach (var (da, r) in new[] { (-13f, 7.2f), (-8f, 10f), (8f, 10f), (13f, 7.2f), (22.5f, 7.2f) })
                    {
                        float rad = (a + da) * Mathf.Deg2Rad;
                        gear.Add(new Vector2(12f + Mathf.Cos(rad) * r, 12f + Mathf.Sin(rad) * r));
                    }
                }
                gear.Add(gear[0]);
                l.Add(gear.ToArray());
                break;
            case "settings":   // three sliders
                l.Add(P(4, 6, 13, 6)); l.Add(P(19, 6, 20, 6)); l.Add(Circle(16, 6, 2.2f));
                l.Add(P(4, 12, 7, 12)); l.Add(P(13, 12, 20, 12)); l.Add(Circle(10, 12, 2.2f));
                l.Add(P(4, 18, 15, 18)); l.Add(P(21, 18, 21, 18)); l.Add(Circle(18, 18, 2.2f));
                break;
            case "store":      // shopping bag
                l.Add(P(5, 8, 19, 8, 18, 21, 6, 21, 5, 8));
                l.Add(Arc(12, 7, 3, 180, 360, 9, 7));
                break;
            case "swords":
                l.Add(P(14.5f, 17.5f, 3, 6, 3, 3, 6, 3, 17.5f, 14.5f));
                l.Add(P(13, 19, 19, 13)); l.Add(P(16, 16, 20, 20)); l.Add(P(19, 21, 21, 19));
                l.Add(P(9.5f, 6.5f, 13, 3, 16, 3, 16, 6, 12.5f, 9.5f));
                l.Add(P(5, 14, 9, 18)); l.Add(P(7, 17, 4, 20)); l.Add(P(3, 19, 5, 21));
                break;
            case "heroes":     // a person
                l.Add(Circle(12, 8, 4));
                l.Add(Arc(12, 21, 8, 180, 360, 0, 0));
                break;
            case "skills":     // star
                var star = new Vector2[11];
                for (int i = 0; i <= 10; i++)
                {
                    float a = -90f + i * 36f, r = i % 2 == 0 ? 10f : 4.3f;
                    star[i] = new Vector2(12f + Mathf.Cos(a * Mathf.Deg2Rad) * r, 12.5f + Mathf.Sin(a * Mathf.Deg2Rad) * r);
                }
                l.Add(star);
                break;
            case "backpack":
                l.Add(Arc(12, 9, 6, 180, 360, 0, 0));
                l.Add(P(6, 9, 6, 21, 18, 21, 18, 9));
                l.Add(Arc(12, 6, 3, 180, 360, 0, 0));
                l.Add(P(9, 14, 15, 14));
                break;
            case "lock":
                Rect(l, 5, 11, 14, 10);
                l.Add(P(8.5f, 11, 8.5f, 7.5f));
                l.Add(Arc(12, 7.5f, 3.5f, 180, 360, 0, 0));
                l.Add(P(15.5f, 7.5f, 15.5f, 11));
                break;
            case "check":
                l.Add(P(5, 12, 10, 17, 19, 7));
                break;
            case "clock":      // a clock face with two hands
                l.Add(Circle(12, 12, 9));
                l.Add(P(12, 12, 12, 6.5f));
                l.Add(P(12, 12, 15.5f, 14));
                break;
            case "arrow":      // pointing right
                l.Add(P(4, 12, 19, 12));
                l.Add(P(13, 6, 19, 12, 13, 18));
                break;
            case "enter":      // an arrow going into a doorway
                l.Add(P(14, 3, 20, 3, 20, 21, 14, 21));
                l.Add(P(3, 12, 14, 12));
                l.Add(P(10, 8, 14, 12, 10, 16));
                break;
            case "up":         // arrow pointing up
                l.Add(P(12, 20, 12, 5));
                l.Add(P(6, 11, 12, 5, 18, 11));
                break;
            case "heart":
                var heart = new Vector2[41];
                for (int i = 0; i <= 40; i++)
                {
                    float t = i / 40f * Mathf.PI * 2f, s3 = Mathf.Sin(t);
                    heart[i] = new Vector2(12f + 0.55f * 16f * s3 * s3 * s3,
                        11f - 0.55f * (13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t)));
                }
                l.Add(heart);
                break;
            case "shield":
                l.Add(P(12, 3, 20, 6, 20, 12, 16.5f, 18, 12, 21, 7.5f, 18, 4, 12, 4, 6, 12, 3));
                break;
            case "helmet":
                l.Add(Arc(12, 14, 8, 180, 360, 0, 0));
                l.Add(P(4, 14, 4, 18, 20, 18, 20, 14));
                l.Add(P(12, 6, 12, 14));
                break;
            case "eye":
                l.Add(P(2, 12, 6, 8, 12, 6.5f, 18, 8, 22, 12, 18, 16, 12, 17.5f, 6, 16, 2, 12));
                l.Add(Circle(12, 12, 2.8f));
                break;
            case "clover":
                l.Add(Circle(12, 7.5f, 3.2f)); l.Add(Circle(16.5f, 12, 3.2f)); l.Add(Circle(12, 16.5f, 3.2f)); l.Add(Circle(7.5f, 12, 3.2f));
                l.Add(P(13.5f, 19.5f, 15, 22.5f));
                break;
            case "sun":
                l.Add(Circle(12, 12, 4));
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f * Mathf.Deg2Rad;
                    l.Add(P(12 + Mathf.Cos(a) * 6.5f, 12 + Mathf.Sin(a) * 6.5f, 12 + Mathf.Cos(a) * 9.5f, 12 + Mathf.Sin(a) * 9.5f));
                }
                break;
            case "lineup":     // 2x2 grid
                Rect(l, 3, 3, 7, 7); Rect(l, 14, 3, 7, 7); Rect(l, 3, 14, 7, 7); Rect(l, 14, 14, 7, 7);
                break;
        }
    }

    static Vector2[] P(params float[] xy)
    {
        var pts = new Vector2[xy.Length / 2];
        for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
        return pts;
    }

    static void Rect(List<Vector2[]> l, float x, float y, float w, float h) => l.Add(P(x, y, x + w, y, x + w, y + h, x, y + h, x, y));

    static Vector2[] Circle(float cx, float cy, float r) => Arc(cx, cy, r, 0, 360, 0, 0);

    /// <summary>An arc from angle a0 to a1 (degrees, 0 = right, y down so 180..360 is the top half).</summary>
    static Vector2[] Arc(float cx, float cy, float r, float a0, float a1, float _, float __)
    {
        const int N = 28;
        var pts = new Vector2[N + 1];
        for (int i = 0; i <= N; i++)
        {
            float a = Mathf.Lerp(a0, a1, i / (float)N) * Mathf.Deg2Rad;
            pts[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
        }
        return pts;
    }

    // ================================================================ raster

    static Sprite Render(string name, List<Vector2[]> lines)
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "Icon_" + name, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[Size * Size];
        float unit = Size / 24f, half = Stroke * 0.5f;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                // pixel centre in grid units, y flipped (texture rows go up, the grid goes down)
                var p = new Vector2((x + 0.5f) / unit, 24f - (y + 0.5f) / unit);
                float d = float.MaxValue;
                foreach (var line in lines)
                    for (int i = 0; i < line.Length - 1 || (line.Length == 1 && i == 0); i++)
                        d = Mathf.Min(d, SegDist(p, line[i], line[Mathf.Min(i + 1, line.Length - 1)]));
                float a = Mathf.Clamp01((half - d) * unit + 0.5f);
                px[y * Size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
    }

    static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float len = ab.sqrMagnitude;
        float t = len < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / len);
        return Vector2.Distance(p, a + ab * t);
    }
}
