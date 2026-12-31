using UnityEngine;

/// <summary>POCO port of HeroHealth (Combat + skill actions).</summary>
public sealed class HeroHealth
{
    readonly Hero hero;
    int current;
    int shield;
    int max;

    public Func<float>? HealingModifier { get; set; }
    /// <summary>Asked before a hit would kill the hero: an action saves it at 1 HP (Unity HeroHealth.LethalDamageInterceptor).</summary>
    public Func<DamageResult, Action?>? LethalDamageInterceptor { get; set; }

    public int Max => hero != null ? hero.MaxHealth : Math.Max(1, max);
    public int Current => current;
    public int Shield => shield;
    public float Normalized => Max > 0 ? (float)current / Max : 0f;
    public bool IsDead => current <= 0;

    public HeroHealth(Hero hero)
    {
        this.hero = hero;
        max = hero.MaxHealth;
        current = max;
    }

    public void Reset(int maxHp, int hp, int shieldPoints = 0)
    {
        max = Math.Max(1, maxHp);
        current = Math.Clamp(hp, 0, max);
        shield = Math.Max(0, shieldPoints);
    }

    public DamageResult TakeDamage(DamageResult result)
    {
        if (IsDead) return result;
        Action? saved = null;
        if (!result.dodged)
        {
            int toHealth = result.amount;
            if (shield > 0)
            {
                result.absorbed = Math.Min(shield, toHealth);
                shield -= result.absorbed;
                toHealth -= result.absorbed;
            }
            if (current - toHealth <= 0 && LethalDamageInterceptor != null) saved = LethalDamageInterceptor(result);
            current = saved != null ? 1 : Math.Max(0, current - toHealth);
        }
        saved?.Invoke();
        return result;
    }

    public void Revive(int health)
    {
        current = Math.Clamp(health, 1, Max);
        shield = 0;
    }

    public void AddShield(int amount)
    {
        if (IsDead || amount <= 0) return;
        shield += amount;
    }

    public int Heal(int amount, bool quiet = false)
    {
        if (IsDead || amount <= 0) return 0;
        if (HealingModifier != null) amount = CombatFormulas.Round(amount * HealingModifier());
        if (amount <= 0) return 0;
        int before = current;
        current = Math.Min(Max, current + amount);
        return current - before;
    }

    public (int healed, int shield) HealOverflowToShield(int amount)
    {
        if (IsDead || amount <= 0) return (0, 0);
        if (HealingModifier != null) amount = CombatFormulas.Round(amount * HealingModifier());
        int room = Max - current;
        int healed = Math.Clamp(amount, 0, room);
        int extra = amount - healed;
        if (healed > 0) current += healed;
        if (extra > 0) shield += extra;
        return (healed, extra);
    }

    public int RemoveShield(int amount)
    {
        amount = Math.Clamp(amount, 0, shield);
        if (amount == 0) return 0;
        shield -= amount;
        return amount;
    }

    public int BreakShield(float percent)
    {
        if (IsDead || shield <= 0) return 0;
        int removed = Math.Clamp(Mathf.CeilToInt(shield * percent / 100f - 0.001f), 0, shield);
        shield -= removed;
        return removed;
    }

    public void ClampToMax()
    {
        int cap = Max;
        max = cap;
        current = Math.Min(current, cap);
    }
}