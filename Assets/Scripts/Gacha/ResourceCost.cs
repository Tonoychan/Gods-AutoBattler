using System;

/// <summary>
/// A bundle of Town resources (Food, Wood, Stone): what a building upgrade, rebuild or research costs
/// (Docs/TownResources.md). One call checks and spends all three (<see cref="PlayerInventory.Spend(ResourceCost)"/>).
/// </summary>
[Serializable]
public struct ResourceCost
{
    public int food, wood, stone;

    public ResourceCost(int food, int wood, int stone = 0) { this.food = food; this.wood = wood; this.stone = stone; }

    public bool IsFree => food <= 0 && wood <= 0 && stone <= 0;

    public static ResourceCost operator *(ResourceCost c, float k) =>
        new ResourceCost(Round(c.food * k), Round(c.wood * k), Round(c.stone * k));

    /// <summary>Rounded to 10, as every shown cost.</summary>
    static int Round(float v) => (int)(Math.Round(v / 10f) * 10f);

    public override string ToString()
    {
        var parts = new System.Collections.Generic.List<string>();
        if (food > 0) parts.Add($"{RewardItem.Short(food)} Food");
        if (wood > 0) parts.Add($"{RewardItem.Short(wood)} Wood");
        if (stone > 0) parts.Add($"{RewardItem.Short(stone)} Stone");
        return parts.Count == 0 ? "free" : string.Join(", ", parts);
    }
}
