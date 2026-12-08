using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds levels 2-1 to 10-10 (Areas 2-10) from the difficulty curve below. Re-running overwrites those levels,
/// so tune the numbers here and run Tools > Levels > Generate Areas 2-10 again. Area 1 (chapter 1) is hand-made
/// and never touched.
///
/// Enemy strength is a multiplier on each hero's base stats, the same way a player hero's level and rarity
/// scale them (a Mythic Lv 60 hero is about x5.9):
///   area start   x1.15 in Area 2, x1.164 more per area (x3.87 in Area 10)
///   in an area   +3.5% per level, and the boss (X-10) another +10%   (Area 10 boss ~x5.6)
/// Enemy skill levels go from 1 in Area 2 to 11 in Area 10, and teams carry more equip skills further in.
/// </summary>
public static class CampaignLevelGenerator
{
    const int FirstArea = 2, LastArea = 10, LevelsPerArea = 10;
    const float AreaStart = 1.15f, AreaGrowth = 1.164f, PerLevel = 0.035f, BossBonus = 0.10f;

    // themed enemy pools, by area
    static readonly Dictionary<int, string[]> Pools = new Dictionary<int, string[]>
    {
        { 2, new[] { "Ganga", "Yamuna", "Varuna", "Saraswati", "Chandra", "Radha", "Krishna", "Lakshmi" } },
        { 3, new[] { "Agni", "Surya", "Kali", "Durga", "Kartik", "Indra", "Shiva", "Vishvakarma" } },
        { 4, new[] { "Vayu", "Surya", "Yama", "Bhudevi", "Kubera", "Hanuman", "Rama", "Sita" } },
        { 5, new[] { "Chandra", "Kali", "Yama", "Parvati", "Kamadeva", "Rukmini", "Radha", "Shiva" } },
        { 6, new[] { "Indra", "Vayu", "Hanuman", "Kartik", "Durga", "Varuna", "Agni", "Ganesha" } },
        { 7, new[] { "Varuna", "Vishnu", "Lakshmi", "Ganga", "Yamuna", "Chandra", "Kubera", "Rukmini" } },
        { 8, new[] { "Kubera", "Lakshmi", "Vishvakarma", "Indra", "Rama", "Sita", "Krishna", "Annapurna" } },
        { 9, new[] { "Shiva", "Parvati", "Ganesha", "Kartik", "Kali", "Durga", "Annapurna", "Hanuman" } },
        { 10, new[] { "Brahma", "Vishnu", "Shiva", "Saraswati", "Lakshmi", "Parvati", "Indra", "Durga", "Kali", "Krishna" } },
    };

    // the boss team of each area (level X-10)
    static readonly Dictionary<int, string[]> Bosses = new Dictionary<int, string[]>
    {
        { 2, new[] { "Ganga", "Yamuna", "Varuna", "Saraswati", "Krishna" } },
        { 3, new[] { "Agni", "Surya", "Kali", "Durga", "Shiva" } },
        { 4, new[] { "Yama", "Vayu", "Surya", "Hanuman", "Rama" } },
        { 5, new[] { "Chandra", "Kali", "Yama", "Parvati", "Shiva" } },
        { 6, new[] { "Indra", "Vayu", "Hanuman", "Kartik", "Durga" } },
        { 7, new[] { "Varuna", "Vishnu", "Lakshmi", "Ganga", "Kubera" } },
        { 8, new[] { "Kubera", "Lakshmi", "Vishvakarma", "Indra", "Krishna" } },
        { 9, new[] { "Shiva", "Parvati", "Ganesha", "Kartik", "Kali" } },
        { 10, new[] { "Brahma", "Vishnu", "Shiva", "Durga", "Kali" } },
    };

