using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Records fights with Unity's real rules (QuickBattle) and writes them as server fixtures
/// (battle-sim-tests/Fixtures/Parity/*.json): exact teams in, Unity's outcome, rounds, survivors, HP and log out.
/// `dotnet test --filter Parity` replays them on the server sim and reports where the two first differ.
/// </summary>
public static class BattleParityExport
{
    const string Dir = "battle-sim-tests/Fixtures/Parity";

    [Serializable] class Unit
    {
        public string id, heroId;
        public int level, rarity, column, row, skillLevel;
        public bool useUnique = true;
        public string[] equippedSkillIds;
        public float[] rules = new float[0];
    }

    [Serializable] class Expected
    {
        public string outcome;
        public int rounds, leftAlive, rightAlive;
        public long rightHp;
        public List<string> log;
    }

    [Serializable] class Fixture
    {
        public string id;
        public int seed, maxRounds = 30;
        public bool decideByHealth = true;
        public string targeting = "FrontLine";
        public List<Unit> left, right;
        public Expected expected;
    }

    [MenuItem("Tools/Gods/Export Battle Parity Fixtures")]
    public static string ExportAll()
    {
        var cat = GameCatalog.Instance;
        var heroes = cat.heroes.Where(h => h != null).Select(h => h.name).ToList();
        var skills = cat.equipSkills.Where(s => s != null).Select(s => s.name).ToList();
        string dir = Path.Combine(Application.dataPath, "..", Dir);
        Directory.CreateDirectory(dir);
        foreach (var old in Directory.GetFiles(dir, "*.json")) File.Delete(old);

        // (name, team size, equipped skills per hero, skill level) — each case a few seeds
        var cases = new (string name, int size, int equip, int skillLevel)[]
        {
            ("duel", 1, 0, 1), ("duel-unique", 1, 0, 1), ("squad3", 3, 0, 1),
            ("squad5", 5, 0, 1), ("squad5-skills", 5, 2, 1), ("squad5-skills-lv5", 5, 2, 5),
        };
        int written = 0;
        foreach (var c in cases)
            for (int k = 0; k < 4; k++)
            {
                var rng = new System.Random(c.name.GetHashCode() ^ (k * 7919));
                var left = Team(rng, heroes, skills, c.size, c.equip, c.skillLevel, c.name != "duel");
                var right = Team(rng, heroes, skills, c.size, c.equip, c.skillLevel, c.name != "duel");
                int seed = 1000 + written;
                var res = QuickBattle.Run(left.Select(ToUnity).ToList(), right.Select(ToUnity).ToList(), seed, "Left", "Right", keepLog: true);
                var f = new Fixture
                {
                    id = $"{c.name}-{k}", seed = seed, left = left, right = right,
                    expected = new Expected
                    {
                        outcome = res.outcome.ToString(), rounds = res.rounds, leftAlive = res.leftAlive,
                        rightAlive = res.rightAlive, rightHp = res.rightHp, log = res.lines,
                    },
                };
                File.WriteAllText(Path.Combine(dir, f.id + ".json"), JsonUtility.ToJson(f, true));
                written++;
            }
        // every launch hero and campaign enemy, in order, five against five: each innate skill gets its turns
        var all = cat.heroes.Concat(cat.enemies).Where(h => h != null).Select(h => h.name).ToList();
        for (int i = 0; i < all.Count; i += 10)
            for (int k = 0; k < 3; k++)
            {
                var rng = new System.Random(i * 31 + k);
                List<Unit> Next(int from) => Enumerable.Range(from, 5).Select(n => all[n % all.Count]).Select((h, n) => new Unit
                {
                    id = h, heroId = h, level = 20 + 10 * k, rarity = 1 + k, column = n < 2 ? 0 : n < 4 ? 1 : 2, row = n < 2 ? 1 + n : n < 4 ? (n - 2) * 3 : 1, skillLevel = 1, equippedSkillIds = new string[0],
                }).ToList();
                var left = Next(i);
                var right = Next(i + 5);
                int seed = 5000 + written;
                var res = QuickBattle.Run(left.Select(ToUnity).ToList(), right.Select(ToUnity).ToList(), seed, "Left", "Right", keepLog: true);
                var f = new Fixture
                {
                    id = $"roster{i / 10}-{k}", seed = seed, left = left, right = right,
                    expected = new Expected { outcome = res.outcome.ToString(), rounds = res.rounds, leftAlive = res.leftAlive, rightAlive = res.rightAlive, rightHp = res.rightHp, log = res.lines },
                };
                File.WriteAllText(Path.Combine(dir, f.id + ".json"), JsonUtility.ToJson(f, true));
                written++;
            }
        return $"Wrote {written} parity fixtures to {Dir}; {ExportRules()}";
    }

