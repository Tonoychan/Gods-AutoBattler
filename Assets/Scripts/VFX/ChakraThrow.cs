using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A spinning chakra (a toothed golden disc) thrown from the caster's hand: it flies to the first target, bounces
/// on to the next, and the next (one hop every <see cref="Hop"/> seconds). Each target gets the skill's impact
/// burst as the disc reaches it; the battle applies that target's damage at the same moment.
/// Looks (picked in the VFX test bench, <see cref="Current"/>):
///   Disc      - straight hops with fading after-images.
///   Arc       - curved hops with a glowing trail.
///   Boomerang - straight hops, then it flies back to the caster's hand.
///   Blazing   - a bigger disc in a fiery halo, leaving sparks.
/// </summary>
public class ChakraThrow : MonoBehaviour
{
    public enum Look { Disc, Arc, Boomerang, Blazing }

    /// <summary>The look used in every battle.</summary>
    public static Look Current = Look.Boomerang;   // the user's pick (C)

    /// <summary>Seconds per hop (the battle waits this long between hits).</summary>
    public static float Hop => Current == Look.Arc ? 0.26f : 0.2f;

    const float ReturnTime = 0.25f;
    const float Fade = 0.15f;
    const int Ghosts = 4;

    readonly List<Vector3> points = new List<Vector3>();
    readonly List<HeroCombatant> targets = new List<HeroCombatant>();
    SpriteRenderer disc, halo;
    readonly SpriteRenderer[] ghosts = new SpriteRenderer[Ghosts];
    readonly List<(SpriteRenderer r, float born)> trail = new List<(SpriteRenderer, float)>();
    readonly Queue<(Vector3 pos, float angle)> history = new Queue<(Vector3, float)>();
    Look look;
    Color color;
    SkillVfx vfx;
    float hop, age, size, spin, nextTrail;
    int arrived;
    bool returns;

    static Sprite discSprite;

    public static void Play(HeroCombatant caster, IReadOnlyList<HeroCombatant> chain, Color color, SkillVfx vfx)
    {
        if (caster == null || chain == null || chain.Count == 0) return;
        SkillVfxPlayer.BuildAssets();
        var go = new GameObject("ChakraThrow");
        var c = go.AddComponent<ChakraThrow>();
        c.look = Current;
        c.color = c.look == Look.Blazing ? new Color(1f, 0.55f, 0.15f) : color;
        c.hop = Hop;
        c.vfx = vfx;
        c.returns = c.look == Look.Boomerang;

        var cb = SkillVfxPlayer.BoundsOf(caster);
        float dir = Mathf.Sign(chain[0].transform.position.x - caster.transform.position.x);
        c.points.Add(new Vector3(cb.center.x + dir * cb.extents.x * 0.4f, cb.min.y + cb.size.y * 0.6f, 0f));
        foreach (var t in chain)
        {
            if (t == null) continue;
            var b = SkillVfxPlayer.BoundsOf(t);
            c.points.Add(new Vector3(b.center.x, b.min.y + b.size.y * 0.55f, 0f));
            c.targets.Add(t);
        }
        c.size = cb.size.y * 0.38f * (c.look == Look.Blazing ? 1.35f : 1f) * (vfx != null ? vfx.size : 1f);

        int order = SkillVfxPlayer.Order + 3;
        c.halo = SkillVfxPlayer.MakeSprite(go.transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, c.color, order);
        if (c.look == Look.Disc || c.look == Look.Boomerang)
            for (int i = 0; i < Ghosts; i++)
                c.ghosts[i] = c.MakeDisc(go.transform, order + 1);
        c.disc = c.MakeDisc(go.transform, order + 2);
        c.LateUpdate();
        BattleVisuals.BusyFor(c.Total + Fade);
    }

    float Travel => hop * targets.Count;
    float Total => Travel + (returns ? ReturnTime : 0.05f);

