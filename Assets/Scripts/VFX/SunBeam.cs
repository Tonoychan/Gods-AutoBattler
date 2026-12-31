using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sun beam (Ra's Solar Flare, user's sketch 2026-12-31): the caster's own ranged-attack beam (same strip, pulsing orb and
/// sparks, see <see cref="RangedBeamAttack"/>) in fire colours at half its width, shot straight across the whole battlefield
/// from the fire point (Ra's sun disc). It starts just above the top enemy and pivots down past the lowest like a searchlight.
/// Targets come in <see cref="SkillVfxPlayer.TravelOrder"/> (top to bottom as seen from the caster); the beam reaches one
/// every <see cref="Hop"/> seconds and the battle applies its damage at that moment.
/// </summary>
public class SunBeam : MonoBehaviour
{
    /// <summary>Seconds the beam takes to reach the first target, then each next one.</summary>
    public const float Hop = 0.2f;
    const float Margin = 7f;    // degrees the sweep starts above the first target and ends below the last
    const float Tail = 0.2f;    // seconds of sweep past the last target
    const float Fade = 0.2f;    // as the ranged beam's fadeTime
    const float SizeOfAttack = 0.5f;   // half the ranged attack beam (user)
    static readonly Color GlowColor = new Color(1f, 0.38f, 0.05f, 0.9f);
    static readonly Color CoreColor = new Color(1f, 0.88f, 0.5f, 1f);

    readonly List<float> angles = new List<float>();   // start, each target, end
    readonly List<HeroCombatant> targets = new List<HeroCombatant>();
    SpriteRenderer beamGlow, beamCore, orbGlow, orbCore;
    RangedBeamAttack source;
    Vector3 origin;
    SkillVfx vfx;
    float age, width, orb, length, dir;
    int arrived;

    public static void Play(HeroCombatant caster, IReadOnlyList<HeroCombatant> order, Color color, SkillVfx vfx)
    {
        if (caster == null || order == null || order.Count == 0) return;
        var go = new GameObject("SkillVFX_SunBeam");
        var b = go.AddComponent<SunBeam>();
        b.vfx = vfx;
        var beam = b.source = caster.GetComponentInChildren<RangedBeamAttack>();
        var cb = SkillVfxPlayer.BoundsOf(caster);
        b.origin = beam != null ? beam.FirePosition() : new Vector3(cb.center.x, cb.max.y, 0f);   // the sun disc
        b.dir = Mathf.Sign(order[0].transform.position.x - caster.transform.position.x);
        foreach (var t in order)
        {
            if (t == null) continue;
            var tb = SkillVfxPlayer.BoundsOf(t);
            b.angles.Add(b.AngleTo(new Vector3(tb.center.x, tb.min.y + tb.size.y * 0.55f, 0f)));
            b.targets.Add(t);
            b.length = Mathf.Max(b.length, Mathf.Abs(tb.center.x - b.origin.x));
        }
        b.angles.Insert(0, b.angles[0] + Margin);
        b.angles.Add(b.angles[b.angles.Count - 1] - Margin);
        var cam = Camera.main;
        b.length = Mathf.Max(b.length * 2f, cam != null && cam.orthographic ? cam.orthographicSize * cam.aspect * 2.5f : 0f);   // past the screen edge
        b.width = (beam != null ? beam.WorldBeamWidth : cb.size.y * 0.2f) * SizeOfAttack;
        b.orb = (beam != null ? beam.WorldOrbSize : cb.size.y * 0.25f) * SizeOfAttack;

        // the ranged beam's own strip and glow (fallback: the generic glow sprite)
        Sprite strip = beam != null ? beam.BeamSprite : SkillVfxPlayer.GlowSprite, radial = beam != null ? beam.RadialSprite : SkillVfxPlayer.GlowSprite;
        Material stripMat = beam != null ? beam.MaterialOf(strip) : SkillVfxPlayer.GlowMat, radialMat = beam != null ? beam.MaterialOf(radial) : SkillVfxPlayer.GlowMat;
        int o = SkillVfxPlayer.Order;
        b.beamGlow = SkillVfxPlayer.MakeSprite(go.transform, strip, stripMat, GlowColor, o + 1);
        b.beamCore = SkillVfxPlayer.MakeSprite(go.transform, strip, stripMat, CoreColor, o + 2);
        b.orbGlow = SkillVfxPlayer.MakeSprite(go.transform, radial, radialMat, GlowColor, o + 3);
        b.orbCore = SkillVfxPlayer.MakeSprite(go.transform, radial, radialMat, CoreColor, o + 4);
        b.LateUpdate();
        BattleVisuals.BusyFor(Hop * b.targets.Count + Tail + Fade);
        BattleSfx.Play(BattleFxLibrary.Instance?.beamFire);
    }

