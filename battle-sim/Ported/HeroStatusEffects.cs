using BattleSim;
using UnityEngine;

/// <summary>Buffs/debuffs on a hero (ported from Unity <c>HeroStatusEffects</c>).</summary>
public sealed class HeroStatusEffects
{
    readonly HeroCombatant self;
    readonly HeroHealth health;
    readonly List<StatusEffectInstance> active = new();
    readonly StatModifiers mods = new();
    readonly SimHitEffects fightBonuses = new();

    public HeroStatusEffects(HeroCombatant self)
    {
        this.self = self;
        health = self.Health;
        health.HealingModifier = () => HealingMultiplier;
    }

    public IReadOnlyList<StatusEffectInstance> Active => active;
    public SimHitEffects Modifiers => fightBonuses;
    /// <summary>Event rules for the whole fight (FightRules).</summary>
    public float[] Rules = [];

    public HeroStats ModifyStats(HeroStats baseStats)
    {
        if (active.Count == 0) return baseStats;
        mods.Clear();
        foreach (var e in active)
            foreach (var c in e.Definition.components)
                c?.ModifyStats(e, mods);
        return mods.Apply(baseStats);
    }

    public bool Apply(StatusEffectDefinition def, int rounds, HeroCombatant? caster)
    {
        if (def == null || health.IsDead) return false;
        rounds = Mathf.Max(1, rounds);

        var existing = active.Find(e => e.Definition == def);
        var inst = existing ?? new StatusEffectInstance { Definition = def, Target = self };
        if (existing != null && existing.Stacks < Mathf.Max(1, def.maxStacks)) existing.Stacks++;
        inst.Caster = caster;
        inst.CasterStats = caster != null ? caster.Hero.Stats : default;
        inst.CasterMaxHealth = caster != null ? caster.Health.Max : 0;
        inst.RoundsLeft = rounds;
        inst.TurnsSeenThisRound = 0;
        if (existing == null) active.Add(inst);
        foreach (var c in def.components) c?.OnApplied(inst, existing != null);
        return existing != null;
    }

    public enum ApplyOutcome { Added, Refreshed, Resisted, Immune, Failed }

    public ApplyOutcome TryApply(StatusEffectDefinition def, int rounds, HeroCombatant? caster, Random? rng)
    {
        if (def == null || health.IsDead) return ApplyOutcome.Failed;
        foreach (var e in active)
            foreach (var c in e.Definition.components)
                if (c != null && c.GrantsImmunity(e, def)) return ApplyOutcome.Immune;
        if (def.isControl)
        {
            float resist = Max(c => c.ControlResistPercent);
            float roll = rng != null ? (float)rng.NextDouble() : BattleRandom.Value;
            if (resist > 0f && roll * 100f < resist) return ApplyOutcome.Resisted;
        }
        return Apply(def, rounds, caster) ? ApplyOutcome.Refreshed : ApplyOutcome.Added;
    }

    float Sum(Func<StatusEffectComponent, Func<StatusEffectInstance, float>> pick)
    {
        float v = 0f;
        foreach (var e in active)
            foreach (var c in e.Definition.components)
                if (c != null) v += pick(c)(e);
        return v;
    }

    float Max(Func<StatusEffectComponent, Func<StatusEffectInstance, float>> pick)
    {
        float v = 0f;
        foreach (var e in active)
            foreach (var c in e.Definition.components)
                if (c != null) v = Mathf.Max(v, pick(c)(e));
        return v;
    }

    public float OutgoingMultiplier(DamageType type, HeroCombatant target)
    {
        float pct = Sum(c => e => c.DamageDealtPercent(e, type) + c.DamageDealtPercentVs(e, type, target)) + FightRules.Dealt(Rules, type, health.Current, health.Max);
        return Mathf.Max(0f, 1f + pct / 100f) * fightBonuses.OutgoingMultiplier(type, null);
    }

    public float IncomingMultiplier(DamageType type)
    {
        float pct = Sum(c => e => c.DamageTakenPercent(e, type)) + FightRules.Taken(Rules, type);
        return Mathf.Max(0f, 1f + pct / 100f) * fightBonuses.IncomingMultiplier(type);
    }

