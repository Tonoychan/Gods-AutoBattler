using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Small looping animations on a Town building, placed on its painted art:
///   Glow   - a soft pulsing light (the shrine's portal, the academy's lotus window)
///   Flame  - a flickering lamp flame (diyas)
///   Glint  - a star sparkle that pops now and then (gold veins, brass)
///   Motes  - specks of light drifting up (magic, coins)
///   Swirl  - a slowly turning spiral (the summoning portal)
///   Sheet  - a looping frame animation of a moving part (fire, smoke): Resources/TownBuildingFx/&lt;sheet&gt;
///   Sway   - cloth that ripples (banners, flags): done by the Custom/TownSway shader on the building's own sprite
/// Points are in the building's SOURCE image pixels (x right, y DOWN, as in an image editor), so they line up
/// with the art whatever the sprite's scale.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class TownBuildingFx : MonoBehaviour
{
    public enum Kind { Glow, Flame, Glint, Motes, Swirl, Sheet }

    [Serializable]
    public class Effect
    {
        public Kind kind;
        [Tooltip("Source-image pixels: x right, y down.")]
        public Vector2 at;
        [Tooltip("World units: the glow's diameter, the area glints/motes appear in, the flame's size.")]
        public float size = 0.3f;
        public Color color = Color.white;
        [Tooltip("Glint: pops per second. Motes: specks per second. Glow / Swirl: pulse speed. Sheet: frames per second.")]
        public float rate = 1f;
        [Tooltip("Sheet: the part's sliced sprite sheet in Resources/TownBuildingFx (size = its width in world units).")]
        public string sheet;
        [Tooltip("Sheet: mirrored left-right.")]
        public bool flip;
    }

    [Serializable]
    public class Cloth
    {
        [Tooltip("Source-image pixels: x, y (top-left corner, y down), width, height.")]
        public Rect area;
        [Tooltip("Banner hangs from its top; a flag is fixed at its left.")]
        public bool flag;
        [Tooltip("How far the cloth moves, in source pixels.")]
        public float amount = 6f;
        public float waves = 1f;
        public float speed = 2.2f;
    }

    public List<Effect> effects = new List<Effect>();
    public List<Cloth> cloth = new List<Cloth>();
    [Tooltip("Material with the Custom/TownSway shader (only needed when there is cloth).")]
    public Material swayMaterial;

    SpriteRenderer body;
    readonly List<Action<float>> animate = new List<Action<float>>();
    readonly List<GameObject> spawned = new List<GameObject>();
    MaterialPropertyBlock block;
    Material plainMaterial;
    bool started;

    void Start()
    {
        body = GetComponent<SpriteRenderer>();
        plainMaterial = body.sharedMaterial;
        started = true;
        BuildAll();
    }

    /// <summary>The building's sprite was just swapped (a new look tier): its animations move to the new art.</summary>
    public void Show(TownBuildingArt.Tier tier)
    {
        effects = tier != null ? tier.effects : new List<Effect>();
        cloth = tier != null ? tier.cloth : new List<Cloth>();
        if (started) BuildAll();
    }

    void BuildAll()
    {
        foreach (var g in spawned) if (g != null) Destroy(g);
        spawned.Clear();
        animate.Clear();
        body.sharedMaterial = plainMaterial;
        body.SetPropertyBlock(null);
        if (body.sprite == null) return;
        SkillVfxPlayer.BuildAssets();
        var before = new HashSet<Transform>();
        foreach (Transform c in transform) before.Add(c);
        foreach (var e in effects) Build(e);
        foreach (Transform c in transform) if (!before.Contains(c)) spawned.Add(c.gameObject);
        SetupCloth();
    }

    void Update()
    {
        float t = Time.time;
        foreach (var a in animate) a(t);
    }

    // ================================================================ placement

    /// <summary>A source-image pixel to the building's local space.</summary>
    Vector3 Local(Vector2 px)
    {
        var s = body.sprite;
        float texH = s.rect.height;
        return new Vector3((px.x - s.pivot.x) / s.pixelsPerUnit, ((texH - px.y) - s.pivot.y) / s.pixelsPerUnit, 0f);
    }

    int Order(int above) => body.sortingOrder + above;

    void Build(Effect e)
    {
        var pos = Local(e.at);
        float phase = UnityEngine.Random.value * 10f;
        switch (e.kind)
        {
            case Kind.Glow:
            {
                var r = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, e.color, Order(1));
                r.transform.localPosition = pos;
                animate.Add(t =>
                {
                    float k = 0.5f + 0.5f * Mathf.Sin(t * e.rate * 2f + phase);
                    r.transform.localScale = Vector3.one * e.size * (0.9f + 0.18f * k);
                    SkillVfxPlayer.SetColor(r, e.color, 0.35f + 0.4f * k);
                });
                break;
            }
            case Kind.Flame:
            {
                var halo = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, e.color, Order(1));
                var core = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, new Color(1f, 0.95f, 0.7f), Order(2));
                halo.transform.localPosition = pos;
                core.transform.localPosition = pos;
                animate.Add(t =>
                {
                    float n = Mathf.PerlinNoise(t * 6f, phase);           // 0..1 flicker
                    halo.transform.localScale = Vector3.one * e.size * (0.85f + 0.35f * n);
                    core.transform.localScale = new Vector3(0.35f, 0.5f, 1f) * e.size * (0.8f + 0.3f * n);
                    SkillVfxPlayer.SetColor(halo, e.color, 0.55f + 0.4f * n);
                    SkillVfxPlayer.SetColor(core, new Color(1f, 0.95f, 0.7f), 0.5f + 0.4f * n);
                });
                break;
            }
            case Kind.Glint:
            {
                var r = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.StarSprite, SkillVfxPlayer.StarMat, e.color, Order(3));
                float start = -1f, life = 0.55f;
                Vector3 spot = pos;
                animate.Add(t =>
                {
                    if (start < 0f || t - start > life)
                    {
                        // wait a random while, then pop somewhere in the area
                        if (UnityEngine.Random.value < Time.deltaTime * e.rate)
                        {
                            start = t;
                            spot = pos + (Vector3)(UnityEngine.Random.insideUnitCircle * e.size * 0.5f);
                        }
                        else { SkillVfxPlayer.SetColor(r, e.color, 0f); return; }
                    }
                    float k = Mathf.Sin(Mathf.Clamp01((t - start) / life) * Mathf.PI);   // in and out
                    r.transform.localPosition = spot;
                    r.transform.localScale = Vector3.one * 0.32f * k;
                    r.transform.localRotation = Quaternion.Euler(0f, 0f, (t - start) * 90f);
                    SkillVfxPlayer.SetColor(r, e.color, k);
                });
                break;
            }
            case Kind.Motes:
            {
                var ps = Motes(pos, e);
                ps.Play();
                break;
            }
            case Kind.Sheet:
            {
                var frames = SheetFrames(e.sheet);
                if (frames.Length == 0) { Debug.LogWarning($"TownBuildingFx: no sheet '{e.sheet}' in Resources/{SheetFolder}"); break; }
                var go = new GameObject("Sheet " + e.sheet);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = pos;
                var r = go.AddComponent<SpriteRenderer>();
                r.sharedMaterial = plainMaterial;
                r.sortingLayerID = body.sortingLayerID;
                r.sortingOrder = Order(1);
                r.flipX = e.flip;
                r.sprite = frames[0];
                float w = frames[0].bounds.size.x;
                go.transform.localScale = Vector3.one * (w > 0f ? e.size / w : 1f);
                animate.Add(t => r.sprite = frames[(int)((t + phase) * e.rate) % frames.Length]);
                break;
            }
            case Kind.Swirl:
            {
                var r = SkillVfxPlayer.MakeSprite(transform, SwirlSprite(), SkillVfxPlayer.GlowMat, e.color, Order(1));
                r.transform.localPosition = pos;
                r.transform.localScale = new Vector3(e.size, e.size * 1.25f, 1f);   // a little taller, like the arch
                animate.Add(t =>
                {
                    r.transform.localRotation = Quaternion.Euler(0f, 0f, -t * 70f * e.rate);
                    SkillVfxPlayer.SetColor(r, e.color, 0.45f + 0.2f * Mathf.Sin(t * 1.7f + phase));
                });
                break;
            }
        }
    }

    public const string SheetFolder = "TownBuildingFx";
    static readonly Dictionary<string, Sprite[]> sheets = new Dictionary<string, Sprite[]>();

    /// <summary>A part's frames, in order (sliced by TownBuildingArtSetup.ImportPartSheets as &lt;sheet&gt;_0, _1, ...).</summary>
    static Sprite[] SheetFrames(string sheet)
    {
        if (string.IsNullOrEmpty(sheet)) return Array.Empty<Sprite>();
        if (!sheets.TryGetValue(sheet, out var f))
        {
            f = Resources.LoadAll<Sprite>($"{SheetFolder}/{sheet}");
            Array.Sort(f, (a, b) => Index(a.name).CompareTo(Index(b.name)));
            sheets[sheet] = f;
        }
        return f;
        static int Index(string n) => int.TryParse(n.Substring(n.LastIndexOf('_') + 1), out int i) ? i : 0;
    }

    ParticleSystem Motes(Vector3 pos, Effect e)
    {
        var go = new GameObject("Motes");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
        main.startColor = e.color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 40;
        var em = ps.emission;
        em.rateOverTime = e.rate;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = e.size * 0.5f;
        sh.rotation = new Vector3(0f, 0f, 0f);
        var vel = ps.velocityOverLifetime;     // drift up, wobble sideways
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
        vel.y = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var col = ps.colorOverLifetime;        // fade in, fade out
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = SkillVfxPlayer.GlowMat;
        pr.sortingOrder = Order(3);
        return ps;
    }

    // ================================================================ cloth

    void SetupCloth()
    {
        if (cloth.Count == 0 || swayMaterial == null) return;
        body.sharedMaterial = swayMaterial;
        var s = body.sprite;
        float w = s.texture.width, h = s.texture.height;
        var rects = new Vector4[4];
        var pars = new Vector4[4];
        int n = Mathf.Min(4, cloth.Count);
        for (int i = 0; i < n; i++)
        {
            var c = cloth[i];
            // widen the area across the ripple so its fade-out falls on the wall, not on the cloth
            var a = c.area;
            if (c.flag) { a.yMin -= a.height * 0.3f; a.yMax += a.height * 0.3f; }
            else { a.xMin -= a.width * 0.3f; a.xMax += a.width * 0.3f; }
            rects[i] = new Vector4(a.xMin / w, 1f - a.yMax / h, a.xMax / w, 1f - a.yMin / h);
            pars[i] = new Vector4(c.amount / (c.flag ? h : w), c.waves, c.speed, c.flag ? 1f : 0f);
        }
        block = new MaterialPropertyBlock();
        body.GetPropertyBlock(block);
        block.SetVectorArray("_SwayRect", rects);
        block.SetVectorArray("_SwayParam", pars);
        block.SetFloat("_SwayCount", n);
        body.SetPropertyBlock(block);
    }

    // ================================================================ art

    static Sprite swirl;

    /// <summary>A soft three-armed spiral, white on transparent, 1 unit across.</summary>
    static Sprite SwirlSprite()
    {
        if (swirl != null) return swirl;
        const int R = 128;
        var tex = new Texture2D(R, R, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "TownSwirl" };
        for (int y = 0; y < R; y++)
            for (int x = 0; x < R; x++)
            {
                float dx = (x + 0.5f) / R * 2f - 1f, dy = (y + 0.5f) / R * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float arm = 0.5f + 0.5f * Mathf.Cos(ang * 3f - d * 9f);          // spiral arms
                float a = Mathf.Pow(arm, 3f) * Mathf.Clamp01(1f - d) * Mathf.Clamp01(d * 4f);
                a += Mathf.Pow(Mathf.Clamp01(1f - d * 3f), 2f) * 0.8f;           // bright heart
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
        tex.Apply();
        swirl = Sprite.Create(tex, new Rect(0, 0, R, R), new Vector2(0.5f, 0.5f), R, 0, SpriteMeshType.FullRect);
        swirl.name = "Swirl";
        return swirl;
    }
}
