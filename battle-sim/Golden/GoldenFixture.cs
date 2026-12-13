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
        var leftTeam = left.Select(u => u.ToCombatant(true)).ToList();
        var rightTeam = right.Select(u => u.ToCombatant(false)).ToList();
        var lines = new List<string>();
        var battle = new SimBattleRunner(leftTeam, rightTeam, lines)
        {
            MaxRounds = maxRounds,
            DecideByHealth = decideByHealth,
            Targeting = ParseTargeting(targeting),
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
}

public sealed class GoldenUnit
{
    public string id { get; set; } = "?";
    public int column { get; set; }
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

    public HeroCombatant ToCombatant(bool isLeft)
    {
        int max = Math.Max(1, maxHp > 0 ? maxHp : hp);
        int cur = Math.Max(1, hp > 0 ? hp : max);
        var c = new HeroCombatant(id, new HeroStats(attack, defense, speed, armour, intelligence, luck), max, cur, column);
        if (shield > 0) c.Health.Reset(max, cur, shield);
        var fx = c.Effects.Modifiers;
        fx.reflectPercent = reflectPercent;
        fx.lifestealPercent = lifestealPercent;
        return c;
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