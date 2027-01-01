#nullable disable   // also compiled by battle-sim (nullable on there); Unity code has no null annotations
using System;
using UnityEngine;

/// <summary>
/// One behaviour of a status effect. Hooks (all optional):
///   ModifyStats          - change the hero's stats while active (summed with every other effect)
///   DamageDealtPercent   - +/- % on damage the hero deals of a type
///   OnRoundEnd           - tick at the end of each round (damage / heal over time)
///   BlocksTurn           - the hero loses its turn (stun, freeze, sleep)
///   HoldsDuration        - keep the round counter from going down this round
///   Taunts               - enemies' single-target attacks must pick this hero
///   Guards               - single-target hits aimed at one particular ally land on this hero instead
///   GuaranteesCrit       - the hero's damage always crits
///   UsedUpByAttack       - the effect ends after the hero's next attack
/// Numbers scale with the effect's stacks. Add a new behaviour by deriving from this class
/// (give it a [SkillPart] name); the Skill Creator lists it.
/// </summary>
[Serializable]
public abstract class StatusEffectComponent
{
    public abstract string Describe();
    public virtual void ModifyStats(StatusEffectInstance effect, StatModifiers mods) { }
    public virtual float DamageDealtPercent(StatusEffectInstance effect, DamageType type) => 0f;
    public virtual void OnRoundEnd(StatusEffectInstance effect, IBattle battle) { }
    public virtual bool BlocksTurn(StatusEffectInstance effect) => false;
    public virtual bool HoldsDuration(StatusEffectInstance effect) => false;
    public virtual bool Taunts(StatusEffectInstance effect) => false;
    public virtual bool Guards(StatusEffectInstance effect, HeroCombatant protectedHero) => false;
    public virtual bool GuaranteesCrit(StatusEffectInstance effect) => false;
    public virtual bool UsedUpByAttack(StatusEffectInstance effect) => false;

    // ---- hit pipeline (see Combat.Hit). Percent values; most are multiplied by stacks. ----
    /// <summary>+/- % damage the hero deals, knowing who it hits (e.g. "+30% vs targets below 30% HP").</summary>
    public virtual float DamageDealtPercentVs(StatusEffectInstance effect, DamageType type, HeroCombatant target) => 0f;
    /// <summary>+/- % damage the hero takes.</summary>
    public virtual float DamageTakenPercent(StatusEffectInstance effect, DamageType type) => 0f;
    public virtual float CritChancePercent(StatusEffectInstance effect) => 0f;
    public virtual float CritDamagePercent(StatusEffectInstance effect) => 0f;
    public virtual float DodgePercent(StatusEffectInstance effect) => 0f;
    /// <summary>Share of the target's dodge chance this hero ignores.</summary>
    public virtual float IgnoreDodgePercent(StatusEffectInstance effect) => 0f;
    /// <summary>Chance the hero's own attacks miss (blind).</summary>
    public virtual float MissChancePercent(StatusEffectInstance effect) => 0f;
    public virtual float HealingReceivedPercent(StatusEffectInstance effect) => 0f;
    /// <summary>% of damage dealt healed back.</summary>
    public virtual float LifestealPercent(StatusEffectInstance effect) => 0f;
    /// <summary>% of damage taken (after mitigation) sent back to the attacker.</summary>
    public virtual float ReflectPercent(StatusEffectInstance effect, DamageType type) => 0f;
    public virtual float CounterChancePercent(StatusEffectInstance effect) => 0f;
    /// <summary>Counterattack power (0.7 = 70% ATK, physical).</summary>
    public virtual float CounterPower(StatusEffectInstance effect) => 0f;
    /// <summary>% of damage dealt to the hero's lowest-HP ally that this hero takes instead.</summary>
    public virtual float ShareDamagePercent(StatusEffectInstance effect) => 0f;

