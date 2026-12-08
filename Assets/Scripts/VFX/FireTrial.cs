using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Agni Pariksha style protection on a hero (built in code):
///  Dome  - a see-through golden shield dome closes over the hero, flames dance around its base;
///  Lotus - a lotus of flame petals blooms open at the hero's feet;
///  Both  - the lotus blooms, then the dome closes over it.
/// The skill's impact prefab (optional, e.g. CFXR Fire) is used for the small flames around the dome's base.
/// Far-side pieces draw behind the hero, near-side pieces in front, all under any hero standing in front.
/// </summary>
public class FireTrial : MonoBehaviour
{
    public enum Look { Dome, Lotus, Both }
    public static Look Current = Look.Lotus;   // the user's pick (C)

    static readonly Color Gold = new Color(1f, 0.78f, 0.3f);
    static readonly Color Flame = new Color(1f, 0.45f, 0.08f);
    static readonly Color Hot = new Color(1f, 0.92f, 0.55f);
    static readonly Color Amber = new Color(1f, 0.62f, 0.12f);   // stays orange over the purple sky (deeper reds turn pink)

    static Sprite domeSprite;
    static Material domeMat;

    public static void Play(HeroCombatant target, SkillVfx vfx, Color color)
    {
        if (target == null || target.Visual == null) return;
        var go = new GameObject("SkillVFX_FireTrial");
        var ft = go.AddComponent<FireTrial>();
        ft.StartCoroutine(ft.Run(target, vfx));
    }

    // the hero's feet now: the effect follows the hero if it steps forward to attack
    Vector3 feet0, vis0;
    Transform vis;
    Vector3 feet => feet0 + (vis != null ? vis.position - vis0 : Vector3.zero);

    IEnumerator Run(HeroCombatant target, SkillVfx vfx)
    {
        var body = target.Visual.GetComponent<SpriteRenderer>();
        int order = body != null ? body.sortingOrder : 0;
        SkillVfxPlayer.Body(target, out feet0, out _, out float h);
        vis = target.Visual.transform; vis0 = vis.position;
        BuildAssets();

        var look = Current;
        if (look == Look.Both)
        {
            StartCoroutine(Lotus(h, order));
            yield return new WaitForSeconds(0.45f);
            yield return Dome(target, vfx, h, order);
        }
        else if (look == Look.Lotus) yield return Lotus(h, order);
        else yield return Dome(target, vfx, h, order);
        Destroy(gameObject, 1.2f);
    }

    // ---------------------------------------------------------------- dome

    IEnumerator Dome(HeroCombatant target, SkillVfx vfx, float h, int order)
    {
        float w = h * 1.35f, ht = h * 1.02f;
        var dome = Sprite(domeSprite, domeMat, order + 1);
        var flash = Sprite(SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, order + 1);
        var baseGlow = Sprite(SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, order - 1);

        // small flames around the dome's base, turning slowly (the prefab is the flame)
        const int N = 8;
        var flames = new List<(Transform t, Renderer[] rs, float phase)>();
        if (vfx != null && vfx.impactPrefab != null)
            for (int i = 0; i < N; i++)
            {
                var f = BattleFx.Spawn(vfx.impactPrefab, feet, h * vfx.impactPrefabSize, order + 1);
                if (f == null) continue;
                f.transform.SetParent(transform, true);
                var smoke = f.transform.Find("Smoke"); if (smoke != null) smoke.gameObject.SetActive(false);
                flames.Add((f.transform, f.GetComponentsInChildren<Renderer>(true), i * Mathf.PI * 2f / N));
            }

        const float close = 0.35f, hold = 0.7f, fade = 0.45f;
        bool ended = false;
        for (float t = 0f; t < close + hold + fade; t += Time.deltaTime)
        {
            if (target == null) break;
            float k = Mathf.Clamp01(t / close);
            float grow = 1f - (1f - k) * (1f - k) * (1f - k);
            float a = t < close + hold ? 1f : 1f - (t - close - hold) / fade;
            float shimmer = 0.85f + 0.15f * Mathf.Sin(t * 14f);

            // the dome rises out of the ground and closes over the hero
            dome.transform.position = feet;
            dome.transform.localScale = new Vector3(w * Mathf.Lerp(0.7f, 1f, grow), ht * grow, 1f);
            SkillVfxPlayer.SetColor(dome, Gold, 0.95f * a * shimmer);

            // a bright flash as it seals, and a warm glow on the ground
            float fl = t < close ? 0f : Mathf.Clamp01(1f - (t - close) / 0.3f);
            SkillVfxPlayer.Place(flash, feet + Vector3.up * ht * 0.55f, h * 1.1f, Hot, 0.55f * fl);
            baseGlow.transform.position = feet;
            baseGlow.transform.localScale = new Vector3(w * 1.3f, w * 0.3f, 1f);
            SkillVfxPlayer.SetColor(baseGlow, Flame, 0.6f * a);

            foreach (var f in flames)
            {
                if (f.t == null) continue;
                float ang = f.phase + t * 1.2f;
                f.t.position = feet + new Vector3(Mathf.Cos(ang) * w * 0.48f * grow, Mathf.Sin(ang) * w * 0.1f, 0f);
                int o = Mathf.Sin(ang) > 0f ? order - 1 : order + 1;   // far side behind the hero, near side in front
                foreach (var r in f.rs) if (r != null) r.sortingOrder = o;
            }
            if (!ended && t >= close + hold)
            {
                ended = true;
                foreach (var f in flames) if (f.t != null) BattleFx.EndLoopsAfter(f.t.gameObject, 0f);
            }
            yield return null;
        }
        Destroy(dome.gameObject); Destroy(flash.gameObject); Destroy(baseGlow.gameObject);
    }

