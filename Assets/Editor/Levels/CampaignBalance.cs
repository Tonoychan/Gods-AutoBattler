using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// How hard each campaign level is: the lowest hero level (its rarity goes up with it) at which a team without equip
/// skills wins at least half of its fights. Play mode (heroes need Awake). Run it before and after a balance change.
/// </summary>
public static class CampaignBalance
{
    [MenuItem("Tools/Levels/Measure Difficulty (Play mode)")]
    static void Menu() => Debug.Log(Measure(new[] { GameCatalog.Instance.heroes.Take(5).Select(h => h.name).ToArray() }, 5));

    /// <summary>One line per area: the hero level needed for every <paramref name="step"/>th level, averaged over the teams.</summary>
    public static string Measure(IEnumerable<string[]> teams, int step, int fights = 6)
    {
        var db = LevelDatabase.Instance;
        var lines = new List<string>();
        for (int i = 0; i < db.Count; i++)
        {
            var level = db.Get(i);
            if (level.number % step != 0 && level.number != 1) continue;
            var need = teams.Select(t => Needed(level, t, fights)).ToList();
            string cell = $"{level.Id} lv {need.Average():0}" + (need.Count > 1 ? $" ({need.Min()}-{need.Max()})" : "");
            if (level.number == 1) lines.Add(cell); else lines[lines.Count - 1] += "   " + cell;
        }
        return string.Join("\n", lines);
    }

    static int Needed(LevelDefinition level, string[] team, int fights)
    {
        int lo = 1, hi = Progression.MaxLevel + 1;   // hi = not even at the top level
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            int wins = Enumerable.Range(0, fights).Count(seed => QuickBattle.Run(Match(level, team, mid, 100 + seed)).LeftWon);
            if (wins * 2 >= fights) hi = mid; else lo = mid + 1;
        }
        return lo;
    }

    static readonly Vector2Int[] Cells = { new(0, 1), new(0, 2), new(1, 1), new(1, 2), new(2, 1) };

    public static MatchRecord Match(LevelDefinition level, string[] team, int heroLevel, int seed)
    {
        var r = new MatchRecord { seed = seed, maxRounds = level.maxRounds, leftName = "Team", rightName = level.Id };
        var rarity = (Rarity)Mathf.Clamp((heroLevel - 1) / Progression.LevelsPerRarity, 0, (int)Rarity.Mythic);
        for (int i = 0; i < team.Length; i++)
        {
            var h = GameCatalog.Instance.Hero(team[i]);
            r.left.Add(Unit(h, Cells[i], Progression.Stats(h.baseStats, heroLevel, rarity), Progression.MaxHealth(h.maxHealth, heroLevel, rarity),
                            h.skills.unique, Progression.SignatureLevel(heroLevel), null, 1));
        }
        foreach (var e in level.enemies.Where(e => e != null && e.hero != null).Take(FormationGrid.MaxUnits))
            r.right.Add(Unit(e.hero, e.cell, e.customStats ? e.stats : e.hero.baseStats, e.customStats ? e.maxHealth : e.hero.maxHealth,
                             e.useUnique ? e.hero.skills.unique : null, 1, e.equipped, e.skillLevel));
        return r;
    }

    static MatchUnit Unit(HeroDefinition h, Vector2Int cell, HeroStats s, int hp, SkillDefinition unique, int uniqueLevel, SkillDefinition[] equipped, int skillLevel) => new MatchUnit
    {
        hero = h.name, x = cell.x, y = cell.y, hp = hp, attack = s.attack, defense = s.defense, speed = s.speed, armour = s.armour,
        intelligence = s.intelligence, luck = s.luck, unique = unique != null ? unique.name : "", uniqueLevel = uniqueLevel,
        skills = (equipped ?? new SkillDefinition[0]).Select(x => x != null ? x.name : "").ToArray(),
        skillLevels = (equipped ?? new SkillDefinition[0]).Select(_ => skillLevel).ToArray(),
    };
}
