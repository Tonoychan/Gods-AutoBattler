partial class GameDatabase
{
    /// <summary>Every player the server knows, most recently active first (the admin tool's Players page).</summary>
    // shortcut: one row per player with no paging; page it when there are thousands
    public List<(string Id, string UpdatedUtc)> ListPlayers() =>
        EventQuery("SELECT id, updated_utc FROM players ORDER BY updated_utc DESC", r => (r.GetString(0), r.IsDBNull(1) ? "" : r.GetString(1)));

    /// <summary>The rewards this player has claimed once (tutorial gifts, sign-in days, Town Hall gems...), newest first.</summary>
    public List<(string Source, string Key, string Utc)> ClaimsOf(string playerId) =>
        EventQuery("SELECT source, claim_key, created_utc FROM reward_claim WHERE player_id = $p ORDER BY created_utc DESC",
            r => (r.GetString(0), r.GetString(1), r.GetString(2)), ("$p", playerId));
}
