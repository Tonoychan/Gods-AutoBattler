using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Writes <c>server/hero-combat.json</c> from every hero in GameCatalog (step 1b.6).</summary>
public static class HeroCombatBlueprintExport
{
    const string DefaultPath = "server/hero-combat.json";

    [MenuItem("Tools/Gods/Export Hero Combat Blueprint (server JSON)")]
    static void Export()
    {
        var cat = GameCatalog.Instance;
        if (cat == null || cat.heroes == null || cat.heroes.Count == 0)
        {
            EditorUtility.DisplayDialog("Hero combat export", "GameCatalog has no heroes. Run Tools > Levels > Refresh Game Catalog.", "OK");
            return;
        }

        var heroes = new List<HeroJson>();
        foreach (var def in cat.heroes)
        {
            if (def == null) continue;
            heroes.Add(new HeroJson
            {
                id = def.name,
                displayName = string.IsNullOrEmpty(def.displayName) ? def.name : def.displayName,
                maxHealth = def.maxHealth,
                baseStats = StatsJson.From(def.baseStats),
                uniqueSkillId = def.skills.unique != null ? def.skills.unique.name : "",
            });
        }

        heroes.Sort((a, b) => string.Compare(a.id, b.id, System.StringComparison.Ordinal));

        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", DefaultPath));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var root = new RootJson { schemaVersion = 1, heroes = heroes };
        File.WriteAllText(path, JsonUtility.ToJson(root, true), Encoding.UTF8);
        Debug.Log($"Wrote {heroes.Count} heroes to {path}");
        EditorUtility.RevealInFinder(path);
    }

    [System.Serializable]
    class RootJson
    {
        public int schemaVersion;
        public List<HeroJson> heroes = new();
    }

    [System.Serializable]
    class HeroJson
    {
        public string id = "";
        public string displayName = "";
        public int maxHealth;
        public StatsJson baseStats = new();
        public string uniqueSkillId = "";
    }

    [System.Serializable]
    class StatsJson
    {
        public int attack;
        public int defense;
        public int speed;
        public int armour;
        public int intelligence;
        public int luck;

        public static StatsJson From(HeroStats s) => new()
        {
            attack = s.attack,
            defense = s.defense,
            speed = s.speed,
            armour = s.armour,
            intelligence = s.intelligence,
            luck = s.luck,
        };
    }
}