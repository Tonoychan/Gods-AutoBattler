using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the whole campaign, levels 1-1 to 10-10, from the tables and the difficulty curve below: Tools > Levels >
/// Generate Campaign. Re-running overwrites every level, so tune the numbers here.
///
/// Enemies come from Assets/Heroes/Enemies (Tools > Heroes > Build Launch Roster): the villains are the
/// everyday enemies with one beast a level (user, 2026-12-22); a new villain leads X-5 (and stands in X-8 again), the area's
/// boss leads X-10, high beasts join the bosses from Area 5 on.
/// Enemy strength is a multiplier on each enemy's base stats, the same way a player hero's level and rarity scale them
/// (a Mythic Lv 60 hero is about x5.9): AreaStart, x AreaGrowth per area, + PerLevel per level, + BossBonus on X-10;
/// Area 1 has its own easy ramp. Check the result with Tools > Levels > Measure Difficulty.
/// Enemy skill levels go from 1 in Area 2 to 11 in Area 10, and teams carry more equip skills further in.
/// </summary>
public static class CampaignLevelGenerator
{
    const int LastArea = 10, LevelsPerArea = 10;
    const float AreaStart = 1.14f, AreaGrowth = 1.166f, PerLevel = 0.035f, BossBonus = 0.08f;

    // Area 1, level by level: strength, number of enemies, equip skills
    static readonly float[] FirstStrength = { 0.70f, 0.80f, 0.90f, 0.98f, 0.92f, 1.05f, 1.05f, 1.06f, 1.10f, 1.15f };
    static readonly int[] FirstCount = { 3, 4, 4, 4, 4, 5, 5, 5, 5, 5 };
    static readonly int[] FirstSkills = { 0, 1, 2, 3, 3, 4, 5, 6, 6, 6 };

    /// <summary>An area's everyday villains, its beasts (one a level), the villain that leads X-5, and the team of X-10
    /// (its first name is the boss). A boss is an everyday villain only in areas after its own.</summary>
    static readonly Dictionary<int, (string[] villains, string[] beasts, string lead, string[] boss)> Areas = new Dictionary<int, (string[], string[], string, string[])>
    {
        { 1, (new[] { "Bhasmasura", "Circe", "Eris", "Pazuzu", "Thrym" }, new[] { "RakshasaFoe", "NagaFoe", "DraugrFoe" }, "Raktabija", new[] { "Mahishasura", "Raktabija", "Bhasmasura", "Circe", "RakshasaFoe" }) },
        { 2, (new[] { "Echidna", "Eris", "Raktabija", "Mahishasura", "Pazuzu" }, new[] { "NagaFoe", "ScorpionManFoe", "RakshasaFoe" }, "Circe", new[] { "Medusa", "Circe", "Echidna", "Eris", "ScorpionManFoe" }) },
        { 3, (new[] { "Raktabija", "Medusa", "Mahishasura", "Pazuzu", "Eris" }, new[] { "OniFoe", "RakshasaFoe", "CyclopsFoe" }, "Bhasmasura", new[] { "Surtr", "Bhasmasura", "Raktabija", "Medusa", "OniFoe" }) },
        { 4, (new[] { "Surtr", "Echidna", "Bhasmasura", "Mahishasura", "Circe" }, new[] { "ScorpionManFoe", "AmmitFoe", "MinotaurFoe" }, "Pazuzu", new[] { "Sekhmet", "Pazuzu", "Surtr", "Circe", "AmmitFoe" }) },
        { 5, (new[] { "BabaYaga", "Medusa", "Sekhmet", "Circe", "Raktabija" }, new[] { "DraugrFoe", "RakshasaFoe", "AmmitFoe" }, "Eris", new[] { "Hel", "Eris", "BabaYaga", "Sekhmet", "CerberusFoe" }) },
        { 6, (new[] { "Surtr", "Hel", "Pazuzu", "Kumbhakarna", "Sekhmet" }, new[] { "TrollFoe", "OniFoe", "CyclopsFoe" }, "Thrym", new[] { "Kronos", "Thrym", "Surtr", "Hel", "FenrirFoe" }) },
        { 7, (new[] { "Medusa", "Kronos", "Circe", "Hel", "Thrym" }, new[] { "NagaFoe", "CyclopsFoe", "DraugrFoe" }, "Echidna", new[] { "Narakasura", "Echidna", "Medusa", "Kronos", "JormungandrFoe" }) },
        { 8, (new[] { "Narakasura", "Eris", "Sekhmet", "Thrym", "Echidna" }, new[] { "MinotaurFoe", "OniFoe", "AmmitFoe" }, "BabaYaga", new[] { "Humbaba", "BabaYaga", "Narakasura", "Sekhmet", "HydraFoe" }) },
        { 9, (new[] { "Humbaba", "Thrym", "Hel", "Surtr", "Kronos" }, new[] { "TrollFoe", "MinotaurFoe", "CyclopsFoe", "ScorpionManFoe" }, "Kumbhakarna", new[] { "Hiranyakashipu", "Kumbhakarna", "Thrym", "Kronos", "OrochiFoe" }) },
        { 10, (new[] { "Hiranyakashipu", "Kumbhakarna", "Humbaba", "Narakasura", "Sekhmet", "Surtr", "Kronos", "Hel" }, new[] { "RakshasaFoe", "OniFoe", "NagaFoe", "ScorpionManFoe", "TrollFoe", "AmmitFoe" }, "Medusa", new[] { "Ravana", "Kumbhakarna", "Hiranyakashipu", "Raktabija", "VritraFoe" }) },
    };

