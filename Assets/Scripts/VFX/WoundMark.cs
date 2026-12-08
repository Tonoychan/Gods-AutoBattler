using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A bleeding cut on a hero's body (built in code), shown for as long as a bleed lasts.
/// When it appears, a bright slash flashes across the chest and leaves a dark red gash.
/// Each time the bleed deals damage, <see cref="Bleed"/> makes blood well up and run down from the cut.
/// Owned and driven by HeroStatusVfx (one per hero).
/// </summary>
public class WoundMark
{
    static Sprite gashSprite, dropSprite, flashSprite;
    static Material mat;
    static readonly Color Blood = new Color(0.75f, 0.03f, 0.05f);

    readonly Transform root;
    readonly SpriteRenderer gash, flash;
    readonly List<(SpriteRenderer r, Vector3 offset, Vector3 vel, float age, float delay, float size)> drops =
        new List<(SpriteRenderer, Vector3, Vector3, float, float, float)>();
    readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
    float shownFor, fade;
    bool showing;

    public WoundMark(Transform parent)
    {
        Build();
        root = new GameObject("Wound").transform;
        root.SetParent(parent, false);
        gash = Part("WoundGash", gashSprite);
        flash = Part("WoundFlash", flashSprite);
        gash.enabled = flash.enabled = false;
    }

    SpriteRenderer Part(string name, Sprite s)
    {
        var g = new GameObject(name);
        g.transform.SetParent(root, false);
        var r = g.AddComponent<SpriteRenderer>();
        r.sprite = s; r.sharedMaterial = mat;
        return r;
    }

