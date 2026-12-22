using UnityEngine;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BattleSim.Golden;

/// <summary>JSON golden fight for <c>dotnet test</c> (export from Unity via Tools → Gods → Export Battle Golden Fixture).</summary>
public sealed class GoldenFixture
{
    public string id { get; set; } = "";
    public int seed { get; set; }
    public int maxRounds { get; set; } = 30;
    public bool decideByHealth { get; set; } = true;
    public string targeting { get; set; } = "FrontLine";
    public List<GoldenUnit> left { get; set; } = [];
    public List<GoldenUnit> right { get; set; } = [];
    public GoldenExpected expected { get; set; } = new();

    public static GoldenFixture LoadFromFile(string path)
    {
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<GoldenFixture>(json, JsonOptions) ?? throw new InvalidDataException(path);
    }

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public SimBattleResult RunSim()
    {
        var catalog = HeroCombatCatalog.Load(ResolveHeroCombatDataPath());
        var skills = SkillCombatCatalog.Load(SkillCombatCatalog.ResolveDefaultDataPath());
        var leftTeam = left.Select(u => u.ToCombatant(true, catalog, skills)).ToList();
        var rightTeam = right.Select(u => u.ToCombatant(false, catalog, skills)).ToList();
        var lines = new List<string>();
        var battle = new SimBattleRunner(leftTeam, rightTeam, lines)
        {
            MaxRounds = maxRounds,
            DecideByHealth = decideByHealth,
            Targeting = ParseTargeting(targeting),
            HeroCatalog = catalog,
        };
        var res = battle.Run(seed);
        res.Log = lines;
        return res;
    }

    static SimBattleRunner.TargetRule ParseTargeting(string? t) => t?.ToLowerInvariant() switch
    {
        "random" => SimBattleRunner.TargetRule.Random,
        "lowesthealth" => SimBattleRunner.TargetRule.LowestHealth,
        "nearest" => SimBattleRunner.TargetRule.Nearest,
        _ => SimBattleRunner.TargetRule.FrontLine,
    };

    /// <summary>Compares sim output to <see cref="expected"/>; returns null when it matches.</summary>
    public string? CompareToExpected(SimBattleResult res)
    {
        var exp = expected;
        if (exp.outcome != null && !string.Equals(exp.outcome, res.Outcome.ToString(), StringComparison.OrdinalIgnoreCase))
            return $"outcome: expected {exp.outcome}, got {res.Outcome}";
        if (exp.rounds > 0 && exp.rounds != res.Rounds)
            return $"rounds: expected {exp.rounds}, got {res.Rounds}";
        if (exp.leftAlive >= 0 && exp.leftAlive != res.LeftAlive)
            return $"leftAlive: expected {exp.leftAlive}, got {res.LeftAlive}";
        if (exp.rightAlive >= 0 && exp.rightAlive != res.RightAlive)
            return $"rightAlive: expected {exp.rightAlive}, got {res.RightAlive}";
        if (exp.rightHp >= 0 && exp.rightHp != res.RightHp)
            return $"rightHp: expected {exp.rightHp}, got {res.RightHp}";

        if (exp.log is { Count: > 0 })
        {
            var actual = res.Log ?? [];
            if (actual.Count != exp.log.Count)
                return $"log length: expected {exp.log.Count}, got {actual.Count}";
            for (int i = 0; i < exp.log.Count; i++)
            {
                if (actual[i] != exp.log[i])
                    return $"log line {i} differs:\n  expected: {exp.log[i]}\n  actual:   {actual[i]}";
            }
        }

        return null;
    }

    internal static string ResolveHeroCombatDataPath()
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++)
        {
            var candidate = Path.Combine(dir, "server", "hero-combat.json");
            if (File.Exists(candidate)) return candidate;
            dir = Directory.GetParent(dir)?.FullName;
        }
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "server", "hero-combat.json"));
    }
}

