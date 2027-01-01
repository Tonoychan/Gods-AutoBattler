#nullable disable   // also compiled by battle-sim (nullable on there); Unity code has no null annotations
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum RowFilter
{
    [Tooltip("Front and back row.")] Any,
    [Tooltip("Front row only (anyone if it is empty).")] Front,
    [Tooltip("Back row only (anyone if it is empty).")] Back,
    [Tooltip("The row the attacked enemy stands in (a beam through its line).")] AttackTargetsRow,
}

public enum TargetSide
{
    Enemies,
    Allies,
    [Tooltip("Only the caster.")] Self,
}

public enum TargetCount
{
    [Tooltip("A single hero.")] One,
    [Tooltip("Up to 'Number' heroes.")] Several,
    [Tooltip("Everyone on that side.")] All,
}

public enum TargetPick
{
    [Tooltip("The battle's Target Rule (same as basic attacks).")] BattleDefault,
    Random,
    [Tooltip("Fewest current HP.")] LowestHealth,
    [Tooltip("Lowest % of max HP (best for heals).")] LowestHealthPercent,
    HighestHealth,
    [Tooltip("Highest Attack (or Intelligence, for casters).")] HighestAttack,
    [Tooltip("Closest to the caster.")] Nearest,
    [Tooltip("The hero that set the trigger off (e.g. the ally whose health dropped). Falls back to Lowest HP %.")] TriggerSource,
    [Tooltip("A random hero in the back row; anyone if the back row is empty.")] BackRow,
    [Tooltip("The enemy the hero just attacked (On Attack skills). Falls back to the battle's rule.")] AttackTarget,
    [Tooltip("Heroes with the most removable debuffs first; random when nobody has one (cleanses).")] MostDebuffs,
    [Tooltip("Units with a shield first (biggest first, summons included); else the attacked enemy, else the battle's rule.")] Shielded,
    [Tooltip("Farthest from the caster: the rearmost of the other team's lineup.")] Farthest,
    [Tooltip("Heroes with the most effects from passive skills first; random when nobody has one (Suppress).")] MostPassives,
}

/// <summary>Who a skill affects. Only living heroes are ever picked.</summary>
[Serializable]
public class SkillTargeting
{
    public TargetSide side = TargetSide.Enemies;
    public TargetCount count = TargetCount.One;
    [Min(1)] public int number = 2;
    public TargetPick pick = TargetPick.BattleDefault;
    [Tooltip("For ally skills: may the caster pick itself?")]
    public bool includeSelf = true;
    [Tooltip("Leave out the enemy the hero just attacked (e.g. 'also hits 2 other enemies').")]
    public bool excludeAttackTarget;
    [Tooltip("May summoned units (e.g. Hamsa) be picked?")]
    public bool includeSummons;
    [Tooltip("Only heroes in this row; falls back to anyone when that row is empty.")]
    public RowFilter row = RowFilter.Any;
    [Tooltip("Only heroes at or below this % of max HP (0 = no limit).")]
    [Range(0, 100)] public float maxHealthPercent;
    [Tooltip("One more target for each of these % HP the caster is at or below (e.g. 40, 15: +1 under 40%, +2 under 15%).")]
    public float[] moreBelowOwnerHp = new float[0];

    /// <summary>How many heroes a Several pick takes now (the base number plus the caster's low-HP extras).</summary>
    int Wanted(SkillContext ctx)
    {
        if (count == TargetCount.One) return 1;
        int n = Mathf.Max(1, number);
        if (moreBelowOwnerHp != null && ctx.Caster != null)
        {
            float hp = ctx.Caster.Health.Normalized * 100f;
            foreach (float p in moreBelowOwnerHp) if (hp <= p + 0.001f) n++;
        }
        return n;
    }

