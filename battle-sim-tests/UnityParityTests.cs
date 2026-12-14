using System.Text.RegularExpressions;
using BattleSim.Golden;
using Xunit;

namespace BattleSim.Tests;

/// <summary>
/// Fights recorded in Unity (Tools → Gods → Export Battle Parity Fixtures, run in Play mode) replayed on the server sim.
/// Must match: outcome, rounds, survivors, right HP, and the HP trail (every "(hp/max HP" in the log, in order;
/// the two logs are worded differently). A failure names the first hit that differs.
/// Dump both logs for diffing: PARITY_DUMP=&lt;dir&gt; dotnet test --filter Category=Parity
/// </summary>
[Collection("BattleSim")]
[Trait("Category", "Parity")]
public class UnityParityTests
{
    static readonly Regex HpMark = new(@"\((\d+)/\d+ HP", RegexOptions.Compiled);

    public static IEnumerable<object[]> Fixtures()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Parity");
        if (!Directory.Exists(dir)) yield break;
        foreach (var path in Directory.GetFiles(dir, "*.json").OrderBy(Path.GetFileName))
            yield return new object[] { Path.GetFileName(path) };
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Server_sim_matches_unity(string file)
    {
        var fixture = GoldenFixture.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Parity", file));
        var unityLog = fixture.expected.log ?? [];
        var res = fixture.RunSim();
        if (Environment.GetEnvironmentVariable("PARITY_DUMP") is { Length: > 0 } dump)
        {
            Directory.CreateDirectory(dump);
            File.WriteAllLines(Path.Combine(dump, file + ".server.txt"), res.Log ?? []);
            File.WriteAllLines(Path.Combine(dump, file + ".unity.txt"), unityLog);
        }

        fixture.expected.log = null;   // wording differs; the HP trail below checks the fight hit by hit
        var err = fixture.CompareToExpected(res);
        Assert.True(err == null, $"{file}: {err}");

        var want = Trail(unityLog);
        var got = Trail(res.Log ?? []);
        int same = 0;
        while (same < want.Count && same < got.Count && want[same].hp == got[same].hp) same++;
        Assert.True(same == want.Count && same == got.Count,
            $"{file}: HP trail differs after {same} hits (Unity {want.Count}, server {got.Count})\n" +
            $"  unity:  {(same < want.Count ? want[same].line : "(end)")}\n  server: {(same < got.Count ? got[same].line : "(end)")}");
    }

    static List<(string hp, string line)> Trail(IEnumerable<string> log) =>
        log.SelectMany(l => HpMark.Matches(l).Select(m => (m.Groups[1].Value, l))).ToList();
}
