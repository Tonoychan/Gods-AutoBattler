using UnityEngine;

/// <summary>
/// Cartoon "dazed" marks drawn next to the stun stars over a stunned hero's head.
/// Hash: a couple of '#' scribbles that pop and wobble by the head.
/// Swirl: a spiral spinning over the head.
/// Lines: short shock lines flicking out on both sides of the head.
/// Dazzle: golden sparkles circling the head (blinded by light).
/// Muted / Locked / Speechless (silence): a crossed-out speech bubble, a padlock, or "..." drifting up.
/// Owned and driven by HeroStatusVfx (one per hero).
/// </summary>
public class StunMarks
{
    public enum Style { None, Hash, Swirl, Lines, Dazzle, Muted, Locked, Speechless, Target, Disarmed }

    /// <summary>The look used in every battle.</summary>
    public static Style Current = Style.Swirl;

    const int Max = 6;
    readonly SpriteRenderer[] parts = new SpriteRenderer[Max];
    static Sprite hashSprite, swirlSprite, lineSprite, sparkSprite, bubbleSprite, lockSprite, dotSprite, reticleSprite, swordSprite;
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

            case Style.Dazzle:
            {
                // four golden sparkles orbit the head on a flat ring, each twinkling (light still in its eyes)
                var gold = new Color(1f, 0.86f, 0.3f);
                for (int i = 0; i < 4; i++)
                {
                    float a = t * 3.2f + i * Mathf.PI * 0.5f;
                    float twinkle = 0.7f + 0.3f * Mathf.Sin(t * 12f + i * 1.9f);
                    var p = parts[used++];
                    Show(p, SparkSprite(), head + new Vector3(Mathf.Cos(a) * h * 0.3f, h * 0.08f + Mathf.Sin(a) * h * 0.07f, 0f),
                         h * 0.22f * pop * twinkle, t * 90f + i * 45f, gold, layer, order);
                }
                break;
            }

            case Style.Muted:
            {
                // a white speech bubble bobbing over the head, crossed out by a red slash
                float bob = Mathf.Sin(t * 3f) * h * 0.015f;
                var at = head + new Vector3(Front(head) * h * 0.32f, -h * 0.12f + bob, 0f);   // by the mouth, in front of the face
                var bubble = parts[used++];
                Show(bubble, BubbleSprite(), at, h * 0.26f * pop, Mathf.Sin(t * 2.3f) * 4f, Color.white, layer, order);
                bubble.flipX = Front(head) < 0f;   // the tail points back at the mouth
                var slash = parts[used++];
                Show(slash, LineSprite(), at, h * 0.3f * pop, 35f, new Color(1f, 0.2f, 0.18f), layer, order);
                slash.transform.localScale = new Vector3(slash.transform.localScale.x, slash.transform.localScale.y * 0.75f, 1f);
                break;
            }

            case Style.Locked:
            {
                // a gold padlock over the head, swinging a little on its shackle
                float swing = Mathf.Sin(t * 2.6f) * 8f;
                Show(parts[used++], LockSprite(), head + new Vector3(Front(head) * h * 0.3f, -h * 0.1f + Mathf.Sin(t * 3f) * h * 0.012f, 0f),
                     h * 0.22f * pop, swing, new Color(1f, 0.82f, 0.3f), layer, order);
                break;
            }

            case Style.Target:
            {
                // a hunter's target lock: a crosshair ring over the chest, turning slowly and pulsing
                float beat = 1f + 0.08f * Mathf.Sin(t * 6f);
                Show(parts[used++], ReticleSprite(), head + Vector3.down * h * 0.45f, h * 0.55f * pop * beat, t * 45f,
                     Color.Lerp(color, Color.white, 0.1f), layer, SkillVfxPlayer.Order);   // over every hero: a back-row target stays visible
                break;
            }

