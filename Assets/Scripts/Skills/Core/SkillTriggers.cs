#nullable disable   // also compiled by battle-sim (nullable on there); Unity code has no null annotations
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Decides when a skill fires. Hooks (override the ones the trigger needs):
///   CheckOnTurn        - on the owner's turn, before its normal attack. ReplacesAttack = the attack is skipped.
///   CheckAfterAttack   - right after the owner's normal attack (the attacked enemy is passed in).
///   CheckAttacked      - right after an enemy's normal attack hits the owner (the attacker is passed in).
///   CheckReaction      - after any action in the battle resolves; fires right away, out of turn.
///   WouldSave          - a hero is about to die; true = this skill saves it (used by "Ally Would Die").
/// Add a new trigger by deriving from this class (give it a [SkillPart] name); the Skill Creator lists it.
/// </summary>
[Serializable]
public abstract class SkillTrigger
{
    public abstract string Describe();

    /// <summary>When CheckOnTurn fires, the hero skips its normal attack this turn.</summary>
    public virtual bool ReplacesAttack => false;
    /// <summary>Can fire again in the same round (each hit, each fall) when the skill has no cooldown; others fire once a round.</summary>
    public virtual bool RepeatsInRound => false;

    public virtual void OnBattleStart(SkillState state) { }

    public virtual bool CheckOnTurn(SkillState state, IBattle battle, System.Random rng, out HeroCombatant source)
    {
        source = null;
        return false;
    }

    public virtual bool CheckAfterAttack(SkillState state, IBattle battle, System.Random rng, HeroCombatant attacked, out HeroCombatant source)
    {
        source = null;
        return false;
    }

    public virtual bool CheckReaction(SkillState state, IBattle battle, out HeroCombatant source)
    {
        source = null;
        return false;
    }

    public virtual bool CheckAttacked(SkillState state, IBattle battle, System.Random rng, HeroCombatant attacker, out HeroCombatant source)
    {
        source = null;
        return false;
    }

    public virtual bool WouldSave(SkillState state, IBattle battle, HeroCombatant dying) => false;

    /// <summary>A new 10-round cycle starts (uses and FiredFor are already reset).</summary>
    public virtual void OnCycleStart(SkillState state) { }

    /// <summary>At the start of each round, before anyone acts (command skills, passives).</summary>
    public virtual bool CheckRoundStart(SkillState state, IBattle battle, out HeroCombatant source)
    {
        source = null;
        return false;
    }

    /// <summary>A hero (not a summon) just fell. killer = the hero that dealt the last damage, or null.</summary>
    public virtual bool CheckDeath(SkillState state, IBattle battle, HeroCombatant fallen, HeroCombatant killer, out HeroCombatant source)
    {
        source = null;
        return false;
    }

    /// <summary>At the end of each round, after everyone acted and before effects tick.</summary>
    public virtual bool CheckRoundEnd(SkillState state, IBattle battle, out HeroCombatant source)
    {
        source = null;
        return false;
    }

    /// <summary>Passive skills apply quietly (no pause) and show as "passive" in the log.</summary>
    public virtual bool IsPassive => false;

    protected static bool Roll(SkillState state, float percent, System.Random rng)
    {
        // Scribe's Insight: allies' skills trigger more often
        if (percent > 0f && percent < 100f && state?.Owner?.Effects != null)
            foreach (var e in state.Owner.Effects.Active)
                foreach (var c in e.Definition.components)
                    if (c != null) percent += c.SkillChancePoints(e);
        if (percent >= 100f || (SkillDebug.ForceChances && percent > 0f)) return true;
        float r = rng != null ? (float)rng.NextDouble() : BattleRandom.Value;
        return r * 100f < percent;
    }

    protected static string Pct(float p) => $"{p:0.#}%";
}

// ------------------------------------------------------------------------------------------------

