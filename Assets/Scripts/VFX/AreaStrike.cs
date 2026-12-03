using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A big strike on every target at once (SkillVfxStyle.AreaStrike). The build-up plays on the caster, then at
/// hitAt (when the battle applies the damage) every target bursts with the skill's impact prefab.
/// Looks (picked in the VFX test bench, <see cref="Current"/>):
///   Stomp    - the caster stamps: dust ring at its feet, a shock ring races along the ground, the screen shakes.
///   FireRing - a ring of fire spreads out from the caster across the field.
///   ThirdEye - the caster glows in an outline, then bright energy beams (like the ranged attack) crash down
///              from the sky on every target.
///   Cosmic   - the field darkens, cosmic glow gathers on the caster, then everything bursts at once.
/// </summary>
public class AreaStrike : MonoBehaviour
{
    public enum Look { Stomp, FireRing, ThirdEye, Cosmic }

    /// <summary>The look used in every battle.</summary>
    public static Look Current = Look.ThirdEye;   // the user's pick (C)

    /// <summary>Seconds of build-up before the hit (the battle waits this long before applying damage).</summary>
    public static float LeadTime => Current switch
    {
        Look.Stomp => 0.4f,
        Look.FireRing => 0.5f,
        Look.ThirdEye => 0.55f,
        _ => 0.65f,
    };

    const float After = 0.45f;     // how long the look lingers after the hit
    const int Flames = 28;
    const int GroundOrder = -45;   // on the ground: behind every hero, over their shadows
    static readonly Color BeamCore = new Color(0.85f, 1f, 1f);   // the ranged beam's white-hot core

    Look look;
    HeroCombatant caster;
    Color color;
    SkillVfx vfx;
    float hitAt, age, h, reach, nextSpark;
    bool hit;
    Vector3 feet, center;
    readonly List<HeroCombatant> targets = new List<HeroCombatant>();
    readonly List<Bounds> spots = new List<Bounds>();
    int layer, casterOrder;

    SpriteRenderer glow, flash, groundRing, groundRing2, dim;
    readonly List<SpriteRenderer> pillars = new List<SpriteRenderer>(), pillarCores = new List<SpriteRenderer>();
    readonly List<SpriteRenderer> heads = new List<SpriteRenderer>(), headCores = new List<SpriteRenderer>();
    readonly List<(SpriteRenderer r, Vector3 vel, float born)> sparks = new List<(SpriteRenderer, Vector3, float)>();
    readonly SpriteRenderer[] flames = new SpriteRenderer[Flames];

    static Sprite white;
    static Material dimMat;

    public static void Play(HeroCombatant caster, IReadOnlyList<HeroCombatant> targets, Color color, SkillVfx vfx, float hitAt)
    {
        if (caster == null) return;
        SkillVfxPlayer.BuildAssets();
        var go = new GameObject("AreaStrike");
        var a = go.AddComponent<AreaStrike>();
        a.look = Current;
        a.caster = caster;
        a.color = a.look == Look.FireRing ? new Color(1f, 0.5f, 0.12f) : color;
        a.vfx = vfx;
        a.hitAt = Mathf.Max(0.1f, hitAt);
        SkillVfxPlayer.Body(caster, out a.feet, out a.center, out a.h);
        var body = caster.Visual != null ? caster.Visual.GetComponent<SpriteRenderer>() : null;
        a.layer = body != null ? body.sortingLayerID : 0;
        a.casterOrder = body != null ? body.sortingOrder : 0;
        foreach (var t in targets)
        {
            if (t == null || t == caster) continue;
            a.targets.Add(t);
            var b = SkillVfxPlayer.BoundsOf(t);
            a.spots.Add(b);
            a.reach = Mathf.Max(a.reach, Mathf.Abs(b.center.x - a.feet.x) + b.extents.x);
        }
        if (a.reach <= 0f) a.reach = a.h * 3f;
        a.Build();
        BattleVisuals.BusyFor(a.hitAt + After);
    }

    SpriteRenderer Glow(Color c, int order, bool ring = false)
    {
        var r = SkillVfxPlayer.MakeSprite(transform, ring ? SkillVfxPlayer.RingSprite : SkillVfxPlayer.GlowSprite,
                                          ring ? SkillVfxPlayer.RingMat : SkillVfxPlayer.GlowMat, c, order);
        r.sortingLayerID = layer;
        return r;
    }

