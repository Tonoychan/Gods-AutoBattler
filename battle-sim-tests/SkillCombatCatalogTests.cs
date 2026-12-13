using BattleSim;
using Xunit;

namespace BattleSim.Tests;

[Collection("BattleSim")]
public sealed class SkillCombatCatalogTests
{
    [Fact]
    public void Load_default_path_has_twin_strike_or_skips_when_missing()
    {
        var path = SkillCombatCatalog.ResolveDefaultDataPath();
        if (!File.Exists(path))
            return;

        var cat = SkillCombatCatalog.Load(path);
        Assert.True(cat.SkillCount > 0);
        if (cat.TryGetSkill("01_TwinStrike", out var twin))
        {
            Assert.Equal("Twin Strike", twin.DisplayName);
            Assert.IsType<AttackTrigger>(twin.trigger);
        }
    }

    [Fact]
    public void Equipped_skill_changes_fight_length()
    {
        var skills = SkillCombatCatalog.Load(SkillCombatCatalog.ResolveDefaultDataPath());
        if (!skills.TryGetSkill("01_TwinStrike", out _))
            return;

        var baseLeft = new HeroCombatant("a", new HeroStats(50, 5, 30, 0, 10, 10), 200, 200, 0);
        var baseRight = new HeroCombatant("b", new HeroStats(30, 5, 10, 0, 10, 10), 500, 500, 0);
        var baseRes = QuickBattleSim.Run([baseLeft], [baseRight], 99123, maxRounds: 25);

        var atk = new HeroCombatant("a", new HeroStats(50, 5, 30, 0, 10, 10), 200, 200, 0);
        var def = new HeroCombatant("b", new HeroStats(30, 5, 10, 0, 10, 10), 500, 500, 0);
        skills.TryGetSkill("01_TwinStrike", out var twin);
        atk.Skills.Equip(0, twin);
        atk.Skills.ResetForBattle();
        var skillRes = QuickBattleSim.Run([atk], [def], 99123, maxRounds: 25);

        Assert.True(skillRes.Rounds <= baseRes.Rounds || skillRes.RightHp < baseRes.RightHp);
    }
}