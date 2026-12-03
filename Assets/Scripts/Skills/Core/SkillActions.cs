using System;
using System.Linq;
using UnityEngine;

/// <summary>
/// One thing a skill does to each of its targets. A skill runs its actions in order, per target.
/// Add a new action by deriving from this class (give it a [SkillPart] name); the Skill Creator lists it.
/// </summary>
[Serializable]
public abstract class SkillAction
{
    public abstract string Describe();
    public abstract void Execute(SkillContext ctx, HeroCombatant target);

    /// <summary>False = the skill can't be used right now (e.g. its summon is already out); it then doesn't trigger.</summary>
    public virtual bool CanExecute(SkillContext ctx) => true;

    /// <summary>True for actions that deal damage (used up 'next attack' effects like a guaranteed crit).</summary>
    public virtual bool DealsDamage => false;
}

/// <summary>Where a number comes from: a stat of the caster, the target's max health, or a flat value.</summary>
public enum ValueSource
{
    [Tooltip("multiplier x one of the caster's stats")] CasterStat,
    [Tooltip("percent of the target's max HP")] TargetMaxHealth,
    [Tooltip("percent of the caster's max HP")] CasterMaxHealth,
    [Tooltip("just the flat amount")] Flat,
}

/// <summary>A scalable amount: (source x multiplier) + flat. Shared by damage, heals and effects.</summary>
[Serializable]
public class SkillAmount
{
    public ValueSource source = ValueSource.CasterStat;
    [Tooltip("Caster stat used when Source = Caster Stat.")]
    public HeroStatType stat = HeroStatType.Attack;
    [Tooltip("Caster Stat: times the stat (1.5 = 150%).  Max Health sources: percent (10 = 10%).")]
    public float multiplier = 1f;
    [Tooltip("Added on top.")]
    public int flat;

    public SkillAmount() { }
    public SkillAmount(ValueSource source, HeroStatType stat, float multiplier, int flat = 0)
    {
        this.source = source;
        this.stat = stat;
        this.multiplier = multiplier;
        this.flat = flat;
    }

    public float Evaluate(HeroStats casterStats, int casterMaxHealth, int targetMaxHealth)
    {
        float v = source switch
        {
            ValueSource.CasterStat => casterStats.Get(stat) * multiplier,
            ValueSource.TargetMaxHealth => targetMaxHealth * multiplier / 100f,
            ValueSource.CasterMaxHealth => casterMaxHealth * multiplier / 100f,
            _ => 0f,
        };
        return Mathf.Max(0f, v + flat);
    }

    public float Evaluate(HeroCombatant caster, HeroCombatant target) =>
        Evaluate(caster.Hero.Stats, caster.Health.Max, target.Health.Max);

    public string Describe()
    {
        string core = source switch
        {
            ValueSource.CasterStat => $"{multiplier * 100f:0.#}% {Short(stat)}",
            ValueSource.TargetMaxHealth => $"{multiplier:0.#}% of target max HP",
            ValueSource.CasterMaxHealth => $"{multiplier:0.#}% of caster max HP",
            _ => "",
        };
        if (flat != 0) core = string.IsNullOrEmpty(core) ? flat.ToString() : $"{core} + {flat}";
        return string.IsNullOrEmpty(core) ? "0" : core;
    }

    public static string Short(HeroStatType s) => s switch
    {
        HeroStatType.Attack => "ATK",
        HeroStatType.Defense => "DEF",
        HeroStatType.Speed => "SPD",
        HeroStatType.Armour => "ARM",
        HeroStatType.Intelligence => "INT",
        _ => "LUK",
    };
}

// ------------------------------------------------------------------------------------------------

[Serializable, SkillPart("Deal Damage", "Damages the target. Uses dodge, defense/armour and crits like a normal attack (each can be switched off).")]
public class DamageAction : SkillAction
{
    public DamageType damageType = DamageType.Physical;
    public SkillAmount amount = new SkillAmount(ValueSource.CasterStat, HeroStatType.Attack, 1.5f);
    public bool canDodge = true;
    public bool canCrit = true;
    [Tooltip("Extra damage against targets at or below this % of max HP (0 = off).")]
    [Range(0, 100)] public float bonusIfTargetBelowPercent;
    [Tooltip("How much extra, in % (50 = +50% damage).")]
    public float bonusPercent = 50f;
    [Tooltip("Share of the target's armour ignored (30 = ignores 30%).")]
    [Range(0, 100)] public float armourPenetrationPercent;
    [Tooltip("Chance to strike the same target again with the same damage (e.g. Meteor Fall).")]
    [Range(0, 100)] public float strikeAgainChancePercent;

    public override bool DealsDamage => true;

