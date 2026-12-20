using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Candidate castle shield / burning effects for a review page (agent tooling, not game code).</summary>
public static class VfxOptions
{
    const string H = "Assets/Hovl Studio/Magic effects pack/Prefabs/", C = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/",
                 W = "Assets/VFXPACK_FIRE_WALLCOEUR/Prefab/", S = "Assets/Shield Shader FREE/Prefabs/Shield FX_ FREE_";
    public static readonly string[] Shields = { "now", "lotus", "lotusblue", "hexgold", "hexblue", "softgold", "softblue", "frost" };
    public static readonly string[] Burns = { "flames", "blobs", "ring", "smoulder", "inferno" };

    /// <summary>Builds one under root, centred on the castle (w = its width). Returns what to call every frame.</summary>
    public static Action<float> Build(string key, Transform root, Vector3 c, float w, int order, SpriteRenderer castle)
    {
        Action<float> tick = null;
        switch (key)
        {
            case "now": Sprite(root, Disc(false, new Color(.55f, .85f, 1f)), c + Vector3.up * w * .02f, new Vector3(w * 1.24f, w * 1.12f, 1), order + 5); break;
            case "lotus": tick = Lotus(root, c, w, order, new Color(1f, .8f, .3f), new Color(1f, .95f, .7f)); break;
            case "lotusblue": tick = Lotus(root, c, w, order, new Color(.35f, .75f, 1f), new Color(.85f, .97f, 1f)); break;
            case "hexgold": Mesh(root, S + "2.prefab", c, w * 1.25f, order + 5); break;
            case "hexblue": Mesh(root, S + "1.prefab", c, w * 1.25f, order + 5); break;
            case "frost": Mesh(root, S + "9.prefab", c, w * 1.25f, order + 5); break;
            case "softgold": Fx(root, H + "Magic shields/Magic shield yellow.prefab", c + Vector3.down * w * .34f, w * 1.35f / 2.7f, order + 5); break;
            case "softblue": Fx(root, H + "Magic shields/Magic shield blue.prefab", c + Vector3.down * w * .34f, w * 1.35f / 2.7f, order + 5); break;

            case "flames":
                foreach (var p in new[] { new Vector2(-.27f, .0f), new Vector2(.25f, .02f), new Vector2(-.04f, -.24f) }) Flame(root, c + (Vector3)p * w, w * .2f, order + 6);
                Smoke(root, c + new Vector3(0, .14f, 0) * w, w, order + 4, .6f); castle.color = new Color(.88f, .76f, .7f); break;
            case "inferno":
                foreach (var p in new[] { new Vector2(-.36f, -.1f), new Vector2(-.17f, .12f), new Vector2(.1f, .17f), new Vector2(.36f, -.1f), new Vector2(-.16f, -.26f), new Vector2(.15f, -.26f) }) Flame(root, c + (Vector3)p * w, w * .25f, order + 6);
                Smoke(root, c + new Vector3(-.1f, .2f, 0) * w, w * 1.2f, order + 4, .75f); Smoke(root, c + new Vector3(.14f, .16f, 0) * w, w, order + 4, .7f); castle.color = new Color(.66f, .48f, .42f); break;
            case "blobs":
                foreach (var p in new[] { new Vector2(-.26f, -.02f), new Vector2(.24f, 0f), new Vector2(0f, -.26f) }) Fx(root, W + "VFX_Fire 1.prefab", c + (Vector3)p * w, w * .3f, order + 6);
                Fx(root, W + "VFX_BlackSmoke.prefab", c + new Vector3(0, .1f, 0) * w, w * .4f, order + 4); castle.color = new Color(.86f, .74f, .68f); break;
            case "ring":
                Fx(root, W + "VFX_GroundFire_Circle.prefab", c + new Vector3(0, -.2f, 0) * w, w * .3f, order + 6);
                Smoke(root, c + new Vector3(0, .12f, 0) * w, w, order + 4, .4f); castle.color = new Color(.86f, .74f, .68f); break;
            case "smoulder":
                Flame(root, c + new Vector3(.2f, .0f, 0) * w, w * .12f, order + 6);
                Smoke(root, c + new Vector3(-.16f, .12f, 0) * w, w * .8f, order + 4, .6f); Smoke(root, c + new Vector3(.2f, .12f, 0) * w, w * .7f, order + 4, .5f);
                castle.color = new Color(.8f, .74f, .72f); break;
        }
        return tick;
    }

