using System.Collections;
using UnityEngine;

/// <summary>
/// A spear thrust through a hero (built in code): a sharp, spear-tipped streak drives straight through the chest
/// from the attacker's side and out the back. A puncture ring flares where it goes in, and short shards spray out
/// where it comes through; then the streak thins and fades. Drawn over every hero.
/// </summary>
public class ThrustPierce : MonoBehaviour
{
    static Material lineMat;
    const float Drive = 0.16f, Linger = 0.55f;   // slower and longer: easy to see (user, 2026-12-31)
    const int StreakPoints = 16;

    public static void Play(HeroCombatant target, HeroCombatant attacker, Color color, float delay = 0f)
    {
        if (target == null || target.Visual == null) return;
        SkillVfxPlayer.BuildAssets();
        var go = new GameObject("SkillVFX_Thrust");
        var s = go.AddComponent<ThrustPierce>();
        s.StartCoroutine(s.Run(target, attacker, color, delay));
    }

    LineRenderer Line(string name, int layer, int order)
    {
        var g = new GameObject(name);
        g.transform.SetParent(transform, false);
        var lr = g.AddComponent<LineRenderer>();
        lr.sharedMaterial = lineMat;
        lr.useWorldSpace = true;
        lr.numCapVertices = 0;
        lr.positionCount = 2;
        lr.sortingLayerID = layer; lr.sortingOrder = order;
        return lr;
    }

    SpriteRenderer Sprite(Sprite s, Material m, int layer, int order)
    {
        var r = SkillVfxPlayer.MakeSprite(transform, s, m, Color.clear, order);
        r.sortingLayerID = layer;
        return r;
    }

