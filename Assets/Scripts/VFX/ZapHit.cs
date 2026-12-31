using UnityEngine;

/// <summary>
/// A lightning zap on a hero at the moment it is hit (built in code): a white flash and a few jagged bolts that
/// crackle out from the hit point across the body, flicker for a moment and are gone (nothing lingers).
/// Drawn just over the hero and under any hero standing in front of it.
/// </summary>
public class ZapHit : MonoBehaviour
{
    const int Bolts = 6, Jags = 7;   // bigger zap (user, 2026-12-31)
    const float Life = 0.34f, Rejag = 0.04f;

    readonly Vector3[][] ends = new Vector3[Bolts][];
    readonly Vector3[][] pts = new Vector3[Bolts][];
    readonly SpriteRenderer[][] glow = new SpriteRenderer[Bolts][], core = new SpriteRenderer[Bolts][];
    SpriteRenderer flash;
    Vector3 at;
    Color color;
    float h, width, age, nextJag;

    public static void Play(HeroCombatant target, Color color)
    {
        if (target == null || target.Visual == null) return;
        SkillVfxPlayer.BuildAssets();
        var body = target.Visual.GetComponent<SpriteRenderer>();
        int order = SkillVfxPlayer.Order;   // over every hero: a back-row target's zap stays visible
        int layer = body != null ? body.sortingLayerID : 0;
        SkillVfxPlayer.Body(target, out _, out var center, out float h);

        var go = new GameObject("SkillVFX_Zap");
        var z = go.AddComponent<ZapHit>();
        z.color = color;
        z.h = h;
        z.width = h * 0.05f;
        z.at = center + Vector3.up * h * 0.08f;
        for (int b = 0; b < Bolts; b++)
        {
            // each bolt shoots out from the hit point in its own direction, some longer than others
            float a = (b * 360f / Bolts + Random.Range(-30f, 30f)) * Mathf.Deg2Rad;
            float len = h * Random.Range(0.45f, 0.7f);
            z.ends[b] = new[] { z.at, z.at + new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 1.2f, 0f) * len };
            z.pts[b] = new Vector3[Jags + 1];
            z.glow[b] = z.Segments(layer, order);
            z.core[b] = z.Segments(layer, order);
        }
        z.flash = SkillVfxPlayer.MakeSprite(go.transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, color, order);
        z.flash.sortingLayerID = layer;
        z.Jag();
        z.LateUpdate();
    }

    SpriteRenderer[] Segments(int layer, int order)
    {
        var r = new SpriteRenderer[Jags];
        for (int i = 0; i < Jags; i++)
        {
            r[i] = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, Color.white, order);
            r[i].sortingLayerID = layer;
        }
        return r;
    }

    void Jag()
    {
        for (int b = 0; b < Bolts; b++)
        {
            Vector3 a = ends[b][0], e = ends[b][1];
            var d = e - a;
            var perp = new Vector3(-d.y, d.x, 0f).normalized;
            for (int i = 0; i <= Jags; i++)
            {
                float t = i / (float)Jags;
                float off = i == 0 ? 0f : Random.Range(-1f, 1f) * h * 0.05f;
                pts[b][i] = a + d * t + perp * off;
            }
        }
    }

    void LateUpdate()
    {
        age += Time.deltaTime;
        if (age >= Life) { Destroy(gameObject); return; }
        if (age >= nextJag) { Jag(); nextJag = age + Rejag; }
        float k = age / Life;
        float alpha = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
        float flicker = 0.7f + 0.3f * Random.value;
        // the bolts shoot out fast, then just crackle in place
        float grow = Mathf.Clamp01(age / 0.06f);

        for (int b = 0; b < Bolts; b++)
            for (int i = 0; i < Jags; i++)
            {
                float s0 = i / (float)Jags, s1 = (i + 1) / (float)Jags;
                bool on = grow > s0;
                glow[b][i].enabled = core[b][i].enabled = on;
                if (!on) continue;
                Vector3 p0 = pts[b][i];
                Vector3 p1 = grow >= s1 ? pts[b][i + 1] : Vector3.Lerp(p0, pts[b][i + 1], (grow - s0) / (s1 - s0));
                float taper = 1f - s0 * 0.6f;   // thinner toward the tips
                Stretch(glow[b][i], p0, p1, width * 3.6f * taper, color, 0.8f * alpha * flicker);
                Stretch(core[b][i], p0, p1, width * taper, Color.white, alpha * flicker);
            }

        // a bright flash at the hit point, gone almost at once
        SkillVfxPlayer.Place(flash, at, h * 0.75f * (1f + k), color, Mathf.Clamp01(1f - k * 2.5f));
    }

    static void Stretch(SpriteRenderer r, Vector3 a, Vector3 b, float w, Color c, float alpha)
    {
        var d = b - a;
        float len = Mathf.Max(0.001f, d.magnitude);
        var size = r.sprite != null ? r.sprite.bounds.size : Vector3.one;
        r.transform.position = (a + b) * 0.5f;
        r.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        r.transform.localScale = new Vector3((len + w) / size.x, w / size.y, 1f);
        c.a = Mathf.Clamp01(alpha);
        r.color = c;
    }
}
