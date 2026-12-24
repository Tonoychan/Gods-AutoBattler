using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Writes <c>server/campaign-levels.json</c> from the LevelDatabase, so the world server can build a level's enemies
/// exactly as LevelBattleController spawns them (Docs/ServerRewards.md step 2). Run again after editing levels.
/// </summary>
public static class CampaignLevelsExport
{
    const string DefaultPath = "server/campaign-levels.json";

    [MenuItem("Tools/Gods/Export Campaign Levels (server JSON)")]
    static void ExportFromMenu()
    {
        var path = Export();
        if (path != null) EditorUtility.RevealInFinder(path);
    }

    /// <summary>Writes the file; returns its path, or null when there are no levels.</summary>
    public static string Export()
    {
        var db = LevelDatabase.Instance;
        if (db == null || db.Count == 0)
        {
            EditorUtility.DisplayDialog("Campaign levels export", "The LevelDatabase has no levels.", "OK");
            return null;
        }
        var root = new RootJson { schemaVersion = 1 };
        for (int i = 0; i < db.Count; i++)
        {
            var l = db.Get(i);
            if (l == null) continue;
            root.levels.Add(new LevelJson
            {
                index = i, id = l.Id, chapter = l.chapter, number = l.number, maxRounds = l.maxRounds,
                // as LevelBattleController spawns them: up to five, each with a hero
                enemies = l.enemies.Where(u => u != null && u.hero != null).Take(FormationGrid.MaxUnits).Select(u => new EnemyJson
                {
                    hero = u.hero.name, x = u.cell.x, y = u.cell.y, useUnique = u.useUnique,
                    equipped = Enumerable.Range(0, SkillLoadout.EquipSlotCount).Select(k => u.GetEquipped(k) != null ? u.GetEquipped(k).name : "").ToArray(),
                    skillLevel = u.skillLevel, customStats = u.customStats, maxHealth = u.maxHealth,
                    attack = u.stats.attack, defense = u.stats.defense, speed = u.stats.speed,
                    armour = u.stats.armour, intelligence = u.stats.intelligence, luck = u.stats.luck,
                }).ToList(),
            });
        }
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", DefaultPath));
        File.WriteAllText(path, JsonUtility.ToJson(root, true), Encoding.UTF8);
        Debug.Log($"Wrote {root.levels.Count} campaign levels to {path}");
        return path;
    }

    [Serializable] class RootJson { public int schemaVersion; public List<LevelJson> levels = new List<LevelJson>(); }
    [Serializable] class LevelJson { public int index, chapter, number, maxRounds; public string id; public List<EnemyJson> enemies = new List<EnemyJson>(); }
    [Serializable]
    class EnemyJson
    {
        public string hero;
        public int x, y;
        public bool useUnique;
        public string[] equipped;
        public int skillLevel;
        public bool customStats;
        public int maxHealth, attack, defense, speed, armour, intelligence, luck;
    }
}
