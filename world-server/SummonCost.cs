/// <summary>Matches Assets/Scripts/ServerDriven/BlueprintLiveOps.cs SummonCost.</summary>
static class SummonCost
{
    const int MaxShrineLevel = 25;

    /// <summary>Coins per summon from the blueprint: 200, 1.25% less a Shrine level (5 coins per 2 levels, rounded down):
    /// 140 at XXV. Whole-number maths, the same as the game, so the two never disagree.</summary>
    public static int PerPull(int shrineLevel)
    {
        int lvl = Math.Clamp(shrineLevel, 1, MaxShrineLevel);
        int at1 = (int)Blueprint.Number(200, "gacha", "summonCostAtShrineLevel1");
        int drop = (int)(Blueprint.Raw("gacha", "summonCostDropPerTwoShrineLevels") ?? 5);
        return Math.Max(1, at1 - drop * (lvl - 1) / 2);
    }
}
