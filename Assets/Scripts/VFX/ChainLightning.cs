using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Chain lightning: a jagged bolt leaves the caster's hand, strikes the first target, then jumps on to the next,
/// and the next (one hop every <c>hop</c> seconds). Each target gets the skill's impact burst as the
/// bolt reaches it; the battle applies that target's damage at the same moment. The bolt flickers (re-jags)
/// while it lasts, then fades. Built from stretched glow sprites (additive), no prefab needed.
/// </summary>
public class ChainLightning : MonoBehaviour
{
    const int Jags = 9;               // sub-segments per hop
    const float Rejag = 0.045f;       // seconds between flickers
    const float Hold = 0.18f;         // stays after the last hit
    const float Fade = 0.22f;

    readonly List<Vector3> points = new List<Vector3>();
    readonly List<HeroCombatant> targets = new List<HeroCombatant>();
    readonly List<Vector3[]> jags = new List<Vector3[]>();
    readonly List<SpriteRenderer[]> glow = new List<SpriteRenderer[]>(), core = new List<SpriteRenderer[]>();
    SpriteRenderer spark;
    Color color;
    SkillVfx vfx;
    float hop, age, nextJag, width;
    int arrived;

    public static void Play(HeroCombatant caster, IReadOnlyList<HeroCombatant> chain, Color color, float hop, SkillVfx vfx)
    {
        if (caster == null || chain == null || chain.Count == 0) return;
        SkillVfxPlayer.BuildAssets();
        var go = new GameObject("ChainLightning");
        var c = go.AddComponent<ChainLightning>();
        c.color = color;
        c.hop = Mathf.Max(0.05f, hop);
        c.vfx = vfx;

        // start at the caster's hand: chest height, a little toward the first target
        // (sky strike: at the top of the screen, above the first target)
        var cb = SkillVfxPlayer.BoundsOf(caster);
        if (vfx != null && vfx.skyStrike)
        {
            var fb = SkillVfxPlayer.BoundsOf(chain[0]);
            var cam = Camera.main;
            float top = cam != null && cam.orthographic ? cam.transform.position.y + cam.orthographicSize : fb.max.y + fb.size.y * 3f;
            c.points.Add(new Vector3(fb.center.x + fb.size.y * 0.15f, top, 0f));
        }
        else
        {
            float dir = Mathf.Sign(chain[0].transform.position.x - caster.transform.position.x);
            c.points.Add(new Vector3(cb.center.x + dir * cb.extents.x * 0.35f, cb.min.y + cb.size.y * 0.6f, 0f));
        }
        c.width = cb.size.y * 0.05f * (vfx != null ? vfx.size : 1f);
        foreach (var t in chain)
        {
            if (t == null) continue;
            var b = SkillVfxPlayer.BoundsOf(t);
            c.points.Add(new Vector3(b.center.x, b.min.y + b.size.y * 0.55f, 0f));
            c.targets.Add(t);
        }
        for (int i = 1; i < c.points.Count; i++)
        {
            c.jags.Add(new Vector3[Jags + 1]);
            c.glow.Add(c.Segments(SkillVfxPlayer.Order + 1));
            c.core.Add(c.Segments(SkillVfxPlayer.Order + 2));
        }
        c.spark = SkillVfxPlayer.MakeSprite(go.transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, color, SkillVfxPlayer.Order + 3);
        c.Jag();
        c.LateUpdate();
        BattleVisuals.BusyFor(c.hop * c.targets.Count + Hold + Fade);
    }

    SpriteRenderer[] Segments(int order)
    {
        var r = new SpriteRenderer[Jags];
        for (int i = 0; i < Jags; i++)
            r[i] = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, Color.white, order);
        return r;
    }

    /// <summary>New random zigzags for every hop (the flicker).</summary>
    void Jag()
    {
        for (int h = 0; h < jags.Count; h++)
        {
            Vector3 a = points[h], b = points[h + 1];
            var d = b - a;
            var perp = new Vector3(-d.y, d.x, 0f).normalized;
            float amp = Mathf.Min(d.magnitude * 0.08f, width * 4f);
            var p = jags[h];
            for (int i = 0; i <= Jags; i++)
            {
                float t = i / (float)Jags;
                float off = (i == 0 || i == Jags) ? 0f : Random.Range(-1f, 1f) * amp * Mathf.Sin(t * Mathf.PI);
                p[i] = a + d * t + perp * off;
            }
        }
    }

    void LateUpdate()
    {
        age += Time.deltaTime;
        float end = hop * targets.Count + Hold;
        if (age >= end + Fade) { Destroy(gameObject); return; }
        if (age >= nextJag) { Jag(); nextJag = age + Rejag; }
        float alpha = age < end ? 1f : 1f - (age - end) / Fade;
        float flicker = 0.75f + 0.25f * Random.value;

        // a hit on every target the bolt has reached
        while (arrived < targets.Count && age >= hop * (arrived + 1))
        {
            var t = targets[arrived++];
            if (t == null || !t.isActiveAndEnabled) continue;
            SkillVfxPlayer.ChainImpact(vfx, t);   // arcs and sparks, no round glow
            if (arrived == 1 && vfx != null && vfx.skyStrike)
            {
                SkillVfxPlayer.Flash(t, Color.white);   // the bolt from the sky lands: white flash and ring
                if (vfx.cameraShake) SkillVfxPlayer.ShakeCamera(0.2f, 0.06f);
            }
        }

        for (int h = 0; h < jags.Count; h++)
        {
            // hop h grows from its start to its target during [h*hop, (h+1)*hop]
            float grow = Mathf.Clamp01((age - h * hop) / hop);
            var p = jags[h];
            for (int i = 0; i < Jags; i++)
            {
                float s0 = i / (float)Jags, s1 = (i + 1) / (float)Jags;
                bool on = grow > s0;
                glow[h][i].enabled = core[h][i].enabled = on;
                if (!on) continue;
                Vector3 a = p[i];
                Vector3 b = grow >= s1 ? p[i + 1] : Vector3.Lerp(p[i], p[i + 1], (grow - s0) / (s1 - s0));
                Stretch(glow[h][i], a, b, width * 3.2f, color, 0.55f * alpha * flicker);
                Stretch(core[h][i], a, b, width, Color.white, alpha * flicker);
            }
        }

        // a bright spark riding the bolt's head (at the caster's hand before it leaves)
        int hopNow = Mathf.Min(jags.Count - 1, Mathf.FloorToInt(age / hop));
        float g = Mathf.Clamp01((age - hopNow * hop) / hop);
        Vector3 head = age < end - Hold ? Vector3.Lerp(points[hopNow], points[hopNow + 1], g) : points[points.Count - 1];
        SkillVfxPlayer.Place(spark, head, width * 9f * flicker, color, alpha);
    }

    static void Stretch(SpriteRenderer r, Vector3 a, Vector3 b, float w, Color c, float alpha)
    {
        var d = b - a;
        float len = Mathf.Max(0.001f, d.magnitude);
        var size = r.sprite != null ? r.sprite.bounds.size : Vector3.one;
        r.transform.position = (a + b) * 0.5f;
        r.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        // a little longer than the segment so neighbours overlap into one line
        r.transform.localScale = new Vector3((len + w) / size.x, w / size.y, 1f);
        c.a = Mathf.Clamp01(alpha);
        r.color = c;
    }
}
