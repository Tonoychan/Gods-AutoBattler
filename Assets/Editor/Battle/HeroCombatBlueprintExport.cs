using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Writes <c>server/hero-combat.json</c> from every hero in GameCatalog (step 1b.6).</summary>
public static class HeroCombatBlueprintExport
{
    const string DefaultPath = "server/hero-combat.json";

    [MenuItem("Tools/Gods/Export Hero Combat Blueprint (server JSON)")]
    static void ExportFromMenu()
    {
        var path = Export();
        if (path != null) EditorUtility.RevealInFinder(path);
    }

    /// <summary>Writes the file; returns its path, or null when the catalog is empty.</summary>
    public static string Export()
    {
        var cat = GameCatalog.Instance;
        if (cat == null || cat.heroes == null || cat.heroes.Count == 0)
        {
            EditorUtility.DisplayDialog("Hero combat export", "GameCatalog has no heroes. Run Tools > Levels > Refresh Game Catalog.", "OK");
            return null;
        }

        var heroes = new List<HeroJson>();
        // every hero definition, summons (Hamsa) included: the server builds summons from this file too
        var defs = AssetDatabase.FindAssets("t:HeroDefinition")
            .Select(g => AssetDatabase.LoadAssetAtPath<HeroDefinition>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(d => d != null).GroupBy(d => d.name).Select(g => g.First());
        foreach (var def in defs)
        {
            heroes.Add(new HeroJson
            {
                id = def.name,
                displayName = string.IsNullOrEmpty(def.displayName) ? def.name : def.displayName,
                maxHealth = def.maxHealth,
                baseStats = StatsJson.From(def.baseStats),
                uniqueSkillId = def.skills.unique != null ? def.skills.unique.name : "",
                attackStyle = (int)def.attackStyle,
                rangedShot = (int)def.rangedShot,
                magicalMelee = def.magicalMelee,
                playable = cat.heroes.Contains(def),
                role = def.role.ToString(),
            });
        }

        heroes.Sort((a, b) => string.Compare(a.id, b.id, System.StringComparison.Ordinal));

        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", DefaultPath));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var root = new RootJson { schemaVersion = 1, heroes = heroes };
        File.WriteAllText(path, JsonUtility.ToJson(root, true), Encoding.UTF8);
        Debug.Log($"Wrote {heroes.Count} heroes to {path}");
        return path;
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
        public int attackStyle;
        public int rangedShot;
        public bool magicalMelee, playable;
        public string role;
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