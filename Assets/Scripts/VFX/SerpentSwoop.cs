using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Feathered Serpent look (Quetzalcoatl's Feathered Gale): a jade serpent uncoils from the caster's staff, glides along a
/// curve that passes through every target, and fades out past the last one. The body is a tapered, scaled ribbon that
/// trails the head along the path; a ruff of quetzal feathers sits behind the head.
/// Art hooks: <see cref="HeadSprite"/> / <see cref="ScaleTexture"/> can be replaced by real art (Resources/Serpent/*).
/// </summary>
public class SerpentSwoop : MonoBehaviour
{
    /// <summary>Seconds the head takes along the whole path.</summary>
    public const float Travel = 0.7f;
    /// <summary>When the hits land: the head is most of the way through the enemy line.</summary>
    public const float HitAt = Travel * 0.75f;
    const float BodySeconds = 0.32f;   // how much of the path behind the head the body covers
    const int BodyPoints = 28;

    static Sprite headSprite, featherSprite;
    static Texture2D scaleTexture;
    static Material bodyMat;

    public static void Play(HeroCombatant caster, IReadOnlyList<HeroCombatant> targets, Color color)
    {
        if (BattleVisuals.Quiet || caster == null || targets == null || targets.Count == 0) return;
        var go = new GameObject("SkillVFX_Serpent");
        var s = go.AddComponent<SerpentSwoop>();
        s.StartCoroutine(BattleVisuals.Track(s.Run(caster, targets, color)));
    }

    IEnumerator Run(HeroCombatant caster, IReadOnlyList<HeroCombatant> targets, Color color)
    {
        SkillVfxPlayer.Body(caster, out var cFeet, out var cCenter, out float h);
        float dir = 1f;
        float sumX = 0f; foreach (var t in targets) { SkillVfxPlayer.Body(t, out _, out var tc, out _); sumX += tc.x - cCenter.x; }
        if (sumX < 0f) dir = -1f;

        // the path: out of the staff, up over the gap, then weaving through the targets (nearest first), out past the last
        var pts = new List<Vector3> { cCenter + new Vector3(dir * h * 0.25f, h * 0.05f, 0f) };
        pts.Add(cCenter + new Vector3(dir * h * 0.9f, h * 0.75f, 0f));
        var sorted = new List<HeroCombatant>(targets);
        sorted.Sort((a, b) => (dir * a.transform.position.x).CompareTo(dir * b.transform.position.x));
        foreach (var t in sorted) { SkillVfxPlayer.Body(t, out _, out var tc, out _); pts.Add(tc); }
        var last = pts[pts.Count - 1];
        pts.Add(last + new Vector3(dir * h * 0.9f, h * 0.5f, 0f));

        int order = SkillVfxPlayer.Order + 2;
        var body = gameObject.AddComponent<LineRenderer>();
        body.useWorldSpace = true;
        body.positionCount = BodyPoints;
        body.textureMode = LineTextureMode.Tile;
        body.numCapVertices = 6;
        body.numCornerVertices = 4;
        body.sharedMaterial = BodyMaterial();
        body.sortingOrder = order;
        var widths = new AnimationCurve(new Keyframe(0f, 0.04f), new Keyframe(0.55f, 0.55f), new Keyframe(0.92f, 1f), new Keyframe(1f, 0.85f));
        body.widthCurve = widths;
        body.widthMultiplier = h * 0.32f;
        bool art = HasArt;
        if (art)
        {
            // the scales tile along the body at the strip's own proportions (one tile = strip length at full width)
            var tex = ScaleTexture();
            body.sharedMaterial.mainTextureScale = new Vector2(1f / (body.widthMultiplier * tex.width / Mathf.Max(1f, tex.height)), 1f);
        }
        var bodyTint = art ? Color.white : color;   // real art keeps its own colours
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(art ? Color.white : Color.Lerp(color, Color.white, 0.15f), 0f), new GradientColorKey(bodyTint, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.25f), new GradientAlphaKey(1f, 1f) });
        body.colorGradient = g;

        var head = MakeSprite("Head", HeadSprite(), Color.white, order + 2);
        // real art: 1 unit = its neck stub, so scaling to the body's end width joins them seamlessly
        head.transform.localScale = Vector3.one * (art ? body.widthMultiplier * widths.Evaluate(1f) : h * 0.6f);
        var ruff = new List<SpriteRenderer>();
        Color[] ruffColors = { new Color(0.25f, 0.82f, 0.63f), new Color(1f, 0.83f, 0.29f), new Color(0.89f, 0.33f, 0.25f), new Color(0.25f, 0.82f, 0.63f), new Color(1f, 0.83f, 0.29f) };
        if (!art) for (int i = 0; i < ruffColors.Length; i++) ruff.Add(MakeSprite("Feather", FeatherSprite(), ruffColors[i], order + 1));   // the real head has its own crest

        float total = Travel + BodySeconds + 0.15f;
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            float fade = t > Travel ? 1f - Mathf.Clamp01((t - Travel) / (BodySeconds + 0.15f)) : 1f;
            float headU = Mathf.Clamp01(t / Travel);
            // body: from (head - BodySeconds) to the head, along the path
            for (int i = 0; i < BodyPoints; i++)
            {
                float k = i / (BodyPoints - 1f);
                float u = Mathf.Clamp01((t - BodySeconds * (1f - k)) / Travel);
                body.SetPosition(i, Spline(pts, u));
            }
            var hp = Spline(pts, headU);
            var ahead = Spline(pts, Mathf.Clamp01(headU + 0.02f));
            var fwd = (ahead - hp); if (fwd.sqrMagnitude < 1e-6f) fwd = new Vector3(dir, 0f, 0f);
            float ang = Mathf.Atan2(fwd.y, fwd.x) * Mathf.Rad2Deg;
            head.transform.SetPositionAndRotation(hp, Quaternion.Euler(0f, 0f, ang));
            head.flipY = fwd.x < 0f;   // keep the head upright when it travels left
            SkillVfxPlayer.SetColor(head, Color.white, fade);
            // feather ruff fanned behind the head
            for (int i = 0; i < ruff.Count; i++)
            {
                float spread = (i - (ruff.Count - 1) * 0.5f) * 28f;
                var rot = Quaternion.Euler(0f, 0f, ang + 180f + spread);
                ruff[i].transform.SetPositionAndRotation(hp - fwd.normalized * h * 0.12f + rot * Vector3.right * h * 0.18f, rot * Quaternion.Euler(0f, 0f, -90f));
                ruff[i].transform.localScale = Vector3.one * h * 0.34f;
                SkillVfxPlayer.SetColor(ruff[i], ruffColors[i], fade);
            }
            var gk = g.alphaKeys; for (int i = 0; i < gk.Length; i++) gk[i].alpha = (i == 0 ? 0f : i == 1 ? 0.95f : 1f) * fade;
            g.SetKeys(g.colorKeys, gk); body.colorGradient = g;
            yield return null;
        }
        Destroy(gameObject);
    }

    SpriteRenderer MakeSprite(string n, Sprite s, Color c, int order)
    {
        var r = new GameObject(n).AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform, false);
        r.sprite = s; r.color = c; r.sortingOrder = order;
        r.sharedMaterial = BodyMaterial();
        return r;
    }

    /// <summary>Catmull-Rom through the points, u 0..1 over the whole path.</summary>
    static Vector3 Spline(List<Vector3> p, float u)
    {
        int segs = p.Count - 1;
        float f = Mathf.Clamp01(u) * segs;
        int i = Mathf.Min(segs - 1, Mathf.FloorToInt(f));
        float t = f - i;
        Vector3 p0 = p[Mathf.Max(0, i - 1)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(p.Count - 1, i + 2)];
        return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
    }

    /// <summary>The generated head and scale art is in Resources/Serpent (else drawn placeholders are used).</summary>
    static bool HasArt => Resources.Load<Sprite>("Serpent/Head") != null && Resources.Load<Texture2D>("Serpent/Scales") != null;

    static Material BodyMaterial()
    {
        if (bodyMat != null) return bodyMat;
        bodyMat = new Material(Shader.Find("Sprites/Default")) { name = "SerpentBody" };
        bodyMat.mainTexture = ScaleTexture();
        return bodyMat;
    }

    /// <summary>Scales along the body (tiles along its length): real art at Resources/Serpent/Scales wins.</summary>
    public static Texture2D ScaleTexture()
    {
        if (scaleTexture != null) return scaleTexture;
        scaleTexture = Resources.Load<Texture2D>("Serpent/Scales");
        if (scaleTexture != null) return scaleTexture;
        const int W = 64, H = 64;
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float v = (y + 0.5f) / H;            // across the body: 0 one edge .. 1 the other
                float belly = Mathf.Clamp01((0.32f - Mathf.Abs(v - 0.3f)) / 0.12f) * (v < 0.42f ? 1f : 0f);
                // overlapping rounded scales, two staggered rows per tile
                float sx = (x + 0.5f) / W * 4f, sy = v * 6f;
                float row = Mathf.Floor(sy), off = (row % 2f) * 0.5f;
                float cx = Mathf.Repeat(sx + off, 1f) - 0.5f, cy = Mathf.Repeat(sy, 1f) - 0.7f;
                float d = Mathf.Sqrt(cx * cx + cy * cy);
                float edge = Mathf.Clamp01((d - 0.38f) / 0.08f);
                var back = Color.Lerp(new Color(0.55f, 0.95f, 0.72f), new Color(0.12f, 0.42f, 0.28f), edge);
                var c = Color.Lerp(back, new Color(0.97f, 0.92f, 0.66f), belly);
                float rim = Mathf.Clamp01(1f - Mathf.Min(v, 1f - v) / 0.08f);   // dark outline at the body's edges
                c = Color.Lerp(c, new Color(0.05f, 0.24f, 0.15f), rim * 0.8f);
                px[y * W + x] = c;
            }
        scaleTexture = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, name = "SerpentScales" };
        scaleTexture.SetPixels(px);
        scaleTexture.Apply();
        return scaleTexture;
    }

    /// <summary>The head, facing right: real art at Resources/Serpent/Head wins; else a drawn placeholder.</summary>
    public static Sprite HeadSprite()
    {
        if (headSprite != null) return headSprite;
        var art = Resources.Load<Sprite>("Serpent/Head");
        if (art != null) return headSprite = art;
        const int W = 128, H = 96;
        var px = new Color[W * H];
        var green = new Color(0.18f, 0.62f, 0.42f); var dark = new Color(0.05f, 0.24f, 0.15f); var cream = new Color(0.97f, 0.92f, 0.66f);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                // skull: an egg pointing right; open jaw: a wedge cut below the snout
                float ex = (u - 0.45f) / 0.5f, ey = (v - 0.58f) / 0.32f;
                float skull = ex * ex + ey * ey;
                float jawTop = 0.5f - 0.18f * u, inMouth = (u > 0.5f && v < jawTop && v > 0.18f + 0.1f * (1f - u)) ? 1f : 0f;
                float lower = ((u - 0.4f) / 0.45f) * ((u - 0.4f) / 0.45f) + ((v - 0.24f) / 0.1f) * ((v - 0.24f) / 0.1f);
                Color c = Color.clear;
                if (lower < 1f) c = Color.Lerp(cream, dark, Mathf.Clamp01((lower - 0.75f) / 0.25f));
                if (skull < 1f && inMouth < 0.5f) c = Color.Lerp(green, dark, Mathf.Clamp01((skull - 0.8f) / 0.2f));
                if (inMouth > 0.5f && skull < 1.15f) c = new Color(0.76f, 0.25f, 0.35f);
                // eye with a slit pupil
                float eyeD = Mathf.Sqrt((u - 0.55f) * (u - 0.55f) * 4f + (v - 0.7f) * (v - 0.7f) * 9f);
                if (eyeD < 0.18f) c = Mathf.Abs(u - 0.55f) < 0.012f ? Color.black : new Color(1f, 0.83f, 0.29f);
                px[y * W + x] = c;
            }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SerpentHeadPlaceholder" };
        tex.SetPixels(px); tex.Apply();
        return headSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.3f, 0.45f), W);
    }

    static Sprite FeatherSprite()
    {
        if (featherSprite != null) return featherSprite;
        const int W = 32, H = 96;
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W - 0.5f, v = (y + 0.5f) / H;
                float half = 0.45f * Mathf.Sin(v * Mathf.PI);   // leaf shape, widest in the middle
                float a = Mathf.Clamp01((half - Mathf.Abs(u)) / 0.06f);
                float quill = Mathf.Abs(u) < 0.03f ? 0.6f : 1f;
                px[y * W + x] = new Color(quill, quill, quill, a);
            }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SerpentFeather" };
        tex.SetPixels(px); tex.Apply();
        return featherSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), H);
    }
}
