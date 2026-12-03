using System;
using UnityEngine;

/// <summary>
/// A plain block of the six hero stats. Serializable, so it shows up in the Inspector
/// wherever it's used (HeroDefinition assets, the Hero component, etc.).
/// </summary>
[Serializable]
public struct HeroStats
{
    [Min(0)] public int attack;
    [Min(0)] public int defense;
    [Min(0)] public int speed;
    [Min(0)] public int armour;
    [Min(0)] public int intelligence;
    [Min(0)] public int luck;

    public HeroStats(int attack, int defense, int speed, int armour, int intelligence, int luck)
    {
        this.attack = attack;
        this.defense = defense;
        this.speed = speed;
        this.armour = armour;
        this.intelligence = intelligence;
        this.luck = luck;
    }

    public int Get(HeroStatType type)
    {
        switch (type)
        {
            case HeroStatType.Attack:       return attack;
            case HeroStatType.Defense:      return defense;
            case HeroStatType.Speed:        return speed;
            case HeroStatType.Armour:       return armour;
            case HeroStatType.Intelligence: return intelligence;
            case HeroStatType.Luck:         return luck;
            default: throw new ArgumentOutOfRangeException(nameof(type), type, null);
        }
    }

    public void Set(HeroStatType type, int value)
    {
        value = Mathf.Max(0, value);
        switch (type)
        {
            case HeroStatType.Attack:       attack = value; break;
            case HeroStatType.Defense:      defense = value; break;
            case HeroStatType.Speed:        speed = value; break;
            case HeroStatType.Armour:       armour = value; break;
            case HeroStatType.Intelligence: intelligence = value; break;
            case HeroStatType.Luck:         luck = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(type), type, null);
        }
    }

    public int this[HeroStatType type]
    {
        get => Get(type);
        set => Set(type, value);
    }

    /// <summary>Adds two stat blocks together (e.g. base stats + equipment bonuses).</summary>
    public static HeroStats operator +(HeroStats a, HeroStats b) => new HeroStats(
        a.attack + b.attack,
        a.defense + b.defense,
        a.speed + b.speed,
        a.armour + b.armour,
        a.intelligence + b.intelligence,
        a.luck + b.luck);

    public override string ToString() =>
        $"ATK {attack} | DEF {defense} | SPD {speed} | ARM {armour} | INT {intelligence} | LUK {luck}";
}