    static GameObject Fx(Transform root, string path, Vector3 at, float scale, int order)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var g = UnityEngine.Object.Instantiate(pf, at, pf.transform.rotation, root);
        g.transform.localScale = pf.transform.localScale * scale;
        foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.sortingOrder = order;
        foreach (var ps in g.GetComponentsInChildren<ParticleSystem>(true)) { var m = ps.main; m.scalingMode = ParticleSystemScalingMode.Hierarchy; }
        foreach (var l in g.GetComponentsInChildren<Light>(true)) l.enabled = false;
        return g;
    }

    static void Mesh(Transform root, string path, Vector3 at, float size, int order)
    {
        var g = Fx(root, path, at, size, order);
        foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.sortingOrder = order;
    }

    /// <summary>A rising column of soft grey puffs, drawn round (the packs' smoke is a dark smudge at this size).</summary>
    static void Smoke(Transform root, Vector3 at, float w, int order, float alpha)
    {
        var ps = new GameObject("Smoke").AddComponent<ParticleSystem>();
        ps.transform.SetParent(root); ps.transform.position = at;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f); m.startSpeed = 0; m.startSize = new ParticleSystem.MinMaxCurve(w * .16f, w * .26f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.startColor = new ParticleSystem.MinMaxGradient(new Color(.2f, .18f, .18f, alpha), new Color(.38f, .35f, .35f, alpha));
        var e = ps.emission; e.rateOverTime = 11;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = w * .07f;
        var v = ps.velocityOverLifetime; v.enabled = true; v.x = new ParticleSystem.MinMaxCurve(w * .04f, w * .13f); v.y = new ParticleSystem.MinMaxCurve(w * .36f, w * .48f); v.z = new ParticleSystem.MinMaxCurve(0, 0);
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .6f, 1, 1.7f));
        var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .18f), new GradientAlphaKey(.7f, .5f), new GradientAlphaKey(0, 1) }); col.color = g;
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = Puff() }; r.sortingOrder = order;
        ps.Play();
    }

    /// <summary>One painted fire: teardrops that rise, shrink and flicker (red-orange rim, yellow heart).</summary>
    static void Flame(Transform root, Vector3 at, float size, int order)
    {
        var ps = new GameObject("Flame").AddComponent<ParticleSystem>();
        ps.transform.SetParent(root); ps.transform.position = at;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .8f); m.startSpeed = 0; m.startSize = new ParticleSystem.MinMaxCurve(size * .55f, size * 1.15f);
        m.startRotation = new ParticleSystem.MinMaxCurve(-.25f, .25f); m.startColor = new ParticleSystem.MinMaxGradient(new Color(1, .86f, .8f), Color.white);
        var e = ps.emission; e.rateOverTime = 26;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = size * .28f;
        var v = ps.velocityOverLifetime; v.enabled = true; v.x = new ParticleSystem.MinMaxCurve(-size * .25f, size * .25f); v.y = new ParticleSystem.MinMaxCurve(size * 1.4f, size * 2.6f); v.z = new ParticleSystem.MinMaxCurve(0, 0);
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .45f), new Keyframe(.25f, 1), new Keyframe(1, .15f)));
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = FlameTex() }; r.sortingOrder = order;
        ps.Play();
    }

    static Texture2D flameTex;
    static Texture2D FlameTex() => flameTex != null ? flameTex : flameTex = Make("Flame", 128, (x, y) =>
    {
        // a teardrop: round below, drawn to a tip above
        float h = Mathf.InverseLerp(-.85f, .95f, y), half = h <= 0 || h >= 1 ? 0 : .62f * Mathf.Sqrt(Mathf.Sin(Mathf.Pow(h, .62f) * Mathf.PI)) * Mathf.Lerp(1, .55f, h);
        float d = half <= 0 ? 2 : Mathf.Abs(x) / half, low = Mathf.Clamp01((.85f - h) / .35f);
        var c = Color.Lerp(new Color(.9f, .2f, .05f), new Color(1, .55f, .1f), Mathf.Clamp01((1 - d) * 3.2f));
        c = Color.Lerp(c, new Color(1, .93f, .5f), Mathf.Clamp01((.72f - d) * 3.5f) * low);
        c.a = Mathf.Clamp01((1 - d) * 9); return c;
    }).texture;

    static SpriteRenderer Sprite(Transform root, Sprite s, Vector3 at, Vector3 size, int order)
    {
        var sr = new GameObject(s.name).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(root); sr.sprite = s; sr.transform.position = at; sr.transform.localScale = size; sr.sortingOrder = order;
        return sr;
    }

    static Action<float> Lotus(Transform root, Vector3 c, float w, int order, Color tint, Color light)
    {
        var ground = c + Vector3.down * w * .2f;
        var flat = new GameObject("Flat").transform; flat.SetParent(root); flat.position = ground; flat.localScale = new Vector3(1, .52f, 1);
        var ring = Sprite(flat, Mandala(tint, light), ground, Vector3.one, order - 1); ring.transform.localPosition = Vector3.zero; ring.transform.localScale = Vector3.one * w * 1.5f;
        var dome = Sprite(root, Disc(true, tint), c + Vector3.up * w * .04f, new Vector3(w * 1.28f, w * 1.2f, 1), order + 5);
        var glint = Sprite(root, Glint(light), c + new Vector3(-.3f, .34f, 0) * w, Vector3.one * w * .5f, order + 6);
        return t =>
        {
            ring.transform.localRotation = Quaternion.Euler(0, 0, t * 360f / 16f);   // one petal a loop
            float p = .5f + .5f * Mathf.Sin(t * 2 * Mathf.PI);
            dome.color = new Color(1, 1, 1, .78f + .22f * p);
            ring.color = new Color(1, 1, 1, .8f + .2f * (1 - p));
            glint.color = new Color(1, 1, 1, .55f + .45f * p);
        };
    }

    static Sprite Make(string name, int n, Func<float, float, Color> f)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) t.SetPixel(x, y, f((x + .5f) / n * 2 - 1, (y + .5f) / n * 2 - 1));
        t.Apply();
        var s = UnityEngine.Sprite.Create(t, new Rect(0, 0, n, n), Vector2.one * .5f, n); s.name = name; return s;
    }

    static Sprite Disc(bool rim, Color tint) => Make("Dome", 512, (x, y) =>
    {
        float d = Mathf.Sqrt(x * x + y * y); if (d > 1) return new Color(tint.r, tint.g, tint.b, 0);
        float edge = Mathf.Clamp01((1 - d) * 60);
        if (!rim) return new Color(tint.r, tint.g, tint.b, Mathf.Lerp(.12f, .55f, Mathf.Pow(d, 6)) * edge);
        float line = Mathf.Exp(-Mathf.Pow((d - .965f) / .014f, 2));
        float a = .05f + .5f * Mathf.Pow(d, 7) + .1f * Mathf.Clamp01(y) * d;
        return Color.Lerp(new Color(tint.r, tint.g, tint.b, a * edge), new Color(1, .99f, .9f, .95f), line * .9f);
    });

    static Sprite Glint(Color light) => Make("Glint", 256, (x, y) =>
    {
        // a crescent: the dome's highlight, top left
        float a = Mathf.Sqrt((x - .75f) * (x - .75f) + (y + .75f) * (y + .75f)), ang = Mathf.Atan2(y + .75f, x - .75f);
        float band = Mathf.Exp(-Mathf.Pow((a - 1.35f) / .07f, 2)), fade = Mathf.Exp(-Mathf.Pow((ang - 2.36f) / .32f, 2));
        return new Color(light.r, light.g, light.b, band * fade * .85f);
    });

    static Texture2D Puff() => Make("Puff", 128, (x, y) =>
    {
        float d = Mathf.Sqrt(x * x + y * y), bump = .06f * Mathf.Sin(Mathf.Atan2(y, x) * 5);
        float shade = .85f + .25f * Mathf.Clamp01(y * .6f + .4f);   // lit from above
        return new Color(shade, shade, shade, Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.55f, .95f, d + bump)));
    }).texture;

    static Sprite Mandala(Color tint, Color light) => Make("Mandala", 768, (x, y) =>
    {
        float d = Mathf.Sqrt(x * x + y * y), ang = Mathf.Atan2(y, x);
        float u = Mathf.Repeat(ang / (2 * Mathf.PI) * 16, 1) * 2 - 1;                 // across a petal, -1..1
        float r = (d - .7f) / .24f;                                                   // along it, 0..1
        float half = r < 0 || r > 1 ? 0 : Mathf.Sin(Mathf.Pow(r, .62f) * Mathf.PI) * .92f;
        float petal = half > 0 && Mathf.Abs(u) < half ? 1 : 0, rimP = half > 0 ? Mathf.Exp(-Mathf.Pow((Mathf.Abs(u) - half) / .1f, 2)) : 0;
        float rings = Mathf.Exp(-Mathf.Pow((d - .69f) / .009f, 2)) + Mathf.Exp(-Mathf.Pow((d - .965f) / .008f, 2));
        float glow = d < 1 ? .22f * Mathf.Exp(-Mathf.Pow((d - .8f) / .2f, 2)) : 0;
        var c = Color.Lerp(tint, light, Mathf.Clamp01(rimP + rings));
        c.a = Mathf.Clamp01(glow + petal * .42f + rimP * .9f + rings * .95f) * Mathf.Clamp01((1 - d) * 60);
        return c;
    });
}
