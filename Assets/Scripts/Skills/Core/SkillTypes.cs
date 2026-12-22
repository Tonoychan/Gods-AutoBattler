using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Which slot a skill can be equipped in.</summary>
public enum SkillCategory
{
    /// <summary>The hero's signature skill (slot 1).</summary>
    Unique,
    /// <summary>Can go in either of the two equip slots (slots 2 and 3).</summary>
    Equipable,
}

/// <summary>How the skill is shown: dash-in swing, the beam, or no movement at all.</summary>
public enum SkillDelivery
{
    [Tooltip("Dash to the first target and swing (Attack animation). Hits on the Strike frame.")] Melee,
    [Tooltip("Fire the beam at the first target (RangedAttack animation). Hits on impact.")] Ranged,
    [Tooltip("No movement: the skill name pops up and it takes effect at once (buffs, heals, auras).")] Instant,
    [Tooltip("The hero splits into mirror images and strikes every target at once (one image per extra target). " +
             "On Attack skills strike together with the normal attack.")] Mirror,
    [Tooltip("On Attack skills: lands on the same hit as the normal attack, no mirror images (e.g. Cleave cutting the enemies next to the target). " +
             "Fired any other way it dashes and swings like Melee.")] WithAttack,
}

public enum EffectKind { Buff, Debuff }

/// <summary>How an equipable skill behaves (Battle rules sheet). Used for grouping and filtering.</summary>
public enum SkillType
{
    [Tooltip("Not set (unique skills).")] None,
    [Tooltip("Chance to trigger after the hero's normal attack.")] Assault,
    [Tooltip("Chance to trigger on the hero's turn, before its attack.")] Active,
    [Tooltip("Always on, or on a condition. Affects only the hero itself.")] Passive,
    [Tooltip("Team-wide, on set rounds or conditions.")] Command,
}

/// <summary>
/// Name and help text for a skill part (trigger, action, effect component) in the Skill Creator's
/// "Add" menus. Put it on any new class; it shows up in the tool automatically.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class SkillPartAttribute : Attribute
{
    public readonly string MenuName;
    public readonly string Tooltip;
    public SkillPartAttribute(string menuName, string tooltip = "")
    {
        MenuName = menuName;
        Tooltip = tooltip;
    }
}

/// <summary>What skills and effects can ask of the battle they are in.</summary>
public interface IBattle
{
    int Round { get; }
    /// <summary>Round within the current 10-round cycle (1..10). Command skills use this.</summary>
    int CycleRound { get; }
    /// <summary>The hero makes one extra normal attack right after the current turn (Rally).</summary>
    void GrantExtraAttack(HeroCombatant hero);
    /// <summary>Living and dead members of the hero's own team (including the hero).</summary>
    IEnumerable<HeroCombatant> TeamOf(HeroCombatant hero);
    /// <summary>Living and dead members of the opposing team.</summary>
    IEnumerable<HeroCombatant> EnemiesOf(HeroCombatant hero);
    /// <summary>The battle's default target choice (its Target Rule) among these candidates.</summary>
    HeroCombatant PickDefaultTarget(HeroCombatant attacker, IReadOnlyList<HeroCombatant> candidates);
    void Log(string line);
    /// <summary>Hero name colored by team, for log lines.</summary>
    string NameOf(HeroCombatant hero);
    /// <summary>The living unit guarding this hero (it takes single-target hits for it), or the hero itself.</summary>
    HeroCombatant GuardOf(HeroCombatant target);

    /// <summary>True while the owner has a living summon made from this prefab.</summary>
    bool HasLiveSummon(HeroCombatant owner, GameObject prefab);
    /// <summary>Spawns a summon for the owner's team next to it. It vanishes after lifetimeRounds (0 = never) or when killed.</summary>
    HeroCombatant Summon(HeroCombatant owner, GameObject prefab, int maxHealth, int lifetimeRounds, Vector2 offset);
    /// <summary>Brings a fallen hero back at this HP; it can act again.</summary>
    void Revive(HeroCombatant hero, int health);
    /// <summary>Moves a hero to a free cell in its team's front column. False when it stands there already or none is free.</summary>
    bool PullForward(HeroCombatant hero);
}

/// <summary>Everything an action needs while a skill is being used.</summary>
public class SkillContext
{
    public IBattle Battle;
    public HeroCombatant Caster;
    public SkillDefinition Skill;
    /// <summary>The hero that set the trigger off (e.g. the ally whose health dropped), or null.</summary>
    public HeroCombatant TriggerSource;
    /// <summary>For skills that fire on an attack: the enemy the hero just attacked, or null.</summary>
    public HeroCombatant AttackTarget;
    /// <summary>The skill's per-battle state (memory for once-only actions). Can be null in tools.</summary>
    public SkillState State;
    public System.Random Rng;

    /// <summary>Damage the last DamageAction dealt to each target (0 when dodged); lets later actions react.</summary>
    public readonly Dictionary<HeroCombatant, DamageResult> LastDamage = new Dictionary<HeroCombatant, DamageResult>();

    public string Name(HeroCombatant h) => Battle != null ? Battle.NameOf(h) : h.Hero.DisplayName;
    public void Log(string line) => Battle?.Log(line);
}
