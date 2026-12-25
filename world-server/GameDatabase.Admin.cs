partial class GameDatabase
{
    /// <summary>Every player the server knows, most recently active first (the admin tool's Players page).</summary>
    // shortcut: one row per player with no paging; page it when there are thousands
    public List<(string Id, string UpdatedUtc)> ListPlayers() =>
        EventQuery("SELECT id, updated_utc FROM players ORDER BY updated_utc DESC", r => (r.GetString(0), r.IsDBNull(1) ? "" : r.GetString(1)));

    /// <summary>Development cheat: every owned hero at the top rarity and its level cap, every owned skill at its top level.</summary>
    public void DebugMaxHeroes(string playerId, int topRarity, int levelCap, int skillTop)
    {
        Exec("UPDATE hero_progress SET rarity = $r, level = $l, xp = 0 WHERE player_id = $p AND hero_id IN (SELECT hero_id FROM hero_owned WHERE player_id = $p)",
            ("$r", topRarity), ("$l", levelCap), ("$p", playerId));
        foreach (var skill in GetSkills(playerId)?.Owned ?? [])
        {
            Exec("DELETE FROM skill_level WHERE player_id = $p AND skill_id = $s", ("$p", playerId), ("$s", skill));
            Exec("INSERT INTO skill_level (player_id, skill_id, level) VALUES ($p, $s, $l)", ("$p", playerId), ("$s", skill), ("$l", skillTop));
        }
    }

    /// <summary>Development cheat: no coins, gems, heroes, skills or shards (the account stays; a new tutorial isn't started).</summary>
    public void DebugResetCollection(string playerId)
    {
        foreach (var table in new[] { "hero_owned", "hero_shards", "hero_progress", "skill_owned", "skill_shards", "skill_level" })
            Exec($"DELETE FROM {table} WHERE player_id = $p", ("$p", playerId));
        Exec("UPDATE players SET coins = 0, gems = 0 WHERE id = $p", ("$p", playerId));
    }

    /// <summary>Development cheat: the campaign back to level 1-1, nothing cleared, no stars.</summary>
    public void DebugResetProgress(string playerId) => SetCampaign(playerId, -1, """{"levels":[],"chests":[]}""");

    /// <summary>The rewards this player has claimed once (tutorial gifts, sign-in days, Town Hall gems...), newest first.</summary>
    public List<(string Source, string Key, string Utc)> ClaimsOf(string playerId) =>
        EventQuery("SELECT source, claim_key, created_utc FROM reward_claim WHERE player_id = $p ORDER BY created_utc DESC",
            r => (r.GetString(0), r.GetString(1), r.GetString(2)), ("$p", playerId));
}
