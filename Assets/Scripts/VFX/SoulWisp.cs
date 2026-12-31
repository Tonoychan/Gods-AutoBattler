using System.Collections;
using UnityEngine;

/// <summary>
/// Soul Drain look (e.g. Hades's Toll of the Dead): a glowing soul wisp with a fading trail rises from the hero that
/// fell, arcs across the field and sinks into the caster, and/or the caster's outline flares when it lands.
/// <see cref="Play"/> returns the seconds until the soul arrives, so the skill's effects land with it.
/// </summary>
public class SoulWisp : MonoBehaviour
{
    public enum Look { Wisp, Flare, Both }
    /// <summary>The look used in every battle (the VFX bench switches it).</summary>
    public static Look Current = Look.Both;   // user pick C, 2026-12-30

    const float Rise = 0.2f, Fly = 0.55f;
    const int TrailCount = 14;

    public static float Play(HeroCombatant from, HeroCombatant to, Color color)
    {
        if (BattleVisuals.Quiet || to == null) return 0f;
        bool wisp = Current != Look.Flare && from != null;
        if (!wisp)
        {
            SpriteGlow.Play(to, color);
            return 0.1f;
        }
        SkillVfxPlayer.BuildAssets();
        var go = new GameObject("SkillVFX_SoulWisp");
        var w = go.AddComponent<SoulWisp>();
        w.StartCoroutine(BattleVisuals.Track(w.Run(from, to, color, Current == Look.Both)));
        return Rise + Fly;
    }

    IEnumerator Run(HeroCombatant from, HeroCombatant to, Color color, bool flare)
    {
        SkillVfxPlayer.Body(from, out _, out var start, out float h);
        Color bright = SkillVfxPlayer.Bright(color), core = Color.Lerp(color, Color.white, 0.75f);
        var glow = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, bright, SkillVfxPlayer.Order + 1);
        var heart = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, core, SkillVfxPlayer.Order + 2);
        var trail = new SpriteRenderer[TrailCount];
        var past = new Vector3[TrailCount];
        for (int i = 0; i < TrailCount; i++) trail[i] = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, bright, SkillVfxPlayer.Order);
        float size = h * 0.7f;
        Vector3 top = start + Vector3.up * h * 0.35f, pos = start;
        for (int i = 0; i < TrailCount; i++) past[i] = start;

        void Draw(float alpha)
        {
            float flicker = 1f + 0.12f * Mathf.Sin(Time.time * 30f);
            SkillVfxPlayer.Place(glow, pos, size * flicker, bright, alpha);
            SkillVfxPlayer.Place(heart, pos, size * 0.35f, core, alpha);
            for (int i = TrailCount - 1; i > 0; i--) past[i] = Vector3.Lerp(past[i], past[i - 1], 0.45f);   // a longer tail
            past[0] = pos;
            for (int i = 0; i < TrailCount; i++)
            {
                float k = 1f - (i + 1f) / (TrailCount + 1f);
                SkillVfxPlayer.Place(trail[i], past[i], size * (0.3f + 0.6f * k), bright, 0.8f * k * alpha);
            }
        }

        // the soul leaves the body and rises a little
        for (float t = 0f; t < Rise; t += Time.deltaTime)
        {
            pos = Vector3.Lerp(start, top, Mathf.SmoothStep(0f, 1f, t / Rise));
            Draw(Mathf.Clamp01(t / 0.1f));
            yield return null;
        }
        // then arcs over to the caster (it may have moved: aim at where it is now)
        for (float t = 0f; t < Fly; t += Time.deltaTime)
        {
            SkillVfxPlayer.Body(to, out _, out var end, out float th);
            float k = Mathf.SmoothStep(0f, 1f, t / Fly);
            var peak = (top + end) * 0.5f + Vector3.up * Mathf.Max(h, th) * 0.45f;
            pos = Vector3.Lerp(Vector3.Lerp(top, peak, k), Vector3.Lerp(peak, end, k), k);
            Draw(1f);
            yield return null;
        }
        if (flare) SpriteGlow.Play(to, color);
        // it sinks in: a quick swell and fade where it landed
        for (float t = 0f; t < 0.18f; t += Time.deltaTime)
        {
            float k = t / 0.18f;
            size = h * 0.7f * (1f + 0.6f * k);
            Draw(1f - k);
            yield return null;
        }
        Destroy(gameObject);
    }
}
