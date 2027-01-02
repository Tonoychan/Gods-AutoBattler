using System.Linq;
using UnityEngine;

/// <summary>
/// Game features the Town Hall, or a campaign stage, unlocks (stage wins when a feature has one; Docs/RetentionPlan.md 5a). A feature with built = false shows in the
/// Town Hall's list as "coming soon" once its level is reached (none at the moment).
/// </summary>
public static class TownFeatures
{
    public const string Quarry = "Quarry";   // Stone (and the Quarry building) open at Town Hall IV
    // the new buildings' features share their building ids
    public const string Storehouse = Buildings.Storehouse, Workshop = Buildings.Workshop, Gurukul = Buildings.Gurukul,
                        Market = Buildings.KuberaMarket, Yagna = Buildings.YagnaAltar, Tirtha = Buildings.TirthaHall;
    public const string DailyQuests = "DailyQuests", Research = "Research",
                        Alliances = "Alliances", WorldMap = "WorldMap", Arena = "Arena", Tower = "Tower", UnrankedPvp = "UnrankedPvp", RankedPvp = "RankedPvp", Events = "Events";

    public class Feature
    {
        public string id, name, description;
        public int townHall;    // Town Hall level that unlocks it
        public int stage;       // campaign levels cleared that unlock it instead (10 = stage 1-10), 0 = the Town Hall does
        public bool built;      // false = coming soon
    }

    public static readonly Feature[] All = new[]
    {
        new Feature { id = DailyQuests, name = "Daily Quests", townHall = 2, stage = 5, built = true, description = "Fresh tasks every day and week, with activity chests." },
        new Feature { id = Research, name = "Research", townHall = 3, built = true, description = "Academy research that raises your heroes' stats." },
        new Feature { id = Alliances, name = "Alliances", townHall = 3, stage = 5,   // 1-5: joined in the first session (RetentionPlan step 8)
                              built = true, description = "Join other players, help each other build faster." },
        new Feature { id = Arena, name = "Arena", townHall = 3, stage = 10, built = true, description = "Weekly battles against other players' defence teams." },
        new Feature { id = Tower, name = "Trial of the Trimurti", townHall = 3, built = true, description = "Climb 90 floors of villains, with chests every week." },
        new Feature { id = WorldMap, name = "World Map", townHall = 3, stage = 11, built = true, description = "March your squads on a map shared with other players." },
        new Feature { id = Storehouse, name = "Storehouse", townHall = 2, built = true, description = "Producers hold more before they're full." },
        new Feature { id = Workshop, name = "Vishvakarma's Workshop", townHall = 2, built = true, description = "Faster builds and research." },
        new Feature { id = Gurukul, name = "Gurukul", townHall = 3, built = true, description = "Train heroes for XP while you're away." },
        new Feature { id = Quarry, name = "Quarry", townHall = 4, built = true, description = "Stone, for buildings from level V and deeper research." },
        new Feature { id = Market, name = "Kubera's Market", townHall = 4, built = true, description = "Trade resources, or buy them with gems." },
        new Feature { id = Yagna, name = "Yagna Altar", townHall = 5, built = true, description = "Timed blessings bought with resources." },
        new Feature { id = Tirtha, name = "Tirtha Hall", townHall = 5, built = true, description = "Daily pilgrimages for rewards." },
        new Feature { id = UnrankedPvp, name = "Unranked PvP", townHall = 4, built = true, description = "Battle other players' teams for practice." },
        new Feature { id = Events, name = "Events", townHall = 1, stage = 15, built = true, description = "Limited-time events with their own rewards." },
        new Feature { id = RankedPvp, name = "Ranked PvP", townHall = 4, built = true, description = "Climb the ranks against other players." },
    }.OrderBy(f => f.townHall).ToArray();   // the Town Hall's list reads in unlock order (OrderBy keeps ties in place)

    /// <summary>Gems for each feature the Town Hall unlocks, claimed on its row once.</summary>
    public const int UnlockGems = 10;
    const string ClaimedKey = "townhall.claimed";

    /// <summary>Reset All Game Data: the Town Hall feature gems claimed on this device.</summary>
    public static void ResetClaims() => PlayerPrefs.DeleteKey(ClaimedKey);
    /// <summary>Claimed on this device; the server's list is the truth (Docs/ServerRewards.md) and is copied here.</summary>
    public static bool Claimed(string id) => ("," + PlayerPrefs.GetString(ClaimedKey, "") + ",").Contains("," + id + ",");