    public float ReflectPercent(DamageType type) =>
        Sum(c => e => c.ReflectPercent(e, type)) + fightBonuses.ReflectPercent(type);

    public float CritChanceBonus => Sum(c => c.CritChancePercent) / 100f + fightBonuses.CritChanceBonus;
    public float CritDamageBonus => Sum(c => c.CritDamagePercent) / 100f + fightBonuses.CritDamageBonus;
    public float DodgeBonus => Sum(c => c.DodgePercent) / 100f + fightBonuses.DodgeBonus;
    public float IgnoreDodge => Mathf.Clamp01(Max(c => c.IgnoreDodgePercent) / 100f + fightBonuses.IgnoreDodge);
    public float MissChance => Mathf.Clamp01(Max(c => c.MissChancePercent) / 100f + fightBonuses.MissChance);
    public float HealingMultiplier =>
        Mathf.Max(0f, 1f + (Sum(c => c.HealingReceivedPercent) + FightRules.Healed(Rules)) / 100f) * fightBonuses.HealingMultiplier;
    public float LifestealPercent => Sum(c => c.LifestealPercent) + fightBonuses.LifestealPercent;
    public float ShareDamagePercent => Mathf.Max(Max(c => c.ShareDamagePercent), fightBonuses.ShareDamagePercent);
    public float MaxHealthPercent => Sum(c => e => c.MaxHealthPercent(e));
    public float BuffPower => Mathf.Max(0f, 1f + Sum(c => e => c.BuffPowerPercent(e)) / 100f);

    // ---- counters (2027-01-01) ----
    bool Has(Func<StatusEffectComponent, StatusEffectInstance, bool> test)
    {
        foreach (var e in active)
            foreach (var c in e.Definition.components)
                if (c != null && test(c, e)) return true;
        return false;
    }
    public bool BlocksRevive => Has((c, e) => c.BlocksRevive(e));
    public bool BlocksExecute => Has((c, e) => c.BlocksExecute(e));
    public bool IgnoresTaunt => Has((c, e) => c.IgnoresTaunt(e));
    public float ReductionIgnored => Mathf.Clamp01(Max(c => c.ReductionIgnoredPercent) / 100f);
    public bool BlocksExtraAttacks => Has((c, e) => c.BlocksExtraAttacks(e));
    public bool PassivesSuppressed => Has((c, e) => c.SuppressesPassives(e));
    public float CritChanceAgainst => Sum(c => e => c.CritChanceAgainstPercent(e)) / 100f;
    public float CritDamageAgainst => Sum(c => e => c.CritDamageAgainstPercent(e)) / 100f;
    /// <summary>Unity clears effects at death and remembers the seal; here a dead hero keeps its effects.</summary>
    public bool SealedAtDeath => BlocksRevive;

    public float CounterChance(out float power)
    {
        power = fightBonuses.counterPower;
        float chance = fightBonuses.CounterChance(out var fp);
        foreach (var e in active)
            foreach (var c in e.Definition.components)
            {
                if (c == null || c.CounterChancePercent(e) <= chance * 100f) continue;
                chance = c.CounterChancePercent(e) / 100f;
                power = c.CounterPower(e);
            }
        if (chance == 0f && fp > 0f) { power = fp; return fightBonuses.counterChancePercent / 100f; }
        return chance;
    }

    public bool ReflectsToAllEnemies =>
        active.Exists(e => Any(e, c => c.ReflectsToAllEnemies(e))) || fightBonuses.ReflectsToAllEnemies;

    public bool ConfuseHitsOwnSide => active.Exists(e => Any(e, c => c.ConfuseHitsOwnSide(e)));
    public float ConfuseChance => Mathf.Clamp01(Max(c => c.ConfuseChancePercent) / 100f);

    public bool IsDisarmed => active.Exists(e => Any(e, c => c.BlocksAttack(e)));
    public bool IsSilenced => active.Exists(e => Any(e, c => c.BlocksSkills(e)));
    public bool IsBound => active.Exists(e => Any(e, c => c.BlocksTurnActions(e)));