    /// <summary>The nearest free cell in the team's front column for a hero further back.</summary>
    public static bool FreeFrontCell(IEnumerable<HeroCombatant> team, HeroCombatant hero, out Vector2Int cell)
    {
        cell = hero.GridCell;
        var standing = team.Where(h => h != null && !h.IsSummon && !h.Health.IsDead && h.GridCell.x >= 0).ToList();
        if (hero.GridCell.x < 0 || standing.Count == 0) return false;
        int front = standing.Min(h => h.GridCell.x);
        if (hero.GridCell.x == front) return false;
        for (int d = 0; d < 4; d++)
            foreach (int y in new[] { hero.GridCell.y - d, hero.GridCell.y + d })
                if (y >= 0 && y < 4 && !standing.Any(h => h.GridCell.x == front && h.GridCell.y == y)) { cell = new Vector2Int(front, y); return true; }
        return false;
    }

    public string Describe()
    {
        if (side == TargetSide.Self) return "self";
        string many = side == TargetSide.Enemies ? "enemies" : "allies";
        string one = side == TargetSide.Enemies ? "enemy" : "ally";
        string self = (side == TargetSide.Allies && !includeSelf ? ", not self" : "") + (excludeAttackTarget ? ", not the attacked one" : "") +
                      (row == RowFilter.AttackTargetsRow ? ", the attacked one's row" : row != RowFilter.Any ? $", {row.ToString().ToLower()} row" : "") +
                      (maxHealthPercent > 0f ? $", at or below {maxHealthPercent:0.#}% HP" : "");
        switch (count)
        {
            case TargetCount.All: return $"all {many}{self}";
            case TargetCount.Several: return $"{number} {many} ({PickText}{self})";
            default: return $"one {one} ({PickText}{self})";
        }
    }

    string PickText => pick switch
    {
        TargetPick.BattleDefault => "battle's target rule",
        TargetPick.LowestHealth => "lowest HP",
        TargetPick.LowestHealthPercent => "lowest HP %",
        TargetPick.HighestHealth => "highest HP",
        TargetPick.HighestAttack => "highest ATK",
        TargetPick.Nearest => "nearest",
        TargetPick.TriggerSource => "the one that triggered it",
        TargetPick.BackRow => "back row",
        TargetPick.AttackTarget => "the attacked enemy",
        TargetPick.MostDebuffs => "debuffed first",
        TargetPick.Shielded => "shielded first",
        TargetPick.Farthest => "rearmost",
        TargetPick.MostPassives => "most passives first",
        _ => "random",
    };

    public List<HeroCombatant> Resolve(SkillContext ctx)
    {
        var caster = ctx.Caster;
        if (side == TargetSide.Self) return new List<HeroCombatant> { caster };

        var pool = (side == TargetSide.Enemies ? ctx.Battle.EnemiesOf(caster) : ctx.Battle.TeamOf(caster))
            .Where(h => h != null && !h.Health.IsDead && (side == TargetSide.Enemies || includeSelf || h != caster))
            .Where(h => includeSummons || !h.IsSummon || (side == TargetSide.Enemies && h.Effects != null && h.Effects.IsTaunting))
            .Where(h => !excludeAttackTarget || h != ctx.AttackTarget)
            .Where(h => maxHealthPercent <= 0f || h.Health.Normalized * 100f <= maxHealthPercent + 0.001f)
            .ToList();
        if (row != RowFilter.Any)
        {
            var want = row == RowFilter.AttackTargetsRow ? (ctx.AttackTarget != null ? ctx.AttackTarget.Row : FormationRow.Front)
                     : row == RowFilter.Front ? FormationRow.Front : FormationRow.Back;
            var inRow = pool.Where(h => h.Row == want).ToList();
            if (inRow.Count > 0) pool = inRow;
        }
        if (pool.Count == 0 || count == TargetCount.All) return pool;

        // taunt: single-target picks against enemies must go to taunting heroes first
        if (side == TargetSide.Enemies)
        {
            var taunters = pool.Where(h => h.Effects != null && h.Effects.IsTaunting).ToList();
            if (taunters.Count > 0)
            {
                var forced = new List<HeroCombatant>();
                int want = Wanted(ctx);
                while (forced.Count < want && taunters.Count > 0) { forced.Add(taunters[0]); pool.Remove(taunters[0]); taunters.RemoveAt(0); }
                if (forced.Count >= want) return Guarded(ctx, forced);
                var rest = ResolveFrom(ctx, pool, want - forced.Count);
                forced.AddRange(rest);
                return Guarded(ctx, forced);
            }
        }
        var picked = ResolveFrom(ctx, pool, Wanted(ctx));
        return side == TargetSide.Enemies ? Guarded(ctx, picked) : picked;
    }