    static readonly Dictionary<int, string[]> Titles = new Dictionary<int, string[]>
    {
        { 2, new[] { "Riverbank Shrine", "The Ghats", "Lotus Shallows", "Ferry of Souls", "Twin Currents", "Moonlit Ford", "Banks of Yamuna", "Rapids of Ganga", "The Sacred Confluence", "Mother of Rivers" } },
        { 3, new[] { "Ember Steps", "Hall of Flames", "Sacred Pyre", "Smoke and Ash", "The Burning Altar", "Forge of the Gods", "Solar Furnace", "Wall of Fire", "Heart of the Blaze", "Lord of Fire" } },
        { 4, new[] { "Shifting Dunes", "Oasis Ambush", "Sun-Scorched Road", "Sandstorm", "Bones of Kings", "Mirage Palace", "Caravan of Gold", "Desert Wind", "Gate of Yama", "The Endless Sands" } },
        { 5, new[] { "Silver Steps", "Fallen Pillars", "Night Garden", "Shadow Court", "The Crescent Gate", "Whispering Halls", "Tomb of Stars", "Dance of Shadows", "Eclipse", "Lord of the Night" } },
        { 6, new[] { "Thunder Pass", "Cloud Bridge", "Howling Cliffs", "Lightning Spire", "Eagle's Nest", "The Frozen Ridge", "Eye of the Storm", "Vajra's Edge", "Sky Fortress", "King of the Heavens" } },
        { 7, new[] { "Coral Gate", "Pearl Halls", "Tidal Throne", "Sunken Garden", "Abyssal Stairs", "Hall of Waves", "Leviathan's Rest", "The Churning Sea", "Ocean's Heart", "Lord of the Deep" } },
        { 8, new[] { "Gilded Gate", "Market of Jewels", "Treasury Steps", "Palace Guard", "Hall of Mirrors", "The Golden Bazaar", "Architect's Tower", "Throne of Wealth", "Celestial Vault", "The Golden King" } },
        { 9, new[] { "Snowbound Path", "Frozen Shrine", "Glacier Steps", "Cave of Meditation", "Nandi's Watch", "The Silent Summit", "Ganas' Revel", "Peak of Penance", "Dance of Tandava", "Throne of Kailash" } },
        { 10, new[] { "Gates of Svarga", "Celestial Bridge", "Hall of Devas", "Garden of Nandana", "Court of Indra", "Ocean of Milk", "Lotus of Creation", "Wheel of Time", "Cosmic Dance", "The Trimurti Ascendant" } },
    };

    // five-hero formations: x = column (0 front, 3 back), y = lane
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

    /// <summary>Enemy stat multiplier for an area (2-10) and level number (1-10).</summary>
    public static float Strength(int area, int number)
    {
        float f = AreaStart * Mathf.Pow(AreaGrowth, area - FirstArea) * (1f + PerLevel * (number - 1));
        return number == LevelsPerArea ? f * (1f + BossBonus) : f;
    }

    public static int SkillLevel(int area, int number) =>
        Mathf.Clamp(1 + Mathf.RoundToInt((area - FirstArea) * 1.25f + (number - 1) * 0.1f), 1, Progression.MaxSkillLevel);

    /// <summary>How many equip skills the enemy team carries (each hero has 2 slots).</summary>
    static int SkillCount(int area, int number) =>
        Mathf.Clamp(5 + (area - 1) / 2 + (number - 1) / 4 + (number == LevelsPerArea ? 1 : 0), 5, 10);

    [MenuItem("Tools/Levels/Generate Areas 2-10")]
    public static void GenerateMenu()
    {
        if (!EditorUtility.DisplayDialog("Generate Areas 2-10",
                "Create or overwrite levels 2-1 to 10-10 from the difficulty curve? Area 1 is not touched.", "Generate", "Cancel"))
            return;
        Debug.Log(Generate());
    }

    public static string Generate()
    {
        var cat = GameCatalog.Instance ?? Object.FindFirstObjectByType<GameCatalog>();
        var heroes = cat.heroes.Where(h => h != null).ToDictionary(h => h.name);
        var skills = cat.equipSkills.Where(s => s != null).ToList();
        int made = 0;

        for (int area = FirstArea; area <= LastArea; area++)
        for (int n = 1; n <= LevelsPerArea; n++)
        {
            var rng = new System.Random(area * 1000 + n);
            var level = LevelEditorWindow.CreateLevel(area, n);
            level.title = Titles[area][n - 1];
            level.maxRounds = 50;
            float f = Strength(area, n);
            int skillLv = SkillLevel(area, n);
            level.notes = $"Generated (Tools > Levels > Generate Areas 2-10): enemy stats x{f:0.00}, skill level {skillLv}." +
                          (n == LevelsPerArea ? $" Area {area} boss." : "");

            var names = n == LevelsPerArea ? Bosses[area] : Pools[area].OrderBy(_ => rng.Next()).Take(FormationGrid.MaxUnits).ToArray();
            var cells = Formations[rng.Next(Formations.Length)];
            var picks = skills.OrderBy(_ => rng.Next()).Take(SkillCount(area, n)).ToList();

            level.enemies = new List<EnemyUnit>();
            for (int i = 0; i < names.Length; i++)
            {
                var h = heroes[names[i]];
                var b = h.baseStats;
                int S(int v) => Mathf.Max(1, Mathf.RoundToInt(v * f));
                level.enemies.Add(new EnemyUnit
                {
                    hero = h, cell = cells[i], useUnique = true, skillLevel = skillLv,
                    customStats = true, maxHealth = Mathf.RoundToInt(h.maxHealth * f),
                    stats = new HeroStats(S(b.attack), S(b.defense), S(b.speed), S(b.armour), S(b.intelligence), S(b.luck)),
                    equipped = new SkillDefinition[SkillLoadout.EquipSlotCount],
                });
            }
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
