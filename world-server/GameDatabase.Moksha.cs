using System.Data.Common;

/// <summary>Moksha Patam (MokshaPatam.cs): each player's place, laps and dice in a run.</summary>
partial class GameDatabase
{
    void InitMokshaSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS moksha (
                run_key TEXT NOT NULL,
                player_id TEXT NOT NULL,
                run_name TEXT NOT NULL,
                ends_utc TEXT NOT NULL,
                tokens_per_die INTEGER NOT NULL,
                place INTEGER NOT NULL DEFAULT 0,
                lap INTEGER NOT NULL DEFAULT 1,
                dice INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (run_key, player_id)
            );
            CREATE INDEX IF NOT EXISTS ix_moksha_player ON moksha(player_id);
            """;
        cmd.ExecuteNonQuery();
    }

    public MokshaPlace MokshaOf(string runKey, string playerId) => EventQuery("SELECT place, lap, dice FROM moksha WHERE run_key = $r AND player_id = $p",
        r => new MokshaPlace(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2)), ("$r", runKey), ("$p", playerId)).FirstOrDefault() ?? new MokshaPlace(0, 1, 0);

    /// <summary>Adds dice; keeps what they are worth in tokens when the run ends.</summary>
    public void AddDice(EventRun run, string playerId, int dice, int tokensPerDie) => EventExec("""
        INSERT INTO moksha (run_key, player_id, run_name, ends_utc, tokens_per_die, dice) VALUES ($r, $p, $n, $e, $t, $d)
        ON CONFLICT (run_key, player_id) DO UPDATE SET dice = moksha.dice + excluded.dice, ends_utc = excluded.ends_utc, tokens_per_die = excluded.tokens_per_die
        """, ("$r", run.Key), ("$p", playerId), ("$n", run.Name), ("$e", run.End.ToString("O")), ("$t", tokensPerDie), ("$d", dice));

    /// <summary>Uses one of the dice and moves; false when another roll came first or none is left.</summary>
    public bool MoveMoksha(string runKey, string playerId, MokshaPlace from, int place, int lap) => from.Dice > 0 && EventExec(
        "UPDATE moksha SET dice = dice - 1, place = $n, lap = $m WHERE run_key = $r AND player_id = $p AND place = $a AND lap = $l AND dice = $d",
        ("$n", place), ("$m", lap), ("$r", runKey), ("$p", playerId), ("$a", from.Place), ("$l", from.Lap), ("$d", from.Dice)) == 1;

    /// <summary>Dice left from runs that are over: taken away and returned, once.</summary>
    public List<(string name, int dice, int tokensPerDie)> TakeOldDice(string playerId, DateTime now) => EventQuery(
            "SELECT run_key, run_name, dice, tokens_per_die FROM moksha WHERE player_id = $p AND dice > 0 AND ends_utc <= $n",
            r => (key: r.GetString(0), name: r.GetString(1), dice: r.GetInt32(2), worth: r.GetInt32(3)), ("$p", playerId), ("$n", now.ToString("O")))
        .Where(x => EventExec("UPDATE moksha SET dice = 0 WHERE run_key = $r AND player_id = $p AND dice = $d", ("$r", x.key), ("$p", playerId), ("$d", x.dice)) == 1)
        .Select(x => (x.name, x.dice, x.worth)).ToList();

    /// <summary>Development: the run is over now, or never was for this player.</summary>
    public void EndMoksha(string runKey, DateTime now) => EventExec("UPDATE moksha SET ends_utc = $n WHERE run_key = $r AND ends_utc > $n", ("$n", now.ToString("O")), ("$r", runKey));
    public void ForgetMoksha(string playerId) => EventExec("DELETE FROM moksha WHERE player_id = $p", ("$p", playerId));
}
