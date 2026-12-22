using BattleSim;
using Xunit;

namespace BattleSim.Tests;

public class BattleModifierTests
{
    static FightUnit Unit(string hero, int column) => new() { Id = hero, HeroId = hero, Column = column, Stats = new HeroStats(100, 50, 20, 10, 80, 5), MaxHp = 1000, Hp = 1000 };

    [Fact]
    public void Targets_and_stats()
    {
        var team = new List<FightUnit> { Unit("Zeus", 0), Unit("Hera", 1) };
        BattleModifier.Apply(team, [new("all", "magicalTaken", 30), new("front", "speed", 50), new("back", "damage", 20), new("Hera", "hp", 10), new("all", "nonsense", 99)]);
        Assert.Equal([0f, 0f, 0f, 30f, 0f, 0f, 0f, 0f], team[0].Rules);
        Assert.Equal([20f, 20f, 0f, 30f, 0f, 0f, 0f, 0f], team[1].Rules);
        Assert.Equal((30, 20), (team[0].Stats.speed, team[1].Stats.speed));
        Assert.Equal((1000, 1100), (team[0].MaxHp, team[1].MaxHp));
    }

    /// <summary>Without its own skill, which may hit several or heal.</summary>
    static FightUnit Plain(string hero, int column) { var u = Unit(hero, column); u.UseUnique = false; return u; }

    [Fact]
    public void Wounds_round_heal_and_first_sweep()
    {
        SimBattleResult Fight(params BattleModifier[] mods)
        {
            var mine = new List<FightUnit> { Plain("Rama", 0) };
            BattleModifier.Apply(mine, mods);
            return QuickBattleSim.RunMelee(mine, [Plain("Hera", 0), Plain("Zeus", 1), Plain("Athena", 2)], new MeleeSimRequest { Seed = 5, MaxRounds = 1, KeepLog = true });
        }
        int hp = Fight().Record!.leftHp[0];
        Assert.InRange(Fight(new BattleModifier("all", "wounds", 40)).Record!.leftHp[0], 1, 600);
        Assert.True(Fight(new BattleModifier("all", "roundHeal", 5)).Record!.leftHp[0] > hp);
        Assert.Equal(1, Fight().Record!.rightHp.Count(h => h < 1000));
        Assert.True(Fight(new BattleModifier("all", "firstSweep", 100)).Record!.rightHp.Count(h => h < 1000) > 1);
    }

    [Fact]
    public void Only_known_stats()
    {
        Assert.True(new BattleModifier("all", "healing", 1).Known);
        Assert.True(new BattleModifier("all", "luck", 1).Known);
        Assert.False(new BattleModifier("all", "nonsense", 1).Known);
    }
}