    // ---- control ----
    /// <summary>The hero can't make normal attacks (disarm). Skills still work.</summary>
    public virtual bool BlocksAttack(StatusEffectInstance effect) => false;
    /// <summary>The hero's skills can't trigger (silence). Already-active effects keep working.</summary>
    public virtual bool BlocksSkills(StatusEffectInstance effect) => false;
    /// <summary>Bind: the hero can't attack on its turn (no normal attack, no on-turn skills). Passives and reactions still work.</summary>
    public virtual bool BlocksTurnActions(StatusEffectInstance effect) => false;
    /// <summary>Chance the hero's attack goes to a random unit instead (confuse).</summary>
    public virtual float ConfuseChancePercent(StatusEffectInstance effect) => 0f;
    /// <summary>Confused attacks go to the hero's own side (itself if alone) instead of a random unit.</summary>
    public virtual bool ConfuseHitsOwnSide(StatusEffectInstance effect) => false;
    /// <summary>Reflected damage hits every enemy, not just the attacker.</summary>
    public virtual bool ReflectsToAllEnemies(StatusEffectInstance effect) => false;
    /// <summary>Runs when the effect is put on (refreshed = it was already active).</summary>
    public virtual void OnApplied(StatusEffectInstance effect, bool refreshed) { }
    /// <summary>Runs when the effect ends or is removed (not on death).</summary>
    public virtual void OnRemoved(StatusEffectInstance effect) { }
    /// <summary>Chance to shrug off control effects (stun, silence, disarm...).</summary>
    public virtual float ControlResistPercent(StatusEffectInstance effect) => 0f;
    /// <summary>True = the other effect can't be put on this hero.</summary>
    public virtual bool GrantsImmunity(StatusEffectInstance effect, StatusEffectDefinition other) => false;
    /// <summary>Points added to the hero's skill trigger chances (10: 25% becomes 35%).</summary>
    public virtual float SkillChancePoints(StatusEffectInstance effect) => 0f;
    /// <summary>Chance to take a normal attack aimed at an ally instead of it.</summary>
    public virtual float InterceptChancePercent(StatusEffectInstance effect) => 0f;
    /// <summary>% less damage from an attack it stepped in for.</summary>
    public virtual float InterceptReductionPercent(StatusEffectInstance effect) => 0f;
    /// <summary>+/- % of the hero's base max HP.</summary>
    public virtual float MaxHealthPercent(StatusEffectInstance effect) => 0f;
    /// <summary>+/- % strength of every buff on the hero (-50 = buff numbers halved). Shields and max HP keep full strength.</summary>
    public virtual float BuffPowerPercent(StatusEffectInstance effect) => 0f;

    // ---- counters (2027-01-01) ----
    /// <summary>The hero can't be revived or saved from death (Soul Seal).</summary>
    public virtual bool BlocksRevive(StatusEffectInstance effect) => false;
    /// <summary>The hero can't be instantly defeated (Death Ward).</summary>
    public virtual bool BlocksExecute(StatusEffectInstance effect) => false;
    /// <summary>The hero's normal attacks ignore taunts, guards and bodyguards (Keen Sight).</summary>
    public virtual bool IgnoresTaunt(StatusEffectInstance effect) => false;
    /// <summary>+/- points of crit chance attackers get against this hero (Stalwart: negative).</summary>
    public virtual float CritChanceAgainstPercent(StatusEffectInstance effect) => 0f;
    /// <summary>+/- points of crit damage attackers get against this hero (Stalwart: negative).</summary>
    public virtual float CritDamageAgainstPercent(StatusEffectInstance effect) => 0f;
    /// <summary>% of the target's damage reduction the hero's hits ignore, immunity included (Piercing Will).</summary>
    public virtual float ReductionIgnoredPercent(StatusEffectInstance effect) => 0f;
    /// <summary>The hero can't be given extra attacks (Chilling Wind).</summary>
    public virtual bool BlocksExtraAttacks(StatusEffectInstance effect) => false;
    /// <summary>Effects the hero got from passive skills have no power while this is on (Suppress).</summary>
    public virtual bool SuppressesPassives(StatusEffectInstance effect) => false;

    protected static bool Matches(DamageFilter filter, DamageType type) =>
        filter == DamageFilter.All ||
        (filter == DamageFilter.Physical && type == DamageType.Physical) ||
        (filter == DamageFilter.Magical && type == DamageType.Magical);

    protected static string FilterText(DamageFilter f) => f == DamageFilter.All ? "" : f.ToString().ToLower() + " ";
    protected static string Signed(float p) => $"{(p >= 0 ? "+" : "")}{p:0.#}%";
}