    /// <summary>The bleed dealt damage: blood wells up from the cut and runs down.</summary>
    public void Bleed()
    {
        if (!showing) return;
        for (int i = 0; i < 6; i++)
        {
            var r = pool.Count > 0 ? pool.Pop() : Part("WoundDrop", dropSprite);
            bool spurt = i < 2;   // a couple of drops pop out, the rest run down
            var vel = spurt ? new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.5f, 0.9f), 0f) : Vector3.zero;
            drops.Add((r, new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(-0.02f, 0.02f), 0f), vel, 0f, i * 0.08f, Random.Range(0.04f, 0.06f)));
        }
    }

    /// <param name="center">The middle of the hero's body.</param>
    /// <param name="h">Hero height.</param>
    /// <param name="front">+1 / -1: the side the hero faces (the cut slants toward it).</param>
    public void Update(bool show, Vector3 center, float h, int layer, int order, float front)
    {
        if (show && !showing) { showing = true; shownFor = 0f; fade = 1f; }
        if (!show && showing) showing = false;
        if (showing) shownFor += Time.deltaTime;
        else fade = Mathf.Max(0f, fade - Time.deltaTime / 0.35f);

        var at = center + new Vector3(-front * h * 0.03f, h * 0.1f, 0f);
        float angle = front > 0f ? 28f : -28f;

        // the cut opens along its length just after a bright slash flashes over it
        bool visible = fade > 0f;
        gash.enabled = visible;
        if (visible)
        {
            float open = Mathf.Clamp01((shownFor - 0.05f) / 0.12f);
            Place(gash, at, angle, new Vector3(h * 0.3f * open, h * 0.14f, 1f), new Color(1f, 1f, 1f, fade), layer, order);
        }
        float fk = showing ? shownFor / 0.25f : 1f;
        flash.enabled = fk < 1f;
        if (flash.enabled)
            Place(flash, at, angle, new Vector3(h * 0.42f * Mathf.Clamp01(fk * 3f), h * 0.05f * (1f - fk), 1f),
                  new Color(1f, 1f, 1f, 1f - fk * fk), layer, order + 1);

        // drops: well up at the cut, then run down the body and fall off
        for (int i = drops.Count - 1; i >= 0; i--)
        {
            var d = drops[i];
            d.age += Time.deltaTime;
            float life = d.age - d.delay;
            var r = d.r;
            if (life < 0f) { r.enabled = false; drops[i] = d; continue; }
            if (life > 1.1f || !visible) { r.enabled = false; pool.Push(r); drops.RemoveAt(i); continue; }
            float swell = Mathf.Clamp01(life / 0.15f);
            Vector3 pos;
            float stretch;
            if (d.vel != Vector3.zero)
            {
                // a spurting drop: a little hop out of the cut, then it falls
                var v = d.vel * h * 1.6f;
                pos = at + d.offset * h + v * life + Vector3.down * 0.5f * h * 6f * life * life;
                stretch = 1f + Mathf.Clamp01(life * 2f) * 0.5f;
            }
            else
            {
                // a running drop: swells, slides slowly down the body, then speeds up
                float run = Mathf.Max(0f, life - 0.15f);
                pos = at + d.offset * h + Vector3.down * h * (0.12f * run + 0.9f * run * run);
                stretch = 1f + run * 1.5f;
            }
            float sz = h * d.size * swell;
            float alpha = Mathf.Clamp01((1.1f - life) / 0.3f) * fade;
            Place(r, pos, 0f, new Vector3(sz, sz * stretch, 1f), new Color(Blood.r, Blood.g, Blood.b, alpha), layer, order);
            drops[i] = d;
        }
    }

    static void Place(SpriteRenderer r, Vector3 pos, float angle, Vector3 scale, Color color, int layer, int order)
    {
        r.enabled = true;
        r.transform.position = new Vector3(pos.x, pos.y, 0f);
        r.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        r.transform.localScale = scale;
        r.color = color;
        r.sortingLayerID = layer;
        r.sortingOrder = order;
    }

    public void Destroy()
    {
        if (root != null) Object.Destroy(root.gameObject);
    }

    // ---------------------------------------------------------------- sprites

    static void Build()
    {
        if (mat != null) return;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        mat = new Material(shader) { name = "WoundMark" };

        // the gash: a ragged lens, almost black at the rim, wet red inside with a bright line down the middle
        gashSprite = Make("WoundGash", 128, 64, (u, v) =>
        {
            float half = 0.85f * Mathf.Pow(Mathf.Max(0f, 1f - u * u), 0.8f) + 0.08f * Mathf.Sin(u * 19f) * (1f - u * u);
            if (half <= 0f || Mathf.Abs(v) > half) return Color.clear;
            float k = Mathf.Abs(v) / half;                       // 0 middle .. 1 rim
            if (k > 0.72f) return new Color(0.22f, 0f, 0.02f, 1f);
            if (k < 0.18f && Mathf.Abs(u) < 0.75f) return new Color(1f, 0.35f, 0.32f, 1f);
            return Color.Lerp(new Color(0.85f, 0.05f, 0.07f), new Color(0.45f, 0f, 0.03f), k);
        });
        // a drop: round at the bottom, pointed at the top (white, tinted when drawn)
        dropSprite = Make("WoundDrop", 48, 48, (u, v) =>
        {
            const float r = 0.55f, cy = -0.3f;
            bool ball = u * u + (v - cy) * (v - cy) < r * r;
            bool tip = v >= cy && v < 0.9f && Mathf.Abs(u) < r * (0.9f - v) / (0.9f - cy);
            return ball || tip ? Color.white : Color.clear;
        });
        // the slash flash: a thin bright streak, fading toward the ends
        flashSprite = Make("WoundFlash", 128, 32, (u, v) =>
        {
            float half = Mathf.Max(0f, 1f - u * u);
            float a = Mathf.Clamp01(1f - Mathf.Abs(v) / Mathf.Max(0.01f, half));
            return new Color(1f, 0.95f, 0.9f, a * a);
        });
    }

    static Sprite Make(string name, int w, int h, System.Func<float, float, Color> f)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // 2x2 supersampling for soft edges
                var c = Color.clear;
                for (int sy = 0; sy < 2; sy++)
                    for (int sx = 0; sx < 2; sx++)
                        c += f((x + 0.25f + sx * 0.5f) / w * 2f - 1f, (y + 0.25f + sy * 0.5f) / h * 2f - 1f);
                c *= 0.25f;
                if (c.a > 0f) { c.r /= c.a; c.g /= c.a; c.b /= c.a; }   // keep the colour, soften only the edge
                px[y * w + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);   // 1 unit long
        s.name = name;
        return s;
    }
}