    public override string Describe() =>
        $"Deal {amount.Describe()} {damageType.ToString().ToLower()} damage" +
        (bonusIfTargetBelowPercent > 0f ? $", +{bonusPercent:0.#}% to targets below {bonusIfTargetBelowPercent:0.#}% HP" : "") +
        (armourPenetrationPercent > 0f ? $", ignores {armourPenetrationPercent:0.#}% armour" : "") +
        (strikeAgainChancePercent > 0f ? $", {strikeAgainChancePercent:0.#}% chance to strike again" : "");

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        Strike(ctx, target);
        if (strikeAgainChancePercent <= 0f || target.Health.IsDead) return;
        float roll = ctx.Rng != null ? (float)ctx.Rng.NextDouble() : UnityEngine.Random.value;
        if (roll * 100f >= strikeAgainChancePercent) return;
        ctx.Log($"    <color=#ffd27a>…and strikes again!</color>");
        ctx.Caster.ShowCallout("Again!", ctx.Skill != null ? ctx.Skill.color : Color.white);
        if (ctx.Skill != null && ctx.Skill.vfx != null && ctx.Skill.vfx.Enabled)
            SkillVfxPlayer.PlayImpacts(ctx.Skill.vfx, ctx.Skill.vfx.ColorFor(ctx.Skill), new[] { target }, ctx.Caster);
        Strike(ctx, target);
    }

    void Strike(SkillContext ctx, HeroCombatant target)
    {
        if (target.Health.IsDead) return;
        float raw = amount.Evaluate(ctx.Caster, target);
        if (bonusIfTargetBelowPercent > 0f && target.Health.Normalized * 100f <= bonusIfTargetBelowPercent) raw *= 1f + bonusPercent / 100f;
        var spec = new HitSpec
        {
            type = damageType, canDodge = canDodge, canCrit = canCrit, rng = ctx.Rng,
            armourPenetration = armourPenetrationPercent / 100f,
            onApplied = r => { ctx.LastDamage[target] = r; Combat.LogDamage(ctx.Battle, target, r); },
        };
        Combat.Hit(ctx.Battle, ctx.Caster, target, raw, spec);
    }
}

[Serializable, SkillPart("Heal", "Restores health to the target (never above max).")]
public class HealAction : SkillAction
{
    public SkillAmount amount = new SkillAmount(ValueSource.CasterStat, HeroStatType.Intelligence, 2f);

    public override string Describe() => $"Heal {amount.Describe()}";

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (target.Health.IsDead) return;
        int healed = target.Health.Heal(Mathf.RoundToInt(amount.Evaluate(ctx.Caster, target)));
        float mult = target.Effects != null ? target.Effects.HealingMultiplier : 1f;
        string reduced = mult < 0.999f ? $" <color=#ff8080>(healing {(mult - 1f) * 100f:0.#}%)</color>" : "";
        ctx.Log($"    {ctx.Name(target)} heals <color=#66ff77><b>{healed}</b></color>{reduced} " +
                $"<color=#9aa4b5>({target.Health.Current}/{target.Health.Max} HP)</color>");
    }
}

[Serializable, SkillPart("Apply Status Effect", "Puts a buff or debuff on the target for some rounds (burn, poison, stun, stat up/down...). " +
                                                "Re-applying refreshes the duration.")]
public class ApplyEffectAction : SkillAction
{
    public StatusEffectDefinition effect;
    [Tooltip("Rounds it lasts. 0 = the effect's default duration.")]
    [Min(0)] public int durationRounds;
    [Range(0, 100)] public float chancePercent = 100f;
    [Tooltip("Skip if this skill's damage on the target was dodged (or there was no damage before this action).")]
    public bool onlyIfDamageLanded;

    public override string Describe()
    {
        string name = effect != null ? effect.DisplayName : "(no effect)";
        int d = durationRounds > 0 ? durationRounds : effect != null ? effect.defaultDuration : 0;
        string chance = chancePercent < 100f ? $"{chancePercent:0.#}% chance to apply" : "Apply";
        string len = effect != null && effect.lastsWholeFight ? "for the rest of the cycle" : $"for {d} round{(d == 1 ? "" : "s")}";
        return $"{chance} {name} {len}{(onlyIfDamageLanded ? " if the hit lands" : "")}";
    }

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (effect == null || target.Health.IsDead || target.Effects == null) return;
        if (onlyIfDamageLanded && (!ctx.LastDamage.TryGetValue(target, out var hit) || hit.dodged)) return;
        float roll = ctx.Rng != null ? (float)ctx.Rng.NextDouble() : UnityEngine.Random.value;
        if (roll * 100f >= chancePercent) { ctx.Log($"    {effect.ColoredName} didn't take on {ctx.Name(target)}"); return; }

