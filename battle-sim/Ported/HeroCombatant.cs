using UnityEngine;

public enum FormationRow { Front, Back }

/// <summary>POCO port of HeroCombatant for server-side skill execution (step 1b.3).</summary>
public sealed class HeroCombatant
{
    public Hero Hero { get; }
    public HeroHealth Health { get; }
    public HeroStatusEffects Effects { get; }
    public HeroSkills Skills { get; }
    public FormationRow Row { get; set; } = FormationRow.Front;
    /// <summary>Unity HeroDefinition.attackStyle: 0 battle default, 1 ranged only, 2 melee only.</summary>
    public int AttackStyle { get; set; }
    public bool ArrowShot { get; set; }
    /// <summary>Its melee attack is magical (Unity HeroDefinition.magicalMelee).</summary>
    public bool MagicalMelee { get; set; }
    /// <summary>Formation X for Nearest targeting (grid column or lane index).</summary>
    public float PositionX { get; set; }
    public float PositionY { get; set; }
    public Vector2Int GridCell { get; set; } = new(-1, -1);
    public bool IsSummon { get; set; }
    public HeroCombatant? SummonOwner { get; set; }
    public bool IsDummy { get; set; }
    public HeroCombatant? LastAttacker { get; set; }

    public BattleTransform transform { get; }

    public HeroCombatant(string id, HeroStats stats, int maxHp, int hp = -1, int column = 0)
    {
        transform = new BattleTransform(this);
        Hero = new Hero(id, stats, maxHp);
        Health = new HeroHealth(Hero);
        Effects = new HeroStatusEffects(this);
        Hero.StatModifier = baseStats => Effects.ModifyStats(baseStats);
        Hero.StatModifierTarget = Effects;
        Skills = new HeroSkills(this);
        Health.HealingModifier = () => Effects.HealingMultiplier;
        if (hp >= 0) Health.Reset(maxHp, hp);
        GridCell = new Vector2Int(column, 0);
        PositionX = column;
    }

    public bool OnGrid => GridCell.x >= 0;

    public void ResetForBattle()
    {
        LastAttacker = null;
        Health.Reset(Hero.MaxHealth, FightRules.StartHp(Effects.Rules, Hero.MaxHealth), FightRules.StartShieldPoints(Effects.Rules, Hero.MaxHealth));   // Kemet's perk
        Effects.Clear();
        Skills.ResetForBattle();
    }

    public void ShowCallout(string text, Color color) { _ = text; _ = color; }
}

/// <summary>Stand-in for Unity <c>transform</c> (skill targeting uses <c>position.x</c>).</summary>
public sealed class BattleTransform
{
    readonly HeroCombatant owner;
    public BattleTransform(HeroCombatant owner) => this.owner = owner;
    public Vector3 position => new Vector3(owner.PositionX, owner.PositionY, 0f);
}