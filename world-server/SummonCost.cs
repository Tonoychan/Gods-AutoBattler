/// <summary>Matches Assets/Scripts/Town/PlayerBuildings.cs SummonCost.</summary>
static class SummonCost
{
    const int MaxShrineLevel = 20;

    public static int PerPull(int shrineLevel)
    {
        int lvl = Math.Clamp(shrineLevel, 1, MaxShrineLevel);
        return (int)Math.Round(200.0 * (1.0 - 0.03 * (lvl - 1)));
    }
}