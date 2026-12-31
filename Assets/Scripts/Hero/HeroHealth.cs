using System;
using UnityEngine;

/// <summary>
/// Hit points for a hero. Takes damage, plays the Hit / Death animations and raises events
/// the HUD listens to (health bar, damage numbers).
/// </summary>
[RequireComponent(typeof(Hero))]
public class HeroHealth : MonoBehaviour
{
    [Tooltip("Animator that plays Hit / Death. Found in children when empty.")]
    [SerializeField] Animator animator;
    [SerializeField] string hitTrigger = "Hit";
    [SerializeField] string deathTrigger = "Death";
    [SerializeField] string dodgeTrigger = "Dodge";

    Hero hero;
    int current;
    int shield;

    /// <summary>
    /// Asked before a hit would kill the hero. Return an action to save it (the hero is left at 1 HP and the
    /// action runs right after, e.g. a heal), or null to let it die. Set by the battle (death-preventing skills).
    /// </summary>
    public Func<DamageResult, Action> LethalDamageInterceptor;

    /// <summary>Multiplier on healing received (heal breakers...). Set by HeroStatusEffects.</summary>
    public Func<float> HealingModifier;

    /// <summary>(current, max)</summary>
    public event Action<int, int> HealthChanged;
    /// <summary>Raised for every incoming attack, including dodges (amount 0).</summary>
    public event Action<DamageResult> Damaged;
    public event Action<int> Healed;
    public event Action Died;

    /// <summary>From the Hero: its definition, or its custom value when stats are overridden.</summary>
    public int Max => (hero != null || (hero = GetComponent<Hero>()) != null) ? hero.MaxHealth : 100;
    public int Current => current;
    /// <summary>Shield points: soak damage before health does.</summary>
    public int Shield => shield;
    public float Normalized => (float)current / Max;
    /// <summary>This much HP can't run out (an event boss): the labels show the damage it took instead.</summary>
    public const int Endless = 10_000_000;
    public bool IsDead => current <= 0;

    void Awake()
    {
        if (hero == null) hero = GetComponent<Hero>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        current = Max;
    }

    /// <summary>Applies a resolved attack (see CombatFormulas.ResolveAttack). Returns it with 'absorbed' (shield) filled in.</summary>
    public DamageResult TakeDamage(DamageResult result)
    {
        if (IsDead) return result;

        Action saved = null;
        if (!result.dodged)
        {
            int toHealth = result.amount;
            if (shield > 0)
            {
                result.absorbed = Mathf.Min(shield, toHealth);
                shield -= result.absorbed;
                toHealth -= result.absorbed;
            }
            if (current - toHealth <= 0 && LethalDamageInterceptor != null) saved = LethalDamageInterceptor(result);
            current = saved != null ? 1 : Mathf.Max(0, current - toHealth);
        }
        Damaged?.Invoke(result);
        if (result.dodged)
        {
            // sidestep (heroes without Dodge art just show the MISS number)
            if (hero == null) hero = GetComponent<Hero>();
            // only from a standing pose: a trigger set mid-swing or mid-flinch would wait and play later, out of place
            if (hero != null && hero.Definition != null && hero.Definition.Has(HeroAnimation.Dodge) && animator != null &&
                (animator.GetCurrentAnimatorStateInfo(0).IsName("Idle") || animator.GetCurrentAnimatorStateInfo(0).IsName("Stunned")))
                SetTrigger(dodgeTrigger);
            return result;
        }

        HealthChanged?.Invoke(current, Max);

        if (IsDead)
        {
            SetTrigger(deathTrigger);
            Died?.Invoke();
        }
        else
        {
            SetTrigger(hitTrigger);
        }
        saved?.Invoke();
        return result;
    }

    /// <summary>Adds shield points (they soak damage before health).</summary>
    public void AddShield(int amount)
    {
        if (IsDead || amount <= 0) return;
        shield += amount;
        HealthChanged?.Invoke(current, Max);
    }

    /// <summary>Plain damage with no type / crit info.</summary>
    public DamageResult TakeDamage(int amount) =>
        TakeDamage(new DamageResult { type = DamageType.Physical, amount = Mathf.Max(0, amount) });

