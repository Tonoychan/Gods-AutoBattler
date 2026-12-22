using System.Data.Common;

/// <summary>Mirror Brawl (MirrorBrawl.cs): each player's team in a run, the opponents offered to them, and how their defence did.</summary>
partial class GameDatabase
{
    void InitBrawlSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS brawl (
                run_key TEXT NOT NULL,
                player_id TEXT NOT NULL,
                team_json TEXT NOT NULL,
                offer_json TEXT NOT NULL DEFAULT '[]',
                held INTEGER NOT NULL DEFAULT 0,
                lost INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (run_key, player_id)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    /// <summary>The player's row, or null before their first look at the run.</summary>
    public BrawlRow? Brawl(string runKey, string playerId) => EventQuery("SELECT team_json, offer_json, held, lost FROM brawl WHERE run_key = $r AND player_id = $p",
        r => new BrawlRow(r.GetString(0), r.GetString(1), r.GetInt32(2), r.GetInt32(3)), ("$r", runKey), ("$p", playerId)).FirstOrDefault();

    /// <summary>True when the player is new in the run.</summary>
    public bool JoinBrawl(string runKey, string playerId, string teamJson) =>
        EventExec(InsertOrIgnore("brawl", "run_key, player_id, team_json", "$r, $p, $t"), ("$r", runKey), ("$p", playerId), ("$t", teamJson)) == 1;

    public void SetBrawlTeam(string runKey, string playerId, string teamJson) => EventExec("UPDATE brawl SET team_json = $t WHERE run_key = $r AND player_id = $p", ("$t", teamJson), ("$r", runKey), ("$p", playerId));
    public void SetBrawlOffer(string runKey, string playerId, string offerJson) => EventExec("UPDATE brawl SET offer_json = $o WHERE run_key = $r AND player_id = $p", ("$o", offerJson), ("$r", runKey), ("$p", playerId));
    public void AddBrawlDefence(string runKey, string playerId, bool held) => EventExec(
        held ? "UPDATE brawl SET held = held + 1 WHERE run_key = $r AND player_id = $p" : "UPDATE brawl SET lost = lost + 1 WHERE run_key = $r AND player_id = $p", ("$r", runKey), ("$p", playerId));

    /// <summary>The players nearest to a rating, without the one who asks.</summary>
    public List<(string id, long rating)> BrawlersNear(string runKey, string playerId, long rating, int limit) => EventQuery(
        $"SELECT b.player_id, s.score FROM brawl b JOIN event_score s ON s.board_key = b.run_key AND s.owner_id = b.player_id WHERE b.run_key = $r AND b.player_id <> $p ORDER BY ABS(s.score - $s), b.player_id LIMIT {limit}",
        r => (r.GetString(0), r.GetInt64(1)), ("$r", runKey), ("$p", playerId), ("$s", rating));

    /// <summary>Development: the player was never in a brawl.</summary>
    public void ForgetBrawl(string playerId) => EventExec("DELETE FROM brawl WHERE player_id = $p", ("$p", playerId));
}
