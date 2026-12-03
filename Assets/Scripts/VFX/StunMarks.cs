using UnityEngine;

/// <summary>
/// Cartoon "dazed" marks drawn next to the stun stars over a stunned hero's head.
/// Hash: a couple of '#' scribbles that pop and wobble by the head.
/// Swirl: a spiral spinning over the head.
/// Lines: short shock lines flicking out on both sides of the head.
/// Owned and driven by HeroStatusVfx (one per hero).
/// </summary>
public class StunMarks
{
    public enum Style { None, Hash, Swirl, Lines }

    /// <summary>The look used in every battle.</summary>
    public static Style Current = Style.Swirl;

    const int Max = 6;
    readonly SpriteRenderer[] parts = new SpriteRenderer[Max];
    static Sprite hashSprite, swirlSprite, lineSprite;
    float shownFor;

    public StunMarks(Transform root)
    {
        for (int i = 0; i < Max; i++)
        {
            var go = new GameObject("StunMark");
            go.transform.SetParent(root, false);
            parts[i] = go.AddComponent<SpriteRenderer>();
            parts[i].enabled = false;
        }
    }

    /// <param name="head">Top of the head.</param>
    /// <param name="h">Hero height.</param>
    /// <param name="order">Sorting order to draw at (just over the hero).</param>
    public void Update(bool show, Vector3 head, float h, Color color, int layer, int order, float facing) =>
        Update(show, Current, head, h, color, layer, order);

    /// <param name="style">The marks to draw (stun uses <see cref="Current"/>; other effects pick their own).</param>
    public void Update(bool show, Style style, Vector3 head, float h, Color color, int layer, int order)
    {
        if (!show || style == Style.None)
        {
            shownFor = 0f;
            foreach (var p in parts) p.enabled = false;
            return;
        }
        shownFor += Time.deltaTime;
        float pop = Mathf.Clamp01(shownFor / 0.2f);
        pop = 1f + 0.3f * Mathf.Sin(pop * Mathf.PI) * (1f - pop) - (1f - pop);   // pops in with a little overshoot
        float t = Time.time;
        var tint = Color.Lerp(color, Color.white, 0.15f);

        int used = 0;
        switch (style)
        {
            case Style.Hash:
                // two scribbles at the sides of the head, out of step with each other
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    float beat = 0.85f + 0.15f * Mathf.Sin(t * 10f + i * 2.1f);
                    var p = parts[used++];
                    Show(p, HashSprite(), head + new Vector3(side * h * 0.2f, -h * 0.02f + i * h * 0.05f, 0f),
                         h * 0.2f * pop * beat, side * 12f + Mathf.Sin(t * 7f + i) * 10f, tint, layer, order);
                }
                break;

            case Style.Swirl:
            {
                var p = parts[used++];
                Show(p, SwirlSprite(), head + Vector3.up * h * 0.1f, h * 0.26f * pop, -t * 300f, tint, layer, order);
                p.transform.localScale = new Vector3(p.transform.localScale.x, p.transform.localScale.y * 0.55f, 1f);   // flat, like a halo
                break;
            }

            case Style.Lines:
                // three short lines on each side, flicking outward from the head
                for (int s = 0; s < 2; s++)
                    for (int i = 0; i < 3; i++)
                    {
                        float side = s == 0 ? -1f : 1f;
                        float ang = (i - 1) * 32f;                                           // fan of three
                        float k = Mathf.Repeat(t * 2.2f + i * 0.33f + s * 0.5f, 1f);         // each flick: out and fade
                        var dir = Quaternion.Euler(0f, 0f, side > 0 ? ang : 180f - ang) * Vector3.right;
                        var p = parts[used++];
                        Show(p, LineSprite(), head + Vector3.down * h * 0.12f + dir * h * (0.2f + 0.06f * k),
                             h * 0.1f * pop, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, tint, layer, order);
                        var c = p.color; c.a = 1f - k * k; p.color = c;
                    }
                break;
        }
        for (int i = used; i < Max; i++) parts[i].enabled = false;
    }

    static void Show(SpriteRenderer r, Sprite sprite, Vector3 pos, float size, float angle, Color color, int layer, int order)
    {
        r.enabled = true;
        r.sprite = sprite;
        r.transform.position = new Vector3(pos.x, pos.y, 0f);
        r.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        r.transform.localScale = Vector3.one * Mathf.Max(0.001f, size);
        r.color = color;
        r.sortingLayerID = layer;
        r.sortingOrder = order;
    }

    public void Destroy()
    {
        foreach (var p in parts) if (p != null) Object.Destroy(p.gameObject);
    }

    // ---------------------------------------------------------------- sprites (white strokes with a dark outline, 1 unit)

    static Sprite HashSprite() => hashSprite != null ? hashSprite : hashSprite = Draw("StunHash", 96, (x, y) =>
    {
        // '#': two slanted verticals and two horizontals
        float d = 9f;
        d = Mathf.Min(d, Seg(x, y, -0.22f, 0.62f, -0.36f, -0.62f));
        d = Mathf.Min(d, Seg(x, y, 0.36f, 0.62f, 0.22f, -0.62f));
        d = Mathf.Min(d, Seg(x, y, -0.62f, 0.24f, 0.66f, 0.24f));
        d = Mathf.Min(d, Seg(x, y, -0.66f, -0.24f, 0.62f, -0.24f));
        return d;
    }, 0.1f);

    static Sprite SwirlSprite() => swirlSprite != null ? swirlSprite : swirlSprite = Draw("StunSwirl", 128, (x, y) =>
    {
        // an Archimedean spiral, two and a half turns from the middle out
        float r = Mathf.Sqrt(x * x + y * y);
        float a = Mathf.Atan2(y, x);
        const float turns = 2.5f, rMax = 0.85f;
        float step = rMax / turns;                                  // radius gained per turn
        float best = 9f;
        for (int k = 0; k <= Mathf.CeilToInt(turns); k++)
        {
            float t = (a + Mathf.PI) / (2f * Mathf.PI) + k;        // turns at this angle
            if (t > turns) continue;
            best = Mathf.Min(best, Mathf.Abs(r - t * step));
        }
        return best;
    }, 0.07f);

    static Sprite LineSprite() => lineSprite != null ? lineSprite : lineSprite = Draw("StunLine", 64, (x, y) =>
        Seg(x, y, -0.75f, 0f, 0.75f, 0f), 0.16f);

    // distance from (x, y) to the segment a-b
    static float Seg(float x, float y, float ax, float ay, float bx, float by)
    {
        var p = new Vector2(x - ax, y - ay);
        var ab = new Vector2(bx - ax, by - ay);
        float t = Mathf.Clamp01(Vector2.Dot(p, ab) / ab.sqrMagnitude);
        return (p - ab * t).magnitude;
    }

    /// <summary>Draws a stroke shape from a distance function (coords -1..1): white core, dark outline.</summary>
    static Sprite Draw(string name, int n, System.Func<float, float, float> distance, float width)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
        var px = new Color[n * n];
        float aa = 2.5f / n, outline = width * 0.45f;
        var dark = new Color(0.12f, 0.05f, 0.1f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = distance((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                float core = Mathf.Clamp01((width - d) / aa + 0.5f);
                float all = Mathf.Clamp01((width + outline - d) / aa + 0.5f);
                var c = Color.Lerp(dark, Color.white, core);
                c.a = all;
                px[y * n + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);   // 1 unit across
    }
}
