using UnityEngine;

/// <summary>Battle hero data (POCO; Unity uses the Hero MonoBehaviour).</summary>
public sealed class Hero
{
    public HeroStats BaseStats { get; set; }
    public string DisplayName { get; set; } = "Hero";
    public int BaseMaxHealth { get; set; } = 100;
    public Func<HeroStats, HeroStats>? StatModifier { get; set; }

    public HeroStats Stats => StatModifier != null ? StatModifier(BaseStats) : BaseStats;
    public int MaxHealth
    {
        get
        {
            float bonus = StatModifier != null ? 0f : 0f;
            if (StatModifierTarget != null) bonus = StatModifierTarget.MaxHealthPercent;
            return bonus == 0f
                ? BaseMaxHealth
                : Mathf.Max(1, CombatFormulas.Round(BaseMaxHealth * (1f + bonus / 100f)));
        }
    }

    internal HeroStatusEffects? StatModifierTarget { get; set; }

    public Hero() { BaseStats = new HeroStats(10, 10, 10, 0, 10, 10); }
    public Hero(string name, HeroStats stats, int maxHealth)
    {
        DisplayName = name;
        BaseStats = stats;
        BaseMaxHealth = maxHealth;
    }
}