    void Build()
    {
        // the glow on the caster sits just over it and under any hero standing in front
        glow = Glow(color, casterOrder + 1);
        flash = Glow(Color.white, casterOrder + 1);
        if (look == Look.Stomp || look == Look.FireRing)
        {
            groundRing = Glow(color, GroundOrder, true);
            groundRing2 = Glow(Color.white, GroundOrder + 1, true);
        }
        if (look == Look.FireRing)
            for (int i = 0; i < Flames; i++) flames[i] = Glow(color, GroundOrder + 2);
        if (look == Look.ThirdEye)
        {
            // a vivid, saturated version of the skill's color (like the ranged beam's deep blue glow)
            Color.RGBToHSV(color, out float hue, out float sat, out _);
            color = Color.HSVToRGB(hue, Mathf.Max(sat, 0.85f), 1f);
            // the hero glows in an outline while it calls the beams down
            SpriteGlow.Play(caster, color, hitAt + 0.3f);
            // each beam sits just over its target and under any hero standing in front (additive: one order is enough)
            foreach (var t in targets)
            {
                var body = t.Visual != null ? t.Visual.GetComponent<SpriteRenderer>() : null;
                int order = (body != null ? body.sortingOrder : 0) + 1;
                pillars.Add(Glow(color, order));
                pillarCores.Add(Glow(BeamCore, order));
                heads.Add(Glow(color, order));
                headCores.Add(Glow(Color.white, order));
            }
        }
        if (look == Look.Cosmic)
        {
            var go = new GameObject("Dim");
            go.transform.SetParent(transform, false);
            dim = go.AddComponent<SpriteRenderer>();
            dim.sprite = White();
            var unlit = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (unlit != null) dim.sharedMaterial = dimMat != null ? dimMat : dimMat = new Material(unlit) { name = "AreaDim" };
            dim.sortingLayerID = layer;
            dim.sortingOrder = GroundOrder - 1;
            dim.color = new Color(0f, 0f, 0.02f, 0f);
            var cam = Camera.main;
            Vector3 c = cam != null ? cam.transform.position : Vector3.zero;
            float size = cam != null ? cam.orthographicSize * 2f * 3f : 40f;
            go.transform.position = new Vector3(c.x, c.y, 0f);
            go.transform.localScale = Vector3.one * size;
        }
        if (look == Look.Stomp) SkillVfxPlayer.ShakeCamera(0.12f, h * 0.02f);   // the first stamp
        LateUpdate();
    }

