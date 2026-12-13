using System.Text.Json;
using BattleSim;
using BattleSim.Golden;
using Xunit;

namespace BattleSim.Tests;

/// <summary>Run with RECORD_GOLDEN=1 to rewrite Fixtures/*.json from current sim output.</summary>
public class RecordGoldenFixtures
{
    [Fact]
    public void Record_all()
    {
        if (Environment.GetEnvironmentVariable("RECORD_GOLDEN") != "1") return;

        var dir = Path.Combine(FindTestProjectRoot(), "Fixtures");
        Directory.CreateDirectory(dir);
        WriteFastVsSlow(Path.Combine(dir, "fast-vs-slow.json"));
        WriteShieldBrawl(Path.Combine(dir, "shield-brawl.json"));
    }

    static void WriteFastVsSlow(string path)
    {
        var f = new GoldenFixture
        {
            id = "fast-vs-slow",
            seed = 42,
            maxRounds = 20,
            left = [new GoldenUnit { id = "fast", column = 0, hp = 100, maxHp = 100, attack = 50, defense = 5, speed = 20, luck = 10 }],
            right = [new GoldenUnit { id = "slow", column = 0, hp = 100, maxHp = 100, attack = 30, defense = 5, speed = 5, luck = 10 }],
        };
        Snapshot(f, path);
    }

    static void WriteShieldBrawl(string path)
    {
        var f = new GoldenFixture
        {
            id = "shield-brawl",
            seed = 7,
            maxRounds = 25,
            left = [new GoldenUnit { id = "brk", column = 0, hp = 120, maxHp = 120, attack = 40, defense = 8, speed = 12, shield = 40 }],
            right = [new GoldenUnit { id = "tank", column = 0, hp = 150, maxHp = 150, attack = 25, defense = 15, speed = 8, armour = 20 }],
        };
        Snapshot(f, path);
    }

    static void Snapshot(GoldenFixture f, string path)
    {
        var res = f.RunSim();
        f.expected = new GoldenExpected
        {
            outcome = res.Outcome.ToString(),
            rounds = res.Rounds,
            leftAlive = res.LeftAlive,
            rightAlive = res.RightAlive,
            rightHp = res.RightHp,
            log = res.Log ?? [],
        };
        File.WriteAllText(path, JsonSerializer.Serialize(f, GoldenFixture.JsonOptions));
    }

    static string FindTestProjectRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++)
        {
            if (File.Exists(Path.Combine(dir, "BattleSim.Tests.csproj")))
                return dir;
            dir = Directory.GetParent(dir)?.FullName;
        }
        return Directory.GetCurrentDirectory();
    }
}