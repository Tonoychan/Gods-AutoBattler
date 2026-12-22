/// <summary>Bot garrison for untouched buildings (ported from LocalWorldService.EnsureGarrison): five squads sized
/// from the attacker's five best heroes, never stronger than a player's squad can get.</summary>
static class ServerBuildingGarrison
{
    public static void Ensure(MapBuildingRow building, int bestFive, int maxTeam)
    {
        if (!string.IsNullOrEmpty(building.OwnerTag) || building.Defenders.Count > 0) return;
        var rng = new Random(building.Id.GetHashCode());
        int basePower = (int)MathF.Round(Math.Max(1000, bestFive) * WorldBuildingRules.GarrisonPower[(int)building.Size]);
        for (int i = 0; i < WorldBuildingRules.Slots; i++)
        {
            int power = Math.Clamp((int)MathF.Round(basePower * (0.8f + 0.4f * (float)rng.NextDouble())), 100, maxTeam);
            building.Defenders.Add(new BuildingDefenderSnap { Name = $"Guard {i + 1}", Power = power });
        }
    }
}