    static readonly Dictionary<int, string[]> Titles = new Dictionary<int, string[]>
    {
        { 1, new[] { "The Forest Path", "River Crossing", "Gate of Fire", "Temple Ruins", "Blood Moon", "The Fallen Court", "Demon Vanguard", "Storm Front", "Horn of War", "The Buffalo Demon" } },
        { 2, new[] { "Riverbank Shrine", "The Ghats", "Lotus Shallows", "Ferry of Souls", "The Enchantress", "Moonlit Ford", "Banks of Yamuna", "Rapids of Ganga", "The Sacred Confluence", "Gaze of Medusa" } },
        { 3, new[] { "Ember Steps", "Hall of Flames", "Sacred Pyre", "Smoke and Ash", "Touch of Ash", "Forge of the Gods", "Solar Furnace", "Wall of Fire", "Heart of the Blaze", "Flames of Ragnarok" } },
        { 4, new[] { "Shifting Dunes", "Oasis Ambush", "Sun-Scorched Road", "Sandstorm", "Demon Wind", "Mirage Palace", "Caravan of Gold", "Desert Wind", "Gate of Yama", "The Lioness" } },
        { 5, new[] { "Silver Steps", "Fallen Pillars", "Night Garden", "Shadow Court", "The Golden Apple", "Whispering Halls", "Tomb of Stars", "Dance of Shadows", "Eclipse", "Queen of the Dead" } },
        { 6, new[] { "Thunder Pass", "Cloud Bridge", "Howling Cliffs", "Lightning Spire", "The Frost King", "The Frozen Ridge", "Eye of the Storm", "Vajra's Edge", "Sky Fortress", "Lord of Time" } },
        { 7, new[] { "Coral Gate", "Pearl Halls", "Tidal Throne", "Sunken Garden", "Mother of Monsters", "Hall of Waves", "Leviathan's Rest", "The Churning Sea", "Ocean's Heart", "The World Serpent" } },
        { 8, new[] { "Gilded Gate", "Market of Jewels", "Treasury Steps", "Palace Guard", "The Forest Witch", "The Golden Bazaar", "Architect's Tower", "Throne of Wealth", "Celestial Vault", "The Cedar Guardian" } },
        { 9, new[] { "Snowbound Path", "Frozen Shrine", "Glacier Steps", "Cave of Meditation", "The Sleeping Giant", "The Silent Summit", "Ganas' Revel", "Peak of Penance", "Dance of Tandava", "The Deathless King" } },
        { 10, new[] { "Gates of Svarga", "Celestial Bridge", "Hall of Devas", "Garden of Nandana", "Halls of Stone", "Ocean of Milk", "Lotus of Creation", "Wheel of Time", "Cosmic Dance", "Ravana" } },
    };

    // five-hero formations, front to back: x = column (0 front, 3 back), y = lane
    static readonly Vector2Int[][] Formations =
    {
        new[] { V(0, 1), V(0, 2), V(1, 0), V(1, 3), V(2, 1) },
        new[] { V(0, 0), V(0, 3), V(1, 1), V(1, 2), V(3, 1) },
        new[] { V(0, 1), V(0, 2), V(1, 1), V(2, 0), V(2, 3) },
        new[] { V(0, 0), V(0, 1), V(0, 2), V(2, 1), V(3, 2) },
        new[] { V(0, 1), V(1, 0), V(1, 2), V(2, 3), V(3, 1) },
        new[] { V(0, 2), V(0, 1), V(1, 3), V(1, 0), V(2, 2) },
    };
    static Vector2Int V(int x, int y) => new Vector2Int(x, y);