[Serializable, SkillPart("Stat Modifier", "Raises or lowers a stat while active. Percent is of the hero's base stat; negative values lower it. Multiplied by stacks.")]
public class StatModifierComponent : StatusEffectComponent
{
    public HeroStatType stat = HeroStatType.Attack;
    [Tooltip("% of the base stat (+25 = 25% more, -30 = 30% less), per stack.")]
    public float percent = 25f;
    [Tooltip("Flat amount added after the percent, per stack.")]
    public int flat;

    public override string Describe()
    {
        string s = SkillAmount.Short(stat);
        string p = percent != 0f ? $"{(percent > 0 ? "+" : "")}{percent:0.#}% {s}" : "";
        string f = flat != 0 ? $"{(flat > 0 ? "+" : "")}{flat} {s}" : "";
        return string.IsNullOrEmpty(p + f) ? $"No change to {s}" : string.Join(" ", p, f).Trim() + " (per stack)";
    }

    public override void ModifyStats(StatusEffectInstance effect, StatModifiers mods) =>
        mods.Add(stat, percent * effect.Power, CombatFormulas.Round(flat * effect.Power));
}

public enum DamageFilter { All, Physical, Magical }

[Serializable, SkillPart("Damage Dealt Modifier", "+/- % damage the hero deals (all, physical only or magical only). Multiplied by stacks.")]
public class DamageDealtModifierComponent : StatusEffectComponent
{
    public DamageFilter appliesTo = DamageFilter.Magical;
    [Tooltip("% per stack (15 = +15% damage).")]
    public float percent = 15f;

    public override string Describe() =>
        $"{(percent >= 0 ? "+" : "")}{percent:0.#}% {(appliesTo == DamageFilter.All ? "" : appliesTo.ToString().ToLower() + " ")}damage dealt (per stack)";

    public override float DamageDealtPercent(StatusEffectInstance effect, DamageType type)
    {
        bool match = appliesTo == DamageFilter.All ||
                     (appliesTo == DamageFilter.Physical && type == DamageType.Physical) ||
                     (appliesTo == DamageFilter.Magical && type == DamageType.Magical);
        return match ? percent * effect.Power : 0f;
    }
}

[Serializable, SkillPart("Damage Over Time", "Deals damage at the end of every round (burn, poison, bleed). Multiplied by stacks. " +
                                             "Caster-stat amounts use the caster's stats from when it was applied.")]
public class DamageOverTimeComponent : StatusEffectComponent
{
    public SkillAmount amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, 5f);
    [Tooltip("Physical / Magical are reduced like normal damage. True ignores defense.")]
    public DamageType damageType = DamageType.Magical;

    public override string Describe() => $"Takes {amount.Describe()} {damageType.ToString().ToLower()} damage each round (per stack)";

    public override void OnRoundEnd(StatusEffectInstance effect, IBattle battle)
    {
        var health = effect.Target.Health;
        if (health.IsDead) return;
        float raw = amount.Evaluate(effect.CasterStats, effect.CasterMaxHealth, health.Max) * effect.Stacks;
        Combat.Tick(battle, effect, raw, damageType);
        var r = effect.LastTick;
        string stacks = effect.Stacks > 1 ? $" <color=#ffe680>x{effect.Stacks}</color>" : "";
        string shield = r.absorbed > 0 ? $" <color=#9fd8ff>({r.absorbed} absorbed)</color>" : "";
        battle?.Log($"  {effect.Definition.ColoredName}{stacks} deals <b>{r.amount}</b>{shield} to {battle.NameOf(effect.Target)} " +
                    $"<color=#9aa4b5>({health.Current}/{health.Max} HP)</color>");
    }
}

[Serializable, SkillPart("Heal Over Time", "Heals at the end of every round (regeneration). Multiplied by stacks.")]
public class HealOverTimeComponent : StatusEffectComponent
{
    public SkillAmount amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, 5f);

    public override string Describe() => $"Heals {amount.Describe()} each round (per stack)";

    public override void OnRoundEnd(StatusEffectInstance effect, IBattle battle)
    {
        var health = effect.Target.Health;
        if (health.IsDead) return;
        int before = health.Current;
        health.Heal(CombatFormulas.Round(amount.Evaluate(effect.CasterStats, effect.CasterMaxHealth, health.Max) * effect.Power));
        if (health.Current > before)
            battle?.Log($"  {effect.Definition.ColoredName} heals {battle.NameOf(effect.Target)} for <color=#66ff77><b>{health.Current - before}</b></color> " +
                        $"<color=#9aa4b5>({health.Current}/{health.Max} HP)</color>");
    }
}