    IEnumerator Run(HeroCombatant target, HeroCombatant attacker, Color color, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (target == null) { Destroy(gameObject); yield break; }
        if (lineMat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            lineMat = new Material(shader) { name = "ThrustPierce" };
        }
        var body = target.Visual.GetComponent<SpriteRenderer>();
        int order = SkillVfxPlayer.Order;   // over every hero, so a back-row target's spear stays visible
        int layer = body != null ? body.sortingLayerID : 0;
        SkillVfxPlayer.Body(target, out _, out var center, out float h);

        // the thrust comes from the attacker's side (or from the middle of the field)
        float dir;
        if (attacker != null && attacker != target) dir = Mathf.Sign(center.x - attacker.transform.position.x);
        else { var cam = Camera.main; dir = cam != null && center.x > cam.transform.position.x ? 1f : -1f; }
        if (dir == 0f) dir = 1f;
        var fwd = new Vector3(dir, 0f, 0f);

        var chest = center + Vector3.up * h * 0.08f;
        var entry = chest - fwd * h * 0.22f;
        var from = chest - fwd * h * 1.0f;      // the streak starts out in front of the body
        var exit = chest + fwd * h * 0.25f;
        var to = chest + fwd * h * 1.1f;        // and drives out the back

        var outline = Line("ThrustOutline", layer, order - 1);   // dark edge: reads on any background
        var glow = Line("ThrustGlow", layer, order);
        var core = Line("ThrustCore", layer, order + 1);
        var ring = Sprite(SkillVfxPlayer.RingSprite, SkillVfxPlayer.RingMat, layer, order + 1);
        var puncture = Sprite(SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, layer, order + 2);

        // shards that spray out the back as the tip comes through
        const int Shards = 8;
        var shards = new LineRenderer[Shards];
        var shardDir = new Vector3[Shards];
        for (int i = 0; i < Shards; i++)
        {
            shards[i] = Line("ThrustShard", layer, order + 1);
            float a = Random.Range(-38f, 38f) * Mathf.Deg2Rad;
            shardDir[i] = new Vector3(Mathf.Cos(a) * dir, Mathf.Sin(a), 0f);
            shards[i].widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f));
        }

        var bright = Color.Lerp(color, Color.white, 0.08f);
        var edge = Color.Lerp(color, Color.white, 0.65f);    // the hot core: near white, tinted with the color
        // a spear: a thin shaft that swells into a sharp head at the tip
        var spear = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.68f, 0.45f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f));
        glow.widthCurve = spear; core.widthCurve = spear; outline.widthCurve = spear;
        bool through = false;
        float throughAt = 0f;

        for (float t = 0f; t < Drive + Linger; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / Drive);
            k = 1f - (1f - k) * (1f - k) * (1f - k);              // a hard, fast drive that eases at the end
            var tip = Vector3.Lerp(from, to, k);
            float len = Mathf.Min(h * 1.5f, (tip - from).magnitude);
            var tail = tip - fwd * len;
            float fade = t < Drive ? 1f : 1f - (t - Drive) / Linger;
            float thin = t < Drive ? 1f : Mathf.Lerp(1f, 0.45f, (t - Drive) / Linger);

            // many points along the streak: a line renderer only takes its width (the spear shape) at its points
            outline.positionCount = glow.positionCount = core.positionCount = StreakPoints;
            for (int i = 0; i < StreakPoints; i++)
            {
                var p = Vector3.Lerp(tail, tip, i / (StreakPoints - 1f));
                outline.SetPosition(i, p); glow.SetPosition(i, p); core.SetPosition(i, p);
            }
            glow.widthMultiplier = h * 0.34f * thin;
            core.widthMultiplier = h * 0.14f * thin;
            outline.widthMultiplier = h * 0.20f * thin;
            outline.startColor = new Color(0.05f, 0.05f, 0.12f, 0f);
            outline.endColor = new Color(0.05f, 0.05f, 0.12f, 0.85f * fade);
            glow.startColor = new Color(bright.r, bright.g, bright.b, 0.15f * fade);
            glow.endColor = new Color(bright.r, bright.g, bright.b, fade);
            core.startColor = new Color(edge.r, edge.g, edge.b, 0f);
            core.endColor = new Color(edge.r, edge.g, edge.b, fade);

            // the puncture: a flash and a ring flaring where the tip goes in (seen edge-on: tall and narrow)
            float passed = Vector3.Dot(tip - entry, fwd);
            if (passed > 0f)
            {
                float pk = Mathf.Clamp01(passed / (h * 0.5f) + Mathf.Max(0f, t - Drive) / Linger);
                ring.transform.position = entry;
                ring.transform.localScale = new Vector3(h * Mathf.Lerp(0.12f, 0.3f, pk), h * Mathf.Lerp(0.25f, 0.75f, pk), 1f);
                ring.color = new Color(bright.r, bright.g, bright.b, 0.95f * (1f - pk));
                puncture.transform.position = entry;
                puncture.transform.localScale = Vector3.one * h * Mathf.Lerp(0.45f, 0.25f, pk);
                puncture.color = new Color(edge.r, edge.g, edge.b, 0.9f * (1f - pk));
            }

            // shards burst out the back once the tip is through
            if (!through && Vector3.Dot(tip - exit, fwd) > 0f) { through = true; throughAt = t; }
            for (int i = 0; i < Shards; i++)
            {
                shards[i].enabled = through;
                if (!through) continue;
                float sk = Mathf.Clamp01((t - throughAt) / 0.22f);
                var a = exit + shardDir[i] * h * Mathf.Lerp(0.05f, 0.7f, sk);
                var b = a + shardDir[i] * h * 0.16f * (1f - sk);
                shards[i].SetPosition(0, a); shards[i].SetPosition(1, b);
                shards[i].widthMultiplier = h * 0.05f * (1f - sk);
                shards[i].startColor = new Color(bright.r, bright.g, bright.b, 0.9f * (1f - sk));
                shards[i].endColor = new Color(edge.r, edge.g, edge.b, 1f - sk);
            }
            yield return null;
        }
        Destroy(gameObject);
    }
}
