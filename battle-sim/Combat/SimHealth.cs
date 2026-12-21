using UnityEngine;

namespace BattleSim;

/// <summary>HP and shield without Unity presentation (ported from HeroHealth.TakeDamage / Heal).</summary>
public sealed class SimHealth
{
    public int Max { get; private set; }
    public int Current { get; private set; }
    public int Shield { get; private set; }
    public float Normalized => Max > 0 ? (float)Current / Max : 0f;
    public bool IsDead => Current <= 0;

    /// <summary>Multiplier on healing (1 = normal).</summary>
    public Func<float>? HealingModifier { get; set; }

    public SimHealth(int max, int current = -1)
    {
        Max = Math.Max(1, max);
        Current = current < 0 ? Max : Math.Clamp(current, 0, Max);
    }

    public void Reset(int max, int current, int shield = 0)
    {
        Max = Math.Max(1, max);
        Current = Math.Clamp(current, 0, Max);
        Shield = Math.Max(0, shield);
    }

    public void SetCurrent(int value) => Current = Math.Clamp(value, 0, Max);

    public void AddShield(int amount)
    {
        if (IsDead || amount <= 0) return;
        Shield += amount;
    }

    public DamageResult TakeDamage(DamageResult result)
    {
        if (IsDead) return result;
        if (!result.dodged)
        {
            int toHealth = result.amount;
            if (Shield > 0)
            {
                result.absorbed = Math.Min(Shield, toHealth);
                Shield -= result.absorbed;
                toHealth -= result.absorbed;
            }
            Current = Math.Max(0, Current - toHealth);
        }
        return result;
    }

    public DamageResult TakeDamage(int amount) =>
        TakeDamage(new DamageResult { type = DamageType.Physical, amount = Math.Max(0, amount) });

    public int Heal(int amount)
    {
        if (IsDead || amount <= 0) return 0;
        if (HealingModifier != null) amount = CombatFormulas.Round(amount * HealingModifier());
        if (amount <= 0) return 0;
        int before = Current;
        Current = Math.Min(Max, Current + amount);
        return Current - before;
    }
}