        int rounds = durationRounds > 0 ? durationRounds : effect.defaultDuration;
        var outcome = target.Effects.TryApply(effect, rounds, ctx.Caster, ctx.Rng);
        if (outcome == HeroStatusEffects.ApplyOutcome.Resisted)
        {
            ctx.Log($"    {ctx.Name(target)} <color=#e0e0ff>resists</color> {effect.ColoredName}!");
            target.ShowCallout("Resisted!", new Color(0.85f, 0.85f, 1f));
            return;
        }
        if (outcome == HeroStatusEffects.ApplyOutcome.Immune)
        {
            ctx.Log($"    {ctx.Name(target)} is <color=#e0e0ff>immune</color> to {effect.ColoredName}");
            target.ShowCallout("Immune", new Color(0.85f, 0.85f, 1f));
            return;
        }
        if (outcome == HeroStatusEffects.ApplyOutcome.Failed) return;
        bool refreshed = outcome == HeroStatusEffects.ApplyOutcome.Refreshed;
        var inst = target.Effects.Get(effect);
        SkillVfxPlayer.EffectApplied(target, effect);
        string len = effect.lastsWholeFight ? "" : $" <color=#9aa4b5>({rounds} round{(rounds == 1 ? "" : "s")})</color>";
        string stacks = effect.maxStacks > 1 && inst != null ? $" <color=#ffe680>x{inst.Stacks}</color>" : "";
        ctx.Log(refreshed ? $"    {ctx.Name(target)}'s {effect.ColoredName}{stacks} {(effect.maxStacks > 1 ? "stacks" : "is refreshed")}{len}"
                          : $"    {ctx.Name(target)} gets {effect.ColoredName}{stacks}{len}");
    }
}

[Serializable, SkillPart("Remove Effects", "Cleanses debuffs (or strips buffs) from the target.")]
public class RemoveEffectsAction : SkillAction
{
    public EffectKind kind = EffectKind.Debuff;
    [Tooltip("How many to remove, newest first (0 = all).")]
    [Min(0)] public int count;
    [Tooltip("Don't use the skill when none of its targets has anything to remove.")]
    public bool onlyIfSomethingToRemove = true;

    public override string Describe() => $"Remove {(count == 0 ? "all" : count.ToString())} {kind.ToString().ToLower()}{(count == 1 ? "" : "s")}";

    public override bool CanExecute(SkillContext ctx)
    {
        if (!onlyIfSomethingToRemove || ctx.Skill == null || ctx.Skill.targeting == null) return true;
        var t = ctx.Skill.targeting;
        var pool = t.side == TargetSide.Self ? new[] { ctx.Caster }
                 : t.side == TargetSide.Enemies ? ctx.Battle.EnemiesOf(ctx.Caster) : ctx.Battle.TeamOf(ctx.Caster);
        return pool.Any(h => h != null && !h.Health.IsDead && h.Effects != null &&
                             h.Effects.Active.Any(e => e.Definition.kind == kind && e.Definition.removable));
    }

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (target.Health.IsDead || target.Effects == null) return;
        int removed = target.Effects.RemoveKind(kind, count);
        if (removed > 0) SkillVfxPlayer.Cleanse(target);
        if (removed > 0) ctx.Log($"    {ctx.Name(target)} loses {removed} {kind.ToString().ToLower()}{(removed == 1 ? "" : "s")}");
    }
}

[Serializable, SkillPart("Shield", "Gives the target shield points that soak damage before health. Shields add up and last until broken.")]
public class ShieldAction : SkillAction
{
    public SkillAmount amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, 20f);

    public override string Describe() => $"Shield for {amount.Describe()}";

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (target.Health.IsDead) return;
        int value = Mathf.RoundToInt(amount.Evaluate(ctx.Caster, target));
        target.Health.AddShield(value);
        ctx.Log($"    {ctx.Name(target)} gains a <color=#9fd8ff><b>{value}</b> shield</color>");
    }
}

[Serializable, SkillPart("Summon", "Spawns a unit (a hero prefab) on the caster's team, in front of its front line. Summons don't take turns, " +
                                   "don't count for winning, and vanish after their lifetime or when killed. Target: Self.")]