/// <summary>"Each round": rolls on the hero's turn, before its normal attack.</summary>
[Serializable, SkillPart("Chance Each Round", "Rolls once on the hero's turn, before its normal attack. " +
                                              "The normal attack still happens unless 'Replaces Attack' is ticked.")]
public class ChanceTrigger : SkillTrigger
{
    [Range(0, 100)] public float chancePercent = 20f;
    [Tooltip("When it fires, the hero does not make its normal attack this turn.")]
    public bool replacesAttack;

    public override bool ReplacesAttack => replacesAttack;

    public override string Describe() =>
        (chancePercent >= 100f ? "Every round" : $"{Pct(chancePercent)} chance each round") +
        (replacesAttack ? ", instead of the normal attack" : ", before the normal attack");

    public override bool CheckOnTurn(SkillState state, IBattle battle, System.Random rng, out HeroCombatant source)
    {
        source = null;
        return Roll(state, chancePercent, rng);
    }
}

/// <summary>"Each attack" / "every Nth attack": fires with the hero's normal attacks.</summary>
[Serializable, SkillPart("On Attack", "Fires with the hero's normal attacks: a chance on each attack, and/or only every Nth attack. " +
                                      "By default it fires right after the attack (same target available as 'Attack Target'); " +
                                      "'Replaces Attack' makes it fire instead of that attack.")]
public class AttackTrigger : SkillTrigger
{
    [Range(0, 100)] public float chancePercent = 100f;
    [Tooltip("1 = every attack, 4 = every 4th attack, ...")]
    [Min(1)] public int everyNthAttack = 1;
    [Tooltip("Only while the hero itself is at or below this % HP (0 = always).")]
    [Range(0, 100)] public float ownerBelowPercent;
    [Tooltip("Fire instead of the normal attack (e.g. 'every 4th attack is Tandava'). Off = fire right after it.")]
    public bool replacesAttack;

    public override bool ReplacesAttack => replacesAttack;

    public override string Describe()
    {
        string when = everyNthAttack <= 1 ? "each attack" : $"every {Ordinal(everyNthAttack)} attack";
        string chance = chancePercent >= 100f ? char.ToUpper(when[0]) + when.Substring(1) : $"{Pct(chancePercent)} chance on {when}";
        return chance + (replacesAttack ? ", instead of that attack" : ", after the attack") + (ownerBelowPercent > 0f ? $", while below {ownerBelowPercent:0.#}% HP" : "");
    }

    static string Ordinal(int n) => n + (n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    bool IsNth(int attackNumber) => everyNthAttack <= 1 || attackNumber % everyNthAttack == 0;

    public override bool CheckOnTurn(SkillState state, IBattle battle, System.Random rng, out HeroCombatant source)
    {
        source = null;
        if (!replacesAttack || state.Owner.Skills == null) return false;
        return IsNth(state.Owner.Skills.AttacksMade + 1) && Roll(state, chancePercent, rng);   // this turn's attack would be number N
    }

    public override bool CheckAfterAttack(SkillState state, IBattle battle, System.Random rng, HeroCombatant attacked, out HeroCombatant source)
    {
        source = null;
        if (replacesAttack || state.Owner.Skills == null) return false;
        if (ownerBelowPercent > 0f && state.Owner.Health.Normalized * 100f > ownerBelowPercent + 0.001f) return false;
        return IsNth(state.Owner.Skills.AttacksMade) && Roll(state, chancePercent, rng);       // already counted
    }
}

/// <summary>"When attacked": an enemy's normal attack just hit the hero; the hero answers at once, out of turn.</summary>
[Serializable, SkillPart("When Attacked", "Fires right after an enemy's normal attack hits the hero, out of turn. " +
                                          "Target the attacker with 'Trigger Source'.")]
public class AttackedTrigger : SkillTrigger
{
    public override bool RepeatsInRound => true;   // every hit / every fall counts (user, 2026-12-30)
    [Range(0, 100)] public float chancePercent = 20f;

