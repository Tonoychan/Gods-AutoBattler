using UnityEngine;

public enum FormationRow { Front, Back }

/// <summary>POCO port of HeroCombatant for server-side skill execution (step 1b.3).</summary>
public sealed class HeroCombatant
{
    public Hero Hero { get; }
    public HeroHealth Health { get; }
    public HeroStatusEffects Effects { get; }
    public FormationRow Row { get; set; } = FormationRow.Front;
    public Vector2Int GridCell { get; set; } = new(-1, -1);
    public bool IsSummon { get; set; }
    public HeroCombatant? SummonOwner { get; set; }
    public bool IsDummy { get; set; }
    public HeroCombatant? LastAttacker { get; set; }

    public HeroCombatant(string id, HeroStats stats, int maxHp, int hp = -1)
    {
        Hero = new Hero(id, stats, maxHp);
        Health = new HeroHealth(Hero);
        Effects = new HeroStatusEffects(this);
        Health.HealingModifier = () => Effects.HealingMultiplier;
        if (hp >= 0) Health.Reset(maxHp, hp);
    }

    public void ShowCallout(string text, Color color) { _ = text; _ = color; }
}