    public StatusEffectDefinition? Find(Func<StatusEffectComponent, StatusEffectInstance, bool> test)
    {
        foreach (var e in active)
            if (Any(e, c => test(c, e))) return e.Definition;
        return null;
    }

    public void NoteTurn()
    {
        foreach (var e in active) e.TurnsSeenThisRound++;
    }

    public void ClearForCycle()
    {
        if (active.Count == 0) return;
        var all = active.Where(e => !e.Definition.survivesCycles).ToArray();   // Unity ClearForCycle
        if (all.Length == 0) return;
        foreach (var e in all) active.Remove(e);
        foreach (var e in all) Removed(e);
    }

    public int RemoveAurasFrom(HeroCombatant caster)
    {
        int removed = 0;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var e = active[i];
            if (!e.Definition.endsWhenCasterFalls || e.Caster != caster) continue;
            active.RemoveAt(i);
            Removed(e);
            removed++;
        }
        return removed;
    }

    public bool Has(StatusEffectDefinition def) => active.Exists(e => e.Definition == def);
    public StatusEffectInstance? Get(StatusEffectDefinition def) => active.Find(e => e.Definition == def);

    public bool IsTaunting => active.Exists(e => Any(e, c => c.Taunts(e)));
    public bool Guards(HeroCombatant hero) =>
        hero != null && active.Exists(e => Any(e, c => c.Guards(e, hero)));
    public bool HasGuaranteedCrit =>
        active.Exists(e => Any(e, c => c.GuaranteesCrit(e))) || fightBonuses.HasGuaranteedCrit;

    public void ConsumeOnAttack(IBattle battle)
    {
        int removed = active.RemoveAll(e => Any(e, c => c.UsedUpByAttack(e)));
        _ = battle;
        if (removed > 0) fightBonuses.guaranteedCrit = false;
    }

    public int RemoveKind(EffectKind kind, int count = 0)
    {
        int removed = 0;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (active[i].Definition.kind != kind || !active[i].Definition.removable) continue;
            var gone = active[i];
            active.RemoveAt(i);
            Removed(gone);
            removed++;
            if (count > 0 && removed >= count) break;
        }
        return removed;
    }

    public void Clear() => active.Clear();

    public bool IsTurnBlocked => active.Exists(e => e.BlocksTurn);

    public bool TryBlockTurn(out StatusEffectDefinition? blocker)
    {
        foreach (var e in active)
        {
            if (!e.BlocksTurn) continue;
            e.TurnsBlockedThisRound++;
            blocker = e.Definition;
            return true;
        }
        blocker = null;
        return false;
    }

    public void TickRoundEnd(IBattle battle)
    {
        if (active.Count == 0) return;

        foreach (var e in active.ToArray())
        {
            if (health.IsDead) break;
            foreach (var c in e.Definition.components) c?.OnRoundEnd(e, battle);
        }
        if (health.IsDead) { Clear(); return; }

        for (int i = active.Count - 1; i >= 0; i--)
        {
            var e = active[i];
            bool hold = false;
            foreach (var c in e.Definition.components)
                if (c != null && c.HoldsDuration(e)) hold = true;
            if (e.Definition.countsTurns && e.TurnsSeenThisRound == 0 && !e.Permanent) hold = true;
            e.TurnsBlockedThisRound = 0;
            e.TurnsSeenThisRound = 0;
            if (hold || e.Permanent) continue;

            e.RoundsLeft--;
            if (e.RoundsLeft <= 0)
            {
                active.RemoveAt(i);
                Removed(e);
                battle?.Log($"  {battle.NameOf(self)}'s {e.Definition.ColoredName} wears off");
            }
        }
    }

    static void Removed(StatusEffectInstance e)
    {
        foreach (var c in e.Definition.components) c?.OnRemoved(e);
    }

    static bool Any(StatusEffectInstance e, Func<StatusEffectComponent, bool> test)
    {
        foreach (var c in e.Definition.components) if (c != null && test(c)) return true;
        return false;
    }
}