public class SummonAction : SkillAction
{
    [Tooltip("Hero prefab to spawn (made with the Hero Creator).")]
    public GameObject prefab;
    [Tooltip("Its max health as a % of the caster's max health.")]
    public float healthPercentOfCaster = 20f;
    [Tooltip("Rounds before it vanishes (0 = stays until killed).")]
    [Min(0)] public int lifetimeRounds = 3;
    [Tooltip("Skip the skill while one of these summons from this caster is still alive.")]
    public bool onlyOneAtATime = true;
    [Tooltip("Where it appears: x = distance in front of the team's front line (toward the enemy), y = up from the caster's spot.")]
    public Vector2 offset = new Vector2(1.5f, 0f);
    [Tooltip("Optional effect put on the summon for its whole life (e.g. Taunt).")]
    public StatusEffectDefinition applyEffect;

    public override string Describe()
    {
        string what = prefab != null ? prefab.name : "(no prefab)";
        string life = lifetimeRounds > 0 ? $" for {lifetimeRounds} rounds" : "";
        string fx = applyEffect != null ? $", with {applyEffect.DisplayName}" : "";
        return $"Summon {what} ({healthPercentOfCaster:0.#}% of caster's max HP){life}{fx}{(onlyOneAtATime ? ", one at a time" : "")}";
    }

    public override bool CanExecute(SkillContext ctx) =>
        prefab != null && !(onlyOneAtATime && ctx.Battle.HasLiveSummon(ctx.Caster, prefab));

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (!CanExecute(ctx)) return;
        int hp = Mathf.Max(1, Mathf.RoundToInt(ctx.Caster.Health.Max * healthPercentOfCaster / 100f));
        var unit = ctx.Battle.Summon(ctx.Caster, prefab, hp, lifetimeRounds, offset);
        if (unit == null) return;
        ctx.Log($"    {ctx.Name(unit)} appears <color=#9aa4b5>({hp} HP{(lifetimeRounds > 0 ? $", {lifetimeRounds} rounds" : "")})</color>");
        if (applyEffect != null && unit.Effects != null)
            unit.Effects.Apply(applyEffect, lifetimeRounds > 0 ? lifetimeRounds : applyEffect.defaultDuration, ctx.Caster);
    }
}
[Serializable, SkillPart("Shatter Shield", "Destroys a % of the target's shield. Optionally deals a magical hit instead when the target has no shield.")]
public class ShatterShieldAction : SkillAction
{
    [Range(1, 100)] public float percent = 50f;
    [Tooltip("Don't use the skill when no enemy has a shield (ignored when there is a fallback hit).")]
    public bool onlyIfShielded = true;
    [Tooltip("No shield on the target: deal this x INT as magical damage instead (0 = do nothing).")]
    [Min(0)] public float fallbackMagicalPower;

    public override bool DealsDamage => fallbackMagicalPower > 0f;

    public override string Describe() =>
        $"Destroy {percent:0.#}% of the target's shield" +
        (fallbackMagicalPower > 0f ? $"; no shield: deal {fallbackMagicalPower * 100f:0.#}% INT magical damage instead" : "");

    public override bool CanExecute(SkillContext ctx)
    {
        if (!onlyIfShielded || fallbackMagicalPower > 0f || ctx.Skill == null) return true;
        return ctx.Battle.EnemiesOf(ctx.Caster).Any(h => h != null && !h.Health.IsDead && h.Health.Shield > 0);
    }

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (target.Health.IsDead) return;
        if (target.Health.Shield > 0)
        {
            int removed = target.Health.BreakShield(percent);
            SkillVfxPlayer.ShieldBreak(target);
            ctx.Log($"    {ctx.Name(target)}'s shield shatters: <color=#9fd8ff>-{removed}</color> <color=#9aa4b5>({target.Health.Shield} left)</color>");
            return;
        }
        if (fallbackMagicalPower <= 0f) { ctx.Log($"    {ctx.Name(target)} has no shield to shatter"); return; }
        ctx.Log($"    {ctx.Name(target)} has no shield: a magical blast instead");
        var spec = new HitSpec
        {
            type = DamageType.Magical, canDodge = true, canCrit = true, rng = ctx.Rng,
            onApplied = r => { ctx.LastDamage[target] = r; Combat.LogDamage(ctx.Battle, target, r); },
        };
        Combat.Hit(ctx.Battle, ctx.Caster, target, ctx.Caster.Hero.Stats.intelligence * fallbackMagicalPower, spec);
    }
}


[Serializable, SkillPart("Extra Attack", "The target makes one extra normal attack right after this turn (Rally).")]
public class ExtraAttackAction : SkillAction
{
    public override string Describe() => "Grant an extra normal attack this round";

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (target.Health.IsDead) return;
        ctx.Battle.GrantExtraAttack(target);
        SkillVfxPlayer.Flash(target, ctx.Skill != null ? ctx.Skill.color : Color.white);
        ctx.Log($"    {ctx.Name(target)} gets an <color=#ffd27a>extra attack</color>");
    }
}
