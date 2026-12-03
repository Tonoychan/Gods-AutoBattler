using System;
using UnityEngine;

public enum SkillVfxStyle
{
    [Tooltip("No extra effect.")] None,
    [Tooltip("Energy gathers on the caster, a shockwave rolls out across the battlefield and bursts on every target " +
             "(best for Instant skills that hit several enemies).")] Shockwave,
    [Tooltip("A lightning bolt jumps from the caster to the first target, then on to the next, and the next " +
             "(each target is hit as the bolt reaches it; best for Instant skills that hit several enemies).")] ChainLightning,
    [Tooltip("A spinning chakra flies from the caster to the first target, then bounces on to the next, and the next " +
             "(each target is hit as it arrives; best for Instant skills that hit several enemies).")] Chakra,
    [Tooltip("Ranged skills: the hero's ranged attack shoots a real arrow instead of the beam " +
             "(the hit lands when the arrow arrives).")] Arrow,
    [Tooltip("A big strike on every target at once: ground stomp, ring of fire, third-eye light pillars or a cosmic " +
             "burst (the look is AreaStrike.Current; best for Instant skills that hit all enemies).")] AreaStrike,
}

/// <summary>Optional visual effect of a skill, built in code (no prefab needed). Played by SkillVfxPlayer.</summary>
[Serializable]
public class SkillVfx
{
    public SkillVfxStyle style = SkillVfxStyle.None;
    [Tooltip("Main color of the effect. Alpha 0 = use the skill's color.")]
    public Color color = new Color(0f, 0f, 0f, 0f);
    [Tooltip("Size multiplier (1 = scaled to the caster's height).")]
    [Min(0.1f)] public float size = 1f;
    [Tooltip("Shake the camera when it hits.")]
    public bool cameraShake = true;
    [Tooltip("Optional particle prefab that also bursts on every target when the skill lands " +
             "(e.g. a Cartoon FX Remaster explosion, lightning or ice hit).")]
    public GameObject impactPrefab;
    [Tooltip("Size of the impact prefab, as a multiple of the target's height.")]
    [Min(0.05f)] public float impactPrefabSize = 0.4f;

    public bool Enabled => style != SkillVfxStyle.None || impactPrefab != null;
    public Color ColorFor(SkillDefinition skill) => color.a > 0f ? color : (skill != null ? skill.color : Color.white);
}
