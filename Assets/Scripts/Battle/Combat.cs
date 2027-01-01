using System.Linq;
using UnityEngine;

/// <summary>Options for one hit (see Combat.Hit).</summary>
public struct HitSpec
{
    public DamageType type;
    public bool canDodge;
    public bool canCrit;
    public bool forceCrit;
    /// <summary>Share of the target's armour ignored (0.3 = 30%).</summary>
    public float armourPenetration;
    /// <summary>Thorns, counters, shared damage...: these don't set off more reactions.</summary>
    public bool isReaction;
    /// <summary>The skill plays its own impact burst: no general hit burst on top (see DamageResult.ownImpact).</summary>
    public bool ownImpact;
    public System.Random rng;
    /// <summary>Runs right after the damage lands, before lifesteal / thorns / counters (write the hit's log line here).</summary>
    public System.Action<DamageResult> onApplied;

    public static HitSpec Normal(DamageType type) => new HitSpec { type = type, canDodge = true, canCrit = true };
}

/// <summary>
/// Every hit in the battle goes through here, so skills and effects can shape it:
///   attacker: damage dealt (+conditional), crit chance / damage, precision, blind
///   defender: damage taken (marks, Iron Skin...), dodge bonus, a guarding ally sharing the damage
///   after the hit: lifesteal on the attacker; thorns and counterattacks from the defender
/// </summary>
public static class Combat
{
    /// <summary>Damage that landed (health lost plus shield absorbed), with the hero who caused it. For battle stats.</summary>
    public static event System.Action<HeroCombatant, int> DamageDealt;

    static void Credit(HeroCombatant source, HeroCombatant target, DamageResult r)
    {
        if (source == null || source == target || r.dodged) return;
        int n = r.amount + r.absorbed;
        if (n > 0) DamageDealt?.Invoke(source, n);
    }

    /// <summary>Resolves raw damage from attacker to target and applies it. Returns the result (with shield absorption).</summary>
    public static DamageResult Hit(IBattle battle, HeroCombatant attacker, HeroCombatant target, float raw, HitSpec spec)
    {
        if (target == null || target.Health.IsDead) return new DamageResult { type = spec.type };
        if (attacker == target) spec.isReaction = true;     // a confused hero hitting itself sets nothing else off
        var aFx = attacker != null ? attacker.Effects : null;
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
                                             spec.canDodge, spec.canCrit, spec.rng, spec.forceCrit || (aFx != null && aFx.HasGuaranteedCrit));

        if (!r.dodged && !spec.isReaction) r.amount -= ShareDamage(battle, target, r.amount);

        if (attacker != null) target.LastAttacker = attacker;
        r.ownImpact = spec.ownImpact;
        r.immune = !r.dodged && incoming <= 0f;
        r = target.Health.TakeDamage(r);
        Credit(attacker, target, r);
        spec.onApplied?.Invoke(r);
        if (r.dodged || attacker == null) return r;

        // ---- after the hit ----
        if (aFx != null && attacker != target && !attacker.Health.IsDead)
        {
            float steal = aFx.LifestealPercent;
            if (steal > 0f)
            {
                int healed = attacker.Health.Heal(CombatFormulas.Round(r.amount * steal / 100f));
                if (healed > 0) battle?.Log($"    {Name(battle, attacker)} drains <color=#66ff77><b>{healed}</b></color> HP " +
                                            $"<color=#9aa4b5>(lifesteal, {attacker.Health.Current}/{attacker.Health.Max})</color>");
            }
        }
        if (spec.isReaction || tFx == null || target.Health.IsDead || attacker.Health.IsDead) return r;

        float reflect = tFx.ReflectPercent(spec.type);
        if (reflect > 0f && r.amount > 0)
        {
            int back = Mathf.Max(1, CombatFormulas.Round(r.amount * reflect / 100f));
            var victims = tFx.ReflectsToAllEnemies && battle != null
                ? battle.EnemiesOf(target).Where(e => e != null && !e.Health.IsDead).ToList()
                : new System.Collections.Generic.List<HeroCombatant> { attacker };
            foreach (var v in victims)
            {
                var thorns = v.Health.TakeDamage(new DamageResult { type = DamageType.True, amount = back });
                v.LastAttacker = target;
                battle?.Log($"    {Name(battle, target)}'s thorns reflect <b>{thorns.amount}</b> to {Name(battle, v)} " +
                            $"<color=#9aa4b5>({v.Health.Current}/{v.Health.Max} HP)</color>");
            }
        }

