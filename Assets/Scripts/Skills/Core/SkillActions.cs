#nullable disable   // also compiled by battle-sim (nullable on there); Unity code has no null annotations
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

    [Tooltip("Runs once per use on its own targets below, after the skill's targets are done (e.g. a chain to 2 more enemies).")]
    public bool elsewhere;
    public SkillTargeting elsewhereTargets = new SkillTargeting();

    /// <summary>Every action of the skill on each target, then the ones that go elsewhere.</summary>
    public static void RunAll(SkillContext ctx, System.Collections.Generic.IEnumerable<HeroCombatant> targets)
    {
        foreach (var t in targets) RunOn(ctx, t);
        RunElsewhere(ctx);
    }

    /// <summary>The skill's normal actions on one of its targets.</summary>
    public static void RunOn(SkillContext ctx, HeroCombatant target)
    {
        foreach (var a in ctx.Skill.actions)
            if (a != null && !a.elsewhere) a.Execute(ctx, target);
    }

    public static void RunElsewhere(SkillContext ctx)
    {
        foreach (var a in ctx.Skill.actions)
        {
            if (a == null || !a.elsewhere) continue;
            var targets = a.elsewhereTargets.Resolve(ctx);
            var vfx = ctx.Skill.vfx;
            if (a.DealsDamage && vfx != null && vfx.Enabled && targets.Count > 0) SkillVfxPlayer.PlayImpacts(vfx, vfx.ColorFor(ctx.Skill), targets, ctx.Caster);
            foreach (var t in targets) a.Execute(ctx, t);
        }
    }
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
        float roll = ctx.Rng != null ? (float)ctx.Rng.NextDouble() : BattleRandom.Value;
        if (!SkillDebug.ForceChances && roll * 100f >= strikeAgainChancePercent) return;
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
            ownImpact = ctx.Skill != null && ctx.Skill.vfx != null && (ctx.Skill.vfx.impactPrefab != null || ctx.Skill.vfx.style == SkillVfxStyle.Slash || ctx.Skill.vfx.style == SkillVfxStyle.Zap || ctx.Skill.vfx.style == SkillVfxStyle.FieldRain),
            onApplied = r => { ctx.LastDamage[target] = r; Combat.LogDamage(ctx.Battle, target, r); },
        };
        Combat.Hit(ctx.Battle, ctx.Caster, target, raw, spec);
    }
}

[Serializable, SkillPart("Heal", "Restores health to the target (never above max).")]
public class HealAction : SkillAction
{
    public SkillAmount amount = new SkillAmount(ValueSource.CasterStat, HeroStatType.Intelligence, 2f);
    [Tooltip("Healing above max HP becomes shield instead of being lost.")]
    public bool overflowToShield;

    public override string Describe() => $"Heal {amount.Describe()}{(overflowToShield ? "; healing above full HP becomes shield" : "")}";

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (target.Health.IsDead) return;
        if (overflowToShield)
        {
            var (h, s) = target.Health.HealOverflowToShield(CombatFormulas.Round(amount.Evaluate(ctx.Caster, target)));
            ctx.Log($"    {ctx.Name(target)} heals <color=#66ff77><b>{h}</b></color>" +
                    (s > 0 ? $" and gains a <color=#9fd8ff><b>{s}</b> shield</color> from the overflow" : "") +
                    $" <color=#9aa4b5>({target.Health.Current}/{target.Health.Max} HP)</color>");
            return;
        }
        int healed = target.Health.Heal(CombatFormulas.Round(amount.Evaluate(ctx.Caster, target)));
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
        string len = effect != null && effect.lastsWholeFight ? (effect.survivesCycles ? "for the whole fight" : "for the rest of the cycle") : $"for {d} round{(d == 1 ? "" : "s")}";
        return $"{chance} {name} {len}{(onlyIfDamageLanded ? " if the hit lands" : "")}";
    }

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (effect == null || target.Health.IsDead || target.Effects == null) return;
        if (onlyIfDamageLanded && (!ctx.LastDamage.TryGetValue(target, out var hit) || hit.dodged)) return;
        float roll = ctx.Rng != null ? (float)ctx.Rng.NextDouble() : BattleRandom.Value;
        if (!SkillDebug.ForceChances && roll * 100f >= chancePercent) { ctx.Log($"    {effect.ColoredName} didn't take on {ctx.Name(target)}"); return; }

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
        if (inst != null && ctx.Skill != null && ctx.Skill.trigger != null && ctx.Skill.trigger.IsPassive) inst.FromPassive = true;   // Suppress switches it off
        if (inst != null && ctx.Skill != null) inst.Source = ctx.Skill;   // the badge shows this skill's icon
        SkillVfxPlayer.EffectApplied(target, effect);
        // a taunt: every enemy it pulls in says so (visual only)
        if (!refreshed && inst != null && ctx.Battle != null && effect.components.Exists(c => c != null && c.Taunts(inst)))
            foreach (var foe in ctx.Battle.EnemiesOf(target))
                if (foe != null && !foe.Health.IsDead) foe.ShowCallout("Taunted!", effect.color);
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
        if (removed > 0) SkillVfxPlayer.Cleanse(target, kind == EffectKind.Debuff);
        if (removed > 0) ctx.Log($"    {ctx.Name(target)} loses {removed} {kind.ToString().ToLower()}{(removed == 1 ? "" : "s")}");
    }
}