            case Style.Disarmed:
            {
                // a sword crossed out by a red slash, bobbing in front of the head (can't make normal attacks)
                float bob = Mathf.Sin(t * 3f) * h * 0.015f;
                var at = head + new Vector3(Front(head) * h * 0.3f, -h * 0.1f + bob, 0f);
                int top = SkillVfxPlayer.Order;   // over every hero: a back-row hero's mark stays visible
                Show(parts[used++], SwordSprite(), at, h * 0.36f * pop, Mathf.Sin(t * 2.3f) * 5f, Color.white, layer, top);
                var slash = parts[used++];
                Show(slash, LineSprite(), at, h * 0.42f * pop, -45f, new Color(1f, 0.2f, 0.18f), layer, top + 1);
                slash.transform.localScale = new Vector3(slash.transform.localScale.x, slash.transform.localScale.y * 0.75f, 1f);
                break;
            }

            case Style.Speechless:
                // three grey dots rise from the head one after another and fade: "..."
                for (int i = 0; i < 3; i++)
                {
                    float k = Mathf.Repeat(t * 0.9f - i * 0.18f, 1f);
                    var p = parts[used++];
                    Show(p, DotSprite(), head + new Vector3(Front(head) * h * (0.22f + i * 0.09f), h * (-0.16f + 0.1f * k), 0f),
                         h * 0.075f * pop, 0f, new Color(0.85f, 0.85f, 0.92f), layer, order);
                    var c = p.color; c.a = Mathf.Sin(k * Mathf.PI); p.color = c;
                }
                break;
        }
        for (int i = used; i < Max; i++) parts[i].enabled = false;
    }

    // +1 / -1: the side the hero faces (toward the middle of the field)
    static float Front(Vector3 head)
    {
        var cam = Camera.main;
        return cam != null && head.x > cam.transform.position.x ? -1f : 1f;
    }

    static void Show(SpriteRenderer r, Sprite sprite, Vector3 pos, float size, float angle, Color color, int layer, int order)
    {
        r.enabled = true;
        r.sprite = sprite;
        r.flipX = false;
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

    static Sprite ReticleSprite() => reticleSprite != null ? reticleSprite : reticleSprite = Draw("TargetReticle", 128, (x, y) =>
    {
        // a ring, four ticks pointing in from outside (a gap in the middle) and a centre dot
        float r = Mathf.Sqrt(x * x + y * y);
        float d = Mathf.Abs(r - 0.6f);
        d = Mathf.Min(d, Seg(x, y, 0f, 0.38f, 0f, 0.88f));
        d = Mathf.Min(d, Seg(x, y, 0f, -0.38f, 0f, -0.88f));
        d = Mathf.Min(d, Seg(x, y, 0.38f, 0f, 0.88f, 0f));
        d = Mathf.Min(d, Seg(x, y, -0.38f, 0f, -0.88f, 0f));
        return Mathf.Min(d, Mathf.Max(0f, r - 0.05f));
    }, 0.06f);

    // a sword pointing up and right: blade, cross guard, grip and pommel
    static Sprite SwordSprite() => swordSprite != null ? swordSprite : swordSprite = Draw("DisarmSword", 128, (x, y) =>
    {
        float d = Seg(x, y, -0.3f, -0.3f, 0.62f, 0.62f) - 0.05f;                // blade (a bit thicker than the stroke)
        d = Mathf.Min(d, Seg(x, y, -0.48f, -0.12f, -0.12f, -0.48f));            // cross guard
        d = Mathf.Min(d, Seg(x, y, -0.3f, -0.3f, -0.6f, -0.6f));                // grip
        d = Mathf.Min(d, Mathf.Sqrt((x + 0.66f) * (x + 0.66f) + (y + 0.66f) * (y + 0.66f)) - 0.05f);   // pommel
        return Mathf.Max(0f, d);
    }, 0.07f);

    static Sprite LineSprite() => lineSprite != null ? lineSprite : lineSprite = Draw("StunLine", 64, (x, y) =>
        Seg(x, y, -0.75f, 0f, 0.75f, 0f), 0.16f);

    static Sprite SparkSprite() => sparkSprite != null ? sparkSprite : sparkSprite = Draw("StunSpark", 96, (x, y) =>
    {
        // a four-point sparkle: two crossed strokes, tapered toward the tips
        float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
        float v = Mathf.Max(0f, ax - 0.16f * (1f - ay));   // vertical ray, wide in the middle
        float hz = Mathf.Max(0f, ay - 0.16f * (1f - ax));  // horizontal ray
        float d1 = ay <= 0.8f ? v : Mathf.Sqrt(v * v + (ay - 0.8f) * (ay - 0.8f));
        float d2 = ax <= 0.8f ? hz : Mathf.Sqrt(hz * hz + (ax - 0.8f) * (ax - 0.8f));
        return Mathf.Min(d1, d2);
    }, 0.06f);


    // a filled speech bubble: an oval with a little tail at the bottom left (distance 0 inside = filled)
    static Sprite BubbleSprite() => bubbleSprite != null ? bubbleSprite : bubbleSprite = Draw("SilenceBubble", 128, (x, y) =>
    {
        float ex = x / 0.78f, ey = (y - 0.15f) / 0.52f;
        float e = Mathf.Sqrt(ex * ex + ey * ey);
        float dOval = Mathf.Max(0f, (e - 1f) * 0.52f);
        // tail: a triangle from under the oval down to a point
        float dTail = Mathf.Max(0f, TriDist(x, y, -0.42f, -0.2f, -0.05f, -0.3f, -0.55f, -0.78f));
        return Mathf.Min(dOval, dTail);
    }, 0.06f);

    // a padlock: a filled body with a dark keyhole, and an arched shackle on top
    static Sprite LockSprite() => lockSprite != null ? lockSprite : lockSprite = Draw("SilenceLock", 128, (x, y) =>
    {
        // keyhole: dark (drawn as outline)
        float kh = Mathf.Min(Mathf.Sqrt(x * x + (y + 0.25f) * (y + 0.25f)) - 0.1f, Mathf.Max(Mathf.Abs(x) - 0.04f, Mathf.Abs(y + 0.4f) - 0.15f));
        if (kh < 0f) return 0.075f;
        float bodyX = Mathf.Abs(x) - 0.58f, bodyY = Mathf.Abs(y + 0.32f) - 0.42f;
        float dBody = Mathf.Max(0f, Mathf.Max(bodyX, bodyY));
        float dShackle;
        if (y >= 0.1f) dShackle = Mathf.Abs(Mathf.Sqrt(x * x + (y - 0.1f) * (y - 0.1f)) - 0.36f);
        else dShackle = Mathf.Min(Seg(x, y, -0.36f, 0.1f, -0.36f, -0.05f), Seg(x, y, 0.36f, 0.1f, 0.36f, -0.05f));
        return Mathf.Min(dBody, Mathf.Max(0f, dShackle - 0.07f));
    }, 0.06f);

    static Sprite DotSprite() => dotSprite != null ? dotSprite : dotSprite = Draw("SilenceDot", 48, (x, y) =>
        Mathf.Max(0f, Mathf.Sqrt(x * x + y * y) - 0.55f), 0.12f);

    // distance to a filled triangle (0 inside)
    static float TriDist(float x, float y, float ax, float ay, float bx, float by, float cx, float cy)
    {
        float s1 = (bx - ax) * (y - ay) - (by - ay) * (x - ax);
        float s2 = (cx - bx) * (y - by) - (cy - by) * (x - bx);
        float s3 = (ax - cx) * (y - cy) - (ay - cy) * (x - cx);
        bool inside = (s1 >= 0 && s2 >= 0 && s3 >= 0) || (s1 <= 0 && s2 <= 0 && s3 <= 0);
        if (inside) return 0f;
        return Mathf.Min(Seg(x, y, ax, ay, bx, by), Mathf.Min(Seg(x, y, bx, by, cx, cy), Seg(x, y, cx, cy, ax, ay)));
    }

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
