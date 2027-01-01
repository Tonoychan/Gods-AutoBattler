using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Sum of every active stat change on a hero: percent of base + flat, per stat.</summary>
public class StatModifiers
{
    readonly float[] percent = new float[6];
    readonly int[] flat = new int[6];

    public void Clear()
    {
        Array.Clear(percent, 0, percent.Length);
        Array.Clear(flat, 0, flat.Length);
    }

    public void Add(HeroStatType stat, float pct, int add)
    {
        percent[(int)stat] += pct;
        flat[(int)stat] += add;
    }

    public HeroStats Apply(HeroStats baseStats)
    {
        var s = baseStats;
        for (int i = 0; i < 6; i++)
        {
            var t = (HeroStatType)i;
            if (percent[i] == 0f && flat[i] == 0) continue;
            s.Set(t, CombatFormulas.Round(baseStats.Get(t) * (1f + percent[i] / 100f)) + flat[i]);
        }
        return s;
    }
}

/// <summary>One active buff/debuff on a hero.</summary>
public class StatusEffectInstance
{
    public StatusEffectDefinition Definition;
    public HeroCombatant Target;
    public HeroCombatant Caster;
    /// <summary>Caster's stats / max HP when applied (damage-over-time snapshots them).</summary>
    public HeroStats CasterStats;
    public int CasterMaxHealth;
    public int RoundsLeft;
    public int Stacks = 1;
    public int TurnsBlockedThisRound;
    /// <summary>Turns the hero had (or lost) this round while affected (for effects that count turns).</summary>
    public int TurnsSeenThisRound;
    /// <summary>The last damage-over-time tick (for the log).</summary>
    public DamageResult LastTick;
    /// <summary>Shield points this effect gave (timed shields take back what is left).</summary>
    public int ShieldGranted;
    /// <summary>Stacks a component has already reacted to (max HP gains heal only for new stacks).</summary>
    public int StacksSeen;

    public bool Permanent => Definition.lastsWholeFight;
    /// <summary>Stacks as the numbers use them: a buff is weaker while the hero carries a Weaken Buffs effect.</summary>
    public float Power =>
        Target == null || Target.Effects == null ? Stacks
        : FromPassive && Target.Effects.PassivesSuppressed ? 0f
        : Definition.kind == EffectKind.Buff ? Stacks * Target.Effects.BuffPower : Stacks;
    /// <summary>Put on by a passive skill (Suppress switches these off).</summary>
    public bool FromPassive;
    /// <summary>The skill that put it on (its icon shows on the hero's badge); null for fight bonuses.</summary>
    public SkillDefinition Source;

    public bool BlocksTurn
    {
        get
        {
            foreach (var c in Definition.components) if (c != null && c.BlocksTurn(this)) return true;
            return false;
        }
    }
}

/// <summary>
/// The buffs and debuffs on a hero. Effects tick and count down at the end of every round;
/// re-applying an effect refreshes its duration. Stat changes feed into Hero.Stats.
/// </summary>
[RequireComponent(typeof(Hero))]
public class HeroStatusEffects : MonoBehaviour, IHeroStatModifier
{
    readonly List<StatusEffectInstance> active = new List<StatusEffectInstance>();
    readonly StatModifiers mods = new StatModifiers();
    HeroCombatant self;
    HeroHealth health;

    /// <summary>Raised whenever an effect is added, refreshed, ticks down or is removed (the HUD redraws).</summary>
    public event Action Changed;

    public IReadOnlyList<StatusEffectInstance> Active => active;
    /// <summary>Event rules for the whole fight (FightRules).</summary>
    [NonSerialized] public float[] Rules = new float[0];

    void Awake()
    {
        self = GetComponent<HeroCombatant>();
        health = GetComponent<HeroHealth>();
        if (health != null) { health.Died += OnDied; health.HealingModifier = () => HealingMultiplier; }
    }

    void OnDestroy()
    {
        if (health != null) health.Died -= OnDied;
    }

    // ---------------- IHeroStatModifier ----------------

    public HeroStats ModifyStats(HeroStats baseStats)
    {
        if (active.Count == 0) return baseStats;
        mods.Clear();
        foreach (var e in active)
            foreach (var c in e.Definition.components)
                c?.ModifyStats(e, mods);
        return mods.Apply(baseStats);
    }

    // ---------------- API ----------------

