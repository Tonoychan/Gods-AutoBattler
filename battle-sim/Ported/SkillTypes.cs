using UnityEngine;

public enum SkillCategory { Unique, Equipable }
public enum SkillDelivery { Melee, Ranged, Instant, Mirror, WithAttack }
public enum EffectKind { Buff, Debuff }
public enum SkillType { None, Assault, Active, Passive, Command }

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

public interface IBattle
{
    int Round { get; }
    int CycleRound { get; }
    void GrantExtraAttack(HeroCombatant hero);
    IEnumerable<HeroCombatant> TeamOf(HeroCombatant hero);
    IEnumerable<HeroCombatant> EnemiesOf(HeroCombatant hero);
    HeroCombatant PickDefaultTarget(HeroCombatant attacker, IReadOnlyList<HeroCombatant> candidates);
    void Log(string line);
    string NameOf(HeroCombatant hero);
    HeroCombatant GuardOf(HeroCombatant target);
    bool HasLiveSummon(HeroCombatant owner, GameObject prefab);
    HeroCombatant? Summon(HeroCombatant owner, GameObject prefab, int maxHealth, int lifetimeRounds, Vector2 offset);
    /// <summary>Brings a fallen hero back at this HP; it can act again.</summary>
    void Revive(HeroCombatant hero, int health);
    /// <summary>Moves a hero to a free cell in its team's front column. False when it stands there already or none is free.</summary>
    bool PullForward(HeroCombatant hero);
}

public class SkillContext
{
    public IBattle Battle = null!;
    public HeroCombatant Caster = null!;
    public SkillDefinition? Skill;
    public HeroCombatant? TriggerSource;
    public HeroCombatant? AttackTarget;
    public SkillState? State;
    public Random? Rng;

    public readonly Dictionary<HeroCombatant, DamageResult> LastDamage = new();

    public string Name(HeroCombatant h) => Battle != null ? Battle.NameOf(h) : h.Hero.DisplayName;
    public void Log(string line) => Battle?.Log(line);
}