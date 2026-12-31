using System.Collections;
using UnityEngine;

/// <summary>
/// A sword slash across a hero (built in code): a blade arc sweeps diagonally down across the body, leaving
/// a sharp tapered trail (white edge, coloured glow) that then thins and fades, like the cut of a blade.
/// Drawn just over the hero and under any hero standing in front of it.
/// </summary>
public class SlashSwipe : MonoBehaviour
{
    static Material mat;
    const int Points = 24;
    const float Sweep = 0.16f, Linger = 0.22f;

    /// <param name="angle">Degrees to turn the cut from its usual shoulder-to-hip diagonal.</param>
    /// <param name="length">Size of the cut (1 = through the whole body).</param>
    /// <param name="onTop">Drawn over every hero (a flurry), not just over its target.</param>
    public static void Play(HeroCombatant target, Color color, float delay = 0f, float angle = 0f, float length = 1f, bool onTop = false)
    {
        if (target == null || target.Visual == null) return;
        var go = new GameObject("SkillVFX_Slash");
        var s = go.AddComponent<SlashSwipe>();
        s.onTop = onTop;
        s.StartCoroutine(s.Run(target, color, delay, angle, length));
    }

    bool onTop;

    /// <summary>A flurry: several quick cuts at random angles all over the hero.</summary>
    public static void Flurry(HeroCombatant target, Color color, int cuts = 7, float gap = 0.05f)
    {
        for (int i = 0; i < cuts; i++)
            Play(target, color, i * gap, Random.Range(-80f, 80f) + (i % 2 == 0 ? 0f : 90f), Random.Range(0.65f, 1.05f), true);
    }

    LineRenderer Line(string name, int layer, int order)
    {
        var g = new GameObject(name);
        g.transform.SetParent(transform, false);
        var lr = g.AddComponent<LineRenderer>();
        lr.sharedMaterial = mat;
        lr.useWorldSpace = true;
        lr.numCapVertices = 2;
        lr.sortingLayerID = layer; lr.sortingOrder = order;
        return lr;
    }

    IEnumerator Run(HeroCombatant target, Color color, float delay, float angle, float length)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (target == null) { Destroy(gameObject); yield break; }
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            mat = new Material(shader) { name = "SlashSwipe" };
        }
        var body = target.Visual.GetComponent<SpriteRenderer>();
        int order = onTop ? SkillVfxPlayer.Order : (body != null ? body.sortingOrder : 0) + 1;
        int layer = body != null ? body.sortingLayerID : 0;
        SkillVfxPlayer.Body(target, out _, out var center, out float h);
        // cut from high on the attackers' side down to low on the far side
        // the attackers stand toward the middle of the field
        var cam = Camera.main;
        float side = cam != null && center.x > cam.transform.position.x ? -1f : 1f;

        var glow = Line("SlashGlow", layer, order);
        var core = Line("SlashCore", layer, order);
        // a diagonal cut through the whole body: from the shoulder on the attackers' side down to the far hip,
        // bowed a little like the path of a swung blade
        var turn = Quaternion.Euler(0f, 0f, angle);
        var start = center + turn * new Vector3(side * h * 0.4f, h * 0.42f, 0f) * length;
        var end = center + turn * new Vector3(-side * h * 0.4f, -h * 0.4f, 0f) * length;
        var bow = new Vector3(-(end - start).y, (end - start).x, 0f).normalized;
        if (bow.y < 0f) bow = -bow;
        var pts = new Vector3[Points];
        for (int i = 0; i < Points; i++)
        {
            float u = i / (Points - 1f);
            pts[i] = Vector3.Lerp(start, end, u) + bow * h * 0.08f * Mathf.Sin(u * Mathf.PI);
        }

        var bright = Color.Lerp(color, Color.white, 0.25f);
        for (float t = 0f; t < Sweep + Linger; t += Time.deltaTime)
        {
            // the head runs along the arc; the trail behind it is up to the whole arc long
            float head = Mathf.Clamp01(t / Sweep);
            head = 1f - (1f - head) * (1f - head);
            int n = Mathf.Max(2, Mathf.CeilToInt(head * (Points - 1)) + 1);
            float fade = t < Sweep ? 1f : 1f - (t - Sweep) / Linger;
            float thin = t < Sweep ? 1f : Mathf.Lerp(1f, 0.25f, (t - Sweep) / Linger);
            foreach (var lr in new[] { glow, core })
            {
                lr.positionCount = n;
                for (int i = 0; i < n; i++) lr.SetPosition(i, pts[i]);
            }
            // tapered: a fine tail, thickest just behind the head, a sharp tip
            var w = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0.15f));
            glow.widthCurve = w; core.widthCurve = w;
            float bold = onTop ? 1.3f : 1f;
            glow.widthMultiplier = h * 0.16f * thin * bold;
            core.widthMultiplier = h * 0.06f * thin * bold;
            glow.startColor = new Color(bright.r, bright.g, bright.b, 0f);
            glow.endColor = new Color(bright.r, bright.g, bright.b, 0.9f * fade);
            core.startColor = new Color(1f, 1f, 1f, 0f);
            core.endColor = new Color(1f, 1f, 1f, fade);
            yield return null;
        }
        Destroy(gameObject);
    }
}
