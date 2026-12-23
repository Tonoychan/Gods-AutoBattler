/// <summary>
/// The Town Hall level each event opens at (Docs/Events.md): events open step by step, so a new player isn't shown everything at
/// once. Below it an event is listed as coming soon, its routes are refused, nothing counts for it and nothing of it is on the
/// player's map. The blueprint's <c>events.levels</c> ({ "powerSurge": 2 }) changes a level.
/// </summary>
static class EventLevels
{
    /// <summary>Off only in the server tests of single events, whose players have no Town (setting EventLevels).</summary>
    public static bool On = true;

    static readonly Dictionary<string, int> Default = new()
    {
        [PowerSurge.Type] = 2, [LiftGovardhan.Type] = 2, [DivinePath.Type] = 2, [MokshaPatam.Type] = 2, [KuberasWheel.Type] = 2,
        [TrimurtiTower.Type] = 3, [BossRush.Type] = 3, [Tandava.Type] = 3, [BattleHonors.Type] = 3, [TreasureHunt.Type] = 3, [AllianceDuel.Type] = 3, [AsuraInvasion.Type] = 3,
        [MirrorBrawl.Type] = 4, [KurukshetraDraft.Type] = 4, [BarbarianSiege.Type] = 4, [DragonFeast.Type] = 4,
        [RelicLabyrinth.Type] = 5, [SamudraManthan.Type] = 5, [KingdomKnockout.Type] = 5, [KingdomWar.Type] = 5,
    };

    /// <summary>Route names that aren't the event's type.</summary>
    static readonly Dictionary<string, string> Routes = new() { ["power-surge"] = PowerSurge.Type, ["govardhan"] = LiftGovardhan.Type, ["quiz"] = MythQuiz.Type };

    public static int Of(string type) => (int)Blueprint.Number(Default.GetValueOrDefault(type, 1), "events", "levels", type);

    public static bool Open(GameDatabase db, string playerId, string type) => !On || Of(type) is var need && (need <= 1 || Town.BuildingLevel(db, playerId, Town.TownHall) >= need);

    public static string Why(string type) => $"Opens at Town Hall {Of(type)}";

    /// <summary>Why a request to an event's route is refused, or null.</summary>
    public static string? Refused(GameDatabase db, string playerId, PathString path)
    {
        if (!On || !path.StartsWithSegments("/events", out var rest) || rest.Value is not { Length: > 1 } r) return null;
        string name = r[1..].Split('/')[0], type = Routes.GetValueOrDefault(name, name);
        if (Open(db, playerId, type)) return null;
        Town.Refresh(db, playerId);   // a Town Hall that is due by now
        return Open(db, playerId, type) ? null : Why(type);
    }

    /// <summary>The event whose map site this is, or null.</summary>
    public static string? OfTarget(string targetId) =>
        AsuraInvasion.IsCamp(targetId) ? AsuraInvasion.Type : TreasureHunt.IsSite(targetId) ? TreasureHunt.Type : targetId == DragonFeast.Target ? DragonFeast.Type : null;
}
