using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The small per-level touches inside a look tier (Docs/TownResources.md, "Building looks"), so every one of the 25
/// levels looks a bit different: the 2nd level of a tier adds pennants, the 3rd marigold garlands, the 4th lamps, the
/// 5th a soft glow with sparkles (each keeps the ones before it). Placed by the sprite's bounds on any building.
/// shortcut: drawn shapes, placed by proportion; swap in drawn pieces and per-building anchor points when the art exists.
/// </summary>
public class TownLevelTouches : MonoBehaviour
{
    SpriteRenderer body;
    int shown = -1;
    Sprite shownSprite;
    readonly List<GameObject> parts = new List<GameObject>();
    readonly List<Action<float>> animate = new List<Action<float>>();
    static Sprite flag, disc;
    static Material plain;

    /// <summary>0 = the tier's first level (nothing extra) ... 4 = its fifth; -1 hides everything (a ruin).</summary>
    public void Show(int step)
    {
        if (body == null) body = GetComponent<SpriteRenderer>();
        if (step == shown && body.sprite == shownSprite) return;
        shown = step;
        shownSprite = body.sprite;
        foreach (var p in parts) if (p != null) Destroy(p);
        parts.Clear();
        animate.Clear();
        if (step <= 0 || body.sprite == null) return;
        Assets();
        // the painted outline (the tap collider follows it), in local space; the sprite's box includes empty padding
        var b = body.sprite.bounds;
        if (TryGetComponent<Collider2D>(out var col))
        {
            Physics2D.SyncTransforms();
            var w = col.bounds;
            Vector3 lo = transform.InverseTransformPoint(w.min), hi = transform.InverseTransformPoint(w.max);
            b = new Bounds((lo + hi) / 2f, new Vector3(Mathf.Abs(hi.x - lo.x), Mathf.Abs(hi.y - lo.y), 1f));
        }
        Vector3 At(float x, float y) => new Vector3(Mathf.Lerp(b.min.x, b.max.x, x), Mathf.Lerp(b.min.y, b.max.y, y), 0f);
        float unit = b.size.x;

        if (step >= 1)   // pennants on the two upper corners
            foreach (var (x, y, c) in new[] { (0.3f, 0.7f, new Color(1f, 0.55f, 0.1f)), (0.7f, 0.7f, new Color(0.85f, 0.15f, 0.15f)) })
            {
                var r = Make("Pennant", flag, c, 3);
                r.transform.localPosition = At(x, y);
                r.transform.localScale = Vector3.one * unit * 0.09f;
                float phase = UnityEngine.Random.value * 6f;
                animate.Add(t => r.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2.4f + phase) * 8f));
            }
        if (step >= 2)   // a marigold garland sagging across the front
            for (int i = 0; i < 9; i++)
            {
                float k = i / 8f;
                var r = Make("Marigold", disc, i % 2 == 0 ? new Color(1f, 0.6f, 0.05f) : new Color(1f, 0.82f, 0.15f), 3);
                r.transform.localPosition = At(Mathf.Lerp(0.28f, 0.72f, k), 0.42f - Mathf.Sin(k * Mathf.PI) * 0.05f);
                r.transform.localScale = Vector3.one * unit * 0.028f;
            }
        if (step >= 3)   // diyas at the foot, flickering
            foreach (var x in new[] { 0.32f, 0.5f, 0.68f })
            {
                var r = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, new Color(1f, 0.75f, 0.3f), body.sortingOrder + 4);
                r.transform.localPosition = At(x, 0.2f);
                parts.Add(r.gameObject);
                float phase = UnityEngine.Random.value * 10f;
                animate.Add(t =>
                {
                    float n = Mathf.PerlinNoise(t * 5f, phase);
                    r.transform.localScale = Vector3.one * unit * (0.05f + 0.025f * n);
                    SkillVfxPlayer.SetColor(r, new Color(1f, 0.75f, 0.3f), 0.6f + 0.4f * n);
                });
            }
        if (step >= 4)   // a soft glow behind and a few sparkles
        {
            var glow = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, new Color(1f, 0.9f, 0.55f), body.sortingOrder - 1);
            glow.transform.localPosition = At(0.5f, 0.5f);
            parts.Add(glow.gameObject);
            animate.Add(t =>
            {
                float k = 0.5f + 0.5f * Mathf.Sin(t * 1.6f);
                glow.transform.localScale = Vector3.one * unit * (1.05f + 0.05f * k);
                SkillVfxPlayer.SetColor(glow, new Color(1f, 0.9f, 0.55f), 0.25f + 0.15f * k);
            });
            for (int i = 0; i < 4; i++)
            {
                var s = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.StarSprite, SkillVfxPlayer.StarMat, Color.white, body.sortingOrder + 5);
                s.transform.localPosition = At(0.25f + 0.17f * i, 0.55f + 0.3f * ((i * 7) % 3) / 2f);
                parts.Add(s.gameObject);
                float phase = i * 1.7f;
                animate.Add(t =>
                {
                    float k = Mathf.Max(0f, Mathf.Sin(t * 1.3f + phase));
                    s.transform.localScale = Vector3.one * unit * 0.06f * k;
                    SkillVfxPlayer.SetColor(s, Color.white, k);
                });
            }
        }
    }

    void Update()
    {
        float t = Time.time;
        foreach (var a in animate) a(t);
    }

    SpriteRenderer Make(string name, Sprite s, Color c, int above)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = s;
        r.color = c;
        r.sortingOrder = body.sortingOrder + above;
        if (plain != null) r.sharedMaterial = plain;
        parts.Add(go);
        return r;
    }

    static void Assets()
    {
        SkillVfxPlayer.BuildAssets();
        if (flag != null) return;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader != null) plain = new Material(shader);
        // a pole on the left with a triangle flying right from its top
        flag = Shape(32, new Vector2(0.12f, 0f), (x, y) => (x >= 0.1f && x <= 0.15f) || (x > 0.15f && Mathf.Abs(y - 0.76f) < 0.2f * (1f - (x - 0.15f) / 0.85f)));
        disc = Shape(32, new Vector2(0.5f, 0.5f), (x, y) => (x - 0.5f) * (x - 0.5f) + (y - 0.5f) * (y - 0.5f) < 0.2f);
    }

    /// <summary>A white shape on a size x size texture (x, y from 0 to 1).</summary>
    static Sprite Shape(int size, Vector2 pivot, Func<float, float, bool> inside)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                tex.SetPixel(x, y, inside((x + 0.5f) / size, (y + 0.5f) / size) ? Color.white : Color.clear);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), pivot, size);
    }
}
