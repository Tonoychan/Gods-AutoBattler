using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Set's Sandstorm (user's pick, 2026-12-31): a small whirlwind spins up on every target, sand streaks circling the body
/// (the far side behind it), then scatters. Soft sand puffs: the effect glow sprite on the normal sprite material, so it
/// reads as dust, not light. The hits land at <see cref="HitAt"/>. (A screen-wide dust storm was tried and dropped.)
/// </summary>
public class SandstormFx : MonoBehaviour
{
    public const float HitAt = 0.45f;
    const float WhirlTime = 1.1f;
    static readonly Color Sand = new Color(0.9f, 0.74f, 0.45f), Dust = new Color(0.62f, 0.47f, 0.27f);

    public static void Play(HeroCombatant caster, IReadOnlyList<HeroCombatant> targets)
    {
        if (BattleVisuals.Quiet || caster == null) return;
        SkillVfxPlayer.BuildAssets();
        var go = new GameObject("SkillVFX_Sandstorm");
        var fx = go.AddComponent<SandstormFx>();
        float dir = 1f;
        if (targets != null && targets.Count > 0 && targets[0] != null) dir = Mathf.Sign(targets[0].transform.position.x - caster.transform.position.x);
        if (targets != null)
            foreach (var t in targets) if (t != null) fx.StartCoroutine(BattleVisuals.Track(fx.Whirl(t, dir)));
        BattleVisuals.BusyFor(WhirlTime);
        Destroy(go, WhirlTime + 0.2f);
    }

    SpriteRenderer Puff(Color c, int order)
    {
        var r = new GameObject("Puff").AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform, false);
        r.sprite = SkillVfxPlayer.GlowSprite;   // default sprite material: alpha-blended dust
        r.sortingOrder = order;
        r.color = new Color(c.r, c.g, c.b, 0f);
        return r;
    }

    static float Size(SpriteRenderer r) => r.sprite != null ? Mathf.Max(0.001f, r.sprite.bounds.size.x) : 1f;

    // ------------------------------------------------------------------ whirlwind on one target

    IEnumerator Whirl(HeroCombatant t, float dir)
    {
        SkillVfxPlayer.Body(t, out var feet, out _, out float h);
        var body = t.Visual != null ? t.Visual.GetComponent<SpriteRenderer>() : null;
        int front = body != null ? body.sortingOrder + 1 : SkillVfxPlayer.Order, back = front - 2;
        const int N = 44;
        var puffs = new SpriteRenderer[N];
        var phase = new float[N]; var height = new float[N]; var size = new float[N];
        for (int i = 0; i < N; i++)
        {
            puffs[i] = Puff(i % 2 == 0 ? Dust : Sand, front);
            if (body != null) puffs[i].sortingLayerID = body.sortingLayerID;
            phase[i] = Random.value * Mathf.PI * 2f;
            height[i] = Mathf.Pow(i / (N - 1f), 0.85f);           // more puffs low down
            size[i] = Random.Range(0.75f, 1.25f);
        }
        float spin = 11f * dir;
        for (float a = 0f; a < WhirlTime; a += Time.deltaTime)
        {
            float grow = Mathf.Clamp01(a / 0.25f);                  // spins up from the feet
            float scatter = Mathf.Clamp01((a - (WhirlTime - 0.35f)) / 0.35f);
            for (int i = 0; i < N; i++)
            {
                float y = height[i] * h * 1.2f * grow;
                float radius = h * (0.06f + 0.3f * height[i] * height[i]) * (1f + scatter * 1.6f);   // funnel: narrow at the feet
                float ang = phase[i] + a * spin * (1.4f - height[i] * 0.5f);
                float sin = Mathf.Sin(ang);
                var p = feet + new Vector3(Mathf.Cos(ang) * radius, y + sin * radius * 0.22f + scatter * h * 0.25f, 0f);
                var r = puffs[i];
                r.transform.position = p;
                r.sortingOrder = sin < 0f ? front : back;           // the near half in front of the hero, the far half behind
                float s = h * (0.09f + 0.1f * height[i]) * size[i] * (1f + scatter * 0.6f);
                r.transform.localScale = new Vector3(s * 3.2f, s * 1.1f, 1f) / Size(r);   // flat streaks circling the body
                float alpha = grow * (1f - scatter) * (sin < 0f ? 1f : 0.75f);
                var c = r.color; c.a = alpha; r.color = c;
            }
            yield return null;
        }
        foreach (var r in puffs) if (r != null) Destroy(r.gameObject);
    }
}