[Serializable, SkillPart("Skip Turn (Stun)", "The hero loses its turns while active. Its round counter only goes down " +
                                             "once it has actually lost a turn, so a 1-round stun always costs one turn.")]
public class SkipTurnComponent : StatusEffectComponent
{
    public override string Describe() => "Skips its turn";
    public override bool BlocksTurn(StatusEffectInstance effect) => true;
    public override bool HoldsDuration(StatusEffectInstance effect) => effect.TurnsBlockedThisRound == 0;
}

[Serializable, SkillPart("Taunt", "Enemies' single-target attacks and skills must pick a taunting hero while one is alive " +
                                  "(attacks that hit everyone are unaffected).")]
public class TauntComponent : StatusEffectComponent
{
    public override string Describe() => "Enemies must target this hero";
    public override bool Taunts(StatusEffectInstance effect) => true;
}

[Serializable, SkillPart("Guard Caster", "Enemies' single-target attacks and skills aimed at the hero who applied this effect " +
                                         "hit this unit instead. Other allies are not protected; attacks that hit everyone are unaffected.")]
public class GuardCasterComponent : StatusEffectComponent
{
    public override string Describe() => "Takes single-target hits meant for its caster";
    public override bool Guards(StatusEffectInstance effect, HeroCombatant protectedHero) =>
        protectedHero != null && effect.Caster == protectedHero;
}

[Serializable, SkillPart("Guaranteed Crit", "The hero's damage always crits while active. Tick 'Used Up By Next Attack' for 'the next attack is a crit'.")]
public class GuaranteedCritComponent : StatusEffectComponent
{
    [Tooltip("The effect is removed after the hero's next attack or damaging skill.")]
    public bool usedUpByNextAttack = true;

    public override string Describe() => usedUpByNextAttack ? "Next attack is a guaranteed critical hit" : "Every hit is a critical hit";
    public override bool GuaranteesCrit(StatusEffectInstance effect) => true;
    public override bool UsedUpByAttack(StatusEffectInstance effect) => usedUpByNextAttack;
}

// ================================================================================================
// Hit pipeline components (equippable skills: passives, marks, curses...)
// ================================================================================================

[Serializable, SkillPart("Damage Taken Modifier", "+/- % damage the hero takes (all, physical or magical). Negative = takes less. Multiplied by stacks.")]
public class DamageTakenModifierComponent : StatusEffectComponent
{
    public DamageFilter appliesTo = DamageFilter.All;
    [Tooltip("% per stack (-12 = takes 12% less, +15 = takes 15% more).")]
    public float percent = -10f;
    [Tooltip("Only while the hero is at or below this % of max HP (0 = always).")]
    public float belowHealthPercent;

    public override string Describe() => $"{Signed(percent)} {FilterText(appliesTo)}damage taken (per stack)" +
                                         (belowHealthPercent > 0f ? $" below {belowHealthPercent:0.#}% HP" : "");
    public override float DamageTakenPercent(StatusEffectInstance effect, DamageType type) =>
        Matches(appliesTo, type) && (belowHealthPercent <= 0f || (effect.Target != null && effect.Target.Health.Normalized * 100f <= belowHealthPercent))
            ? percent * effect.Power : 0f;
}

public enum DamageCondition
{
    [Tooltip("Always.")] Always,
    [Tooltip("While the hero itself is at or below the HP %.")] SelfBelowHealth,
    [Tooltip("Against targets at or below the HP %.")] TargetBelowHealth,
}

[Serializable, SkillPart("Conditional Damage", "+/- % damage dealt while a health condition holds (Last Stand, Executioner's Edge).")]
public class ConditionalDamageComponent : StatusEffectComponent
{
    public DamageCondition condition = DamageCondition.TargetBelowHealth;
    [Range(1, 100)] public float healthPercent = 30f;
    public DamageFilter appliesTo = DamageFilter.All;
    public float percent = 30f;

    public override string Describe()
    {
        string when = condition switch
        {
            DamageCondition.SelfBelowHealth => $" while below {healthPercent:0.#}% HP",
            DamageCondition.TargetBelowHealth => $" vs targets below {healthPercent:0.#}% HP",
            _ => "",
        };
        return $"{Signed(percent)} {FilterText(appliesTo)}damage dealt{when}";
    }

