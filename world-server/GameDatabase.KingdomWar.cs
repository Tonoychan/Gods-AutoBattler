using System.Data.Common;

/// <summary>A kingdom's side of a war. Points: its war points once the war is over, -1 before. Won: 1, or 0. King: the player elected in it, "" before that.</summary>
sealed record WarSide(string RunKey, string Id, string Foe, string King, string KingAlliance, int Points, int Won, DateTime? Done);

/// <summary>The monthly kingdom war (KingdomWar.cs): its pairs and results, the leaders' votes and the King's picks. Sign-ups, the hour and the battle are in Samudra Manthan's tables.</summary>
partial class GameDatabase
{
    void InitKingdomWarSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS kingdom_war (
                run_key TEXT NOT NULL,
                kingdom TEXT NOT NULL,
                foe TEXT NOT NULL,
                king TEXT NOT NULL DEFAULT '',
                king_alliance TEXT NOT NULL DEFAULT '',
                points INTEGER NOT NULL DEFAULT -1,
                won INTEGER NOT NULL DEFAULT 0,
                done_utc TEXT NOT NULL DEFAULT '',
                PRIMARY KEY (run_key, kingdom)
            );
            CREATE TABLE IF NOT EXISTS kingdom_vote (
                run_key TEXT NOT NULL,
                kingdom TEXT NOT NULL,
                alliance_id TEXT NOT NULL,
                candidate TEXT NOT NULL,
                PRIMARY KEY (run_key, kingdom, alliance_id)
            );
            CREATE TABLE IF NOT EXISTS kingdom_pick (
                run_key TEXT NOT NULL,
                kingdom TEXT NOT NULL,
                player_id TEXT NOT NULL,
                sub INTEGER NOT NULL,
                PRIMARY KEY (run_key, kingdom, player_id)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    const string WarSideColumns = "run_key, kingdom, foe, king, king_alliance, points, won, done_utc";
    static WarSide ReadWarSide(DbDataReader r) => new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt32(5), r.GetInt32(6), r.GetString(7).Length > 0 ? ParseUtc(r.GetString(7)) : null);

    public void AddWarSide(string runKey, string kingdom, string foe) => EventExec(InsertOrIgnore("kingdom_war", "run_key, kingdom, foe", "$r, $k, $f"), ("$r", runKey), ("$k", kingdom), ("$f", foe));
    public List<WarSide> WarSides(string runKey) => EventQuery($"SELECT {WarSideColumns} FROM kingdom_war WHERE run_key = $r ORDER BY kingdom", ReadWarSide, ("$r", runKey));
    /// <summary>A kingdom's wars, the latest first.</summary>
    public List<WarSide> WarsOf(string kingdom) => EventQuery($"SELECT {WarSideColumns} FROM kingdom_war WHERE kingdom = $k AND foe <> '' ORDER BY SUBSTR(run_key, LENGTH(run_key) - 11) DESC", ReadWarSide, ("$k", kingdom));
    public void CrownKing(string runKey, string kingdom, string king, string alliance) => EventExec("UPDATE kingdom_war SET king = $p, king_alliance = $a WHERE run_key = $r AND kingdom = $k",
        ("$p", king), ("$a", alliance), ("$r", runKey), ("$k", kingdom));
    /// <summary>True once: the war is over.</summary>
    public bool EndWarSide(string runKey, string kingdom, int points, bool won, DateTime at) => EventExec("UPDATE kingdom_war SET points = $n, won = $w, done_utc = $d WHERE run_key = $r AND kingdom = $k AND done_utc = ''",
        ("$n", points), ("$w", won ? 1 : 0), ("$d", at.ToString("O")), ("$r", runKey), ("$k", kingdom)) == 1;

    public void VoteKing(string runKey, string kingdom, string allianceId, string candidate) => EventExec("""
        INSERT INTO kingdom_vote (run_key, kingdom, alliance_id, candidate) VALUES ($r, $k, $a, $c)
        ON CONFLICT (run_key, kingdom, alliance_id) DO UPDATE SET candidate = excluded.candidate
        """, ("$r", runKey), ("$k", kingdom), ("$a", allianceId), ("$c", candidate));
    public Dictionary<string, string> KingVotes(string runKey, string kingdom) => EventQuery("SELECT alliance_id, candidate FROM kingdom_vote WHERE run_key = $r AND kingdom = $k",
        r => (r.GetString(0), r.GetString(1)), ("$r", runKey), ("$k", kingdom)).ToDictionary(x => x.Item1, x => x.Item2);

    /// <summary>The King's choice: replaces the one before.</summary>
    public void SetWarPicks(string runKey, string kingdom, IEnumerable<(string player, bool sub)> picks)
    {
        EventExec("DELETE FROM kingdom_pick WHERE run_key = $r AND kingdom = $k", ("$r", runKey), ("$k", kingdom));
        foreach (var (player, sub) in picks)
            EventExec(InsertOrIgnore("kingdom_pick", "run_key, kingdom, player_id, sub", "$r, $k, $p, $s"), ("$r", runKey), ("$k", kingdom), ("$p", player), ("$s", sub ? 1 : 0));
    }
    public Dictionary<string, bool> WarPicks(string runKey, string kingdom) => EventQuery("SELECT player_id, sub FROM kingdom_pick WHERE run_key = $r AND kingdom = $k",
        r => (r.GetString(0), r.GetInt32(1) == 1), ("$r", runKey), ("$k", kingdom)).ToDictionary(x => x.Item1, x => x.Item2);

    /// <summary>Development: a war never was.</summary>
    public void ForgetKingdomWar(string runKey)
    {
        foreach (string table in new[] { "kingdom_war", "kingdom_vote", "kingdom_pick", "war_signup", "war_time" }) EventExec($"DELETE FROM {table} WHERE run_key = $r", ("$r", runKey));
        foreach (string table in new[] { "event_score", "event_claim", "event_board" }) EventExec($"DELETE FROM {table} WHERE board_key LIKE $r", ("$r", runKey + "%"));
        EventExec("DELETE FROM war_seat WHERE battle_id LIKE $r", ("$r", runKey + "%"));
        EventExec("DELETE FROM war_battle WHERE run_key = $r", ("$r", runKey));
    }
}
