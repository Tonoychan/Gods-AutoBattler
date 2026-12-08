using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The 4x4 formation grid. Column 0 is the front line (nearest the enemy), column 3 the back.
/// Rows are lanes, 0 = top lane (A) to 3 = bottom lane (D).
/// </summary>
public static class FormationGrid
{
    public const int Columns = 4;
    public const int Rows = 4;
    /// <summary>Most heroes a side may place on its grid.</summary>
    public const int MaxUnits = 5;

    public static bool InBounds(Vector2Int cell) => cell.x >= 0 && cell.x < Columns && cell.y >= 0 && cell.y < Rows;
    public static string CellName(Vector2Int cell) => $"{(char)('A' + cell.y)}{cell.x + 1}";
}

/// <summary>One enemy on a level's grid: which hero, where, its stats and its skills.</summary>
[Serializable]
public class EnemyUnit
{
    public HeroDefinition hero;
    [Tooltip("x = column (0 = front line, 3 = back), y = lane (0 = top, 3 = bottom).")]
    public Vector2Int cell;
    [Tooltip("Use the hero's own unique skill.")]
    public bool useUnique = true;
    [Tooltip("Up to two equip skills (each skill once per team).")]
    public SkillDefinition[] equipped = new SkillDefinition[SkillLoadout.EquipSlotCount];
    [Tooltip("Level (1-11) of the equip skills above, scaled like the player's skill levels.")]
    [Range(1, 11)] public int skillLevel = 1;

    [Tooltip("Off = the hero's own stats. On = the stats below (later replaced by an enemy level).")]
    public bool customStats;
    [Min(1)] public int maxHealth = 100;
    public HeroStats stats = new HeroStats(10, 5, 10, 5, 10, 5);

    public SkillDefinition GetEquipped(int i) => equipped != null && i >= 0 && i < equipped.Length ? equipped[i] : null;

    public EnemyUnit Clone() => new EnemyUnit
    {
        hero = hero, cell = cell, useUnique = useUnique, skillLevel = skillLevel, customStats = customStats, maxHealth = maxHealth, stats = stats,
        equipped = equipped != null ? (SkillDefinition[])equipped.Clone() : new SkillDefinition[SkillLoadout.EquipSlotCount],
    };
}

/// <summary>
/// One level (e.g. 1-1): the enemy team, its placement on the grid and the fight rules.
/// Edit with Tools > Levels > Level Editor; the LevelDatabase lists every level in play order.
/// </summary>
[CreateAssetMenu(fileName = "Level", menuName = "Heroes/Level")]
public class LevelDefinition : ScriptableObject
{
    [Min(1)] public int chapter = 1;
    [Min(1)] public int number = 1;
    [Tooltip("Optional title shown with the level id (e.g. 'The Burning Gate').")]
    public string title;
    [Min(1)] public int maxRounds = 50;
    [TextArea(2, 4)] public string notes;
    public List<EnemyUnit> enemies = new List<EnemyUnit>();

    public string Id => $"{chapter}-{number}";
    public string DisplayName => string.IsNullOrEmpty(title) ? $"Level {Id}" : $"Level {Id} · {title}";

    public EnemyUnit At(Vector2Int cell) => enemies.FirstOrDefault(e => e != null && e.cell == cell);

    /// <summary>Empty when the level is fine; otherwise what is wrong with it.</summary>
    public List<string> Problems()
    {
        var list = new List<string>();
        var units = enemies.Where(e => e != null).ToList();
        if (units.Count == 0) list.Add("No enemies.");
        if (units.Count > FormationGrid.MaxUnits) list.Add($"{units.Count} enemies: at most {FormationGrid.MaxUnits} per team.");
        if (units.Any(e => e.hero == null)) list.Add("An enemy has no hero.");
        foreach (var g in units.GroupBy(e => e.cell).Where(g => g.Count() > 1))
            list.Add($"Two enemies share cell {FormationGrid.CellName(g.Key)}.");
        if (units.Any(e => !FormationGrid.InBounds(e.cell))) list.Add("An enemy is outside the 4x4 grid.");
        foreach (var g in units.SelectMany(e => e.equipped ?? new SkillDefinition[0]).Where(s => s != null).GroupBy(s => s).Where(g => g.Count() > 1))
            list.Add($"'{g.Key.DisplayName}' is equipped on {g.Count()} enemies (1 hero per team).");
        return list;
    }
}
