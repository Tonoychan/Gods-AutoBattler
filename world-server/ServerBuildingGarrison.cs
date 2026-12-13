/// <summary>Bot garrison for untouched buildings (ported from LocalWorldService.EnsureGarrison).</summary>
static class ServerBuildingGarrison
{
    public static void Ensure(MapBuildingRow building, int accountPower)
    {
        if (!string.IsNullOrEmpty(building.OwnerTag) || building.Defenders.Count > 0) return;
        var rng = new Random(building.Id.GetHashCode());
        int basePower = (int)MathF.Round(Math.Max(1000, accountPower) * WorldBuildingRules.GarrisonPower[(int)building.Size]);
        for (int i = 0; i < WorldBuildingRules.Slots; i++)
        {
            int power = Math.Max(100, (int)MathF.Round(basePower * (0.8f + 0.4f * (float)rng.NextDouble())));
            building.Defenders.Add(new BuildingDefenderSnap { Name = $"Garrison {i + 1}", Power = power });
        }
    }
}