    /// <summary>
    /// Adds the effect. If already active: adds a stack (when it stacks, up to its max) and refreshes the duration.
    /// Returns true when it was already active.
    /// </summary>
    public bool Apply(StatusEffectDefinition def, int rounds, HeroCombatant caster)
    {
        if (def == null || (health != null && health.IsDead)) return false;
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

        Changed?.Invoke();
        return existing != null;
    }

    public enum ApplyOutcome { Added, Refreshed, Resisted, Immune, Failed }

    /// <summary>Like Apply, but control effects can be resisted and immunities block the effect.</summary>
    public ApplyOutcome TryApply(StatusEffectDefinition def, int rounds, HeroCombatant caster, System.Random rng = null)
    {
        if (def == null || (health != null && health.IsDead)) return ApplyOutcome.Failed;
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

    // ---------------- hit pipeline queries ----------------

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

    /// <summary>Multiplier on damage this hero deals to that target (all damage-dealt effects).</summary>
    public float OutgoingMultiplier(DamageType type, HeroCombatant target)
    {
        float pct = 0f;
        foreach (var e in active)
            foreach (var c in e.Definition.components)
                if (c != null) pct += c.DamageDealtPercent(e, type) + c.DamageDealtPercentVs(e, type, target);
        return Mathf.Max(0f, 1f + (pct + FightRules.Dealt(Rules, type, health != null ? health.Current : 1, health != null ? health.Max : 1)) / 100f);
    }

    /// <summary>Multiplier on damage this hero takes.</summary>
    public float IncomingMultiplier(DamageType type)
    {
        float pct = 0f;
        foreach (var e in active)
            foreach (var c in e.Definition.components)
                if (c != null) pct += c.DamageTakenPercent(e, type);
        return Mathf.Max(0f, 1f + (pct + FightRules.Taken(Rules, type)) / 100f);
    }

    public float ReflectPercent(DamageType type)
    {
        float pct = 0f;
        foreach (var e in active)
            foreach (var c in e.Definition.components)
                if (c != null) pct += c.ReflectPercent(e, type);
        return pct;
    }

    public float CritChanceBonus => Sum(c => c.CritChancePercent) / 100f;
    public float CritDamageBonus => Sum(c => c.CritDamagePercent) / 100f;
    public float DodgeBonus => Sum(c => c.DodgePercent) / 100f;
    public float IgnoreDodge => Mathf.Clamp01(Max(c => c.IgnoreDodgePercent) / 100f);
    public float MissChance => Mathf.Clamp01(Max(c => c.MissChancePercent) / 100f);
    public float HealingMultiplier => Mathf.Max(0f, 1f + (Sum(c => c.HealingReceivedPercent) + FightRules.Healed(Rules)) / 100f);
    public float LifestealPercent => Sum(c => c.LifestealPercent);
    public float ShareDamagePercent => Max(c => c.ShareDamagePercent);
    /// <summary>+/- % of base max HP from every active effect.</summary>
    public float MaxHealthPercent => Sum(c => c.MaxHealthPercent);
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
    /// <summary>It had a Soul Seal when it died (its effects are cleared at death; revives check this).</summary>
    public bool SealedAtDeath { get; private set; }
    void OnDied() { SealedAtDeath = BlocksRevive; Clear(); }
    public float ConfuseChance => Mathf.Clamp01(Max(c => c.ConfuseChancePercent) / 100f);

    /// <summary>Best counterattack on the hero: chance (0..1) and power, or chance 0.</summary>
    public float CounterChance(out float power)
    {
        power = 0f;
        float chance = 0f;
        foreach (var e in active)
            foreach (var c in e.Definition.components)
            {
                if (c == null || c.CounterChancePercent(e) <= chance * 100f) continue;
                chance = c.CounterChancePercent(e) / 100f;
                power = c.CounterPower(e);
            }
        return chance > 0f && SkillDebug.ForceChances ? 1f : chance;   // VFX bench: every hit is countered
    }

    static void Removed(StatusEffectInstance e)
    {
        foreach (var c in e.Definition.components) c?.OnRemoved(e);
    }

    public bool ReflectsToAllEnemies => active.Exists(e => Any(e, c => c.ReflectsToAllEnemies(e)));
    public bool ConfuseHitsOwnSide => active.Exists(e => Any(e, c => c.ConfuseHitsOwnSide(e)));

    public bool IsDisarmed => active.Exists(e => Any(e, c => c.BlocksAttack(e)));
    public bool IsSilenced => active.Exists(e => Any(e, c => c.BlocksSkills(e)));
    public bool IsBound => active.Exists(e => Any(e, c => c.BlocksTurnActions(e)));
    /// <summary>The first active effect that matches (for log lines like "silenced by Hush Blow").</summary>
    public StatusEffectDefinition Find(Func<StatusEffectComponent, StatusEffectInstance, bool> test)
    {
        foreach (var e in active) if (Any(e, c => test(c, e))) return e.Definition;
        return null;
    }

    /// <summary>The hero's turn came (taken or lost): effects that count turns may now count down.</summary>
    public void NoteTurn()
    {
        foreach (var e in active) e.TurnsSeenThisRound++;
    }

    /// <summary>New 10-round cycle: every buff, debuff and stack clears.</summary>
    public void ClearForCycle()
    {
        if (active.Count == 0) return;
        var all = active.Where(e => !e.Definition.survivesCycles).ToArray();   // e.g. Bloodlust stays
        if (all.Length == 0) return;
        foreach (var e in all) active.Remove(e);   // gone before OnRemoved runs (max HP clamps to the new max)
        foreach (var e in all) Removed(e);
        Changed?.Invoke();
    }

    /// <summary>Removes every aura (Ends When Caster Falls) that this fallen hero applied. Returns how many.</summary>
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
        if (removed > 0) Changed?.Invoke();
        return removed;
    }

