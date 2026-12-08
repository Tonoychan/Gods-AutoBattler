using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The ground shatters under the targets (built in code). First a short rumble: the screen trembles, hairline
/// cracks creep out and pebbles hop at the targets' feet. On the hit, a fissure tears open along the row under
/// all of them, cracks burst out from under each target's feet with a hot glow inside, rocks fly up and dust
/// billows. The cracks stay a moment, then fade.
/// </summary>
public class EarthShatter : MonoBehaviour
{
    public const float Rumble = 0.45f;       // seconds of rumble before the ground breaks (the skill's lead time)
    const float Open = 0.12f, Hold = 0.7f, Fade = 0.5f;

    static Sprite lineSprite, rockSprite, puffSprite;
    static Material mat;
    static readonly Color CrackDark = new Color(0.16f, 0.08f, 0.05f);
    static readonly Color CrackGlow = new Color(1f, 0.6f, 0.2f);
    static readonly Color DustColor = new Color(0.74f, 0.62f, 0.47f);
    static readonly Color[] RockColors = { new Color(0.55f, 0.42f, 0.32f), new Color(0.45f, 0.36f, 0.3f), new Color(0.62f, 0.5f, 0.38f) };

    class Crack
    {
        public Vector3[] pts;
        public float width, start;            // start: 0..1, how far into the opening it begins (branches start late)
        public SpriteRenderer[] dark, glow;
    }

    class Bit
    {
        public SpriteRenderer r;
        public Vector3 pos, vel;
        public float ground, size, spin, age, life, delay;
        public bool dust;
    }

    readonly List<Crack> cracks = new List<Crack>();
    readonly List<Bit> bits = new List<Bit>();
    readonly List<(SpriteRenderer r, Vector3 at, float w)> craters = new List<(SpriteRenderer, Vector3, float)>();
    readonly List<(Vector3 feet, float h, HeroCombatant hero)> spots = new List<(Vector3, float, HeroCombatant)>();
    SkillVfx vfx;
    float age, hitAt, h;
    int groundOrder, frontOrder, layer;
    bool broke;

    public static void Play(HeroCombatant caster, IReadOnlyList<HeroCombatant> targets, SkillVfx vfx, float hitAt)
    {
        if (targets == null || targets.Count == 0) return;
        Build();
        var go = new GameObject("SkillVFX_EarthShatter");
        var e = go.AddComponent<EarthShatter>();
        e.vfx = vfx;
        e.hitAt = Mathf.Max(0.05f, hitAt);
        int minOrder = int.MaxValue, maxOrder = int.MinValue;
        foreach (var t in targets)
        {
            if (t == null) continue;
            SkillVfxPlayer.Body(t, out var feet, out _, out float th);
            e.spots.Add((feet, th, t));
            var body = t.Visual != null ? t.Visual.GetComponent<SpriteRenderer>() : null;
            if (body != null) { minOrder = Mathf.Min(minOrder, body.sortingOrder); maxOrder = Mathf.Max(maxOrder, body.sortingOrder); e.layer = body.sortingLayerID; }
        }
        if (e.spots.Count == 0) { Destroy(go); return; }
        e.groundOrder = minOrder == int.MaxValue ? 0 : minOrder - 1;   // on the ground: under the heroes' bodies
        e.frontOrder = maxOrder == int.MinValue ? 1 : maxOrder + 1;    // rocks and dust: over them
        float sum = 0f; foreach (var s in e.spots) sum += s.h;
        e.h = sum / e.spots.Count * Mathf.Max(0.5f, vfx != null ? vfx.size : 1f);
        e.Setup();
        SkillVfxPlayer.ShakeCamera(e.hitAt, e.h * 0.008f);   // the rumble
    }

