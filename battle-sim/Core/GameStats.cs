// Ported from Assets/Scripts/Stats (step 1b slice 1). Keep formulas in sync with Unity.

public enum HeroStatType
{
    Attack, Defense, Speed, Armour, Intelligence, Luck,
}

[Serializable]
public struct HeroStats
{
    public int attack;
    public int defense;
    public int speed;
    public int armour;
    public int intelligence;
    public int luck;

    public HeroStats(int attack, int defense, int speed, int armour, int intelligence, int luck)
    {
        this.attack = attack;
        this.defense = defense;
        this.speed = speed;
        this.armour = armour;
        this.intelligence = intelligence;
        this.luck = luck;
    }

    public int Get(HeroStatType type) => type switch
    {
        HeroStatType.Attack => attack,
        HeroStatType.Defense => defense,
        HeroStatType.Speed => speed,
        HeroStatType.Armour => armour,
        HeroStatType.Intelligence => intelligence,
        HeroStatType.Luck => luck,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    public void Set(HeroStatType type, int value)
    {
        value = Math.Max(0, value);
        switch (type)
        {
            case HeroStatType.Attack: attack = value; break;
            case HeroStatType.Defense: defense = value; break;
            case HeroStatType.Speed: speed = value; break;
            case HeroStatType.Armour: armour = value; break;
            case HeroStatType.Intelligence: intelligence = value; break;
            case HeroStatType.Luck: luck = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(type));
        }
    }

    public override string ToString() =>
        $"ATK {attack} | DEF {defense} | SPD {speed} | ARM {armour} | INT {intelligence} | LUK {luck}";
}

public enum DamageType { Physical, Magical, True }

public struct DamageResult
{
    public DamageType type;
    public int amount;
    public bool dodged;
    public bool missed;
    public bool critical;
    public int absorbed;
    public bool ownImpact;

    public override string ToString() =>
        dodged ? $"{type}: DODGED" : $"{type}: {amount}{(critical ? " (CRIT)" : "")}";
}

public struct HitModifiers
{
    public float dodgeBonus;
    public float ignoreDodge;
    public float critChanceBonus;
    public float critDamageBonus;
    public float armourPenetration;
    public float missChance;
}