        float counter = tFx.CounterChance(out float power);
        if (counter > 0f && !attacker.Health.IsDead && Roll(spec.rng) < counter)
        {
            target.ShowCallout("Counter!", new Color(1f, 0.55f, 0.3f));
            if (attacker.IsAttacking) attacker.FlinchAfterSwing = true;   // visual only: the flinch waits for its swing to end
            SkillVfxPlayer.Glow(target, new Color(1f, 0.55f, 0.3f));   // the buff look: an outline glow
            battle?.Log($"    {Name(battle, target)} <color=#ff9a50><b>counterattacks</b></color>!");
            var c = Hit(battle, target, attacker, target.Hero.Stats.attack * power,
                        new HitSpec { type = DamageType.Physical, canDodge = true, canCrit = true, isReaction = true, rng = spec.rng,
                                      onApplied = cr => LogDamage(battle, attacker, cr, "      ") });
        }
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
                    float chance = c != null ? c.InterceptChancePercent(e) : 0f;
                    if (chance <= 0f) continue;
                    float roll = BattleRandom.Value;
                    if (!SkillDebug.ForceChances && roll * 100f >= chance) continue;
                    factor = Mathf.Max(0f, 1f - c.InterceptReductionPercent(e) / 100f);
                    mate.ShowCallout(e.Definition.DisplayName, e.Definition.color);
                    battle.Log($"  {battle.NameOf(mate)} steps in front of {battle.NameOf(target)} <color=#9aa4b5>({e.Definition.DisplayName})</color>");
                    return mate;
                }
        }
        return target;
    }

    /// <summary>A living teammate with Share Damage takes part of a hit aimed at its lowest-HP ally. Returns the part taken.</summary>
    static int ShareDamage(IBattle battle, HeroCombatant target, int amount)
    {
        if (battle == null || amount <= 1) return 0;
        foreach (var mate in battle.TeamOf(target))
        {
            if (mate == null || mate == target || mate.IsSummon || mate.Health.IsDead || mate.Effects == null) continue;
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

    /// <summary>Damage over time (burn, poison, bleed): no dodge or crit, but damage-taken effects apply.</summary>
    public static DamageResult Tick(IBattle battle, StatusEffectInstance effect, float raw, DamageType type)
    {
        var target = effect.Target;
        if (target == null || target.Health.IsDead) return default;
        if (target.Effects != null) raw *= target.Effects.IncomingMultiplier(type);
        var r = CombatFormulas.ResolveDamage(raw, effect.CasterStats, target.Hero.Stats, type, false, false);
        r.sourceEffect = effect.Definition;
        if (effect.Caster != null) target.LastAttacker = effect.Caster;
        r = target.Health.TakeDamage(r);
        Credit(effect.Caster, target, r);
        effect.LastTick = r;
        return r;
    }

    /// <summary>Writes "X takes N damage" for a skill or reaction hit.</summary>
    public static void LogDamage(IBattle battle, HeroCombatant target, DamageResult r, string indent = "    ")
    {
        if (battle == null || target == null) return;
        if (r.missed) { battle.Log($"{indent}<color=#b0b0b0>missed {Name(battle, target)}! (blind)</color>"); return; }
        if (r.dodged) { battle.Log($"{indent}{Name(battle, target)} <color=#b0b0b0>dodged!</color>"); return; }
        string n = r.critical ? $"<color=#ffb020><b>{r.amount} CRIT!</b></color>" : $"<b>{r.amount}</b>";
        string shield = r.absorbed > 0 ? $" <color=#9fd8ff>({r.absorbed} absorbed by shield)</color>" : "";
        battle.Log($"{indent}{Name(battle, target)} takes {n} {r.type.ToString().ToLower()} damage{shield} " +
                   $"<color=#9aa4b5>({target.Health.Current}/{target.Health.Max} HP)</color>");
    }

    static string Name(IBattle battle, HeroCombatant h) => battle != null ? battle.NameOf(h) : h.Hero.DisplayName;
    static float Roll(System.Random rng) => rng != null ? (float)rng.NextDouble() : BattleRandom.Value;
}
