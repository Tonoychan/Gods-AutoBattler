using System.Data.Common;

/// <summary>Barbarian Siege (BarbarianSiege.cs): each alliance's siege of an event day, and how far each member held.</summary>
partial class GameDatabase
{
    void InitSiegeSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS siege (
                run_key TEXT NOT NULL,
                alliance_id TEXT NOT NULL,
                start_utc TEXT NOT NULL,
                run_end_utc TEXT NOT NULL,
                name TEXT NOT NULL,
                config_json TEXT NOT NULL,
                state INTEGER NOT NULL DEFAULT 0,
                wave INTEGER NOT NULL DEFAULT 0,
                top_power INTEGER NOT NULL DEFAULT 0,
                x INTEGER NOT NULL DEFAULT -1,
                y INTEGER NOT NULL DEFAULT -1,
                PRIMARY KEY (run_key, alliance_id)
            );
            CREATE TABLE IF NOT EXISTS siege_member (
                run_key TEXT NOT NULL,
                player_id TEXT NOT NULL,
                alliance_id TEXT NOT NULL,
                held INTEGER NOT NULL DEFAULT 0,
                hp INTEGER NOT NULL DEFAULT 1000,
                fallen INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (run_key, player_id)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    const string SiegeColumns = "run_key, alliance_id, start_utc, run_end_utc, name, config_json, state, wave, top_power, x, y";
    static Siege ReadSiege(DbDataReader r) => new(r.GetString(0), r.GetString(1), InvasionTime(r.GetString(2)), InvasionTime(r.GetString(3)), r.GetString(4), r.GetString(5),
        (SiegeState)r.GetInt32(6), r.GetInt32(7), r.GetInt32(8), r.GetInt32(9), r.GetInt32(10));

    /// <summary>True when the time is chosen now; false = it was chosen before.</summary>
    public bool ChooseSiege(EventRun run, string allianceId, DateTime start, string configJson) => EventExec(
        InsertOrIgnore("siege", "run_key, alliance_id, start_utc, run_end_utc, name, config_json", "$r, $a, $s, $e, $n, $c"),
        ("$r", run.Key), ("$a", allianceId), ("$s", start.ToString("O")), ("$e", run.End.ToString("O")), ("$n", run.Name), ("$c", configJson)) == 1;

    public void SaveSiege(Siege s) => EventExec("UPDATE siege SET start_utc = $s, state = $t, wave = $w, top_power = $p, x = $x, y = $y WHERE run_key = $r AND alliance_id = $a",
        ("$s", s.Start.ToString("O")), ("$t", (int)s.State), ("$w", s.Wave), ("$p", s.TopPower), ("$x", s.X), ("$y", s.Y), ("$r", s.RunKey), ("$a", s.AllianceId));

    /// <summary>An alliance's sieges, the latest first.</summary>
    public List<Siege> Sieges(string allianceId) => EventQuery($"SELECT {SiegeColumns} FROM siege WHERE alliance_id = $a ORDER BY start_utc DESC", ReadSiege, ("$a", allianceId));

    /// <summary>Every siege of the kingdom that isn't over.</summary>
    public List<Siege> OpenSieges() => EventQuery($"SELECT {SiegeColumns} FROM siege WHERE state < {(int)SiegeState.Over} AND {Kingdom.Owns("run_key")}", ReadSiege);

    /// <summary>The strength of the last wave, once the first alliance of the day has begun: the same for all of them.</summary>
    public int SiegeTopPower(string runKey) => EventQuery("SELECT MAX(top_power) FROM siege WHERE run_key = $r", r => r.IsDBNull(0) ? 0 : Convert.ToInt32(r.GetValue(0)), ("$r", runKey)).FirstOrDefault();

    public void AddSiegeMember(string runKey, string allianceId, string playerId) =>
        EventExec(InsertOrIgnore("siege_member", "run_key, player_id, alliance_id", "$r, $p, $a"), ("$r", runKey), ("$p", playerId), ("$a", allianceId));

    public void SaveSiegeMember(string runKey, SiegeMember m) => EventExec("UPDATE siege_member SET held = $h, hp = $l, fallen = $f WHERE run_key = $r AND player_id = $p",
        ("$h", m.Held), ("$l", m.Hp), ("$f", m.Fallen ? 1 : 0), ("$r", runKey), ("$p", m.PlayerId));

    /// <summary>The members who take part, the furthest first.</summary>
    public List<SiegeMember> SiegeMembers(string runKey, string allianceId) => EventQuery(
        "SELECT player_id, held, hp, fallen FROM siege_member WHERE run_key = $r AND alliance_id = $a ORDER BY fallen, held DESC, hp DESC, player_id",
        r => new SiegeMember(r.GetString(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3) != 0), ("$r", runKey), ("$a", allianceId));

    /// <summary>The last wave a player held in their latest siege, or -1.</summary>
    public int LastSiegeWave(string playerId) => EventQuery(
        "SELECT m.held FROM siege_member m JOIN siege s ON s.run_key = m.run_key AND s.alliance_id = m.alliance_id WHERE m.player_id = $p ORDER BY s.start_utc DESC LIMIT 1",
        r => r.GetInt32(0), ("$p", playerId)).DefaultIfEmpty(-1).First();

    /// <summary>Development: an alliance's siege of a day never happened.</summary>
    public void ForgetSiege(string runKey, string allianceId)
    {
        EventExec("DELETE FROM siege_member WHERE run_key = $r AND alliance_id = $a", ("$r", runKey), ("$a", allianceId));
        EventExec("DELETE FROM siege WHERE run_key = $r AND alliance_id = $a", ("$r", runKey), ("$a", allianceId));
    }
}
