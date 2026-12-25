using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Everything needed to fight a match again: both teams as they started, the seed, and how it ended. BattleManager makes
/// one for every fight; the world server's battle-sim/Sim/MatchRecord.cs has the same fields. <see cref="Replays"/> keeps
/// and plays them.
/// </summary>
[Serializable]
public class MatchRecord
{
    public int v = 1;
    public string title = "", leftName = "", rightName = "";
    public int seed;
    public int maxRounds = 30;
    /// <summary>Campaign level whose painting is behind it.</summary>
    public int backdrop;
    public List<MatchUnit> left = new List<MatchUnit>(), right = new List<MatchUnit>();

    /// <summary>LeftWon, RightWon or Draw.</summary>
    public string outcome = "";
    public int rounds;
    /// <summary>HP at the end, in team order (0 = fell).</summary>
    public List<int> leftHp = new List<int>(), rightHp = new List<int>();

    /// <summary>Same ending: outcome, round, and every hero's HP.</summary>
    public bool SameEnding(MatchRecord o) =>
        o != null && outcome == o.outcome && rounds == o.rounds && leftHp.SequenceEqual(o.leftHp) && rightHp.SequenceEqual(o.rightHp);
}

/// <summary>One hero of a recorded match, with its final numbers (level, research and bonuses are already in them).</summary>
[Serializable]
public class MatchUnit
{
    public string hero = "";
    /// <summary>The art when it isn't the hero's own (server beasts fight with a stand-in's skill); "" = the hero.</summary>
    public string look = "";
    /// <summary>Shown instead of the hero's name; "" = the hero's.</summary>
    public string name = "";
    public int x, y, level, rarity;
    public int hp, attack, defense, speed, armour, intelligence, luck;
    /// <summary>The signature skill, "" = none.</summary>
    public string unique = "";
    public int uniqueLevel = 1;
    /// <summary>One per equip slot, "" = empty.</summary>
    public string[] skills = new string[0];
    public int[] skillLevels = new int[0];
    public float scale = 1f;
    /// <summary>Event rules (FightRules), empty = none.</summary>
    public float[] rules = new float[0];

    /// <summary>A hero standing ready for a fight.</summary>
    public static MatchUnit Of(HeroCombatant c)
    {
        var def = c.Hero.Definition;
        var s = c.Hero.BaseStats;
        var u = new MatchUnit
        {
            hero = def != null ? def.name : "", name = def != null && c.Hero.DisplayName != def.displayName ? c.Hero.DisplayName : "",
            x = c.GridCell.x, y = c.GridCell.y, hp = c.Hero.BaseMaxHealth, level = c.Hero.Level,
            scale = c.transform.localScale.x / GameCatalog.Instance.heroPrefab.transform.localScale.x,
            attack = s.attack, defense = s.defense, speed = s.speed, armour = s.armour, intelligence = s.intelligence, luck = s.luck,
            rules = c.Effects != null ? c.Effects.Rules : new float[0],
            skills = new string[SkillLoadout.EquipSlotCount], skillLevels = new int[SkillLoadout.EquipSlotCount],
        };
        var loadout = c.Skills != null ? c.Skills.Loadout : null;
        if (loadout?.unique != null) (u.unique, u.uniqueLevel) = (loadout.unique.name, SkillScaler.LevelOf(loadout.unique));
        for (int i = 0; i < u.skills.Length; i++)
        {
            var skill = loadout?.GetEquipped(i);
            (u.skills[i], u.skillLevels[i]) = skill != null ? (skill.name, SkillScaler.LevelOf(skill)) : ("", 1);
        }
        return u;
    }
}
