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
        ("world_hero_down", "player_id"), ("player_progress", "player_id"), ("event_score", "owner_id"), ("event_claim", "owner_id"), ("activity_day", "player_id"), ("event_mail", "player_id"), ("event_note", "player_id"), ("new_player", "player_id"), ("shard_chat", "player_id"), ("private_chat", "from_id"), ("private_chat", "to_id"), ("player_day", "player_id"), ("idle_chest", "player_id"), ("player_event", "player_id"), ("fight_replay", "player_id"), ("festival_count", "player_id"), ("siege_member", "player_id"), ("knockout_bet", "player_id"), ("war_signup", "player_id"), ("war_vote", "player_id"), ("war_seat", "player_id"), ("reward_claim", "player_id"), ("quest_count", "player_id"), ("store_state", "player_id"), ("dig_scout", "player_id"), ("moksha", "player_id"), ("brawl", "player_id"), ("draft_team", "player_id"), ("draft_run", "player_id"), ("labyrinth_run", "player_id"), ("players", "id"),
    };

    /// <summary>Deletes every row of this player (call after they left their alliance). Returns rows deleted.</summary>
    public int ResetPlayer(string playerId)
    {
        int n = 0;
        foreach (var (table, column) in PlayerRows)
            n += Exec($"DELETE FROM {table} WHERE {column} = $p", ("$p", playerId));
        kingdomOf.TryRemove(playerId, out _);   // the next request joins the newest kingdom again
        return n;
    }
}
