using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the whole campaign, levels 1-1 to 20-10 (20 chapters since 2027-01-02; 11-20 reuse the art of 1-10 until
/// their own comes), from the tables and the difficulty curve below: Tools > Levels >
/// Generate Campaign. Re-running overwrites every level, so tune the numbers here.
///
/// Enemies come from Assets/Heroes/Enemies (Tools > Heroes > Build Launch Roster): villains only; beasts
/// are kept for boss levels X-11 the user will make later (2026-12-22); a new villain leads X-5 (and stands in X-8 again), the area's
/// boss leads X-10.
/// Enemy strength is a multiplier on each enemy's base stats, the same way a player hero's level and rarity scale them
/// (a Mythic Lv 60 hero is about x5.9): AreaStart, x AreaGrowth per area, + PerLevel per level, + BossBonus on X-10;
/// Area 1 has its own easy ramp. Check the result with Tools > Levels > Measure Difficulty.
/// Enemy skill levels go from 1 in Area 2 to 11 in Area 10, and teams carry more equip skills further in.
/// </summary>
public static class CampaignLevelGenerator
{
    const int LastArea = 20, LevelsPerArea = 10;
    // spread over 20 chapters so 20-10 is about a top hero's strength (a Mythic Lv 60 is x5.9); was 1.166 / 0.035 for 10
    const float AreaStart = 1.14f, AreaGrowth = 1.0856f, PerLevel = 0.0095f, BossBonus = 0.08f;

    // Area 1, level by level: strength, number of enemies, equip skills
    static readonly float[] FirstStrength = { 0.70f, 0.80f, 0.90f, 0.98f, 0.92f, 1.05f, 1.05f, 1.06f, 1.10f, 1.15f };
    static readonly int[] FirstCount = { 3, 4, 4, 4, 4, 5, 5, 5, 5, 5 };
    static readonly int[] FirstSkills = { 0, 1, 2, 3, 3, 4, 5, 6, 6, 6 };

    /// <summary>An area's everyday villains, the villain that leads X-5, and the team of X-10 (its first name is the boss).
    /// A boss is an everyday villain only in areas after its own.</summary>
    static readonly Dictionary<int, (string[] villains, string lead, string[] boss)> Areas = new Dictionary<int, (string[], string, string[])>
    {
        { 1, (new[] { "Bhasmasura", "Circe", "Eris", "Pazuzu", "Thrym", "Echidna", "Kumbhakarna" }, "Raktabija", new[] { "Mahishasura", "Raktabija", "Bhasmasura", "Circe", "Echidna" }) },
        { 2, (new[] { "Echidna", "Eris", "Raktabija", "Mahishasura", "Pazuzu", "Bhasmasura", "Thrym" }, "Circe", new[] { "Medusa", "Circe", "Echidna", "Eris", "Mahishasura" }) },
        { 3, (new[] { "Raktabija", "Medusa", "Mahishasura", "Pazuzu", "Eris", "Echidna", "Kumbhakarna" }, "Bhasmasura", new[] { "Surtr", "Bhasmasura", "Raktabija", "Medusa", "Mahishasura" }) },
        { 4, (new[] { "Surtr", "Echidna", "Bhasmasura", "Mahishasura", "Circe", "Raktabija", "Thrym" }, "Pazuzu", new[] { "Sekhmet", "Pazuzu", "Surtr", "Circe", "Mahishasura" }) },
        { 5, (new[] { "BabaYaga", "Medusa", "Sekhmet", "Circe", "Raktabija", "Pazuzu", "Mahishasura" }, "Eris", new[] { "Hel", "Eris", "BabaYaga", "Sekhmet", "Raktabija" }) },
        { 6, (new[] { "Surtr", "Hel", "Pazuzu", "Kumbhakarna", "Sekhmet", "Eris", "Mahishasura" }, "Thrym", new[] { "Kronos", "Thrym", "Surtr", "Hel", "Pazuzu" }) },
        { 7, (new[] { "Medusa", "Kronos", "Circe", "Hel", "Thrym", "Raktabija", "Surtr" }, "Echidna", new[] { "Narakasura", "Echidna", "Medusa", "Kronos", "Thrym" }) },
        { 8, (new[] { "Narakasura", "Eris", "Sekhmet", "Thrym", "Echidna", "Kronos", "Mahishasura" }, "BabaYaga", new[] { "Humbaba", "BabaYaga", "Narakasura", "Sekhmet", "Eris" }) },
        { 9, (new[] { "Humbaba", "Thrym", "Hel", "Surtr", "Kronos", "Narakasura", "Pazuzu" }, "Kumbhakarna", new[] { "Hiranyakashipu", "Kumbhakarna", "Thrym", "Kronos", "Hel" }) },
        { 10, (new[] { "Hiranyakashipu", "Kumbhakarna", "Humbaba", "Narakasura", "Sekhmet", "Surtr", "Kronos", "Hel" }, "Medusa", new[] { "Ravana", "Kumbhakarna", "Hiranyakashipu", "Raktabija", "Narakasura" }) },
        // 11-20: the old bosses return, in order, with the whole host behind them
        { 11, (new[] { "Kumbhakarna", "Medusa", "Surtr", "Narakasura", "Pazuzu", "Thrym", "Hel" }, "Circe", new[] { "Mahishasura", "Circe", "Kumbhakarna", "Surtr", "Hel" }) },
        { 12, (new[] { "Sekhmet", "Kronos", "Raktabija", "Humbaba", "Eris", "Echidna", "Thrym" }, "Bhasmasura", new[] { "Medusa", "Bhasmasura", "Sekhmet", "Kronos", "Raktabija" }) },
        { 13, (new[] { "Hel", "Narakasura", "Mahishasura", "BabaYaga", "Circe", "Pazuzu", "Kumbhakarna" }, "Echidna", new[] { "Surtr", "Echidna", "Hel", "Narakasura", "Mahishasura" }) },
        { 14, (new[] { "Kronos", "Humbaba", "Medusa", "Eris", "Raktabija", "Thrym", "Bhasmasura" }, "BabaYaga", new[] { "Sekhmet", "BabaYaga", "Kronos", "Humbaba", "Medusa" }) },
        { 15, (new[] { "Narakasura", "Surtr", "Hiranyakashipu", "Circe", "Pazuzu", "Kumbhakarna", "Echidna" }, "Eris", new[] { "Hel", "Eris", "Narakasura", "Surtr", "Hiranyakashipu" }) },
        { 16, (new[] { "Humbaba", "Sekhmet", "Medusa", "Raktabija", "Thrym", "Mahishasura", "BabaYaga" }, "Pazuzu", new[] { "Kronos", "Pazuzu", "Humbaba", "Sekhmet", "Medusa" }) },
        { 17, (new[] { "Hiranyakashipu", "Hel", "Surtr", "Kumbhakarna", "Circe", "Eris", "Bhasmasura" }, "Thrym", new[] { "Narakasura", "Thrym", "Hiranyakashipu", "Hel", "Surtr" }) },
        { 18, (new[] { "Kronos", "Medusa", "Sekhmet", "Narakasura", "Echidna", "Raktabija", "Mahishasura" }, "Circe", new[] { "Humbaba", "Circe", "Kronos", "Medusa", "Sekhmet" }) },
        { 19, (new[] { "Ravana", "Humbaba", "Surtr", "Hel", "Narakasura", "Kumbhakarna", "BabaYaga" }, "Mahishasura", new[] { "Hiranyakashipu", "Mahishasura", "Ravana", "Humbaba", "Hel" }) },
        { 20, (new[] { "Hiranyakashipu", "Kronos", "Humbaba", "Narakasura", "Sekhmet", "Surtr", "Medusa", "Hel" }, "Kumbhakarna", new[] { "Ravana", "Hiranyakashipu", "Kronos", "Narakasura", "Humbaba" }) },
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
        { 11, new[] { "Burning Groves", "Thorned Path", "Ash-Bark Hollow", "The Stolen Flute", "Witch-Light", "Roots of Rage", "The Withered Glade", "Hunter's Moon", "Demon Camp", "The Buffalo Returns" } },
        { 12, new[] { "Black Waters", "Drowned Steps", "The Poisoned Ghat", "Serpent Ford", "Ashes on the Tide", "Bridge of Bones", "The Silent Ferry", "Whirlpool", "Flood of Sorrow", "Medusa Reborn" } },
        { 13, new[] { "Cinder Road", "Broken Altar", "The Flame Eaters", "Smouldering Halls", "Mother of Serpents", "Ember Storm", "Molten Gate", "Pyre of Kings", "The Last Flame", "Surtr Unbound" } },
        { 14, new[] { "Glass Desert", "Bleached Bones", "The Sunken Tomb", "Dune Riders", "The Iron Hut", "Sand Serpents", "Scorched Oasis", "Pillars of Salt", "The Burning Sky", "Lioness of Ra" } },
        { 15, new[] { "Starless Steps", "Court of Masks", "Graveyard Garden", "Phantom Halls", "Apple of Discord", "Veiled Moon", "Crypt of Kings", "Night Procession", "Black Eclipse", "Hel's Dominion" } },
        { 16, new[] { "Broken Sky", "Thunder Road", "Hail of Spears", "The Shattered Spire", "Wind Demon", "Cliffs of Howling", "Storm Crown", "Skyfall", "Eye of Chaos", "The Titan of Ages" } },
        { 17, new[] { "Abyssal Gate", "Drowned Palace", "Kraken's Reef", "Tide of Ghosts", "The Frost Tide", "Pearl Prison", "Deep Current", "Maelstrom", "Throne of Depths", "The Serpent King" } },
        { 18, new[] { "Tarnished Gate", "Bazaar of Lies", "The Gilded Cage", "Vault of Curses", "The Sorceress", "Fool's Gold", "Tower of Greed", "Throne of Rust", "Crown of Thorns", "Guardian of Cedars" } },
        { 19, new[] { "Avalanche Pass", "Ice Temple", "The Frozen Host", "Cave of Winds", "The Buffalo Lord", "White Silence", "Giants' Stair", "Peak of Storms", "Summit of Ruin", "The Deathless Returns" } },
        { 20, new[] { "Fallen Svarga", "Broken Bridge", "Hall of Shadows", "Withered Nandana", "The Sleeping Titan", "Poisoned Ocean", "Lotus of Ruin", "End of Time", "Dance of Destruction", "Ravana's Last Stand" } },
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
        float f = AreaStart * Mathf.Pow(AreaGrowth, area - 2) * (1f + PerLevel * (number - 1)) * MidBump(area, number)
            * (ChapterBoost.TryGetValue(area, out float boost) ? boost : 1f);
        if (number == LevelsPerArea)   // the last boss is the hardest fight
            return f * (1f + BossBonus) * (area == LastArea ? 1.06f : 1f) * (LateBossBoost.TryGetValue(area, out float bb) ? bb : 1f);
        if (area >= LateFrom)   // 17-20: a straight climb from 16-9 to 20-9, one step a stage
        {
            float from = Strength(LateFrom - 1, LevelsPerArea - 1);
            float to = AreaStart * Mathf.Pow(AreaGrowth, LastArea - 2) * (1f + PerLevel * (LevelsPerArea - 2));   // 20-9 as the plain curve has it
            int steps = (LastArea - LateFrom + 1) * (LevelsPerArea - 1);
            return Mathf.Lerp(from, to, ((area - LateFrom) * (LevelsPerArea - 1) + number) / (float)steps);
        }
        // never easier than the stage before (bosses aside): the hump's way down met a chapter's start 0.5% lower
        float before = number > 1 ? Strength(area, number - 1) : Strength(area - 1, LevelsPerArea - 1);
        return Mathf.Max(f, before);
    }

    /// <summary>Harder chapters 4-15 (user 2027-01-02): a smooth hump on top of the curve, nothing at 4-1, the most
    /// (x e^MidBumpSize, +30%) around chapter 10, nothing again from 16-1, so 1-3 and 16-20 stay as they were and the
    /// way never drops.</summary>
    const float MidBumpSize = 0.262f;
    /// <summary>Whole-chapter boosts (user 2027-01-02): the bosses 14-10, 15-10, 16-10 at about hero level 45, 48, 52
    /// (Measure Difficulty, teams without equip skills; they were 42, 42, 47).</summary>
    /// <summary>Chapters 17-20 (user 2027-01-02: "raise 17-18"): their normal stages climb steadily from 16-9 to 20-9
    /// instead of sitting flat under the harder chapter 16; their bosses apart (17-10 ~lv 55, 18-10 ~lv 57, 19-10 and
    /// 20-10 as they were).</summary>
    const int LateFrom = 17;
    static readonly Dictionary<int, float> LateBossBoost = new Dictionary<int, float> { { 17, 1.10f }, { 18, 1.25f } };
    static readonly Dictionary<int, float> ChapterBoost = new Dictionary<int, float> { { 14, 1.080f }, { 15, 1.161f }, { 16, 1.168f } };
    static float MidBump(int area, int number)
    {
        float pos = area - 1 + (number - 1) / 10f;   // 4-1 = 3.0, 16-1 = 15.0
        return pos <= 3f || pos >= 15f ? 1f : Mathf.Exp(MidBumpSize * Mathf.Sin(Mathf.PI * (pos - 3f) / 12f));
    }

    public static int SkillLevel(int area, int number) => area == 1 ? 1 :
        Mathf.Clamp(1 + Mathf.RoundToInt((area - 2) * 0.55f + (number - 1) * 0.05f), 1, Progression.MaxSkillLevel);   // 11 by 20-10

    /// <summary>How many equip skills the enemy team carries (each enemy has 2 slots).</summary>
    static int SkillCount(int area, int number) => area == 1 ? FirstSkills[number - 1] :
        Mathf.Clamp(5 + (area - 1) / 4 + (number - 1) / 4 + (number == LevelsPerArea ? 1 : 0), 5, 10);   // all 10 slots late on

    [MenuItem("Tools/Levels/Generate Campaign")]
    public static void GenerateMenu()
    {
        if (!EditorUtility.DisplayDialog("Generate the campaign", "Create or overwrite levels 1-1 to 20-10 from the tables and the difficulty curve?", "Generate", "Cancel")) return;
        Debug.Log(Generate());
    }

    static List<string> Team(int area, int number, System.Random rng)
    {
        var (villains, lead, boss) = Areas[area];
        if (number == LevelsPerArea) return boss.ToList();
        int count = area == 1 ? FirstCount[number - 1] : FormationGrid.MaxUnits;
        var team = new List<string>();
        if (number == 5 || (number == 8 && area > 1)) team.Add(lead);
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
