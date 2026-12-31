using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Chain lightning (realistic look, user 2026-12-31): a dim leader creeps from the caster's hand (or the top of the screen
/// for a sky strike) to the first target, then the bolt fires as a bright white return stroke with a pale violet-blue
/// glow and haze, side forks that die quickly, and two fainter re-strikes in nearly the same shape. Then it jumps on to
/// the next target (one hop every <c>hop</c> seconds). Each target gets the skill's impact burst as the bolt reaches it;
/// the battle applies that target's damage at the same moment. A brief white flash lights the screen on each strike.
/// Built from line strokes (additive), no prefab needed.
/// </summary>
public class ChainLightning : MonoBehaviour
{
    const int Depth = 5;               // midpoint splits per hop: 2^5 + 1 = 33 points
    const float Hold = 0.2f;           // stays (dimly) after the last hit
    const float Fade = 0.22f;
    static readonly float[] Restrikes = { 0f, 0.07f, 0.15f };   // seconds after a hop lands: the stroke flashes again
    static readonly float[] RestrikePower = { 1f, 0.8f, 0.6f };
    static Material mat;
    static Sprite white;

    class Fork { public Vector3[] pts; public LineRenderer glow, core; }
    class Hop
    {
        public Vector3 from, to;
        public Vector3[] pts;
        public LineRenderer haze, glow, core;
        public readonly List<Fork> forks = new List<Fork>();
    }

    readonly List<HeroCombatant> targets = new List<HeroCombatant>();
    readonly List<Hop> hops = new List<Hop>();
    SpriteRenderer flash;
    Color glowColor;
    SkillVfx vfx;
    float hop, age, width;
    int arrived, lastStrobe = -1;

