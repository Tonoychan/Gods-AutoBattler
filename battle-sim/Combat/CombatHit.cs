using UnityEngine;

namespace BattleSim;

/// <summary>Melee sim hit pipeline for <see cref="FightUnit"/> (skills use global <see cref="Combat"/>).</summary>
public static class CombatHit
{
    public static DamageResult Hit(ISimBattle battle, FightUnit? attacker, FightUnit target, float raw, SimHitSpec spec)
    {
        if (target.Health.IsDead) return new DamageResult { type = spec.type };
        if (attacker == target) spec.isReaction = true;

        var aFx = attacker?.Effects;
        var tFx = target.Effects;

        if (aFx != null) raw *= aFx.OutgoingMultiplier(spec.type, target);
        if (tFx != null) raw *= tFx.IncomingMultiplier(spec.type);

        var mods = new HitModifiers { armourPenetration = spec.armourPenetration };
        if (aFx != null)
        {
            mods.critChanceBonus = aFx.CritChanceBonus;
            mods.critDamageBonus = aFx.CritDamageBonus;
            mods.ignoreDodge = aFx.IgnoreDodge;
            mods.missChance = aFx.MissChance;
        }
        if (tFx != null) mods.dodgeBonus = tFx.DodgeBonus;

        var attackerStats = attacker != null ? attacker.Stats : default;
        var r = CombatFormulas.ResolveDamage(raw, attackerStats, target.Stats, spec.type, mods,
            spec.canDodge, spec.canCrit, spec.rng,
            spec.forceCrit || (aFx != null && aFx.HasGuaranteedCrit));

        if (!r.dodged && !spec.isReaction) r.amount -= ShareDamage(battle, target, r.amount);

        if (attacker != null) target.LastAttacker = attacker;
        r.ownImpact = spec.ownImpact;
        r = target.Health.TakeDamage(r);
        spec.onApplied?.Invoke(r);
        if (r.dodged || attacker == null) return r;

        if (aFx != null && attacker != target && !attacker.Health.IsDead)
        {
            float steal = aFx.LifestealPercent;
            if (steal > 0f)
            {
                int healed = attacker.Health.Heal(CombatFormulas.Round(r.amount * steal / 100f));
                if (healed > 0)
                    battle.Log($"    {Name(battle, attacker)} drains {healed} HP (lifesteal, {attacker.Health.Current}/{attacker.Health.Max})");
            }
        }

        if (spec.isReaction || tFx == null || target.Health.IsDead || attacker.Health.IsDead) return r;

        float reflect = tFx.ReflectPercent(spec.type);
        if (reflect > 0f && r.amount > 0)
        {
            int back = Mathf.Max(1, CombatFormulas.Round(r.amount * reflect / 100f));
            var victims = tFx.ReflectsToAllEnemies
                ? battle.EnemiesOf(target).Where(e => e != null && !e.Health.IsDead).ToList()
                : new List<FightUnit> { attacker };
            foreach (var v in victims)
            {
                var thorns = v.Health.TakeDamage(new DamageResult { type = DamageType.True, amount = back });
                v.LastAttacker = target;
                battle.Log($"    {Name(battle, target)}'s thorns reflect {thorns.amount} to {Name(battle, v)} " +
                           $"({v.Health.Current}/{v.Health.Max} HP)");
            }
        }

        float counter = tFx.CounterChance(out float power);
        if (counter > 0f && !attacker.Health.IsDead && Roll(spec.rng) < counter)
        {
            battle.Log($"    {Name(battle, target)} counterattacks!");
            Hit(battle, target, attacker, target.Stats.attack * power,
                new SimHitSpec
                {
                    type = DamageType.Physical,
                    canDodge = true,
                    canCrit = true,
                    isReaction = true,
                    rng = spec.rng,
                    onApplied = cr => LogDamage(battle, attacker, cr, "      "),
                });
        }

        return r;
    }

    /// <summary>Damage over time: no dodge or crit; damage-taken multipliers apply.</summary>
    public static DamageResult Tick(ISimBattle battle, FightUnit target, HeroStats casterStats, FightUnit? caster, float raw, DamageType type)
    {
        if (target.Health.IsDead) return default;
        if (target.Effects != null) raw *= target.Effects.IncomingMultiplier(type);
        var r = CombatFormulas.ResolveDamage(raw, casterStats, target.Stats, type, false, false);
        if (caster != null) target.LastAttacker = caster;
        r = target.Health.TakeDamage(r);
        return r;
    }

    public static void LogDamage(ISimBattle battle, FightUnit target, DamageResult r, string indent = "    ")
    {
        if (r.missed) { battle.Log($"{indent}missed {Name(battle, target)}! (blind)"); return; }
        if (r.dodged) { battle.Log($"{indent}{Name(battle, target)} dodged!"); return; }
        string n = r.critical ? $"{r.amount} CRIT!" : $"{r.amount}";
        string shield = r.absorbed > 0 ? $" ({r.absorbed} absorbed by shield)" : "";
        battle.Log($"{indent}{Name(battle, target)} takes {n} {r.type.ToString().ToLower()} damage{shield} " +
                   $"({target.Health.Current}/{target.Health.Max} HP)");
    }

    static int ShareDamage(ISimBattle battle, FightUnit target, int amount)
    {
        if (amount <= 1) return 0;
        foreach (var mate in battle.TeamOf(target))
        {
            if (mate == target || mate.IsSummon || mate.Health.IsDead) continue;
            float pct = mate.Effects.ShareDamagePercent;
            if (pct <= 0f) continue;
            var lowest = battle.TeamOf(mate).Where(h => h != mate && !h.IsSummon && !h.Health.IsDead)
                .OrderBy(h => h.Health.Normalized).FirstOrDefault();
            if (lowest != target) continue;
            int share = Mathf.Clamp(CombatFormulas.Round(amount * pct / 100f), 0, amount - 1);
            if (share <= 0) continue;
            mate.Health.TakeDamage(new DamageResult { type = DamageType.True, amount = share });
            battle.Log($"    {Name(battle, mate)} shares the burden: takes {share} for {Name(battle, target)}");
            return share;
        }
        return 0;
    }

    static string Name(ISimBattle battle, FightUnit h) => battle.NameOf(h);
    static float Roll(Random? rng) => rng != null ? (float)rng.NextDouble() : SimRng.Value;
}