    static void MarkClaimed(string id)
    {
        if (Claimed(id)) return;
        var have = PlayerPrefs.GetString(ClaimedKey, "");
        PlayerPrefs.SetString(ClaimedKey, have.Length == 0 ? id : have + "," + id);
        PlayerPrefs.Save();
    }

    /// <summary>Pays a feature's gems once, on the server when signed in (it checks the Town Hall's level). False when
    /// it's already claimed or refused; without an account they're given here as before.</summary>
    public static async System.Threading.Tasks.Task<bool> ClaimAsync(string id)
    {
        if (Claimed(id)) return false;
        if (!Account.SignedIn)
        {
            MarkClaimed(id);
            PlayerInventory.Current.AddGems(UnlockGems);
            return true;
        }
        await SaveSync.DrainAsync();   // the reply replaces the inventory: it must already include earlier changes
        var (reply, error) = await WorldServer.ClaimTownHallAsync(id);
        if (error == "already_claimed") MarkClaimed(id);
        if (error != null || reply?.claim?.wallet == null) return false;
        MarkClaimed(id);
        SaveSync.ApplyGachaSummon(reply.claim);
        return true;
    }

    public static Feature Get(string id) => All.FirstOrDefault(f => f.id == id);

    public static int RequiredTownHall(string id) => id switch
    {
        Arena => BlueprintEvents.ArenaTownHall,
        UnrankedPvp => BlueprintEvents.UnrankedTownHall,
        RankedPvp => BlueprintEvents.RankedTownHall,
        _ => BlueprintLiveOps.RequiredTownHall(id),
    };

    public static int LegacyRequiredTownHall(string id) => Get(id)?.townHall ?? 1;

    /// <summary>Campaign levels cleared that open it (the server's Town.RequiredStage must agree), 0 = the Town Hall does.</summary>
    public static int RequiredStage(string id) => BlueprintLiveOps.RequiredStage(id) is >= 0 and var s ? s : Get(id)?.stage ?? 0;

    public static bool IsUnlocked(string id) => BlueprintLiveOps.FeatureLive(id) && OpenAt(id, PlayerBuildings.Current.Level(Buildings.TownHall));

    static bool OpenAt(string id, int townHall) =>
        RequiredStage(id) is > 0 and var s ? PlayerProgress.HighestCleared + 1 >= s : townHall >= RequiredTownHall(id);

    /// <summary>What opens it, for "... opens at {Requirement}": "stage 1-10" or "Town Hall 3".</summary>
    public static string Requirement(string id) =>
        RequiredStage(id) is > 0 and var s ? "stage " + StageName(s) : "Town Hall " + RequiredTownHall(id);

    /// <summary>"1-10" for the 10th level (1-based), as the campaign names it.</summary>
    public static string StageName(int level) =>
        $"{(level - 1) / BlueprintLiveOps.LevelsPerArea + 1}-{(level - 1) % BlueprintLiveOps.LevelsPerArea + 1}";

    /// <summary>The stage-gated feature the player opens next, or null when none is left.</summary>
    public static Feature NextByStage() => All.Where(f => f.built && BlueprintLiveOps.FeatureLive(f.id) && RequiredStage(f.id) > PlayerProgress.HighestCleared + 1)
        .OrderBy(f => RequiredStage(f.id)).FirstOrDefault();

    /// <summary>How many features are open with this Town Hall level (and the campaign as it stands).</summary>
    public static int UnlockedAt(int townHallLevel) => All.Count(f => OpenAt(f.id, townHallLevel));

    /// <summary>Names of the features a Town Hall level newly unlocks, e.g. "Alliances".</summary>
    public static string NewAt(int townHallLevel) =>
        string.Join(", ", All.Where(f => f.townHall == townHallLevel).Select(f => f.name));

    /// <summary>The feature a building's screen needs, or null when it's always open.</summary>
    public static string ForBuilding(string buildingId) => buildingId switch
    {
        Buildings.Academy => Research,
        Buildings.AllianceTower => Alliances,
        Buildings.Quarry => Quarry,
        Buildings.Storehouse or Buildings.Workshop or Buildings.Gurukul or Buildings.KuberaMarket
            or Buildings.YagnaAltar or Buildings.TirthaHall => buildingId,
        _ => null,
    };
}