    /// <summary>Fights with event rules (FightRules), one rule at a time and all together.</summary>
    [MenuItem("Tools/Gods/Export Battle Parity Fixtures (event rules)")]
    public static string ExportRules()
    {
        var cat = GameCatalog.Instance;
        var heroes = cat.heroes.Where(h => h != null).Select(h => h.name).ToList();
        var skills = cat.equipSkills.Where(s => s != null).Select(s => s.name).ToList();
        string dir = Path.Combine(Application.dataPath, "..", Dir);
        var cases = new (string name, float[] left, float[] right)[]
        {
            ("magic-weakness", new float[0], new float[] { 0, 0, 0, 30, 0 }), ("physical-weakness", new float[0], new float[] { 0, 0, 30, 0, 0 }),
            ("more-damage", new float[0], new float[] { 20, 20, 0, 0, 0 }), ("more-healing", new float[0], new float[] { 0, 0, 0, 0, 50 }),
            ("half-healing", new float[] { 0, 0, 0, 0, -50 }, new float[] { 0, 0, 0, 0, -50 }), ("all", new float[] { 15, 10, -10, 5, 20 }, new float[] { -5, 25, 30, -15, 50 }),
        };
        int written = 0;
        foreach (var c in cases)
            for (int k = 0; k < 2; k++)
            {
                var rng = new System.Random(written * 977 + 13);
                var left = Team(rng, heroes, skills, 5, 2, 3, true);
                var right = Team(rng, heroes, skills, 5, 2, 3, true);
                foreach (var u in left) (u.level, u.rarity, u.rules) = (40, 3, c.left);
                foreach (var u in right) (u.level, u.rarity, u.rules) = (40, 3, c.right);
                int seed = 9000 + written;
                var res = QuickBattle.Run(left.Select(ToUnity).ToList(), right.Select(ToUnity).ToList(), seed, "Left", "Right", keepLog: true);
                var again = Replays.Check(res.record);   // the record keeps the rules
                if (again != null) throw new Exception($"{c.name}-{k}: {again}");
                var f = new Fixture
                {
                    id = $"rules-{c.name}-{k}", seed = seed, left = left, right = right,
                    expected = new Expected { outcome = res.outcome.ToString(), rounds = res.rounds, leftAlive = res.leftAlive, rightAlive = res.rightAlive, rightHp = res.rightHp, log = res.lines },
                };
                File.WriteAllText(Path.Combine(dir, f.id + ".json"), JsonUtility.ToJson(f, true));
                written++;
            }
        return $"Wrote {written} fixtures with event rules to {Dir}";
    }

    static List<Unit> Team(System.Random rng, List<string> heroes, List<string> skills, int size, int equip, int skillLevel, bool unique)
    {
        var picked = heroes.OrderBy(_ => rng.Next()).Take(size).ToList();
        var cells = Enumerable.Range(0, 16).OrderBy(_ => rng.Next()).Take(size).ToList();   // 4x4 grid
        var pool = new Queue<string>(skills.OrderBy(_ => rng.Next()));   // a player owns one copy of each skill
        return picked.Select((h, i) => new Unit
        {
            id = h, heroId = h, level = 1 + rng.Next(60), rarity = rng.Next(6),
            column = cells[i] % 4, row = cells[i] / 4, skillLevel = skillLevel, useUnique = unique,
            equippedSkillIds = Enumerable.Range(0, equip).Select(_ => pool.Dequeue()).ToArray(),
        }).ToList();
    }

    static CustomBattle.Unit ToUnity(Unit u) => new CustomBattle.Unit
    {
        hero = u.heroId, cell = new Vector2Int(u.column, u.row), level = u.level, rarity = u.rarity,
        skillLevel = u.skillLevel, skills = u.equippedSkillIds, useUnique = u.useUnique, rules = u.rules,
    };
}
