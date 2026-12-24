namespace BattleSim;

/// <summary>
/// Everything needed to fight a match again: both teams as they started, the seed, and how it ended. The game's
/// Assets/Scripts/Battle/MatchRecord.cs has the same fields and plays it (it checks the ending first).
/// </summary>
public sealed class MatchRecord
{
    public int v { get; set; } = 1;
    public string title { get; set; } = "";
    public string leftName { get; set; } = "";
    public string rightName { get; set; } = "";
    public int seed { get; set; }
    public int maxRounds { get; set; } = 30;
    /// <summary>The campaign level whose painting is behind it (Unity MatchRecord.backdrop).</summary>
    public int backdrop { get; set; }
    public List<MatchUnit> left { get; set; } = [];
    public List<MatchUnit> right { get; set; } = [];

    /// <summary>LeftWon, RightWon or Draw.</summary>
    public string outcome { get; set; } = "";
    public int rounds { get; set; }
    /// <summary>HP at the end, in team order (0 = fell).</summary>
    public List<int> leftHp { get; set; } = [];
    public List<int> rightHp { get; set; } = [];
}

/// <summary>One hero of a recorded match, with its final numbers (level, research and bonuses are already in them).</summary>
public sealed class MatchUnit
{
    public string hero { get; set; } = "";
    /// <summary>The art when it isn't the hero's own (a beast fights with a stand-in's stats and skill); "" = the hero.</summary>
    public string look { get; set; } = "";
    /// <summary>Shown instead of the hero's name; "" = the hero's.</summary>
    public string name { get; set; } = "";
    public int x { get; set; }
    public int y { get; set; }
    public int level { get; set; }
    public int rarity { get; set; }
    public int hp { get; set; }
    public int attack { get; set; }
    public int defense { get; set; }
    public int speed { get; set; }
    public int armour { get; set; }
    public int intelligence { get; set; }
    public int luck { get; set; }
    /// <summary>The signature skill, "" = none.</summary>
    public string unique { get; set; } = "";
    public int uniqueLevel { get; set; } = 1;
    /// <summary>One per equip slot, "" = empty.</summary>
    public string[] skills { get; set; } = [];
    public int[] skillLevels { get; set; } = [];
    public float scale { get; set; } = 1f;
    /// <summary>Event rules (FightRules), empty = none.</summary>
    public float[] rules { get; set; } = [];

    public static MatchUnit Of(FightUnit u)
    {
        var ids = new string[SkillLoadout.EquipSlotCount];
        var levels = new int[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = u.EquippedSkillIds != null && i < u.EquippedSkillIds.Length ? u.EquippedSkillIds[i]?.Trim() ?? "" : "";
            levels[i] = u.EquippedSkillLevels != null && i < u.EquippedSkillLevels.Length ? Math.Max(1, u.EquippedSkillLevels[i]) : 1;
        }
        return new MatchUnit
        {
            hero = u.HeroId ?? u.Id, look = u.Look, name = u.Name, x = u.Column, y = u.Row, level = u.Level, rarity = u.Rarity, hp = u.MaxHp,
            attack = u.Stats.attack, defense = u.Stats.defense, speed = u.Stats.speed, armour = u.Stats.armour,
            intelligence = u.Stats.intelligence, luck = u.Stats.luck,
            unique = u.UseUnique ? u.UniqueSkillId ?? "" : "", uniqueLevel = Math.Max(1, u.UniqueSkillLevel),
            skills = ids, skillLevels = levels, scale = u.Scale, rules = u.Rules,
        };
    }
}