    public override string Describe() =>
        (chancePercent >= 100f ? "Each time" : $"{Pct(chancePercent)} chance each time") + " an enemy attacks the hero, right after the hit";

    public override bool CheckAttacked(SkillState state, IBattle battle, System.Random rng, HeroCombatant attacker, out HeroCombatant source)
    {
        source = attacker;
        return attacker != null && !attacker.Health.IsDead && Roll(state, chancePercent, rng);
    }
}

public enum HealthWatch
{
    [Tooltip("Only the hero itself.")] Self,
    [Tooltip("Any teammate, not the hero itself.")] Allies,
    [Tooltip("The hero or any teammate.")] SelfOrAllies,
    [Tooltip("Any enemy (e.g. finish off a weakened foe).")] Enemies,
}

public enum TriggerTiming
{
    [Tooltip("Right after the hit that crossed the threshold, out of turn.")] Immediately,
    [Tooltip("On the hero's next turn, before its normal attack.")] OnOwnTurn,
}

static class Watch
{
    public static IEnumerable<HeroCombatant> Heroes(HealthWatch watch, HeroCombatant owner, IBattle battle) => watch switch
    {
        HealthWatch.Self => new[] { owner },
        HealthWatch.Allies => battle.TeamOf(owner).Where(h => h != owner),
        HealthWatch.Enemies => battle.EnemiesOf(owner),
        _ => battle.TeamOf(owner),
    };

    public static string Text(HealthWatch watch) => watch switch
    {
        HealthWatch.Self => "the hero",
        HealthWatch.Allies => "an ally (not the hero)",
        HealthWatch.Enemies => "an enemy",
        _ => "the hero or an ally",
    };
}

/// <summary>Fires when a watched hero's health falls to or below a % of its max.</summary>
[Serializable, SkillPart("Health Condition", "Fires when the hero / an ally / an enemy drops to or below a % of max HP. " +
                                             "Fires once per hero per drop (re-arms if healed back above), or only once per hero per fight.")]
public class HealthThresholdTrigger : SkillTrigger
{
    public HealthWatch watch = HealthWatch.SelfOrAllies;
    [Tooltip("Fires when health is at or below this % of max (70 = 'lost 30% of its health').")]
    [Range(1, 100)] public float healthPercent = 70f;
    public TriggerTiming timing = TriggerTiming.Immediately;
    [Tooltip("Fire at most once for each hero per fight (never re-arms).")]
    public bool oncePerHero;

    public override string Describe() =>
        $"When {Watch.Text(watch)} drops to {healthPercent:0.#}% HP or less" +
        (oncePerHero ? ", once per hero" : "") +
        (timing == TriggerTiming.Immediately ? ", reacts at once" : ", on its next turn");

    public override void OnBattleStart(SkillState state) => state.FiredFor.Clear();

    public override bool CheckOnTurn(SkillState state, IBattle battle, System.Random rng, out HeroCombatant source)
    {
        source = null;
        return timing == TriggerTiming.OnOwnTurn && Find(state, battle, out source);
    }

    public override bool CheckReaction(SkillState state, IBattle battle, out HeroCombatant source)
    {
        source = null;
        return timing == TriggerTiming.Immediately && Find(state, battle, out source);
    }

    bool Find(SkillState state, IBattle battle, out HeroCombatant source)
    {
        source = null;
        foreach (var h in Watch.Heroes(watch, state.Owner, battle))
        {
            if (h == null || h.IsSummon) continue;
            bool below = !h.Health.IsDead && h.Health.Normalized * 100f <= healthPercent + 0.001f;
            if (!below)
            {
                if (!oncePerHero) state.FiredFor.Remove(h);      // healed back up (or dead): re-arm
                continue;
            }
            if (state.FiredFor.Contains(h)) continue;
            if (source == null || h.Health.Normalized < source.Health.Normalized) source = h;   // lowest first
        }
        return source != null;
    }
}

/// <summary>Fires the moment a watched hero would be killed; the hero survives at 1 HP and the skill runs on it.</summary>
[Serializable, SkillPart("Ally Would Die", "When a watched hero takes a hit that would kill it, it survives at 1 HP and this skill " +
                                           "is used on it at once (target it with 'Trigger Source'). Pair with Max Uses = 1 for 'once per battle'.")]
public class WouldDieTrigger : SkillTrigger
{
    public HealthWatch watch = HealthWatch.Allies;