[Serializable, SkillPart("Shield", "Gives the target shield points that soak damage before health. Shields add up and last until broken.")]
public class ShieldAction : SkillAction
{
    public SkillAmount amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, 20f);
    [Range(0, 100)] public float chancePercent = 100f;
    [Tooltip("The shield can't grow past this many times one shield's value (0 = no limit). 2 = 'stacks up to 2 times'.")]
    [Min(0)] public int maxStacks;
    [Tooltip("Shield a random ally of the caster (not the caster) instead of the skill's target.")]
    public bool randomAllyInstead;

    public override string Describe() =>
        (chancePercent < 100f ? $"{chancePercent:0.#}% chance: " : "") +
        $"Shield {(randomAllyInstead ? "a random ally " : "")}for {amount.Describe()}" +
        (maxStacks > 0 ? $" (stacks up to {maxStacks}x)" : "");

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (randomAllyInstead)
        {
            var mates = ctx.Battle.TeamOf(ctx.Caster).Where(h => h != null && h != ctx.Caster && !h.IsSummon && !h.Health.IsDead).ToList();
            if (mates.Count == 0) return;
            target = mates[ctx.Rng != null ? ctx.Rng.Next(mates.Count) : BattleRandom.Range(0, mates.Count)];
        }
        if (target.Health.IsDead) return;
        float roll = ctx.Rng != null ? (float)ctx.Rng.NextDouble() : BattleRandom.Value;
        if (!SkillDebug.ForceChances && roll * 100f >= chancePercent) return;
        int value = CombatFormulas.Round(amount.Evaluate(ctx.Caster, target));
        if (maxStacks > 0) value = Mathf.Min(value, Mathf.Max(0, value * maxStacks - target.Health.Shield));
        if (value <= 0) { ctx.Log($"    {ctx.Name(target)}'s shield is already full"); return; }
        target.Health.AddShield(value);
        ctx.Log($"    {ctx.Name(target)} gains a <color=#9fd8ff><b>{value}</b> shield</color> <color=#9aa4b5>({target.Health.Shield} total)</color>");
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
        int hp = Mathf.Max(1, CombatFormulas.Round(ctx.Caster.Health.Max * healthPercentOfCaster / 100f));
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
            SkillVfxPlayer.ShieldShatter(target, ctx.Caster);   // breaks like glass and vanishes (user, 2026-12-31)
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
        if (target.Effects != null && target.Effects.BlocksExtraAttacks) { ctx.Log($"    {ctx.Name(target)} is too chilled for an extra attack"); return; }
        ctx.Battle.GrantExtraAttack(target);
        SkillVfxPlayer.Glow(target, ctx.Skill != null ? ctx.Skill.color : Color.white);   // the buff look: an outline glow
        ctx.Log($"    {ctx.Name(target)} gets an <color=#ffd27a>extra attack</color>");
    }
}

[Serializable, SkillPart("Execute", "Instantly defeats the target if it is at or below a % of max HP (shields don't save it). " +
                                    "With an On Attack trigger it checks the attacked enemy; the skill doesn't fire otherwise.")]
public class ExecuteAction : SkillAction
{
    [Range(1, 100)] public float healthPercent = 15f;

    public override bool DealsDamage => true;
    public override string Describe() => $"Instantly defeat the target if it is at or below {healthPercent:0.#}% HP";

    static bool Low(HeroCombatant h, float pct) => h != null && !h.Health.IsDead && h.Health.Normalized * 100f <= pct + 0.001f &&
                                                     !(h.Effects != null && h.Effects.BlocksExecute);   // Death Ward

    public override bool CanExecute(SkillContext ctx)
    {
        if (ctx.AttackTarget != null) return Low(ctx.AttackTarget, healthPercent);
        return ctx.Battle.EnemiesOf(ctx.Caster).Any(h => Low(h, healthPercent));
    }

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (!Low(target, healthPercent)) return;
        int shield = target.Health.RemoveShield(target.Health.Shield);
        target.LastAttacker = ctx.Caster;
        var r = target.Health.TakeDamage(new DamageResult { type = DamageType.True, amount = target.Health.Current });
        ctx.LastDamage[target] = r;
        if (target.Health.IsDead)
        {
            target.ShowCallout("Executed!", ctx.Skill != null ? ctx.Skill.color : Color.red);
            ctx.Log($"    {ctx.Name(target)} is <color=#ff5050><b>executed</b></color>" +
                    (shield > 0 ? $" <color=#9aa4b5>(its {shield} shield didn't help)</color>" : ""));
        }
        else ctx.Log($"    {ctx.Name(target)} survives the execution at {target.Health.Current} HP!");
    }
}