    /// <summary>Elevation of a point as seen from the fire point, in degrees (up = positive, whichever way the caster faces).</summary>
    float AngleTo(Vector3 p) => Mathf.Atan2(p.y - origin.y, Mathf.Abs(p.x - origin.x)) * Mathf.Rad2Deg;

    void LateUpdate()
    {
        age += Time.deltaTime;
        float sweepEnd = Hop * targets.Count + Tail;
        if (age >= sweepEnd + Fade) { Destroy(gameObject); return; }
        float alpha = age < sweepEnd ? 1f : 1f - (age - sweepEnd) / Fade;
        float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 40f);   // as the ranged beam

        while (arrived < targets.Count && age >= Hop * (arrived + 1))
        {
            var t = targets[arrived++];
            if (t != null && t.isActiveAndEnabled) SkillVfxPlayer.ImpactOn(vfx, t);
        }

        // angle now: start -> target 1 -> ... -> target n (one Hop each), then on to the end in Tail
        float ang;
        if (age < Hop * targets.Count)
        {
            int seg = Mathf.FloorToInt(age / Hop);
            ang = Mathf.Lerp(angles[seg], angles[seg + 1], (age - seg * Hop) / Hop);
        }
        else ang = Mathf.Lerp(angles[angles.Count - 2], angles[angles.Count - 1], Mathf.Clamp01((age - Hop * targets.Count) / Tail));
        float rad = ang * Mathf.Deg2Rad;
        var along = new Vector3(dir * Mathf.Cos(rad), Mathf.Sin(rad), 0f);

        // same proportions as RangedBeamAttack.DrawRay / PlaceOrb
        float w = width * alpha * pulse;
        Strip(beamGlow, along, w * 2.2f, GlowColor, alpha);
        Strip(beamCore, along, w * 0.8f, CoreColor, alpha);
        float os = orb * 1.1f * pulse * alpha;
        SkillVfxPlayer.Place(orbGlow, origin, os * 2.2f / SpriteSize(orbGlow), GlowColor, alpha);
        SkillVfxPlayer.Place(orbCore, origin, os / SpriteSize(orbCore), CoreColor, alpha);
        if (age < sweepEnd) Sparks(along);
    }

    static float SpriteSize(SpriteRenderer r) => r.sprite != null ? Mathf.Max(0.001f, r.sprite.bounds.size.x) : 1f;

    /// <summary>The strip from the fire point along the beam, whatever the sprite's pivot (the ranged beam's is at its left end).</summary>
    void Strip(SpriteRenderer r, Vector3 along, float w, Color c, float alpha)
    {
        var size = r.sprite != null ? r.sprite.bounds.size : Vector3.one;
        float pivot = r.sprite != null ? r.sprite.pivot.x / r.sprite.rect.width : 0.5f;
        r.transform.SetPositionAndRotation(origin + along * (length * pivot), Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg));
        r.transform.localScale = new Vector3(length / size.x, Mathf.Max(0.001f, w) / size.y, 1f);
        SkillVfxPlayer.SetColor(r, c, alpha);
    }

    /// <summary>Embers along the visible beam, through the ranged beam's own spark particles.</summary>
    void Sparks(Vector3 along)
    {
        if (source == null) return;
        var cam = Camera.main;
        float seen = cam != null && cam.orthographic ? Mathf.Min(length, cam.orthographicSize * cam.aspect * 2f) : length;
        var perp = new Vector3(-along.y, along.x, 0f);
        float s = width / 0.5f;   // spark sizes scale with the beam
        var ep = new ParticleSystem.EmitParams();
        for (int i = 0; i < 4; i++)
        {
            ep.position = origin + along * Random.Range(0f, seen) + perp * Random.Range(-0.5f, 0.5f) * width;
            ep.velocity = along * Random.Range(2f, 6f) * s + perp * Random.Range(-1.5f, 1.5f) * s;
            ep.startSize = Random.Range(0.05f, 0.14f) * s;
            ep.startLifetime = Random.Range(0.15f, 0.35f);
            ep.startColor = Random.value < 0.5f ? CoreColor : GlowColor;
            source.EmitSpark(ep);
        }
    }
}