    public override string Describe() => $"When {Watch.Text(watch)} would die, saves it";

    public override bool WouldSave(SkillState state, IBattle battle, HeroCombatant dying) =>
        dying != null && !dying.IsSummon && Watch.Heroes(watch, state.Owner, battle).Contains(dying) &&
        !(dying.Effects != null && dying.Effects.BlocksRevive);   // Soul Seal
}

// ------------------------------------------------------------------------------------------------

/// <summary>Command skills: fires at the start of chosen rounds of each 10-round cycle (or every round).</summary>
[Serializable, SkillPart("Round Start", "Fires at the start of the listed rounds of each 10-round cycle, before anyone acts " +
                                        "(e.g. 1 = start of battle; 3, 6, 9 = every third round). Empty list = every round.")]
public class RoundStartTrigger : SkillTrigger
{
    [Tooltip("Rounds of the 10-round cycle (1-10). Empty = every round.")]
    public List<int> rounds = new List<int> { 1 };
    [Tooltip("Chance to fire on each of those rounds (100 = always).")]
    [Range(0, 100)] public float chancePercent = 100f;

    public override string Describe()
    {
        string chance = chancePercent >= 100f ? "" : $"{Pct(chancePercent)} chance ";
        if (rounds == null || rounds.Count == 0) return chancePercent >= 100f ? "At the start of every round" : $"{chance}at the start of every round";
        var r = rounds.OrderBy(x => x).ToList();
        string list = r.Count == 1 ? $"round {r[0]}" : "rounds " + string.Join(r.Count == 2 ? " and " : ", ", r);
        return $"{(chance.Length > 0 ? char.ToUpper(chance[0]) + chance.Substring(1) + "at" : "At")} the start of {list} of each cycle";
    }

    public override bool CheckRoundStart(SkillState state, IBattle battle, out HeroCombatant source)
    {
        source = null;
        bool round = rounds == null || rounds.Count == 0 || rounds.Contains(battle.CycleRound);
        return round && Roll(state, chancePercent, null);
    }
}

/// <summary>Passive skills: their actions (usually a permanent self effect) apply at the start of every cycle.</summary>
[Serializable, SkillPart("Passive (Always On)", "Applies its actions at the start of the battle and of every new 10-round cycle " +
                                                "(effects clear between cycles). Use with an Apply Status Effect on Self that lasts the whole fight.")]
public class PassiveTrigger : SkillTrigger
{
    public override bool IsPassive => true;
    public override string Describe() => "Always active (passive)";

    public override bool CheckRoundStart(SkillState state, IBattle battle, out HeroCombatant source)
    {
        source = null;
        return battle.CycleRound == 1;
    }
}

public enum FallWatch
{
    [Tooltip("An enemy this hero dealt the final blow to.")] HeroDefeatsEnemy,
    [Tooltip("Any teammate falls (not the hero itself).")] AllyFalls,
    [Tooltip("Any enemy falls.")] EnemyFalls,
}

/// <summary>Fires when a hero falls: a kill by this hero (Bloodlust), or an ally going down (Vengeful Spirits).</summary>
[Serializable, SkillPart("Hero Falls", "Fires right after a hero is defeated: one this hero defeated, any ally, or any enemy. " +
                                       "'Trigger Source' targets the fallen hero.")]
public class HeroFallsTrigger : SkillTrigger
{
    public override bool RepeatsInRound => true;   // every hit / every fall counts (user, 2026-12-30)
    public FallWatch watch = FallWatch.HeroDefeatsEnemy;