    public override float DamageDealtPercentVs(StatusEffectInstance effect, DamageType type, HeroCombatant target)
    {
        if (!Matches(appliesTo, type)) return 0f;
        switch (condition)
        {
            case DamageCondition.SelfBelowHealth:
                return effect.Target != null && effect.Target.Health.Normalized * 100f <= healthPercent ? percent * effect.Power : 0f;
            case DamageCondition.TargetBelowHealth:
                return target != null && target.Health.Normalized * 100f <= healthPercent ? percent * effect.Power : 0f;
            default:
                return percent * effect.Power;
        }
    }
}

[Serializable, SkillPart("Crit Modifier", "Adds crit chance and/or crit damage (percentage points).")]
public class CritModifierComponent : StatusEffectComponent
{
    [Tooltip("Added crit chance, in points (10 = +10%).")]
    public float critChance;
    [Tooltip("Added crit damage, in points of the multiplier (30 = 1.5x becomes 1.8x).")]
    public float critDamage;

    public override string Describe()
    {
        var parts = new System.Collections.Generic.List<string>();
        if (critChance != 0f) parts.Add($"{Signed(critChance)} crit chance");
        if (critDamage != 0f) parts.Add($"{Signed(critDamage)} crit damage");
        return parts.Count == 0 ? "No crit change" : string.Join(", ", parts);
    }
    public override float CritChancePercent(StatusEffectInstance effect) => critChance * effect.Power;
    public override float CritDamagePercent(StatusEffectInstance effect) => critDamage * effect.Power;
}

[Serializable, SkillPart("Dodge Modifier", "Adds dodge chance (points) and/or ignores part of the target's dodge (Precision).")]
public class DodgeModifierComponent : StatusEffectComponent
{
    [Tooltip("Added dodge chance, in points (12 = +12%).")]
    public float dodgeChance;
    [Tooltip("Share of the target's dodge chance ignored when this hero attacks (50 = half).")]
    [Range(0, 100)] public float ignoreTargetDodge;

    public override string Describe()
    {
        var parts = new System.Collections.Generic.List<string>();
        if (dodgeChance != 0f) parts.Add($"{Signed(dodgeChance)} dodge chance");
        if (ignoreTargetDodge >= 100f) parts.Add("its attacks can't be dodged");
        else if (ignoreTargetDodge > 0f) parts.Add($"ignores {ignoreTargetDodge:0.#}% of the target's dodge");
        return parts.Count == 0 ? "No dodge change" : string.Join(", ", parts);
    }
    public override float DodgePercent(StatusEffectInstance effect) => dodgeChance * effect.Power;
    public override float IgnoreDodgePercent(StatusEffectInstance effect) => ignoreTargetDodge;
}

[Serializable, SkillPart("Miss Chance (Blind)", "The hero's attacks and damaging skills miss this often.")]
public class MissChanceComponent : StatusEffectComponent
{
    [Range(0, 100)] public float chancePercent = 30f;
    public override string Describe() => $"{chancePercent:0.#}% chance to miss";
    public override float MissChancePercent(StatusEffectInstance effect) => chancePercent;
}

[Serializable, SkillPart("Healing Received", "+/- % healing the hero receives (heal breakers, curses). Multiplied by stacks.")]
public class HealingReceivedComponent : StatusEffectComponent
{
    public float percent = -30f;
    public override string Describe() => $"{Signed(percent)} healing received";
    public override float HealingReceivedPercent(StatusEffectInstance effect) => percent * effect.Power;
}

[Serializable, SkillPart("Lifesteal", "Heals the hero for a % of the damage it deals.")]
public class LifestealComponent : StatusEffectComponent
{
    public float percent = 15f;
    public override string Describe() => $"Heals {percent:0.#}% of damage dealt";
    public override float LifestealPercent(StatusEffectInstance effect) => percent * effect.Power;
}

[Serializable, SkillPart("Reflect Damage (Thorns)", "Sends a % of the damage the hero takes back to the attacker (true damage).")]
public class ReflectDamageComponent : StatusEffectComponent
{
    public DamageFilter appliesTo = DamageFilter.Physical;
    public float percent = 10f;
    [Tooltip("Every living enemy takes the reflected damage, not just the attacker.")]
    public bool toAllEnemies;
    public override string Describe() => $"Reflects {percent:0.#}% of {FilterText(appliesTo)}damage taken {(toAllEnemies ? "to every enemy" : "to the attacker")}";
    public override bool ReflectsToAllEnemies(StatusEffectInstance effect) => toAllEnemies;
    public override float ReflectPercent(StatusEffectInstance effect, DamageType type) => Matches(appliesTo, type) ? percent * effect.Power : 0f;
}