    // ---------------------------------------------------------------- lotus

    IEnumerator Lotus(float h, int order)
    {
        // seen from the side: a back row of big petals (behind the hero) and a front row of small ones (in front)
        var back = new List<(SpriteRenderer r, float ang, float len)>();
        var front = new List<(SpriteRenderer r, float ang, float len)>();
        float[] backAngles = { -72f, -48f, -24f, 0f, 24f, 48f, 72f };
        float[] frontAngles = { -55f, -18f, 18f, 55f };
        foreach (float a in backAngles)
            back.Add((Sprite(SkillVfxPlayer.PetalSprite, SkillVfxPlayer.PetalMat, order - 1), a, h * (0.72f - Mathf.Abs(a) * 0.002f)));
        foreach (float a in frontAngles)
            front.Add((Sprite(SkillVfxPlayer.PetalSprite, SkillVfxPlayer.PetalMat, order + 1), a, h * 0.42f));
        var glow = Sprite(SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, order + 1);
        var core = Sprite(SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, order - 1);

        const float open = 0.45f, hold = 0.6f, fade = 0.45f;
        for (float t = 0f; t < open + hold + fade; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / open);
            float bloom = 1f - (1f - k) * (1f - k);
            float a = t < open + hold ? Mathf.Clamp01(t / 0.12f) : 1f - (t - open - hold) / fade;

            void Petal(SpriteRenderer r, float ang, float len, float spread, Color c, int i)
            {
                // petals start closed (upright bud) and fan out; each flickers like a flame
                float deg = ang * spread * bloom;
                float flick = 1f + 0.12f * Mathf.Sin(t * 22f + i * 1.7f);
                float l = len * (0.35f + 0.65f * bloom) * flick;
                var dir = Quaternion.Euler(0f, 0f, -deg) * Vector3.up;
                r.transform.position = feet + dir * l * 0.5f;
                r.transform.rotation = Quaternion.Euler(0f, 0f, -deg);
                r.transform.localScale = new Vector3(l * 0.7f, l, 1f);
                SkillVfxPlayer.SetColor(r, c, a);
            }
            for (int i = 0; i < back.Count; i++) Petal(back[i].r, back[i].ang, back[i].len, 1f, i % 2 == 0 ? Amber : Gold, i);
            for (int i = 0; i < front.Count; i++) Petal(front[i].r, front[i].ang, front[i].len, 1.1f, Hot, i + 10);

            glow.transform.position = feet + Vector3.up * h * 0.08f;
            glow.transform.localScale = new Vector3(h * 1.3f, h * 0.45f, 1f);
            SkillVfxPlayer.SetColor(glow, Flame, 0.55f * a);
            SkillVfxPlayer.Place(core, feet + Vector3.up * h * 0.12f, h * 0.5f * bloom, Hot, 0.7f * a);
            yield return null;
        }
        foreach (var p in back) Destroy(p.r.gameObject);
        foreach (var p in front) Destroy(p.r.gameObject);
        Destroy(glow.gameObject); Destroy(core.gameObject);
    }

    // ---------------------------------------------------------------- helpers

    SpriteRenderer Sprite(Sprite s, Material m, int order) => SkillVfxPlayer.MakeSprite(transform, s, m, Color.white, order);

    static void BuildAssets()
    {
        SkillVfxPlayer.BuildAssets();
        if (domeSprite != null) return;
        const int R = 128;
        var shader = Shader.Find("Custom/AdditiveSprite");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var tex = new Texture2D(R, R, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "VfxDome" };
        for (int y = 0; y < R; y++)
            for (int x = 0; x < R; x++)
            {
                // a half circle standing on its flat side: bright rim, faint glassy fill brighter toward the edge,
                // a highlight near the top and a bright band where it meets the ground
                float dx = (x + 0.5f) / R * 2f - 1f, dy = (y + 0.5f) / R;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = 0f;
                if (d <= 1f)
                {
                    float rim = (d - 0.94f) / 0.045f;
                    a = Mathf.Exp(-rim * rim) + 0.05f + 0.25f * Mathf.Pow(d, 4f);
                    float hx = (dx + 0.35f) / 0.18f, hy = (dy - 0.72f) / 0.08f;
                    a += 0.35f * Mathf.Exp(-(hx * hx + hy * hy));
                    a += 0.6f * Mathf.Exp(-(dy / 0.04f) * (dy / 0.04f)) * (1f - dx * dx);
                }
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(a)));
            }
        tex.Apply();
        domeMat = new Material(shader) { mainTexture = tex, name = "SkillVfx_Dome" };
        // 1 world unit wide and high, standing on its base (pivot at the bottom middle)
        domeSprite = UnityEngine.Sprite.Create(tex, new Rect(0, 0, R, R), new Vector2(0.5f, 0f), R, 0, SpriteMeshType.FullRect);
        domeSprite.name = "Dome";
    }
}
