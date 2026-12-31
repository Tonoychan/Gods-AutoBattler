using System.Collections;
using UnityEngine;

/// <summary>
/// Wing Wrap look (e.g. Isis's Wings of Isis): two feathered wings open behind the hero's shoulders, sweep in and fold
/// around it for a moment, then fade; and/or the hero's outline flares in the skill's colour.
/// </summary>
public class WingWrap : MonoBehaviour
{
    public enum Look { Wings, Flare, Both }
    /// <summary>The look used in every battle (the VFX bench switches it).</summary>
    public static Look Current = Look.Flare;   // user pick B, 2026-12-30 (the wings stay on the bench to compare)

    static Sprite wingSprite;
    static Material solid;   // alpha-blended: solid feathers that read over glows (an additive wing washes out)
    const float Open = 0.18f, Sweep = 0.3f, Hold = 0.2f, Fade = 0.3f;

    public static void Play(HeroCombatant hero, Color color)
    {
        if (BattleVisuals.Quiet || hero == null) return;
        if (Current != Look.Wings) SpriteGlow.Play(hero, color);
        if (Current == Look.Flare) return;
        SkillVfxPlayer.BuildAssets();
        var go = new GameObject("SkillVFX_WingWrap");
        var w = go.AddComponent<WingWrap>();
        w.StartCoroutine(BattleVisuals.Track(w.Run(hero, color)));
    }

    IEnumerator Run(HeroCombatant hero, Color color)
    {
        var gold = new Color(1f, 0.84f, 0.4f);
        var heroSprite = hero.Visual != null ? hero.Visual.GetComponent<SpriteRenderer>() : null;
        // behind the hero (over any hero behind it), like the shield's cells: the wings frame it, never cover it
        int order = heroSprite != null ? heroSprite.sortingOrder - 1 : SkillVfxPlayer.Order;
        // per side: a gold edge just behind a teal wing
        var wings = new SpriteRenderer[2];
        var edges = new SpriteRenderer[2];
        for (int i = 0; i < 2; i++)
        {
            edges[i] = MakeWing(gold, order);
            wings[i] = MakeWing(color, order);
        }

        for (float t = 0f, total = Open + Sweep + Hold + Fade; t < total; t += Time.deltaTime)
        {
            SkillVfxPlayer.Body(hero, out var feet, out var center, out float h);
            Vector3 shoulder = feet + Vector3.up * h * 0.5f;
            float size = h * 0.85f;
            // angle of the wing from straight up: spread out wide, then swept in to wrap the body
            float spread;
            float alpha = 1f;
            const float Wide = 80f, Wrapped = 8f;   // spread wide out to the sides, then swept up close around the body
            if (t < Open) { float k = t / Open; spread = Wide; alpha = k; }
            else if (t < Open + Sweep) { float k = Mathf.SmoothStep(0f, 1f, (t - Open) / Sweep); spread = Mathf.Lerp(Wide, Wrapped, k); }
            else if (t < Open + Sweep + Hold) spread = Wrapped;
            else { float k = (t - Open - Sweep - Hold) / Fade; spread = Wrapped; alpha = 1f - k; }
            float fold = Mathf.InverseLerp(Wide, Wrapped, spread);   // 0 open .. 1 wrapped: a little narrower as it closes
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var pos = shoulder + Vector3.right * side * h * 0.12f;
                var rot = Quaternion.Euler(0f, 0f, -side * spread);
                var scale = new Vector3(side * size * (1f - 0.2f * fold), size, 1f);
                Set(edges[i], pos, rot, scale * 1.08f, gold, alpha);
                Set(wings[i], pos + Vector3.back * 0.01f, rot, scale, Color.Lerp(color, Color.white, 0.25f), 0.95f * alpha);   // same order: nearer the camera, so over its edge
            }
            yield return null;
        }
        Destroy(gameObject);
    }

    SpriteRenderer MakeWing(Color c, int order)
    {
        var r = new GameObject("Wing").AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform, false);
        r.sprite = WingSprite();
        if (solid == null) solid = new Material(Shader.Find("Sprites/Default")) { name = "WingSolid" };
        r.sharedMaterial = solid;
        r.sortingOrder = order;
        r.color = c;
        return r;
    }

    static void Set(SpriteRenderer r, Vector3 pos, Quaternion rot, Vector3 scale, Color c, float alpha)
    {
        r.transform.SetPositionAndRotation(pos, rot);
        r.transform.localScale = scale;
        SkillVfxPlayer.SetColor(r, c, alpha);
    }

    /// <summary>A wing 1 unit tall, its root at the pivot (bottom left), feathers fanning up and out to the right.</summary>
    static Sprite WingSprite()
    {
        if (wingSprite != null) return wingSprite;
        const int N = 128;
        var px = new Color[N * N];
        // five long feathers: angle from the root (degrees from straight up, toward +x) and length
        float[] ang = { 8f, 24f, 40f, 56f, 72f }, len = { 1f, 0.94f, 0.84f, 0.72f, 0.58f };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N, v = (y + 0.5f) / N, a = 0f;
                for (int f = 0; f < ang.Length; f++)
                {
                    float rad = ang[f] * Mathf.Deg2Rad;
                    float along = u * Mathf.Sin(rad) + v * Mathf.Cos(rad);          // distance along the feather
                    float across = Mathf.Abs(u * Mathf.Cos(rad) - v * Mathf.Sin(rad));
                    float k = along / len[f];
                    if (k < 0f || k > 1f) continue;
                    float width = 0.11f * Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) + 0.03f;   // tapers at both ends
                    a = Mathf.Max(a, Mathf.Clamp01((width - across) / 0.012f));
                }
                // the solid shoulder part where the feathers meet
                float root = Mathf.Sqrt(u * u + v * v);
                if (root < 0.32f) a = Mathf.Max(a, Mathf.Clamp01((0.32f - root) / 0.02f));
                px[y * N + x] = new Color(1f, 1f, 1f, a);
            }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Wing" };
        tex.SetPixels(px);
        tex.Apply();
        wingSprite = Sprite.Create(tex, new Rect(0, 0, N, N), Vector2.zero, N);
        return wingSprite;
    }
}