[Serializable, SkillPart("Heal Team At Stacks", "When the caster has at least N stacks of an effect: heal every ally (and itself) " +
                                                "for a % of their max HP. Once per cycle (Waxing Moon's full moon).")]
public class HealTeamAtStacksAction : SkillAction
{
    public StatusEffectDefinition effect;
    [Min(1)] public int stacks = 8;
    public float healPercent = 20f;

    public override string Describe() =>
        $"At {stacks} stacks of {(effect != null ? effect.DisplayName : "(no effect)")}: heal all allies {healPercent:0.#}% max HP (once per cycle)";

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (effect == null || ctx.Caster.Effects == null) return;
        var inst = ctx.Caster.Effects.Get(effect);
        if (inst == null || inst.Stacks < stacks) return;
        const string key = "healedAtStacks";
        if (ctx.State != null && !ctx.State.Flags.Add(key)) return;
        ctx.Log($"    <color=#{ColorUtility.ToHtmlStringRGB(ctx.Skill != null ? ctx.Skill.color : Color.white)}>{stacks} stacks reached!</color>");
        ctx.Caster.ShowCallout("Full Moon!", ctx.Skill != null ? ctx.Skill.color : Color.white);
        foreach (var ally in ctx.Battle.TeamOf(ctx.Caster).Where(h => h != null && !h.IsSummon && !h.Health.IsDead).ToList())
        {
            int healed = ally.Health.Heal(CombatFormulas.Round(ally.Health.Max * healPercent / 100f));
            SkillVfxPlayer.Flash(ally, ctx.Skill != null ? ctx.Skill.color : Color.white);
            ctx.Log($"    {ctx.Name(ally)} heals <color=#66ff77><b>{healed}</b></color> <color=#9aa4b5>({ally.Health.Current}/{ally.Health.Max} HP)</color>");
        }
    }
}

[Serializable, SkillPart("Revive", "Brings back the ally whose fall set this skill off, with a % of its max HP. Target: Self, with a Hero Falls trigger (ally).")]
public class ReviveAction : SkillAction
{
    [Range(1, 100)] public float healthPercent = 50f;

    public override string Describe() => $"Revive the fallen ally with {healthPercent:0.#}% HP";

    static bool Down(SkillContext ctx) => ctx.TriggerSource != null && ctx.TriggerSource.Health.IsDead && !ctx.TriggerSource.IsSummon &&
                                          !(ctx.TriggerSource.Effects != null && ctx.TriggerSource.Effects.SealedAtDeath);   // Soul Seal
    public override bool CanExecute(SkillContext ctx) => Down(ctx);

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (!Down(ctx)) return;
        var h = ctx.TriggerSource;
        h.Effects.Clear();   // it comes back without old buffs and debuffs
        ctx.Battle.Revive(h, Mathf.Max(1, CombatFormulas.Round(h.Health.Max * healthPercent / 100f)));
        h.ShowCallout("Revived!", ctx.Skill != null ? ctx.Skill.color : Color.white);
        ctx.Log($"    {ctx.Name(h)} <color=#66ff77><b>returns to life</b></color> <color=#9aa4b5>({h.Health.Current}/{h.Health.Max} HP)</color>");
    }
}

[Serializable, SkillPart("Steal Buff", "Takes the target's newest removable buff and gives it to a random ally of the caster, for the rounds it had left.")]
public class StealBuffAction : SkillAction
{
    public override string Describe() => "Steal 1 buff and give it to a random ally";

    static StatusEffectInstance Newest(HeroCombatant h) =>
        h == null || h.Health.IsDead || h.Effects == null ? null : h.Effects.Active.LastOrDefault(e => e.Definition.kind == EffectKind.Buff && e.Definition.removable);

    public override bool CanExecute(SkillContext ctx) => ctx.Battle.EnemiesOf(ctx.Caster).Any(h => Newest(h) != null);

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        var buff = Newest(target);
        if (buff == null) return;
        var def = buff.Definition;
        int rounds = Mathf.Max(1, buff.RoundsLeft);
        target.Effects.RemoveKind(EffectKind.Buff, 1);
        var team = ctx.Battle.TeamOf(ctx.Caster).Where(h => h != null && !h.IsSummon && !h.Health.IsDead).ToList();
        var ally = team[ctx.Rng != null ? ctx.Rng.Next(team.Count) : BattleRandom.Range(0, team.Count)];
        ally.Effects.Apply(def, rounds, ctx.Caster);
        SkillVfxPlayer.EffectApplied(ally, def);
        ctx.Log($"    {ctx.Name(target)}'s {def.ColoredName} is stolen for {ctx.Name(ally)}");
    }
}

[Serializable, SkillPart("Pull Forward", "Drags the target to a free cell in its team's front column.")]
public class PullForwardAction : SkillAction
{
    public override string Describe() => "Pull the target to the front row";

    public override void Execute(SkillContext ctx, HeroCombatant target)
    {
        if (target.Health.IsDead) return;
        if (ctx.Battle.PullForward(target)) ctx.Log($"    {ctx.Name(target)} is dragged to the <color=#ffd27a>front row</color>");
    }
}
