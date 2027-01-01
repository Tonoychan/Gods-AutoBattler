/// <summary>
/// The server event log's coverage (Docs/Analytics.md): every change to a player's currencies, resources, shards,
/// heroes and skills is logged where the database makes it (GameDatabase.Track), tagged with the request that caused it
/// (<see cref="Source"/>, e.g. "/quests/chest") so the admin Analytics page can show where each currency comes from and
/// goes; plus activities, event rewards, achievements and lineups. Each category can be switched off in the admin tool
/// (Live ops &gt; Game rules &gt; Analytics).
/// </summary>
static class Analytics
{
    /// <summary>The request being served (set by a middleware in Program.cs); null for background jobs.</summary>
    public static readonly AsyncLocal<string?> Source = new();

    public const string Currency = "currency", Resources = "resources", Shards = "shards", Unlocks = "unlocks",
        Activity = "activity", World = "world", Rewards = "rewards", Achievements = "achievements", Lineup = "lineup",
        Purchases = "purchases", Ads = "ads";

    /// <summary>A wallet column's category: coins and gems are currency, the rest resources.</summary>
    public static string WalletCategory(string kind) => kind is "coins" or "gems" ? Currency : Resources;
}

partial class GameDatabase
{
    /// <summary>One analytics event if its category is on: data + " @" + the request it came from.</summary>
    public void Track(string playerId, string category, string kind, string data)
    {
        if (!GameRules.Track(category)) return;
        string? src = Analytics.Source.Value;
        LogEvent(playerId, kind, src == null ? data : $"{data} @{src}");
    }
}
