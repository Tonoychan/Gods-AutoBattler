/// <summary>Matches Assets/Scripts/Town/PlayerBuildings.cs SummonCost.</summary>
static class SummonCost
{
    const int MaxShrineLevel = 25;

    /// <summary>Coins per summon: 200, 1.25% less a Shrine level (2.5 coins, rounded down): 140 at XXV. Whole-number
    /// maths, the same as Unity Buildings.SummonCost, so the two never disagree.</summary>
    public static int PerPull(int shrineLevel)
    {
        int lvl = Math.Clamp(shrineLevel, 1, MaxShrineLevel);
        return 200 - 5 * (lvl - 1) / 2;
    }
}