[Serializable, SkillPart("Counterattack", "When hit by an attack or skill, a chance to strike back at once (physical, from ATK).")]
public class CounterAttackComponent : StatusEffectComponent
{
    [Range(0, 100)] public float chancePercent = 20f;
    [Tooltip("1 = 100% ATK.")]
    public float power = 0.7f;
    public override string Describe() => $"{chancePercent:0.#}% chance to counter for {power * 100f:0.#}% ATK physical";
    public override float CounterChancePercent(StatusEffectInstance effect) => chancePercent;
    public override float CounterPower(StatusEffectInstance effect) => power;
}

[Serializable, SkillPart("Share Damage", "When the hero's lowest-HP ally is hit, the hero takes a % of that damage instead.")]
public class ShareDamageComponent : StatusEffectComponent
{
    public float percent = 20f;
    public override string Describe() => $"Takes {percent:0.#}% of the damage dealt to its lowest-HP ally";
    public override float ShareDamagePercent(StatusEffectInstance effect) => percent;
}

[Serializable, SkillPart("Disarm", "The hero can't make normal attacks. Its skills still work.")]
public class DisarmComponent : StatusEffectComponent
{
    public override string Describe() => "Can't make normal attacks";
    public override bool BlocksAttack(StatusEffectInstance effect) => true;
}

[Serializable, SkillPart("Silence", "The hero's skills can't trigger. Passive effects already on it keep working.")]
public class SilenceComponent : StatusEffectComponent
{
    public override string Describe() => "Skills can't trigger";
    public override bool BlocksSkills(StatusEffectInstance effect) => true;
}

public enum ConfuseTarget { OwnAlly, RandomUnit }

[Serializable, SkillPart("Confuse", "A chance that the hero's normal attack hits its own ally (or itself), or a random unit.")]
public class ConfuseComponent : StatusEffectComponent
{
    [Range(0, 100)] public float chancePercent = 50f;
    [Tooltip("Own Ally: hits one of its own allies (itself if it has none). Random Unit: anyone but itself.")]
    public ConfuseTarget target = ConfuseTarget.OwnAlly;

    public override string Describe() => target == ConfuseTarget.OwnAlly
        ? $"{chancePercent:0.#}% chance to attack its own ally (itself if none)"
        : $"{chancePercent:0.#}% chance to attack a random unit";
    public override float ConfuseChancePercent(StatusEffectInstance effect) => chancePercent;
    public override bool ConfuseHitsOwnSide(StatusEffectInstance effect) => target == ConfuseTarget.OwnAlly;
}

[Serializable, SkillPart("Control Resist", "A chance to resist control effects (stun, silence, disarm, confuse...).")]
public class ControlResistComponent : StatusEffectComponent
{
    [Range(0, 100)] public float chancePercent = 30f;
    public override string Describe() => $"{chancePercent:0.#}% chance to resist control effects";
    public override float ControlResistPercent(StatusEffectInstance effect) => chancePercent;
}

[Serializable, SkillPart("Immunity", "The chosen effect (or every debuff) can't be put on the hero while this is active.")]
public class ImmunityComponent : StatusEffectComponent
{
    public StatusEffectDefinition effect;
    [Tooltip("Immune to every debuff, not just the chosen effect.")]
    public bool allDebuffs;
    public override string Describe() => allDebuffs ? "Immune to all debuffs" : $"Immune to {(effect != null ? effect.DisplayName : "(nothing)")}";
    public override bool GrantsImmunity(StatusEffectInstance self, StatusEffectDefinition other) =>
        other != null && ((allDebuffs && other.kind == EffectKind.Debuff) || (effect != null && other == effect));
}

[Serializable, SkillPart("Max Health Modifier", "+/- % max HP while active (per stack). Gaining it can heal by the same amount; " +
                                                 "losing it never leaves the hero above its max.")]
public class MaxHealthModifierComponent : StatusEffectComponent
{
    [Tooltip("% of the hero's base max HP, per stack.")]
    public float percent = 10f;
    [Tooltip("Heal by the max HP gained each time a stack is added.")]
    public bool healByGain = true;