    /// <summary>Enemy stat multiplier for an area and level number (1-10).</summary>
    public static float Strength(int area, int number)
    {
        if (area == 1) return FirstStrength[number - 1];
        float f = AreaStart * Mathf.Pow(AreaGrowth, area - 2) * (1f + PerLevel * (number - 1));
        return number == LevelsPerArea ? f * (1f + BossBonus) : f;
    }

    public static int SkillLevel(int area, int number) => area == 1 ? 1 :
        Mathf.Clamp(1 + Mathf.RoundToInt((area - 2) * 1.25f + (number - 1) * 0.1f), 1, Progression.MaxSkillLevel);

    /// <summary>How many equip skills the enemy team carries (each enemy has 2 slots).</summary>
    static int SkillCount(int area, int number) => area == 1 ? FirstSkills[number - 1] :
        Mathf.Clamp(5 + (area - 1) / 2 + (number - 1) / 4 + (number == LevelsPerArea ? 1 : 0), 5, 10);

    [MenuItem("Tools/Levels/Generate Campaign")]
    public static void GenerateMenu()
    {
        if (!EditorUtility.DisplayDialog("Generate the campaign", "Create or overwrite levels 1-1 to 10-10 from the tables and the difficulty curve?", "Generate", "Cancel")) return;
        Debug.Log(Generate());
    }

    static List<string> Team(int area, int number, System.Random rng)
    {
        var (villains, beasts, lead, boss) = Areas[area];
        if (number == LevelsPerArea) return boss.ToList();
        int count = area == 1 ? FirstCount[number - 1] : FormationGrid.MaxUnits;
        var team = new List<string>();
        if (number == 5 || (number == 8 && area > 1)) team.Add(lead);
        team.Add(beasts[(number - 1) % beasts.Length]);
        team.AddRange(villains.OrderBy(_ => rng.Next()).Take(count - team.Count));   // nobody twice
        return team;
    }

    public static string Generate()
    {
        var cat = GameCatalog.Instance;
        var foes = cat.enemies.Where(h => h != null).ToDictionary(h => h.name);
        var skills = cat.equipSkills.Where(s => s != null).ToList();
        int made = 0;

        for (int area = 1; area <= LastArea; area++)
        for (int n = 1; n <= LevelsPerArea; n++)
        {
            var rng = new System.Random(area * 1000 + n);
            var level = LevelEditorWindow.CreateLevel(area, n);
            level.title = Titles[area][n - 1];
            level.maxRounds = 50;
            float f = Strength(area, n);
            int skillLv = SkillLevel(area, n);
            level.notes = $"Generated (Tools > Levels > Generate Campaign): enemy stats x{f:0.00}, skill level {skillLv}." + (n == LevelsPerArea ? $" Area {area} boss." : "");

            var team = Team(area, n, rng).Select(name => foes[name]).ToList();
            var cells = Formations[rng.Next(Formations.Length)];
            var picks = skills.OrderBy(_ => rng.Next()).Take(SkillCount(area, n)).ToList();

            // tanks in front, then the melee fighters, shooters and supports behind
            level.enemies = team.OrderBy(h => h.role == HeroRole.Tank ? 0 : h.attackStyle == HeroAttackStyle.RangedOnly ? 2 : 1).Select((h, i) =>
            {
                int S(int v) => Mathf.Max(1, Mathf.RoundToInt(v * f));
                var b = h.baseStats;
                return new EnemyUnit
                {
                    hero = h, cell = cells[i], useUnique = true, skillLevel = skillLv, customStats = true, maxHealth = Mathf.RoundToInt(h.maxHealth * f),
                    stats = new HeroStats(S(b.attack), S(b.defense), S(b.speed), S(b.armour), S(b.intelligence), S(b.luck)),
                    equipped = new SkillDefinition[SkillLoadout.EquipSlotCount],
                };
            }).ToList();
            // first slot for everyone, then second slots
            for (int k = 0; k < picks.Count; k++)
                level.enemies[k % level.enemies.Count].equipped[k / level.enemies.Count] = picks[k];

            EditorUtility.SetDirty(level);
            made++;
        }
        AssetDatabase.SaveAssets();
        var db = LevelEditorWindow.EnsureDatabase();   // syncs every level into the database, in play order
        return $"Generated {made} levels; the database now has {db.Count} levels.";
    }
}
