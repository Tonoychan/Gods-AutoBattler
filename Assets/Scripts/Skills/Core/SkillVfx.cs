#nullable disable   // also compiled by battle-sim (nullable on there); Unity code has no null annotations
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
    [Tooltip("Fire protection on each target: a golden shield dome, a lotus of flame petals at the feet, or both " +
             "(the look is FireTrial.Current; the impact prefab, e.g. CFXR Fire, is the small flames around the dome).")] FireTrial,
    [Tooltip("A steel shield pops up over each target, cracks and splits into two halves that tumble away " +
             "(for armour-breaking skills).")] ArmourBreak,
    [Tooltip("A sword slash swipes across each target (with the impact prefab, e.g. the melee hit burst; " +
             "for Instant skills that cut extra enemies, e.g. Cleave).")] Slash,
    [Tooltip("A lightning zap on each target as it is hit: a flash and jagged bolts crackling over the body for a " +
             "moment, nothing left behind (e.g. Spark Touch).")] Zap,
    [Tooltip("The ground shatters under the targets: a short rumble, then a fissure tears open along the row, cracks burst " +
             "out from under each target, rocks fly and dust billows (Instant skills; e.g. Earthshaker).")] EarthShatter,
    [Tooltip("Each target's outline glows in the effect color and fades (a soft, clean look for heals and blessings; " +
             "with the impact prefab, that also bursts on them).")] OutlineGlow,
    [Tooltip("A flaming meteor streaks down onto each target, trailing fire and smoke, its shadow growing at their feet; " +
             "it lands with a flash, a ground ring, embers and a shake, and the impact prefab bursts (Instant skills; e.g. Meteor Fall).")] Meteor,
    [Tooltip("A spear-tipped streak drives straight through each target's chest from the attacker's side and out the back: " +
             "a puncture ring where it goes in, shards spraying out behind (with the impact prefab; e.g. Piercing Spear).")] Thrust,
    [Tooltip("Skills set off by a hero falling: its soul flies from the fallen hero into the caster, and/or the caster's outline " +
             "flares (the look is SoulWisp.Current); the skill's effects land when the soul arrives (e.g. Toll of the Dead).")] SoulDrain,
    [Tooltip("Wings fold around each target for a moment, and/or its outline flares (the look is WingWrap.Current; " +
             "with the impact prefab, that bursts too; e.g. Wings of Isis).")] WingWrap,
    [Tooltip("Rain falls over the whole battlefield, on both teams, and the impact prefab (e.g. water droplets) bursts on each target " +
             "(e.g. Tidal Wave).")] FieldRain,
    [Tooltip("A jade feathered serpent uncoils from the caster and glides through every target; the hits land as it passes " +
             "(SerpentSwoop; e.g. Feathered Gale).")] Serpent,
    [Tooltip("One straight beam of fire from the caster's fire point across the whole battlefield, pivoting from above the top " +
             "target down past the lowest; each target is hit as the beam crosses it (SunBeam; e.g. Solar Flare).")] SunBeam,
    [Tooltip("A small sand whirlwind spins up on every target and scatters; the impact prefab bursts as it strikes " +
             "(SandstormFx; e.g. Sandstorm).")] Sandstorm,
    [Tooltip("A copy of the caster pops up beside each target in a puff (the impact prefab), strikes once with the caster's " +
             "own Attack animation and vanishes in another puff (ClonePop; e.g. Seventy-Two Transformations).")] ClonePop,
    [Tooltip("A flurry of quick sword cuts at random angles all over each target (SlashSwipe.Flurry; e.g. Storm Blade).")] SlashFlurry,
    [Tooltip("Golden hieroglyphs float up around each target and fade while its outline glows (HieroglyphFx; e.g. Scribe's Insight).")] Hieroglyphs,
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
    [Tooltip("Ranged skills: color of the hero's beam for this skill. Alpha 0 = the hero's normal beam.")]
    public Color beamColor = new Color(0f, 0f, 0f, 0f);
    [Tooltip("Ranged skills: beam thickness and orb size for this skill (1 = the hero's normal beam).")]
    [Min(0.1f)] public float beamSize = 1f;
    [Tooltip("Ranged skills that hit several enemies: the beam splits, one beam to every target.")]
    public bool beamEveryTarget;
    [Tooltip("Chain Lightning: the first bolt drops from the sky onto the first target (white flash), instead of leaving the caster's hand.")]
    public bool skyStrike;
    [Tooltip("The impact prefab is drawn over every hero (e.g. a 'WHAM!' text), not under heroes standing in front of the target.")]
    public bool impactOnTop;
    [Tooltip("Melee skills: the hero dashes past the target, strikes it from behind, then runs home (e.g. Assassinate).")]
    public bool fromBehind;
    [Tooltip("Shockwave: the wave rolls only from the caster toward the targets (a sunburst at the enemy row), not all around.")]
    public bool towardTargets;
    [Tooltip("Shockwave: the ground slam at the caster's feet takes the effect colour (e.g. blue water for Tidal Wave) instead of its own.")]
    public bool tintSlam;
    public bool HasBeamLook => beamColor.a > 0f || !Mathf.Approximately(beamSize, 1f);
    public bool Enabled => style != SkillVfxStyle.None || impactPrefab != null;
    public Color ColorFor(SkillDefinition skill) => color.a > 0f ? color : (skill != null ? skill.color : Color.white);
}