    /// <summary>Takes away shield points (a timed shield running out). Returns the points removed.</summary>
    public int RemoveShield(int amount)
    {
        amount = Mathf.Clamp(amount, 0, shield);
        if (amount == 0) return 0;
        shield -= amount;
        HealthChanged?.Invoke(current, Max);
        return amount;
    }

    /// <summary>Removes a % of the shield (shield shatter). Returns the points removed.</summary>
    public int BreakShield(float percent)
    {
        if (IsDead || shield <= 0) return 0;
        int removed = Mathf.Clamp(Mathf.CeilToInt(shield * percent / 100f - 0.001f), 0, shield);
        shield -= removed;
        HealthChanged?.Invoke(current, Max);
        return removed;
    }

    /// <summary>Heals (scaled by healing modifiers). Returns the health actually restored.</summary>
    /// <param name="quiet">Fill the bar without the heal number and look (e.g. a max-HP buff filling its new HP).</param>
    public int Heal(int amount, bool quiet = false)
    {
        if (IsDead || amount <= 0) return 0;
        if (HealingModifier != null) amount = CombatFormulas.Round(amount * HealingModifier());
        if (amount <= 0) return 0;
        int before = current;
        current = Mathf.Min(Max, current + amount);
        if (current == before) return 0;
        if (!quiet) Healed?.Invoke(current - before);
        HealthChanged?.Invoke(current, Max);
        return current - before;
    }

    /// <summary>Max HP changed (a max-HP buff ended): keeps health at or below it and redraws the bar.</summary>
    public void ClampToMax()
    {
        if (current > Max) current = Max;
        HealthChanged?.Invoke(current, Max);
    }

    /// <summary>Heals; whatever would go above max HP becomes shield instead. Returns (healed, shield gained).</summary>
    public (int healed, int shield) HealOverflowToShield(int amount)
    {
        if (IsDead || amount <= 0) return (0, 0);
        if (HealingModifier != null) amount = CombatFormulas.Round(amount * HealingModifier());
        int room = Max - current;
        int healed = Mathf.Clamp(amount, 0, room);
        int extra = amount - healed;
        if (healed > 0)
        {
            current += healed;
            Healed?.Invoke(healed);
        }
        if (extra > 0) shield += extra;
        if (healed > 0 || extra > 0) HealthChanged?.Invoke(current, Max);
        return (healed, extra);
    }

    /// <summary>Sets health directly (e.g. a summon starting at a fraction of its max).</summary>
    public void SetCurrent(int value)
    {
        current = Mathf.Clamp(value, 0, Max);
        HealthChanged?.Invoke(current, Max);
    }

    /// <summary>A fallen hero stands again with this HP, no shield.</summary>
    public void Revive(int health)
    {
        current = Mathf.Clamp(health, 1, Max);
        shield = 0;
        HealthChanged?.Invoke(current, Max);
    }

    /// <summary>Back to the health it starts a fight with (0 = full), no shield (does not replay animations).</summary>
    public void ResetHealth(int start = 0)
    {
        current = start > 0 ? Mathf.Min(start, Max) : Max;
        shield = 0;
        HealthChanged?.Invoke(current, Max);
    }

    void SetTrigger(string trigger)
    {
        if (animator != null && animator.runtimeAnimatorController != null && !string.IsNullOrEmpty(trigger))
            animator.SetTrigger(trigger);
    }

    // ---- Quick tests: right-click the component header in Play Mode ----
    [ContextMenu("Test/Take 15 Damage")]   void TestHit()   => TakeDamage(15);
    [ContextMenu("Test/Take 30 Crit")]     void TestCrit()  => TakeDamage(new DamageResult { type = DamageType.Physical, amount = 30, critical = true });
    [ContextMenu("Test/Take 12 Magical")]  void TestMagic() => TakeDamage(new DamageResult { type = DamageType.Magical, amount = 12 });
    [ContextMenu("Test/Dodge")]            void TestDodge() => TakeDamage(new DamageResult { dodged = true });
    [ContextMenu("Test/Heal 25")]          void TestHeal()  { Heal(25); }
    [ContextMenu("Test/Shield 20")]        void TestShield() => AddShield(20);
}
