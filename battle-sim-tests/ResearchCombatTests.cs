using BattleSim;
using Xunit;

namespace BattleSim.Tests;

public class ResearchCombatTests
{
    [Fact]
    public void Percents_follow_the_tier_rates_and_blessing_adds_to_every_stat()
    {
        // Might I x5 (1%), Might III x2 (2%), Vitality V x1 (3%), Blessing V x1 (2%); Builder is not Combat
        var pct = ResearchCombat.Percents(new[] { ("might.1", 5), ("might.3", 2), ("vitality.5", 1), ("bless.5", 1), ("builder.1", 5) });
        Assert.Equal(5 + 4 + 2, pct[ResearchCombat.Attack]);
        Assert.Equal(3 + 2, pct[ResearchCombat.HP]);
        Assert.Equal(2, pct[ResearchCombat.Luck]);
    }

    [Fact]
    public void Stats_match_the_device_formula_and_no_research_matches_plain_progression()
    {
        var b = new HeroStats(20, 10, 15, 8, 12, 6);
        var none = new int[ResearchCombat.Count];
        Assert.Equal(Progression.Stats(b, 12, Rarity.Rare), ResearchCombat.Stats(b, 12, Rarity.Rare, none));
        Assert.Equal(Progression.MaxHealth(300, 12, Rarity.Rare), ResearchCombat.MaxHealth(300, 12, Rarity.Rare, none));

        var pct = new int[ResearchCombat.Count];
        pct[ResearchCombat.Attack] = 10;
        pct[ResearchCombat.HP] = 20;
        float f = Progression.StatFactor(12, Rarity.Rare);
        Assert.Equal((int)MathF.Round((float)(20 * (double)f * 1.1)), ResearchCombat.Stats(b, 12, Rarity.Rare, pct).attack);
        Assert.Equal((int)MathF.Round((float)(300 * (double)f * 1.2)), ResearchCombat.MaxHealth(300, 12, Rarity.Rare, pct));
    }
}