    /// <summary>Single-target enemy picks: a hero with a guard (e.g. Brahma's Hamsa) is swapped for its guard.</summary>
    static List<HeroCombatant> Guarded(SkillContext ctx, List<HeroCombatant> picked)
    {
        var result = new List<HeroCombatant>(picked.Count);
        foreach (var h in picked)
        {
            var g = ctx.Battle.GuardOf(h) ?? h;
            if (!result.Contains(g)) result.Add(g);
        }
        return result;
    }

    List<HeroCombatant> ResolveFrom(SkillContext ctx, List<HeroCombatant> pool, int n)
    {

        var result = new List<HeroCombatant>();

        var preferred = pick == TargetPick.TriggerSource ? ctx.TriggerSource : pick == TargetPick.AttackTarget ? ctx.AttackTarget : null;
        if (preferred != null && pool.Contains(preferred))
        {
            result.Add(preferred);
            pool.Remove(preferred);
        }

        while (result.Count < n && pool.Count > 0)
        {
            var next = PickOne(ctx, pool);
            result.Add(next);
            pool.Remove(next);
        }
        return result;
    }

    HeroCombatant PickOne(SkillContext ctx, List<HeroCombatant> pool)
    {
        var caster = ctx.Caster;
        float Rand() => ctx.Rng != null ? (float)ctx.Rng.NextDouble() : BattleRandom.Value;
        switch (pick)
        {
            case TargetPick.BattleDefault:
                return ctx.Battle.PickDefaultTarget(caster, pool) ?? pool[0];
            case TargetPick.LowestHealth:
                return pool.OrderBy(h => h.Health.Current).ThenBy(_ => Rand()).First();
            case TargetPick.LowestHealthPercent:
            case TargetPick.TriggerSource:
                return pool.OrderBy(h => h.Health.Normalized).ThenBy(_ => Rand()).First();
            case TargetPick.HighestHealth:
                return pool.OrderByDescending(h => h.Health.Current).ThenBy(_ => Rand()).First();
            case TargetPick.HighestAttack:
                return pool.OrderByDescending(h => Mathf.Max(h.Hero.Stats.attack, h.Hero.Stats.intelligence))   // a caster's attack is its Intelligence
                           .ThenBy(_ => Rand()).First();
            case TargetPick.Nearest:
                float x = caster.transform.position.x;
                return pool.OrderBy(h => Mathf.Abs(h.transform.position.x - x)).First();
            case TargetPick.Farthest:
                float fx = caster.transform.position.x;
                return pool.OrderByDescending(h => Mathf.Abs(h.transform.position.x - fx)).First();
            case TargetPick.BackRow:
                var back = pool.Where(h => h.Row == FormationRow.Back).ToList();
                var from = back.Count > 0 ? back : pool;
                return from[Mathf.Min(from.Count - 1, (int)(Rand() * from.Count))];
            case TargetPick.MostDebuffs:
                return pool.OrderByDescending(h => h.Effects != null ? h.Effects.Active.Count(e => e.Definition.kind == EffectKind.Debuff && e.Definition.removable) : 0)
                           .ThenBy(_ => Rand()).First();
            case TargetPick.MostPassives:
                return pool.OrderByDescending(h => h.Effects != null ? h.Effects.Active.Count(e => e.FromPassive) : 0)
                           .ThenBy(_ => Rand()).First();
            case TargetPick.Shielded:
                var shielded = pool.Where(h => h.Health.Shield > 0).OrderByDescending(h => h.Health.Shield).FirstOrDefault();
                if (shielded != null) return shielded;
                if (ctx.AttackTarget != null && pool.Contains(ctx.AttackTarget)) return ctx.AttackTarget;
                return ctx.Battle.PickDefaultTarget(caster, pool) ?? pool[0];
            case TargetPick.AttackTarget:
                return ctx.Battle.PickDefaultTarget(caster, pool) ?? pool[0];
            default:
                return pool[Mathf.Min(pool.Count - 1, (int)(Rand() * pool.Count))];
        }
    }
}
