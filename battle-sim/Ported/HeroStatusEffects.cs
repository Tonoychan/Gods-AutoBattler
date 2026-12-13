using BattleSim;

/// <summary>Lightweight effects container for battle-sim (full Unity version ticks every round).</summary>
public sealed class HeroStatusEffects
{
    readonly HeroCombatant owner;
    readonly List<StatusEffectInstance> active = new();
    readonly SimHitEffects hit = new();

    public HeroStatusEffects(HeroCombatant owner) => this.owner = owner;

    public IReadOnlyList<StatusEffectInstance> Active => active;

    public StatusEffectInstance? Get(StatusEffectDefinition def) =>
        active.Find(e => e.Definition == def);

    public enum ApplyOutcome { Added, Refreshed, Resisted, Immune, Failed }

    public bool Apply(StatusEffectDefinition def, int rounds, HeroCombatant? caster) =>
        TryApply(def, rounds, caster, null) is ApplyOutcome.Added or ApplyOutcome.Refreshed;

    public ApplyOutcome TryApply(StatusEffectDefinition def, int rounds, HeroCombatant? caster, Random? rng)
    {
        if (def == null || owner.Health.IsDead) return ApplyOutcome.Failed;
        rounds = Math.Max(1, rounds);
        var existing = active.Find(e => e.Definition == def);
        if (existing != null)
        {
            if (existing.Stacks < Math.Max(1, def.maxStacks)) existing.Stacks++;
            existing.RoundsLeft = rounds;
            existing.Caster = caster;
            return ApplyOutcome.Refreshed;
        }
        active.Add(new StatusEffectInstance
        {
            Definition = def,
            Target = owner,
            Caster = caster,
            RoundsLeft = rounds,
        });
        return ApplyOutcome.Added;
    }

    public int RemoveKind(EffectKind kind, int count)
    {
        int removed = 0;
        for (int i = active.Count - 1; i >= 0 && (count == 0 || removed < count); i--)
        {
            if (active[i].Definition.kind != kind || !active[i].Definition.removable) continue;
            active.RemoveAt(i);
            removed++;
        }
        return removed;
    }

    // ---- hit pipeline (delegates to SimHitEffects; status components land in 1b.4+) ----
    public SimHitEffects Modifiers => hit;

    public float OutgoingMultiplier(DamageType type, HeroCombatant target) => hit.OutgoingMultiplier(type, null);
    public float IncomingMultiplier(DamageType type) => hit.IncomingMultiplier(type);
    public float ReflectPercent(DamageType type) => hit.ReflectPercent(type);
    public float CritChanceBonus => hit.CritChanceBonus;
    public float CritDamageBonus => hit.CritDamageBonus;
    public float DodgeBonus => hit.DodgeBonus;
    public float IgnoreDodge => hit.IgnoreDodge;
    public float MissChance => hit.MissChance;
    public float HealingMultiplier => hit.HealingMultiplier;
    public float LifestealPercent => hit.LifestealPercent;
    public float ShareDamagePercent => hit.ShareDamagePercent;
    public bool ReflectsToAllEnemies => hit.ReflectsToAllEnemies;
    public bool HasGuaranteedCrit => hit.HasGuaranteedCrit;

    public float CounterChance(out float power) => hit.CounterChance(out power);

    public void Clear() => active.Clear();

    public void ClearForCycle() => active.Clear();

    public void NoteTurn() { }

    public bool TryBlockTurn(out StatusEffectDefinition? blocker)
    {
        blocker = null;
        return false;
    }

    public bool IsSilenced => false;
    public bool IsDisarmed => false;
    public bool IsBound => false;
    public bool IsTurnBlocked => false;
    public bool IsTaunting => false;
    public float ConfuseChance => 0f;
    public bool ConfuseHitsOwnSide => false;

    public bool Guards(HeroCombatant target) => false;

    public StatusEffectDefinition? Find(Func<StatusEffectComponent, StatusEffectInstance, bool> test) => null;

    public int RemoveAurasFrom(HeroCombatant fallen) => 0;

    public void ConsumeOnAttack(IBattle battle) { }
}