    public override string Describe() => watch switch
    {
        FallWatch.AllyFalls => "When an ally falls",
        FallWatch.EnemyFalls => "When an enemy falls",
        _ => "When this hero defeats an enemy",
    };

    public override bool CheckDeath(SkillState state, IBattle battle, HeroCombatant fallen, HeroCombatant killer, out HeroCombatant source)
    {
        source = fallen;
        var owner = state.Owner;
        if (fallen == null || fallen == owner || fallen.IsSummon) return false;
        bool ally = battle.TeamOf(owner).Contains(fallen);
        switch (watch)
        {
            case FallWatch.AllyFalls: return ally;
            case FallWatch.EnemyFalls: return !ally;
            default: return !ally && killer == owner;
        }
    }
}

/// <summary>Fires at the end of every round (after everyone acted, before effects tick).</summary>
[Serializable, SkillPart("Round End", "Fires at the end of every round, after everyone acted and before buffs and debuffs tick.")]
public class RoundEndTrigger : SkillTrigger
{
    [Range(0, 100)] public float chancePercent = 100f;

    public override string Describe() => chancePercent >= 100f ? "At the end of every round" : $"{Pct(chancePercent)} chance at the end of every round";

    public override bool CheckRoundEnd(SkillState state, IBattle battle, out HeroCombatant source)
    {
        source = null;
        return Roll(state, chancePercent, null);
    }
}

/// <summary>Start of the battle (and of every cycle), plus once each time the hero's own HP first drops below a threshold.</summary>
[Serializable, SkillPart("Battle Start + HP Thresholds", "Fires at the start of the battle and of every new cycle, and once per match " +
                                                       "the first time the hero's own HP drops to or below each listed %.")]
public class StartAndHealthTrigger : SkillTrigger
{
    [Tooltip("Own HP % thresholds; each fires once per match.")]
    public List<float> healthPercents = new List<float> { 75f, 20f };

    public override string Describe()
    {
        var list = healthPercents == null || healthPercents.Count == 0 ? "" :
            " and when its HP first drops below " + string.Join(" and ", healthPercents.OrderByDescending(p => p).Select(p => $"{p:0.#}%"));
        return "At the start of the battle (and each cycle)" + list;
    }

    public override bool CheckRoundStart(SkillState state, IBattle battle, out HeroCombatant source)
    {
        source = null;
        return battle.CycleRound == 1;
    }

    public override bool CheckReaction(SkillState state, IBattle battle, out HeroCombatant source)
    {
        source = null;
        var h = state.Owner;
        if (h == null || h.Health.IsDead || healthPercents == null) return false;
        foreach (var p in healthPercents.OrderBy(x => x))
        {
            string key = "hp<=" + p;
            if (state.MatchFlags.Contains(key) || h.Health.Normalized * 100f > p + 0.001f) continue;
            // mark every threshold already passed (a big hit can cross two at once: fire once)
            foreach (var q in healthPercents) if (h.Health.Normalized * 100f <= q + 0.001f) state.MatchFlags.Add("hp<=" + q);
            return true;
        }
        return false;
    }
}

/// <summary>What a stun stops (user, 2027-01-01): the normal attack (the turn is skipped) and Active and Assault skills,
/// whatever sets them off. Command and Passive skills, and heroes' own skills, keep working.</summary>
public static class StunRule
{
    public static bool Stops(SkillDefinition skill) => skill != null && (skill.type == SkillType.Active || skill.type == SkillType.Assault);
    public static bool Stops(SkillState state) =>
        state != null && Stops(state.Definition) && state.Owner != null && state.Owner.Effects != null && state.Owner.Effects.IsTurnBlocked;
}
