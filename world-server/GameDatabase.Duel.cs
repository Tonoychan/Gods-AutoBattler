using System.Data.Common;

/// <summary>Alliance Duel (AllianceDuel.cs): who fights whom in a week. A pair of real alliances has two rows, one for each side.</summary>
partial class GameDatabase
{
    void InitDuelSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS alliance_duel (
                run_key TEXT NOT NULL,
                alliance_id TEXT NOT NULL,
                foe_id TEXT NOT NULL,
                foe_name TEXT NOT NULL,
                foe_tag TEXT NOT NULL,
                foe_emblem INTEGER NOT NULL,
                foe_color INTEGER NOT NULL,
                bot_daily INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (run_key, alliance_id)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public void AddDuel(string runKey, DuelPair d) => EventExec(
        InsertOrIgnore("alliance_duel", "run_key, alliance_id, foe_id, foe_name, foe_tag, foe_emblem, foe_color, bot_daily", "$r, $a, $f, $n, $t, $e, $c, $b"),
        ("$r", runKey), ("$a", d.AllianceId), ("$f", d.FoeId), ("$n", d.FoeName), ("$t", d.FoeTag), ("$e", d.FoeEmblem), ("$c", d.FoeColor), ("$b", d.BotDaily));

    public List<DuelPair> Duels(string runKey) => EventQuery(
        "SELECT alliance_id, foe_id, foe_name, foe_tag, foe_emblem, foe_color, bot_daily FROM alliance_duel WHERE run_key = $r ORDER BY alliance_id",
        r => new DuelPair(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(4), r.GetInt32(5), r.GetInt32(6)), ("$r", runKey));
}