    void Setup()
    {
        // the fissure: one long jagged tear along the row, through every target's feet
        var feet = new List<Vector3>();
        foreach (var s in spots) feet.Add(s.feet);
        feet.Sort((a, b) => a.y.CompareTo(b.y));
        var path = new List<Vector3>();
        Vector3 dir = feet.Count > 1 ? (feet[feet.Count - 1] - feet[0]).normalized : new Vector3(0.35f, 1f, 0f).normalized;
        path.Add(feet[0] - dir * h * 0.55f);
        path.AddRange(feet);
        path.Add(feet[feet.Count - 1] + dir * h * 0.75f);
        var fissure = new List<Vector3> { path[0] };
        for (int i = 1; i < path.Count; i++)
        {
            Vector3 a = path[i - 1], b = path[i];
            var perp = new Vector3(-(b - a).y, (b - a).x, 0f).normalized;
            int n = Mathf.Max(2, Mathf.RoundToInt((b - a).magnitude / (h * 0.12f)));
            for (int k = 1; k <= n; k++)
            {
                float t = k / (float)n;
                fissure.Add(Vector3.Lerp(a, b, t) + (k < n ? perp * Random.Range(-1f, 1f) * h * 0.05f : Vector3.zero));
            }
        }
        AddCrack(fissure.ToArray(), h * 0.09f, 0f);

        // cracks bursting out from under each target's feet, flattened onto the ground
        foreach (var s in spots)
        {
            int branches = 6;
            for (int b = 0; b < branches; b++)
            {
                float a = (b * 360f / branches + Random.Range(-22f, 22f)) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.38f, 0f);
                float len = s.h * Random.Range(0.6f, 0.95f);
                var pts = Jagged(s.feet, s.feet + d * len, 5, s.h * 0.045f);
                AddCrack(pts, s.h * 0.06f, 0.15f);
                // a small fork off the middle of some branches
                if (Random.value < 0.6f)
                {
                    var from = pts[2];
                    float fa = a + Random.Range(0.5f, 0.9f) * (Random.value < 0.5f ? -1f : 1f);
                    var fd = new Vector3(Mathf.Cos(fa), Mathf.Sin(fa) * 0.38f, 0f);
                    AddCrack(Jagged(from, from + fd * len * 0.45f, 3, s.h * 0.03f), s.h * 0.04f, 0.45f);
                }
            }
            // a dark sunken patch under the feet
            var crater = Part(puffSprite, groundOrder - 2);
            craters.Add((crater, s.feet, s.h));
        }
    }

    static Vector3[] Jagged(Vector3 a, Vector3 b, int segs, float jag)
    {
        var p = new Vector3[segs + 1];
        var perp = new Vector3(-(b - a).y, (b - a).x, 0f).normalized;
        for (int i = 0; i <= segs; i++)
            p[i] = Vector3.Lerp(a, b, i / (float)segs) + (i == 0 || i == segs ? Vector3.zero : perp * Random.Range(-1f, 1f) * jag);
        return p;
    }

    void AddCrack(Vector3[] pts, float width, float start)
    {
        var c = new Crack { pts = pts, width = width, start = start, dark = new SpriteRenderer[pts.Length - 1], glow = new SpriteRenderer[pts.Length - 1] };
        for (int i = 0; i < pts.Length - 1; i++)
        {
            c.dark[i] = Part(lineSprite, groundOrder);
            c.glow[i] = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, CrackGlow, groundOrder - 1);   // a hot rim under the dark split
            c.glow[i].sortingLayerID = layer;
        }
        cracks.Add(c);
    }

    SpriteRenderer Part(Sprite s, int order)
    {
        var g = new GameObject(s.name);
        g.transform.SetParent(transform, false);
        var r = g.AddComponent<SpriteRenderer>();
        r.sprite = s; r.sharedMaterial = mat;
        r.sortingLayerID = layer; r.sortingOrder = order;
        r.enabled = false;
        return r;
    }

    void Break()
    {
        broke = true;
        SkillVfxPlayer.ShakeCamera(0.35f, h * 0.05f);
        BattleSfx.Play(BattleFxLibrary.Instance != null ? BattleFxLibrary.Instance.shieldBreakSound : null, 0.9f);
        foreach (var s in spots)
        {
            for (int i = 0; i < 9; i++)
                bits.Add(new Bit
                {
                    r = Part(rockSprite, frontOrder),
                    pos = s.feet + new Vector3(Random.Range(-0.25f, 0.25f) * s.h, Random.Range(-0.03f, 0.03f) * s.h, 0f),
                    vel = new Vector3(Random.Range(-1.1f, 1.1f), Random.Range(1.4f, 2.6f), 0f) * s.h,
                    ground = s.feet.y + Random.Range(-0.06f, 0.04f) * s.h,
                    size = s.h * Random.Range(0.04f, 0.085f), spin = Random.Range(-540f, 540f), life = 1.4f,
                });
            for (int i = 0; i < 7; i++)
                bits.Add(new Bit
                {
                    r = Part(puffSprite, frontOrder), dust = true,
                    pos = s.feet + new Vector3(Random.Range(-0.3f, 0.3f) * s.h, Random.Range(0f, 0.08f) * s.h, 0f),
                    vel = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.1f, 0.35f), 0f) * s.h,
                    size = s.h * Random.Range(0.22f, 0.36f), life = Random.Range(0.8f, 1.1f), delay = Random.Range(0f, 0.08f),
                });
            if (s.hero != null) SkillVfxPlayer.ImpactOn(vfx, s.hero);
        }
    }

    void Update()
    {
        age += Time.deltaTime;
        float total = hitAt + Open + Hold + Fade;
        if (age >= total && bits.Count == 0) { Destroy(gameObject); return; }

        // rumble: pebbles hop at the feet
        if (!broke && Random.value < Time.deltaTime * 14f)
            foreach (var s in spots)
                bits.Add(new Bit
                {
                    r = Part(rockSprite, frontOrder),
                    pos = s.feet + new Vector3(Random.Range(-0.3f, 0.3f) * s.h, 0f, 0f),
                    vel = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.35f, 0.6f), 0f) * s.h,
                    ground = s.feet.y, size = s.h * Random.Range(0.02f, 0.035f), spin = Random.Range(-200f, 200f), life = 0.5f,
                });
        if (!broke && age >= hitAt) Break();

        // how far each crack has spread: hairlines creep out during the rumble, then the ground tears open
        float rumbleK = Mathf.Clamp01(age / hitAt);
        float open = broke ? Mathf.Clamp01((age - hitAt) / Open) : 0f;
        float fade = age < hitAt + Open + Hold ? 1f : 1f - Mathf.Clamp01((age - hitAt - Open - Hold) / Fade);
        float glowK = !broke ? 0.35f : Mathf.Lerp(1f, 0.55f, Mathf.Clamp01((age - hitAt) / 0.5f));
        foreach (var c in cracks)
        {
            float early = (c.start <= 0f ? 0.25f : c.start < 0.3f ? 0.15f : 0f) * rumbleK;
            float g = Mathf.Max(early, Mathf.Clamp01((open - c.start) / (1f - c.start)));
            int n = c.pts.Length - 1;
            float wobble = broke ? 1f : 0.5f;                                          // hairlines while rumbling
            for (int i = 0; i < n; i++)
            {
                float s0 = i / (float)n, s1 = (i + 1) / (float)n;
                bool on = g > s0 && fade > 0f;
                c.dark[i].enabled = c.glow[i].enabled = on;
                if (!on) continue;
                Vector3 p0 = c.pts[i], p1 = g >= s1 ? c.pts[i + 1] : Vector3.Lerp(p0, c.pts[i + 1], (g - s0) / (s1 - s0));
                float taper = Mathf.Lerp(1f, 0.35f, s0);
                Stretch(c.dark[i], p0, p1, c.width * taper * wobble, CrackDark, fade);
                Stretch(c.glow[i], p0, p1, c.width * taper * wobble * 3.2f, CrackGlow, glowK * fade);
            }
        }
        foreach (var (r, at, w) in craters)
        {
            float k = broke ? Mathf.Clamp01((age - hitAt) / Open) : 0f;
            r.enabled = k > 0f && fade > 0f;
            if (!r.enabled) continue;
            r.transform.position = at;
            r.transform.rotation = Quaternion.identity;
            r.transform.localScale = new Vector3(w * 0.75f * k, w * 0.2f * k, 1f);
            r.color = new Color(CrackDark.r, CrackDark.g, CrackDark.b, 0.55f * fade);
        }

        // rocks fly and fall back; dust billows and fades
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            var b = bits[i];
            b.age += Time.deltaTime;
            float t = b.age - b.delay;
            if (t < 0f) continue;
            if (t >= b.life) { Destroy(b.r.gameObject); bits.RemoveAt(i); continue; }
            b.r.enabled = true;
            if (b.dust)
            {
                b.pos += b.vel * Time.deltaTime;
                b.vel *= 1f - Time.deltaTime * 2f;
                float k = t / b.life;
                b.r.transform.position = b.pos;
                b.r.transform.localScale = Vector3.one * b.size * (0.55f + 0.8f * Mathf.Sqrt(k));
                b.r.color = new Color(DustColor.r, DustColor.g, DustColor.b, 0.75f * (1f - k) * Mathf.Clamp01(t / 0.06f));
                continue;
            }
            b.vel += Vector3.down * h * 7f * Time.deltaTime;
            b.pos += b.vel * Time.deltaTime;
            if (b.pos.y < b.ground && b.vel.y < 0f) { b.pos.y = b.ground; b.vel = new Vector3(b.vel.x * 0.4f, -b.vel.y * 0.25f, 0f); b.spin *= 0.4f; }
            b.r.transform.position = b.pos;
            b.r.transform.rotation = Quaternion.Euler(0f, 0f, b.spin * t);
            b.r.transform.localScale = Vector3.one * b.size;
            var rc = RockColors[i % RockColors.Length];
            b.r.color = new Color(rc.r, rc.g, rc.b, Mathf.Clamp01((b.life - t) / 0.3f));
        }
    }

    static void Stretch(SpriteRenderer r, Vector3 a, Vector3 b, float w, Color c, float alpha)
    {
        var d = b - a;
        float len = Mathf.Max(0.001f, d.magnitude);
        var size = r.sprite != null ? r.sprite.bounds.size : Vector3.one;
        r.transform.position = (a + b) * 0.5f;
        r.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        r.transform.localScale = new Vector3((len + w * 0.6f) / size.x, w / size.y, 1f);
        c.a = Mathf.Clamp01(alpha);
        r.color = c;
    }

    // ---------------------------------------------------------------- sprites

    static void Build()
    {
        SkillVfxPlayer.BuildAssets();
        if (mat != null) return;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        mat = new Material(shader) { name = "EarthShatter" };

        // a crack segment: a bar with soft ends (1 unit long)
        lineSprite = Make("ShatterLine", 64, 16, (u, v) =>
        {
            float a = Mathf.Clamp01((1f - Mathf.Abs(v)) * 2.5f) * Mathf.Clamp01((1f - Mathf.Abs(u)) * 6f);
            return new Color(1f, 1f, 1f, a);
        });
        // a rock: a lumpy polygon, lit from the top left
        rockSprite = Make("ShatterRock", 48, 48, (u, v) =>
        {
            float ang = Mathf.Atan2(v, u);
            float r = 0.78f + 0.12f * Mathf.Sin(ang * 3f + 0.7f) + 0.07f * Mathf.Sin(ang * 5f + 2f);
            float d = Mathf.Sqrt(u * u + v * v);
            if (d > r) return Color.clear;
            float light = Mathf.Clamp01(0.75f + 0.35f * (-u * 0.6f + v * 0.8f) / r);
            if (d > r - 0.12f) light *= 0.6f;                  // a darker rim
            return new Color(light, light, light, 1f);
        });
        // a dust puff: a soft round cloud
        puffSprite = Make("ShatterPuff", 64, 64, (u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            return new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), 1.5f));
        });
    }

    static Sprite Make(string name, int w, int hgt, System.Func<float, float, Color> f)
    {
        var tex = new Texture2D(w, hgt, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
        var px = new Color[w * hgt];
        for (int y = 0; y < hgt; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = f((x + 0.5f) / w * 2f - 1f, (y + 0.5f) / hgt * 2f - 1f);
        tex.SetPixels(px);
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, w, hgt), new Vector2(0.5f, 0.5f), w);   // 1 unit wide
        s.name = name;
        return s;
    }
}