    public bool Has(StatusEffectDefinition def) => active.Exists(e => e.Definition == def);
    public StatusEffectInstance Get(StatusEffectDefinition def) => active.Find(e => e.Definition == def);

    /// <summary>Enemies must target this hero with single-target attacks.</summary>
    public bool IsTaunting => active.Exists(e => Any(e, c => c.Taunts(e)));

    /// <summary>This unit takes single-target hits aimed at that hero (e.g. Hamsa guarding Brahma).</summary>
    public bool Guards(HeroCombatant hero) => hero != null && active.Exists(e => Any(e, c => c.Guards(e, hero)));

    /// <summary>The hero's next damage is a sure crit.</summary>
    public bool HasGuaranteedCrit => active.Exists(e => Any(e, c => c.GuaranteesCrit(e)));

    /// <summary>Multiplier on damage this hero deals of a type (1 = unchanged), from every active effect.</summary>
    public float DamageDealtMultiplier(DamageType type)
    {
        float pct = 0f;
        foreach (var e in active)
            foreach (var c in e.Definition.components)
                if (c != null) pct += c.DamageDealtPercent(e, type);
        return Mathf.Max(0f, 1f + (pct + FightRules.Dealt(Rules, type, health != null ? health.Current : 1, health != null ? health.Max : 1)) / 100f);
    }

    /// <summary>After the hero attacks: removes effects that are used up by an attack (e.g. 'next attack crits').</summary>
    public void ConsumeOnAttack(IBattle battle)
    {
        int removed = active.RemoveAll(e => Any(e, c => c.UsedUpByAttack(e)));
        if (removed > 0) Changed?.Invoke();
    }

    static bool Any(StatusEffectInstance e, Func<StatusEffectComponent, bool> test)
    {
        foreach (var c in e.Definition.components) if (c != null && test(c)) return true;
        return false;
    }

    /// <summary>Removes up to count effects of a kind, newest first (count 0 = all). Returns how many.</summary>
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
        if (removed > 0) Changed?.Invoke();
        return removed;
    }

    public void Clear()
    {
        if (active.Count == 0) return;
        active.Clear();
        Changed?.Invoke();
    }

    /// <summary>True while an effect (stun...) stops the hero from acting (does not count as a lost turn).</summary>
    public bool IsTurnBlocked => active.Exists(e => e.BlocksTurn);

    /// <summary>Called when the hero's turn comes. True = an effect (stun...) makes it lose the turn.</summary>
    public bool TryBlockTurn(out StatusEffectDefinition blocker)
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

    /// <summary>End of round: every effect ticks (damage/heal over time), then counts down; finished ones are removed.</summary>
    public void TickRoundEnd(IBattle battle)
    {
        if (active.Count == 0) return;

        foreach (var e in active.ToArray())
        {
            if (health != null && health.IsDead) break;
            foreach (var c in e.Definition.components) c?.OnRoundEnd(e, battle);
        }
        if (health != null && health.IsDead) { Clear(); return; }

        for (int i = active.Count - 1; i >= 0; i--)
        {
            var e = active[i];
            bool hold = false;
            foreach (var c in e.Definition.components) if (c != null && c.HoldsDuration(e)) hold = true;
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
        Changed?.Invoke();
    }
}