    public static void Play(HeroCombatant caster, IReadOnlyList<HeroCombatant> chain, Color color, float hop, SkillVfx vfx)
    {
        if (caster == null || chain == null || chain.Count == 0) return;
        if (mat == null)
        {
            var sh = Shader.Find("Custom/AdditiveSprite");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            mat = new Material(sh) { name = "Lightning" };
        }
        var go = new GameObject("ChainLightning");
        var c = go.AddComponent<ChainLightning>();
        c.glowColor = Color.Lerp(color, new Color(0.72f, 0.78f, 1f), 0.6f);   // real lightning: pale violet-blue, not cartoon blue
        c.hop = Mathf.Max(0.05f, hop);
        c.vfx = vfx;

        // start at the caster's hand: chest height, a little toward the first target
        // (sky strike: at the top of the screen, above the first target)
        var cb = SkillVfxPlayer.BoundsOf(caster);
        Vector3 from;
        var cam = Camera.main;
        if (vfx != null && vfx.skyStrike)
        {
            var fb = SkillVfxPlayer.BoundsOf(chain[0]);
            float top = cam != null && cam.orthographic ? cam.transform.position.y + cam.orthographicSize : fb.max.y + fb.size.y * 3f;
            from = new Vector3(fb.center.x + fb.size.y * 0.15f, top + 0.5f, 0f);
        }
        else
        {
            float dir = Mathf.Sign(chain[0].transform.position.x - caster.transform.position.x);
            from = new Vector3(cb.center.x + dir * cb.extents.x * 0.35f, cb.min.y + cb.size.y * 0.6f, 0f);
        }
        c.width = cb.size.y * 0.022f * (vfx != null ? Mathf.Max(0.5f, vfx.size / 0.5f) : 1f);
        foreach (var t in chain)
        {
            if (t == null) continue;
            var b = SkillVfxPlayer.BoundsOf(t);
            var to = new Vector3(b.center.x, b.min.y + b.size.y * 0.55f, 0f);
            c.hops.Add(c.MakeHop(from, to));
            c.targets.Add(t);
            from = to;
        }

        // the screen flash
        if (white == null) { var tex = Texture2D.whiteTexture; white = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width); }
        c.flash = new GameObject("Flash").AddComponent<SpriteRenderer>();
        c.flash.transform.SetParent(go.transform, false);
        c.flash.sprite = white;
        c.flash.sortingOrder = SkillVfxPlayer.Order + 10;
        c.flash.color = new Color(1f, 1f, 1f, 0f);
        if (cam != null && cam.orthographic)
        {
            c.flash.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 0f);
            c.flash.transform.localScale = new Vector3(cam.orthographicSize * cam.aspect * 2.2f, cam.orthographicSize * 2.2f, 1f);
        }

        c.LateUpdate();
        BattleVisuals.BusyFor(c.hop * c.targets.Count + Hold + Fade);
    }

    Hop MakeHop(Vector3 from, Vector3 to)
    {
        var h = new Hop { from = from, to = to };
        h.pts = Bolt(from, to, 0.22f, Depth);
        h.haze = Line(h.pts.Length, SkillVfxPlayer.Order + 1);
        h.glow = Line(h.pts.Length, SkillVfxPlayer.Order + 2);
        h.core = Line(h.pts.Length, SkillVfxPlayer.Order + 3);
        MakeForks(h);
        return h;
    }

    /// <summary>Side forks off the main stroke: shorter, thinner, angled away from it.</summary>
    void MakeForks(Hop h)
    {
        foreach (var f in h.forks) { Destroy(f.glow.gameObject); Destroy(f.core.gameObject); }
        h.forks.Clear();
        int n = Random.Range(2, 5);
        float len = Vector3.Distance(h.from, h.to);
        for (int i = 0; i < n; i++)
        {
            int at = Random.Range(h.pts.Length / 5, h.pts.Length * 4 / 5);
            var dir = (h.to - h.from).normalized;
            float turn = Random.Range(25f, 55f) * (Random.value < 0.5f ? -1f : 1f);
            var end = h.pts[at] + Quaternion.Euler(0f, 0f, turn) * dir * len * Random.Range(0.18f, 0.4f);
            var f = new Fork { pts = Bolt(h.pts[at], end, 0.2f, 4) };
            f.glow = Line(f.pts.Length, SkillVfxPlayer.Order + 2);
            f.core = Line(f.pts.Length, SkillVfxPlayer.Order + 3);
            h.forks.Add(f);
        }
    }

    /// <summary>A crooked path by midpoint displacement: each split pushes the middle sideways, less at each level.</summary>
    static Vector3[] Bolt(Vector3 a, Vector3 b, float rough, int depth)
    {
        int n = (1 << depth) + 1;
        var p = new Vector3[n];
        p[0] = a; p[n - 1] = b;
        var perp = new Vector3(-(b - a).y, (b - a).x, 0f).normalized;
        float amp = Vector3.Distance(a, b) * rough;
        for (int step = n - 1; step > 1; step /= 2, amp *= 0.62f)   // slow falloff: kinks at every scale, like a real channel
            for (int i = 0; i + step < n; i += step)
            {
                int m = i + step / 2;
                p[m] = (p[i] + p[i + step]) * 0.5f + perp * Random.Range(-amp, amp);
            }
        return p;
    }

    LineRenderer Line(int points, int order)
    {
        var lr = new GameObject("Stroke").AddComponent<LineRenderer>();
        lr.transform.SetParent(transform, false);
        lr.sharedMaterial = mat;
        lr.useWorldSpace = true;
        lr.positionCount = points;
        lr.numCornerVertices = 0; lr.numCapVertices = 1;   // sharp corners at the kinks
        lr.sortingOrder = order;
        lr.enabled = false;
        return lr;
    }

    void LateUpdate()
    {
        age += Time.deltaTime;
        float end = hop * targets.Count + Hold;
        if (age >= end + Fade) { Destroy(gameObject); return; }
        float fade = age < end ? 1f : 1f - (age - end) / Fade;

        // a hit on every target the bolt has reached
        while (arrived < targets.Count && age >= hop * (arrived + 1))
        {
            var t = targets[arrived++];
            if (t == null || !t.isActiveAndEnabled) continue;
            SkillVfxPlayer.ChainImpact(vfx, t);   // arcs and sparks, no round glow
            if (arrived == 1 && vfx != null && vfx.cameraShake) SkillVfxPlayer.ShakeCamera(0.22f, 0.07f);
        }

        float flashA = 0f;
        for (int h = 0; h < hops.Count; h++)
        {
            var hp = hops[h];
            float landed = age - hop * (h + 1);    // seconds since this hop's stroke fired (negative: leader still creeping)
            if (landed < -hop) { Show(hp, false); continue; }

            if (landed < 0f)
            {
                // the leader: a thin, dim stroke feeling its way along the path
                float grow = Mathf.Clamp01((landed + hop) / hop);
                int n = Mathf.Max(2, Mathf.CeilToInt(grow * (hp.pts.Length - 1)) + 1);
                Draw(hp.core, hp.pts, n, Color.white, 0.45f * fade, width * 0.5f);
                Draw(hp.glow, hp.pts, n, glowColor, 0.25f * fade, width * 2.5f);
                hp.haze.enabled = false;
                foreach (var f in hp.forks) f.glow.enabled = f.core.enabled = false;
                continue;
            }

            // the return stroke and its re-strikes: bright flashes that decay fast, nearly the same shape each time
            int strike = 0;
            for (int s = 0; s < Restrikes.Length; s++) if (landed >= Restrikes[s]) strike = s;
            if (h == 0 && strike != lastStrobe)
            {
                lastStrobe = strike;
                if (strike > 0) { hp.pts = Wiggle(hp.pts, width * 0.6f); MakeForks(hp); }
            }
            float since = landed - Restrikes[strike];
            float bright = Mathf.Lerp(0.35f, 1f, Mathf.Exp(-since / 0.035f)) * RestrikePower[strike] * fade;
            if (h == 0 && since < 0.1f) flashA = Mathf.Max(flashA, (vfx != null && vfx.skyStrike ? 0.3f : 0.16f) * RestrikePower[strike] * Mathf.Exp(-since / 0.03f));
            int all = hp.pts.Length;
            Draw(hp.haze, hp.pts, all, glowColor, 0.07f * bright, width * 6f);
            Draw(hp.glow, hp.pts, all, glowColor, 0.45f * bright, width * 2.4f);
            Draw(hp.core, hp.pts, all, Color.white, bright, width * (0.7f + 0.3f * bright));
            float forkA = Mathf.Clamp01(1f - since / 0.09f) * bright;   // forks die quickly after each strike
            foreach (var f in hp.forks)
            {
                Draw(f.glow, f.pts, f.pts.Length, glowColor, 0.4f * forkA, width * 2f);
                Draw(f.core, f.pts, f.pts.Length, Color.white, 0.85f * forkA, width * 0.55f);
            }
        }
        flash.color = new Color(1f, 1f, 1f, flashA);
    }

    /// <summary>The same stroke shifted a little (a re-strike follows the old channel, not a new path).</summary>
    static Vector3[] Wiggle(Vector3[] pts, float amount)
    {
        var p = (Vector3[])pts.Clone();
        for (int i = 1; i < p.Length - 1; i++) p[i] += (Vector3)(Random.insideUnitCircle * amount);
        return p;
    }

    static void Show(Hop h, bool on)
    {
        h.haze.enabled = h.glow.enabled = h.core.enabled = on;
        foreach (var f in h.forks) f.glow.enabled = f.core.enabled = on;
    }

    static void Draw(LineRenderer lr, Vector3[] pts, int n, Color c, float alpha, float w)
    {
        lr.enabled = alpha > 0.003f;
        if (!lr.enabled) return;
        lr.positionCount = n;
        for (int i = 0; i < n; i++) lr.SetPosition(i, pts[i]);
        c.a = Mathf.Clamp01(alpha);
        lr.startColor = lr.endColor = c;
        lr.widthMultiplier = w;
    }
}