    SpriteRenderer MakeDisc(Transform parent, int order)
    {
        var go = new GameObject("Chakra");
        go.transform.SetParent(parent, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = DiscSprite();
        r.sortingOrder = order;
        r.enabled = false;
        return r;
    }

    /// <summary>Where the disc is at time a, and whether it is still flying.</summary>
    Vector3 PositionAt(float a)
    {
        if (a >= Travel)
        {
            var last = points[points.Count - 1];
            if (!returns) return last;
            float k = Mathf.Clamp01((a - Travel) / ReturnTime);
            return Vector3.Lerp(last, points[0], k * k * (3f - 2f * k)) + Vector3.up * Mathf.Sin(k * Mathf.PI) * size * 0.8f;
        }
        int h = Mathf.Min(points.Count - 2, Mathf.FloorToInt(a / hop));
        float g = Mathf.Clamp01((a - h * hop) / hop);
        Vector3 p0 = points[h], p1 = points[h + 1];
        var p = Vector3.Lerp(p0, p1, g);
        if (look == Look.Arc)
        {
            // curved: up over the battlefield, more for longer hops
            float height = Mathf.Min(Vector3.Distance(p0, p1) * 0.3f, size * 3f);
            p += Vector3.up * Mathf.Sin(g * Mathf.PI) * height;
        }
        return p;
    }

    void LateUpdate()
    {
        age += Time.deltaTime;
        if (age >= Total + Fade) { Destroy(gameObject); return; }
        float alpha = age < Total ? 1f : 1f - (age - Total) / Fade;
        // pops in at the hand
        float grow = Mathf.Clamp01(age / 0.08f);

        // a hit on every target the disc has reached
        while (arrived < targets.Count && age >= hop * (arrived + 1))
        {
            var t = targets[arrived++];
            if (t != null && t.isActiveAndEnabled) SkillVfxPlayer.ImpactOn(vfx, t);
        }

        spin -= Time.deltaTime * 1500f;                       // spins hard (clockwise)
        var pos = PositionAt(age);
        disc.enabled = alpha > 0f;
        disc.transform.position = pos;
        disc.transform.rotation = Quaternion.Euler(0f, 0f, spin);
        disc.transform.localScale = Vector3.one * size * grow;
        disc.color = new Color(1f, 1f, 1f, alpha);
        float pulse = 0.85f + 0.15f * Mathf.Sin(age * 40f);
        SkillVfxPlayer.Place(halo, pos, size * (look == Look.Blazing ? 3.2f : 2.2f) * grow * pulse, color, (look == Look.Blazing ? 0.9f : 0.6f) * alpha);

        // after-images: where the disc was a few frames ago, fainter and fainter
        history.Enqueue((pos, spin));
        while (history.Count > Ghosts * 2 + 1) history.Dequeue();
        if (ghosts[0] != null)
        {
            var past = history.ToArray();
            for (int i = 0; i < Ghosts; i++)
            {
                int idx = past.Length - 1 - (i + 1) * 2;
                var gr = ghosts[i];
                gr.enabled = idx >= 0 && alpha > 0f;
                if (!gr.enabled) continue;
                gr.transform.position = past[idx].pos;
                gr.transform.rotation = Quaternion.Euler(0f, 0f, past[idx].angle);
                gr.transform.localScale = Vector3.one * size * grow * (1f - 0.12f * (i + 1));
                var c = Color.Lerp(Color.white, color, 0.5f);
                c.a = alpha * 0.45f * (1f - (i + 1) / (float)(Ghosts + 1));
                gr.color = c;
            }
        }

        // trail (arc: a glowing ribbon of dots; blazing: sparks that drift and fade)
        if ((look == Look.Arc || look == Look.Blazing) && age < Total && age >= nextTrail)
        {
            nextTrail = age + 0.012f;
            var r = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, color, SkillVfxPlayer.Order + 2);
            var jitter = look == Look.Blazing ? (Vector3)(Random.insideUnitCircle * size * 0.35f) : Vector3.zero;
            r.transform.position = pos + jitter;
            trail.Add((r, age));
        }
        float trailLife = look == Look.Blazing ? 0.3f : 0.22f;
        for (int i = trail.Count - 1; i >= 0; i--)
        {
            var (r, born) = trail[i];
            float k = (age - born) / trailLife;
            if (k >= 1f) { Destroy(r.gameObject); trail.RemoveAt(i); continue; }
            if (look == Look.Blazing) r.transform.position += Vector3.up * size * 1.2f * Time.deltaTime;
            float w = size * (look == Look.Blazing ? 0.9f : 1.1f) * (1f - k);
            var c = look == Look.Blazing ? Color.Lerp(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.3f, 0.05f), k) : color;
            SkillVfxPlayer.Place(r, r.transform.position, w, c, 0.7f * (1f - k) * alpha);
        }
    }

    // ---------------------------------------------------------------- the disc (drawn once, 1 unit across)

    static Sprite DiscSprite()
    {
        if (discSprite != null) return discSprite;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Chakra" };
        var px = new Color[n * n];
        var outline = new Color(0.35f, 0.16f, 0.02f);
        var gold = new Color(1f, 0.82f, 0.25f);
        var light = new Color(1f, 0.97f, 0.75f);
        var deep = new Color(0.9f, 0.5f, 0.08f);
        const int teeth = 10;
        float aa = 1.5f / n;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Atan2(v, u);
                // saw teeth: the rim's outer edge climbs, then drops (they point the way it spins)
                float saw = Mathf.Repeat(a / (2f * Mathf.PI) * teeth, 1f);
                float outer = 0.72f + 0.24f * saw;
                // 6 spokes between the hub and the rim
                float spokeAng = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, Mathf.Round(a * Mathf.Rad2Deg / 60f) * 60f)) * Mathf.Deg2Rad;
                bool spoke = r > 0.2f && r < 0.6f && spokeAng * r < 0.06f;
                bool rim = r > 0.52f && r < outer;
                bool hub = r < 0.22f;

                Color c = new Color(0, 0, 0, 0);
                if (rim || spoke || hub)
                {
                    c = gold;
                    if (rim) c = Color.Lerp(deep, gold, Mathf.InverseLerp(0.52f, 0.72f, r));          // darker inside the rim
                    if (rim && r > 0.6f && r < 0.66f) c = light;                                        // bright groove
                    if (hub) c = Color.Lerp(light, gold, r / 0.22f);
                    c.a = 1f;
                }
                // dark cartoon outline around every shape
                float edge = Mathf.Min(Mathf.Abs(r - outer), Mathf.Abs(r - 0.52f));
                bool nearShape = (rim && edge < 0.045f) || (hub && 0.22f - r < 0.04f) || (spoke && 0.06f - spokeAng * r < 0.025f);
                if (nearShape) c = new Color(outline.r, outline.g, outline.b, 1f);
                // soften the outermost edge
                if (rim) c.a *= Mathf.Clamp01((outer - r) / aa);
                px[y * n + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        discSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return discSprite;
    }
}
