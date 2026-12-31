using UnityEngine;

/// <summary>
/// A glow that hugs a hero's sprite: a soft colored outline around the body (copies of the current frame,
/// filled with the color and offset in 8 directions behind the hero) plus a flash of light over the body.
/// Follows every animation frame, dash and flip, pulses while it lasts, then fades.
/// Play with <see cref="Play"/>; used by cleanses and anything that wants a "lit up" hero.
/// </summary>
public class SpriteGlow : MonoBehaviour
{
    const string MaterialPath = "SpriteSilhouette";   // Resources/SpriteSilhouette.mat
    static Material material;
    static readonly Vector2[] Dirs =
    {
        new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1),
        new Vector2(0.71f, 0.71f), new Vector2(-0.71f, 0.71f), new Vector2(0.71f, -0.71f), new Vector2(-0.71f, -0.71f),
    };

    SpriteRenderer source, overlay;
    SpriteRenderer[] inner, outer;
    Color color;
    float duration, age, width;
    /// <summary>While true the glow stays lit (pulsing); set false and it fades out.</summary>
    public bool Held;

    /// <param name="duration">Seconds the outline stays (fades in and out within it).</param>
    /// <param name="widthFraction">Outline thickness as a fraction of the hero's height.</param>
    public static SpriteGlow Play(HeroCombatant hero, Color color, float duration = 1.1f, float widthFraction = 0.012f)
    {
        var src = hero != null && hero.Visual != null ? hero.Visual.GetComponent<SpriteRenderer>() : null;
        if (src == null || src.sprite == null) return null;
        if (material == null)
        {
            material = Resources.Load<Material>(MaterialPath);
            if (material == null)
            {
                var shader = Shader.Find("Custom/SpriteSilhouette");
                if (shader != null) material = new Material(shader) { name = "SpriteSilhouette (runtime)" };
            }
            if (material == null) return null;
        }

        var go = new GameObject(hero.name + "_Glow");
        var g = go.AddComponent<SpriteGlow>();
        g.source = src;
        g.color = color;
        g.duration = Mathf.Max(0.2f, duration);
        g.width = src.bounds.size.y * widthFraction;
        g.inner = g.MakeRing("Outline");
        g.outer = g.MakeRing("Halo");
        g.overlay = g.MakeRenderer("Overlay");
        BattleVisuals.BusyFor(g.duration);
        g.LateUpdate();
        return g;
    }

    SpriteRenderer[] MakeRing(string name)
    {
        var ring = new SpriteRenderer[Dirs.Length];
        for (int i = 0; i < Dirs.Length; i++) ring[i] = MakeRenderer(name);
        return ring;
    }

    SpriteRenderer MakeRenderer(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sharedMaterial = material;
        return r;
    }

    void LateUpdate()
    {
        if (source == null || !source.gameObject.activeInHierarchy) { Destroy(gameObject); return; }
        age += Time.deltaTime;
        if (Held) age = Mathf.Min(age, duration * 0.5f);   // hold at full strength
        if (age >= duration) { Destroy(gameObject); return; }

        // fade in fast, hold with a pulse, fade out
        float k = age / duration;
        float env = Mathf.Clamp01(age / 0.12f) * Mathf.Clamp01((1f - k) / 0.35f);
        float pulse = 0.8f + 0.2f * Mathf.Sin(age * 14f);

        var st = source.transform;
        transform.SetPositionAndRotation(st.position, st.rotation);
        transform.localScale = st.lossyScale;
        var toLocal = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(st.lossyScale.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(st.lossyScale.y)), 1f);

        for (int i = 0; i < Dirs.Length; i++)
        {
            Place(inner[i], Dirs[i] * width, toLocal, source.sortingOrder - 1, env * pulse * 0.9f);
            Place(outer[i], Dirs[i] * width * 2.4f, toLocal, source.sortingOrder - 2, env * pulse * 0.35f);
        }
        // light over the body: strong at first, settles to a faint sheen
        float flash = Mathf.Clamp01(1f - age / 0.45f);
        Place(overlay, Vector2.zero, toLocal, source.sortingOrder + 1, env * (0.1f + 0.35f * flash));
    }

    void Place(SpriteRenderer r, Vector2 worldOffset, Vector3 toLocal, int order, float alpha)
    {
        r.sprite = source.sprite;
        r.flipX = source.flipX;
        r.flipY = source.flipY;
        r.sortingLayerID = source.sortingLayerID;
        r.sortingOrder = order;
        r.transform.localPosition = new Vector3(worldOffset.x * toLocal.x, worldOffset.y * toLocal.y, 0f);
        var c = color;
        c.a = Mathf.Clamp01(alpha);
        r.color = c;
    }
}
