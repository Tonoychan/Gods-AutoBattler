using BattleSim;
using UnityEngine;

/// <summary>Server port of Assets/Scripts/Battle/Combat.cs (skills call this).</summary>
public static class Combat
{
    public static DamageResult Hit(IBattle battle, HeroCombatant? attacker, HeroCombatant target, float raw, HitSpec spec)
    {
        if (target.Health.IsDead) return new DamageResult { type = spec.type };
        if (attacker == target) spec.isReaction = true;

        var aFx = attacker?.Effects;
        var tFx = target.Effects;

        if (aFx != null) raw *= aFx.OutgoingMultiplier(spec.type, target);
        float incoming = tFx != null ? tFx.IncomingMultiplier(spec.type) : 1f;
        if (incoming < 1f && aFx != null) incoming = 1f - (1f - incoming) * (1f - aFx.ReductionIgnored);   // Piercing Will
        raw *= incoming;

        var mods = new HitModifiers { armourPenetration = spec.armourPenetration };
        if (aFx != null)
        {
            mods.critChanceBonus = aFx.CritChanceBonus;
            mods.critDamageBonus = aFx.CritDamageBonus;
            mods.ignoreDodge = aFx.IgnoreDodge;
            mods.missChance = aFx.MissChance;
        }
        if (tFx != null)
        {
            mods.dodgeBonus = tFx.DodgeBonus;
            mods.critChanceBonus += tFx.CritChanceAgainst;   // Stalwart
            mods.critDamageBonus += tFx.CritDamageAgainst;
        }

        var attackerStats = attacker != null ? attacker.Hero.Stats : default;
        var r = CombatFormulas.ResolveDamage(raw, attackerStats, target.Hero.Stats, spec.type, mods,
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
                    battle.Log($"    {Name(battle, attacker)} drains <color=#66ff77><b>{healed}</b></color> HP " +
                               $"<color=#9aa4b5>(lifesteal, {attacker.Health.Current}/{attacker.Health.Max})</color>");
            }
        }

        if (spec.isReaction || tFx == null || target.Health.IsDead || attacker.Health.IsDead) return r;

        float reflect = tFx.ReflectPercent(spec.type);
        if (reflect > 0f && r.amount > 0)
        {
            int back = Mathf.Max(1, CombatFormulas.Round(r.amount * reflect / 100f));
            var victims = tFx.ReflectsToAllEnemies
                ? battle.EnemiesOf(target).Where(e => e != null && !e.Health.IsDead).ToList()
                : new List<HeroCombatant> { attacker };
            foreach (var v in victims)
            {
                var thorns = v.Health.TakeDamage(new DamageResult { type = DamageType.True, amount = back });
                v.LastAttacker = target;
                battle.Log($"    {Name(battle, target)}'s thorns reflect <b>{thorns.amount}</b> to {Name(battle, v)} " +
                           $"<color=#9aa4b5>({v.Health.Current}/{v.Health.Max} HP)</color>");
            }
        }

        float counter = tFx.CounterChance(out float power);
        if (counter > 0f && !attacker.Health.IsDead && Roll(spec.rng) < counter)
        {
            battle.Log($"    {Name(battle, target)} <color=#ff9a50><b>counterattacks</b></color>!");
            Hit(battle, target, attacker, target.Hero.Stats.attack * power,
                new HitSpec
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

    public static DamageResult Tick(IBattle battle, StatusEffectInstance effect, float raw, DamageType type)
    {
        var target = effect.Target;
        if (target == null || target.Health.IsDead) return default;
        if (target.Effects != null) raw *= target.Effects.IncomingMultiplier(type);
        var r = CombatFormulas.ResolveDamage(raw, effect.CasterStats, target.Hero.Stats, type, false, false);
        if (effect.Caster != null) target.LastAttacker = effect.Caster;
        r = target.Health.TakeDamage(r);
        effect.LastTick = r;
        return r;
    }

    /// <summary>An ally with Intercept may step in front of an attacked hero. Returns who takes the hit; <paramref name="factor"/> = its damage.</summary>
    public static HeroCombatant Intercept(IBattle battle, HeroCombatant target, out float factor)
    {
        factor = 1f;
        foreach (var mate in battle.TeamOf(target).ToList())
        {
            if (mate == null || mate == target || mate.IsSummon || mate.Health.IsDead || mate.Effects == null || mate.Effects.IsTurnBlocked) continue;
            foreach (var e in mate.Effects.Active)
                foreach (var c in e.Definition.components)
                {
                    if (c == null) continue;
                    float chance = c.InterceptChancePercent(e);
                    if (chance <= 0f || BattleRandom.Value * 100f >= chance) continue;
                    factor = Mathf.Max(0f, 1f - c.InterceptReductionPercent(e) / 100f);
                    mate.ShowCallout(e.Definition.DisplayName, e.Definition.color);
                    battle.Log($"  {battle.NameOf(mate)} steps in front of {battle.NameOf(target)} <color=#9aa4b5>({e.Definition.DisplayName})</color>");
                    return mate;
                }
        }
        return target;
    }

    static int ShareDamage(IBattle battle, HeroCombatant target, int amount)
    {
        if (amount <= 1) return 0;
        foreach (var mate in battle.TeamOf(target))
        {
            if (mate == null || mate == target || mate.IsSummon || mate.Health.IsDead) continue;
            float pct = mate.Effects.ShareDamagePercent;
            if (pct <= 0f) continue;
            var lowest = battle.TeamOf(mate).Where(h => h != null && h != mate && !h.IsSummon && !h.Health.IsDead)
                .OrderBy(h => h.Health.Normalized).FirstOrDefault();
            if (lowest != target) continue;
            int share = Mathf.Clamp(CombatFormulas.Round(amount * pct / 100f), 0, amount - 1);
            if (share <= 0) continue;
            mate.Health.TakeDamage(new DamageResult { type = DamageType.True, amount = share });
            battle.Log($"    {Name(battle, mate)} shares the burden: takes <b>{share}</b> for {Name(battle, target)}");
            return share;
        }
        return 0;
    }

    public static void LogDamage(IBattle battle, HeroCombatant target, DamageResult r, string indent = "    ")
    {
        if (r.missed) { battle.Log($"{indent}<color=#b0b0b0>missed {Name(battle, target)}! (blind)</color>"); return; }
        if (r.dodged) { battle.Log($"{indent}{Name(battle, target)} <color=#b0b0b0>dodged!</color>"); return; }
        string n = r.critical ? $"<color=#ffb020><b>{r.amount} CRIT!</b></color>" : $"<b>{r.amount}</b>";
        string shield = r.absorbed > 0 ? $" <color=#9fd8ff>({r.absorbed} absorbed by shield)</color>" : "";
        battle.Log($"{indent}{Name(battle, target)} takes {n} {r.type.ToString().ToLower()} damage{shield} " +
                   $"<color=#9aa4b5>({target.Health.Current}/{target.Health.Max} HP)</color>");
    }

    static string Name(IBattle battle, HeroCombatant h) => battle.NameOf(h);
    static float Roll(Random? rng) => rng != null ? (float)rng.NextDouble() : BattleRandom.Value;
}