    public override string Describe() => $"{Signed(percent)} max HP (per stack){(healByGain ? ", heals by the amount gained" : "")}";
    public override float MaxHealthPercent(StatusEffectInstance effect) => percent * effect.Stacks;

    public override void OnApplied(StatusEffectInstance effect, bool refreshed)
    {
        var health = effect.Target != null ? effect.Target.Health : null;
        if (health == null || health.IsDead) return;
        int gainedStacks = effect.Stacks - effect.StacksSeen;
        effect.StacksSeen = effect.Stacks;
        health.ClampToMax();
        if (healByGain && gainedStacks > 0)
            health.Heal(CombatFormulas.Round(effect.Target.Hero.BaseMaxHealth * percent * gainedStacks / 100f), quiet: true);   // fills the new HP, no heal look
    }

    public override void OnRemoved(StatusEffectInstance effect)
    {
        effect.StacksSeen = 0;
        if (effect.Target != null) effect.Target.Health.ClampToMax();
    }
}

[Serializable, SkillPart("Timed Shield", "Gives shield points when applied; whatever is left of them disappears when the effect ends.")]
public class TimedShieldComponent : StatusEffectComponent
{
    public SkillAmount amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, 8f);

    public override string Describe() => $"Shield of {amount.Describe()} while active";

    public override void OnApplied(StatusEffectInstance effect, bool refreshed)
    {
        var health = effect.Target != null ? effect.Target.Health : null;
        if (health == null || health.IsDead) return;
        if (refreshed) health.RemoveShield(Mathf.Min(effect.ShieldGranted, health.Shield));   // top back up, don't stack
        int value = CombatFormulas.Round(amount.Evaluate(effect.CasterStats, effect.CasterMaxHealth, health.Max));
        health.AddShield(value);
        effect.ShieldGranted = value;
    }

    public override void OnRemoved(StatusEffectInstance effect)
    {
        var health = effect.Target != null ? effect.Target.Health : null;
        if (health == null || health.IsDead) return;
        health.RemoveShield(Mathf.Min(effect.ShieldGranted, health.Shield));
        effect.ShieldGranted = 0;
    }
}

[Serializable, SkillPart("Bind", "The hero can't attack on its turn: no normal attack and no on-turn skills. Passives, reactions and commands still work.")]
public class BindComponent : StatusEffectComponent
{
    public override string Describe() => "Can't attack (no normal attack or on-turn skills); passives still work";
    public override bool BlocksAttack(StatusEffectInstance effect) => true;
    public override bool BlocksTurnActions(StatusEffectInstance effect) => true;
}

[Serializable, SkillPart("Charm", "The hero's normal attacks always hit its own ally (itself if it has none).")]
public class CharmComponent : StatusEffectComponent
{
    public override string Describe() => "Attacks its own ally (itself if none)";
    public override float ConfuseChancePercent(StatusEffectInstance effect) => 100f;
    public override bool ConfuseHitsOwnSide(StatusEffectInstance effect) => true;
}

[Serializable, SkillPart("Skill Chance", "The hero's chance-based skills trigger more often (percentage points).")]
public class SkillChanceComponent : StatusEffectComponent
{
    [Tooltip("Added to every chance, in points (10: 25% becomes 35%).")]
    public float points = 10f;

    public override string Describe() => $"{Signed(points)} skill trigger chance";
    public override float SkillChancePoints(StatusEffectInstance effect) => points * effect.Power;
}

[Serializable, SkillPart("Intercept", "A chance to step in front of an ally an enemy attacks and take the hit instead, with less damage.")]
public class InterceptComponent : StatusEffectComponent
{
    [Range(0, 100)] public float chancePercent = 30f;
    [Range(0, 100)] public float damageReduction = 50f;

    public override string Describe() => $"{chancePercent:0.#}% chance to take an attack for an ally, with {damageReduction:0.#}% less damage";
    public override float InterceptChancePercent(StatusEffectInstance effect) => chancePercent;
    public override float InterceptReductionPercent(StatusEffectInstance effect) => damageReduction;
}

[Serializable, SkillPart("Rage", "More damage the more HP the hero has lost.")]
public class RageComponent : StatusEffectComponent
{
    [Tooltip("+% damage for every 10% of max HP lost.")]
    public float percent = 3f;

