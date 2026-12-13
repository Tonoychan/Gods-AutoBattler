using BattleSim;
using BattleSim.Golden;
using Xunit;

namespace BattleSim.Tests;

[Collection("BattleSim")]
public class GoldenFixtureTests
{
    static string FixtureDir =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures");

    public static IEnumerable<object[]> FixtureFiles()
    {
        if (!Directory.Exists(FixtureDir)) yield break;
        foreach (var path in Directory.GetFiles(FixtureDir, "*.json").OrderBy(Path.GetFileName))
            yield return new object[] { path };
    }

    [Theory]
    [MemberData(nameof(FixtureFiles))]
    public void Golden_fight_matches_expected(string path)
    {
        var fixture = GoldenFixture.LoadFromFile(path);
        var res = fixture.RunSim();
        var err = fixture.CompareToExpected(res);
        Assert.True(err == null, $"{Path.GetFileName(path)} ({fixture.id}): {err}");
    }

    [Fact]
    public void Combat_pipeline_self_check_passes() =>
        Assert.True(CombatPipelineCheck.RunAll());

    [Fact]
    public void Same_seed_is_deterministic()
    {
        var path = Path.Combine(FixtureDir, "fast-vs-slow.json");
        if (!File.Exists(path)) return;
        var f = GoldenFixture.LoadFromFile(path);
        var a = f.RunSim();
        var b = f.RunSim();
        Assert.Equal(a.Outcome, b.Outcome);
        Assert.Equal(a.Rounds, b.Rounds);
        Assert.Equal(a.Log, b.Log);
    }
}