public sealed class GoldenUnit
{
    public string id { get; set; } = "?";
    public string? heroId { get; set; }
    public int level { get; set; } = 1;
    public int rarity { get; set; }
    public int column { get; set; }
    /// <summary>Grid lane (0 = top), for positions (nearest / chain order).</summary>
    public int row { get; set; }
    public int hp { get; set; }
    public int maxHp { get; set; }
    public int shield { get; set; }
    public int attack { get; set; }
    public int defense { get; set; }
    public int speed { get; set; }
    public int armour { get; set; }
    public int intelligence { get; set; }
    public int luck { get; set; }
    public float reflectPercent { get; set; }
    public float lifestealPercent { get; set; }
    /// <summary>Event rules (FightRules).</summary>
    public float[] rules { get; set; } = [];
    public bool useUnique { get; set; } = true;
    public string? uniqueSkillId { get; set; }
    public string?[]? equippedSkillIds { get; set; }
    /// <summary>Level of every equipped skill (Unity export); 0 or 1 = unscaled.</summary>
    public int skillLevel { get; set; } = 1;

    public HeroCombatant ToCombatant(bool isLeft, HeroCombatCatalog catalog, SkillCombatCatalog skills)
    {
        if (!string.IsNullOrWhiteSpace(heroId))
        {
            if (!catalog.TryGet(heroId, out var entry))
                throw new InvalidDataException($"unknown heroId in golden fixture: {heroId}");
            int lvl = level > 0 ? level : 1;
            var r = (Rarity)Math.Clamp(rarity, 0, (int)Rarity.Mythic);
            var stats = Progression.Stats(entry.BaseStats, lvl, r);
            int max = maxHp > 0 ? maxHp : Progression.MaxHealth(entry.MaxHealth, lvl, r);
            int cur = hp > 0 ? hp : max;
            max = Math.Max(1, max);
            cur = Math.Max(1, cur);
            string combatId = id is "?" or "" ? entry.Id : id;
            var c = new HeroCombatant(combatId, stats, max, cur, column) { GridCell = new Vector2Int(column, row) };
            if (shield > 0) c.Health.Reset(max, cur, shield);
            c.Effects.Rules = rules;
            var fx = c.Effects.Modifiers;
            fx.reflectPercent = reflectPercent;
            fx.lifestealPercent = lifestealPercent;
            ApplySkills(combatId, heroId, c, catalog, skills);
            return c;
        }

        int maxRaw = Math.Max(1, maxHp > 0 ? maxHp : hp);
        int curRaw = Math.Max(1, hp > 0 ? hp : maxRaw);
        var raw = new HeroCombatant(id, new HeroStats(attack, defense, speed, armour, intelligence, luck), maxRaw, curRaw, column);
        if (shield > 0) raw.Health.Reset(maxRaw, curRaw, shield);
        raw.Effects.Rules = rules;
        var rawFx = raw.Effects.Modifiers;
        rawFx.reflectPercent = reflectPercent;
        rawFx.lifestealPercent = lifestealPercent;
        ApplySkills(id, heroId, raw, catalog, skills);
        return raw;
    }

    void ApplySkills(string combatId, string? heroBlueprintId, HeroCombatant c, HeroCombatCatalog catalog, SkillCombatCatalog skills)
    {
        HeroCombatEntry? entry = null;
        if (!string.IsNullOrWhiteSpace(heroBlueprintId))
            catalog.TryGet(heroBlueprintId, out entry);
        var unit = new FightUnit
        {
            Id = combatId,
            HeroId = heroBlueprintId,
            UseUnique = useUnique,
            UniqueSkillId = uniqueSkillId ?? entry?.UniqueSkillId,
            EquippedSkillIds = equippedSkillIds,
            EquippedSkillLevels = equippedSkillIds?.Select(_ => skillLevel).ToArray(),
        };
        CombatantSkillsFactory.ApplyLoadout(unit, c, entry, skills);
    }
}

public sealed class GoldenExpected
{
    public string? outcome { get; set; }
    public int rounds { get; set; }
    public int leftAlive { get; set; } = -1;
    public int rightAlive { get; set; } = -1;
    public long rightHp { get; set; } = -1;
    public List<string>? log { get; set; }
    /// <summary>When set, fixture was exported from Unity QuickBattle; server log may differ until full parity.</summary>
    public string? parityNote { get; set; }
}