    public override string Describe() => $"{Signed(percent)} damage dealt per 10% HP lost";
    public override float DamageDealtPercent(StatusEffectInstance effect, DamageType type) =>
        effect.Target == null ? 0f : percent * Mathf.FloorToInt((1f - effect.Target.Health.Normalized) * 10f + 0.001f);
}

[Serializable, SkillPart("Weaken Buffs", "While active, every buff on the hero is this much weaker (-50 = buff numbers halved). Shields and max HP buffs keep full strength. Not multiplied by stacks.")]
public class BuffPowerComponent : StatusEffectComponent
{
    [Tooltip("% change to the strength of the hero's buffs (-50 = half as strong).")]
    public float percent = -50f;

    public override string Describe() => $"{Signed(percent)} strength of all buffs (except shields)";
    public override float BuffPowerPercent(StatusEffectInstance effect) => percent;
}

// ---------------------------------------------------------------- counters (2027-01-01): every skill can be answered

[Serializable, SkillPart("Soul Seal", "While active, the hero can't be revived or saved from death (Resurrection, Preserver's Grace, Undying...).")]
public class SoulSealComponent : StatusEffectComponent
{
    public override string Describe() => "Can't be revived or saved from death";
    public override bool BlocksRevive(StatusEffectInstance effect) => true;
}

[Serializable, SkillPart("Death Ward", "The hero can't be instantly defeated (Weighing of the Heart, Death's Decree...).")]
public class DeathWardComponent : StatusEffectComponent
{
    public override string Describe() => "Can't be instantly defeated";
    public override bool BlocksExecute(StatusEffectInstance effect) => true;
}

[Serializable, SkillPart("Keen Sight", "The hero's normal attacks ignore taunts, guards and bodyguards, and deal extra damage to summons and clones.")]
public class KeenSightComponent : StatusEffectComponent
{
    [Tooltip("% extra damage against summons and clones.")]
    public float summonBonusPercent = 50f;

    public override string Describe() => $"Attacks ignore taunts and guards; +{summonBonusPercent:0.#}% damage to summons";
    public override bool IgnoresTaunt(StatusEffectInstance effect) => true;
    public override float DamageDealtPercentVs(StatusEffectInstance effect, DamageType type, HeroCombatant target) =>
        target != null && target.IsSummon ? summonBonusPercent * effect.Power : 0f;
}

[Serializable, SkillPart("Stalwart", "Attackers get less crit chance and less crit damage against the hero.")]
public class StalwartComponent : StatusEffectComponent
{
    [Tooltip("Points of crit chance attackers lose against this hero.")]
    public float critChance = 10f;
    [Tooltip("Points of crit damage attackers lose against this hero.")]
    public float critDamage = 25f;

    public override string Describe() => $"Attackers: -{critChance:0.#}% crit chance, -{critDamage:0.#}% crit damage against this hero";
    public override float CritChanceAgainstPercent(StatusEffectInstance effect) => -critChance * effect.Power;
    public override float CritDamageAgainstPercent(StatusEffectInstance effect) => -critDamage * effect.Power;
}

[Serializable, SkillPart("Piercing Will", "The hero's hits ignore a share of the target's damage reduction (Iron Skin, Two-Thirds Divine...), immunity included.")]
public class PiercingWillComponent : StatusEffectComponent
{
    [Range(0, 100)] public float ignorePercent = 100f;
    public override string Describe() => $"Hits ignore {ignorePercent:0.#}% of damage reduction and break immunity";
    public override float ReductionIgnoredPercent(StatusEffectInstance effect) => ignorePercent;
}

[Serializable, SkillPart("No Extra Attacks", "The hero can't be given extra attacks (Rally, Swift Messenger...).")]
public class NoExtraAttackComponent : StatusEffectComponent
{
    public override string Describe() => "Can't get extra attacks";
    public override bool BlocksExtraAttacks(StatusEffectInstance effect) => true;
}

[Serializable, SkillPart("Suppress Passives", "While active, the effects the hero got from passive skills (Regeneration, Iron Skin, Steady Guard...) have no power.")]
public class SuppressPassivesComponent : StatusEffectComponent
{
    public override string Describe() => "Passive skills stop working";
    public override bool SuppressesPassives(StatusEffectInstance effect) => true;
}