    void LateUpdate()
    {
        age += Time.deltaTime;
        if (age >= hitAt + After) { Destroy(gameObject); return; }
        float build = Mathf.Clamp01(age / hitAt);                       // 0..1 up to the hit
        float fade = age < hitAt ? 1f : 1f - (age - hitAt) / After;     // 1 until the hit, then out

        if (!hit && age >= hitAt) Strike();

        switch (look)
        {
            case Look.Stomp:
            {
                // glow on the caster swells, then the shock ring runs along the ground to the far target
                SkillVfxPlayer.Place(glow, center, h * (0.9f + 0.4f * build), color, 0.5f * build * fade);
                float w = Mathf.Lerp(h * 0.4f, reach * 2.2f, 1f - (1f - build) * (1f - build));
                Flat(groundRing, feet, w, color, 0.9f * fade);
                Flat(groundRing2, feet, w * 0.96f, Color.white, 0.6f * fade);
                SkillVfxPlayer.Place(flash, feet + Vector3.up * h * 0.1f, h * 0.9f * (1f + age * 2f), Color.white, Mathf.Clamp01(1f - age / 0.18f) * 0.8f);
                break;
            }
            case Look.FireRing:
            {
                float k = build * build * (3f - 2f * build);
                float w = Mathf.Lerp(h * 0.3f, reach * 2.2f, k);
                Flat(groundRing, feet, w, color, 0.85f * fade);
                Flat(groundRing2, feet, w * 0.94f, new Color(1f, 0.9f, 0.4f), 0.5f * fade);
                // flames standing up on the rim, flickering
                for (int i = 0; i < Flames; i++)
                {
                    float ang = i / (float)Flames * Mathf.PI * 2f;
                    var p = feet + new Vector3(Mathf.Cos(ang) * w * 0.5f, Mathf.Sin(ang) * w * 0.09f + h * 0.12f, 0f);
                    float flick = 0.7f + 0.3f * Mathf.Sin(age * 30f + i * 1.7f);
                    var f = flames[i];
                    f.transform.position = p;
                    f.transform.localScale = new Vector3(h * 0.22f, h * 0.38f, 1f) * flick;
                    var c = Color.Lerp(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.35f, 0.08f), (i % 3) / 2f);
                    SkillVfxPlayer.SetColor(f, c, 0.85f * fade);
                }
                SkillVfxPlayer.Place(glow, center, h * 1.2f, color, 0.45f * Mathf.Clamp01(age / 0.15f) * fade);
                break;
            }
            case Look.ThirdEye:
                Beams(fade);
                break;
            case Look.Cosmic:
            {
                dim.color = new Color(0f, 0f, 0.02f, 0.72f * Mathf.Clamp01(age / 0.2f) * fade);
                float pulse = 1f + 0.12f * Mathf.Sin(age * 25f);
                SkillVfxPlayer.Place(glow, center, h * (0.8f + 1.4f * build) * pulse, color, 0.75f * fade);
                SkillVfxPlayer.Place(flash, center, h * 0.6f * build * pulse, Color.white, 0.7f * build * fade);
                break;
            }
        }
    }

    /// <summary>
    /// Energy beams from the sky, built like the ranged attack's beam: a wide colored glow, a white-hot core,
    /// a bright orb at the head and sparks flying off. They shoot down fast, hit, then thin out and fade.
    /// </summary>
    void Beams(float fade)
    {
        float start = hitAt * 0.4f;                                         // the outline glows a moment first
        float drop = Mathf.Clamp01((age - start) / (hitAt - start));
        drop = 1f - (1f - drop) * (1f - drop) * (1f - drop);                // fast, easing into the ground
        float pulse = 0.85f + 0.15f * Mathf.Sin(age * 45f);
        float thin = age < hitAt ? 1f : Mathf.Clamp01(1f - (age - hitAt) / After);
        bool on = age >= start;
        for (int i = 0; i < pillars.Count; i++)
        {
            var b = spots[i];
            float topY = b.max.y + h * 5f;
            float groundY = b.min.y + b.size.y * 0.15f;
            float headY = Mathf.Lerp(topY, groundY, drop);
            float w = h * 0.2f * pulse * (0.4f + 0.6f * thin);
            float a = on ? 1f : 0f;
            Column(pillars[i], b.center.x, headY, topY, w * 3f, color, a * fade);
            Column(pillarCores[i], b.center.x, headY, topY, w * 0.8f, BeamCore, a * fade);
            var head = new Vector3(b.center.x, headY, 0f);
            float hs = h * (age < hitAt ? 0.35f : 0.35f + (age - hitAt) * 1.5f) * pulse;   // the orb swells on impact
            SkillVfxPlayer.Place(heads[i], head, hs * 1.8f, color, 0.9f * a * fade);
            SkillVfxPlayer.Place(headCores[i], head, hs * 0.7f, Color.white, a * fade);
        }

        // sparks flying off the beams
        if (on && age < hitAt + 0.15f && age >= nextSpark)
        {
            nextSpark = age + 0.015f;
            for (int i = 0; i < spots.Count; i++)
            {
                var b = spots[i];
                float topY = b.max.y + h * 5f, groundY = b.min.y + b.size.y * 0.15f;
                float headY = Mathf.Lerp(topY, groundY, drop);
                var at = new Vector3(b.center.x, Random.Range(headY, Mathf.Min(topY, headY + h * 2.5f)), 0f);
                var vel = new Vector3(Random.Range(-1f, 1f) * h * 2.2f, Random.Range(-0.5f, 1.2f) * h, 0f);
                var r = Glow(Random.value < 0.5f ? color : BeamCore, SkillVfxPlayer.Order + 4);
                r.transform.position = at;
                sparks.Add((r, vel, age));
            }
        }
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            var (r, vel, born) = sparks[i];
            float k = (age - born) / 0.3f;
            if (k >= 1f) { Destroy(r.gameObject); sparks.RemoveAt(i); continue; }
            r.transform.position += vel * Time.deltaTime;
            r.transform.localScale = Vector3.one * h * 0.07f * (1f - k);
            var c = r.color; c.a = 1f - k; r.color = c;
        }
    }

    /// <summary>The hit: every target bursts (the battle applies the damage now).</summary>
    void Strike()
    {
        hit = true;
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            if (t == null || !t.isActiveAndEnabled) continue;
            SkillVfxPlayer.ImpactOn(vfx, t);
        }
        SkillVfxPlayer.ShakeCamera(look == Look.Cosmic || look == Look.Stomp ? 0.3f : 0.2f, h * (look == Look.Stomp ? 0.05f : 0.035f));
    }

    static void Flat(SpriteRenderer r, Vector3 at, float width, Color c, float alpha)
    {
        r.transform.position = at;
        r.transform.localScale = new Vector3(Mathf.Max(0.001f, width), Mathf.Max(0.001f, width * 0.18f), 1f);
        SkillVfxPlayer.SetColor(r, c, alpha);
    }

    static void Column(SpriteRenderer r, float x, float bottom, float top, float width, Color c, float alpha)
    {
        var size = r.sprite != null ? r.sprite.bounds.size : Vector3.one;
        float len = Mathf.Max(0.001f, top - bottom);
        r.transform.position = new Vector3(x, (top + bottom) * 0.5f, 0f);
        r.transform.localScale = new Vector3(width / size.x, (len + width) / size.y, 1f);
        SkillVfxPlayer.SetColor(r, c, alpha);
    }

    static Sprite White()
    {
        if (white != null) return white;
        var tex = new Texture2D(2, 2) { name = "White" };
        tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        tex.Apply();
        white = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2);   // 1 unit
        return white;
    }
}
