/// <summary>Development only: forget one player (the game's "Reset all game data" debug button wipes the device; this
/// wipes the same player on the server, so an old alliance, castle or heroes don't come back).</summary>
partial class GameDatabase
{
    static readonly (string table, string column)[] PlayerRows =
    {
        ("alliance_player", "player_id"), ("alliance_tie", "player_id"), ("alliance_help", "player_id"), ("alliance_help_by", "helper_id"),
        ("alliance_shard_request", "player_id"), ("alliance_shard_donor", "donor_id"), ("alliance_clock", "player_id"),
        ("alliance_member", "player_id"), ("alliance_application", "player_id"), ("alliance_left", "player_id"),
        ("hero_owned", "player_id"), ("hero_shards", "player_id"), ("hero_progress", "player_id"),
        ("skill_owned", "player_id"), ("skill_shards", "player_id"), ("skill_level", "player_id"),
        ("world_march", "player_id"), ("caravan", "player_id"), ("world_notice", "player_id"), ("world_player_castle", "player_id"),
        ("world_hero_down", "player_id"), ("player_progress", "player_id"), ("event_score", "owner_id"), ("event_claim", "owner_id"), ("activity_day", "player_id"), ("event_mail", "player_id"), ("event_note", "player_id"), ("new_player", "player_id"), ("shard_chat", "player_id"), ("private_chat", "from_id"), ("private_chat", "to_id"), ("player_day", "player_id"), ("idle_chest", "player_id"), ("player_event", "player_id"), ("fight_replay", "player_id"), ("festival_count", "player_id"), ("siege_member", "player_id"), ("knockout_bet", "player_id"), ("war_signup", "player_id"), ("war_vote", "player_id"), ("war_seat", "player_id"), ("reward_claim", "player_id"), ("quest_count", "player_id"), ("store_state", "player_id"), ("dig_scout", "player_id"), ("moksha", "player_id"), ("brawl", "player_id"), ("draft_team", "player_id"), ("draft_run", "player_id"), ("labyrinth_run", "player_id"), ("player_civ", "player_id"), ("kingdom_pick", "player_id"), ("players", "id"),
    };

    /// <summary>Deletes every row of this player (call after they left their alliance). Returns rows deleted.</summary>
    public int ResetPlayer(string playerId)
    {
        int n = 0;
        foreach (var (table, column) in PlayerRows)
            n += Exec($"DELETE FROM {table} WHERE {column} = $p", ("$p", playerId));
        // a knockout sign-up goes; a seat in a bracket already drawn stays (the other players' matches point at it)
        n += Exec("DELETE FROM knockout_player WHERE player_id = $p AND run_key NOT IN (SELECT run_key FROM knockout_match)", ("$p", playerId));
        // a dig they had going: the site is free again (their march is gone)
        n += Exec("UPDATE dig_site SET digger = '', dig_day = '', march_id = '', dig_ends_utc = '' WHERE digger = $p AND paid = 0", ("$p", playerId));
        // Arena and PvP: their record, and their place in every season's ladder
        n += Exec("DELETE FROM arena_state WHERE state_key = $a OR state_key = $v", ("$a", "player:" + playerId), ("$v", "pvp:player:" + playerId));
        foreach (var (key, json) in EventQuery("SELECT state_key, json FROM arena_state WHERE state_key LIKE 'season:%' OR state_key LIKE 'pvp:season:%'",
                     r => (r.GetString(0), r.GetString(1))))
        {
            if (System.Text.Json.Nodes.JsonNode.Parse(json) is not System.Text.Json.Nodes.JsonObject season || season["players"] is not System.Text.Json.Nodes.JsonArray list) continue;
            var mine = list.Where(x => x?.GetValue<string>() == playerId).ToList();
            if (mine.Count == 0) continue;
            foreach (var x in mine) list.Remove(x);
            ArenaPut(key, season.ToJsonString());
            n++;
        }
        kingdomOf.TryRemove(playerId, out _);   // the next request joins the newest kingdom again
        seenToday.TryRemove(playerId, out _);    // their first visit after the reset counts as one
        return n;
    }
}
