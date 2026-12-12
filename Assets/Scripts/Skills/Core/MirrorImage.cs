using UnityEngine;

/// <summary>
/// A glowing copy of a hero that mirrors its animation frame by frame, offset so it strikes a different
/// target at the same moment as the hero (Mirror delivery, e.g. Ten-Armed Fury). It splits out of the
/// hero, follows every dash and swing, then merges back and fades when dismissed.
/// </summary>
public class MirrorImage : MonoBehaviour
{
    const float SplitTime = 0.18f;
    const float MergeTime = 0.25f;

    static Material additive;   // sprite texture comes from the SpriteRenderer, so one material serves every hero
    SpriteRenderer source, body, glow;
    Vector3 offset;
    Color tint;
    float age;
    float merge = -1f;

    /// <param name="offset">World offset from the hero: (this image's target) - (the hero's target).</param>
    public static MirrorImage Spawn(HeroCombatant caster, Vector3 offset, Color tint)
    {
        if (BattleVisuals.Quiet) return null;
        var src = caster != null && caster.Visual != null ? caster.Visual.GetComponent<SpriteRenderer>() : null;
        if (src == null) return null;
        var go = new GameObject(caster.name + "_Mirror");
        var m = go.AddComponent<MirrorImage>();
        m.source = src;
        m.offset = offset;
        m.tint = tint;

        // the sprite tinted with the skill color, plus an additive copy on top so it reads as energy
        m.body = go.AddComponent<SpriteRenderer>();
        m.body.sharedMaterial = src.sharedMaterial;
        SkillVfxPlayer.BuildAssets();
        var glowGo = new GameObject("Glow");
        glowGo.transform.SetParent(go.transform, false);
        m.glow = glowGo.AddComponent<SpriteRenderer>();
        if (additive == null && SkillVfxPlayer.GlowMat != null) additive = new Material(SkillVfxPlayer.GlowMat.shader) { name = "MirrorAdditive" };
        m.glow.sharedMaterial = additive != null ? additive : src.sharedMaterial;
        m.LateUpdate();
        return m;
    }

    /// <summary>Merge back into the hero and fade out.</summary>
    public void Dismiss() { if (merge < 0f) merge = 0f; }

    void LateUpdate()
    {
        if (source == null) { Destroy(gameObject); return; }
        age += Time.deltaTime;
        float split = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / SplitTime));
        float alpha = split;
        if (merge >= 0f)
        {
            merge += Time.deltaTime;
            float k = Mathf.Clamp01(merge / MergeTime);
            split *= 1f - k;
            alpha = 1f - k;
            if (k >= 1f) { Destroy(gameObject); return; }
        }

        var st = source.transform;
        transform.SetPositionAndRotation(st.position + offset * split, st.rotation);
        transform.localScale = st.lossyScale;
        foreach (var r in new[] { body, glow })
        {
            r.sprite = source.sprite;
            r.flipX = source.flipX;
            r.flipY = source.flipY;
        }
        body.sortingOrder = source.sortingOrder - 1;
        glow.sortingOrder = source.sortingOrder;

        var c = Color.Lerp(Color.white, tint, 0.55f);
        c.a = 0.75f * alpha;
        body.color = c;
        var g = tint;
        g.a = 0.45f * alpha * (0.85f + 0.15f * Mathf.Sin(age * 25f));
        glow.color = g;
    }
}
