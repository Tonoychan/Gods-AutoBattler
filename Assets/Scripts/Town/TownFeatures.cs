using System.Linq;

/// <summary>
/// Game features the Town Hall unlocks as it levels up. Missions and PvP aren't built yet: they
/// show in the Town Hall's list as "coming soon" once their level is reached.
/// </summary>
public static class TownFeatures
{
    public const string Missions = "Missions", DailyQuests = "DailyQuests", Research = "Research",
                        Alliances = "Alliances", UnrankedPvp = "UnrankedPvp", RankedPvp = "RankedPvp";

    public class Feature
    {
        public string id, name, description;
        public int townHall;    // Town Hall level that unlocks it
        public bool built;      // false = coming soon
    }

    public static readonly Feature[] All =
    {
        new Feature { id = Missions, name = "Missions", townHall = 2, description = "Goals that pay out coins, shards and more." },
        new Feature { id = DailyQuests, name = "Daily Quests", townHall = 2, built = true, description = "Fresh tasks every day and week, with activity chests." },
        new Feature { id = Research, name = "Research", townHall = 2, built = true, description = "Academy research that raises your heroes' stats." },
        new Feature { id = Alliances, name = "Alliances", townHall = 3, built = true, description = "Join other players, help each other build faster." },
        new Feature { id = UnrankedPvp, name = "Unranked PvP", townHall = 4, description = "Battle other players' teams for practice." },
        new Feature { id = RankedPvp, name = "Ranked PvP", townHall = 5, description = "Climb the ranks against other players." },
    };

    public static Feature Get(string id) => All.FirstOrDefault(f => f.id == id);

    public static int RequiredTownHall(string id) => Get(id)?.townHall ?? 1;

    public static bool IsUnlocked(string id) => PlayerBuildings.Current.Level(Buildings.TownHall) >= RequiredTownHall(id);

    /// <summary>How many features a Town Hall level has unlocked in all.</summary>
    public static int UnlockedAt(int townHallLevel) => All.Count(f => f.townHall <= townHallLevel);

    /// <summary>Names of the features a Town Hall level newly unlocks, e.g. "Alliances".</summary>
    public static string NewAt(int townHallLevel) =>
        string.Join(", ", All.Where(f => f.townHall == townHallLevel).Select(f => f.name));

    /// <summary>The feature a building's screen needs, or null when it's always open.</summary>
    public static string ForBuilding(string buildingId) => buildingId switch
    {
        Buildings.Academy => Research,
        Buildings.AllianceTower => Alliances,
        _ => null,
    };
}
