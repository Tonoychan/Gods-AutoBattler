using System.Data.Common;

/// <summary>Asura Invasion (AsuraInvasion.cs): each alliance's invasion of an event day, and its camps on the map.</summary>
partial class GameDatabase
{
    void InitInvasionSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS invasion (
                run_key TEXT NOT NULL,
                alliance_id TEXT NOT NULL,
                start_utc TEXT NOT NULL,
                state INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (run_key, alliance_id)
            );
            CREATE TABLE IF NOT EXISTS invasion_camp (
                id TEXT NOT NULL PRIMARY KEY,
                run_key TEXT NOT NULL,
                alliance_id TEXT NOT NULL,
                kind INTEGER NOT NULL,
                x INTEGER NOT NULL,
                y INTEGER NOT NULL,
                level INTEGER NOT NULL,
                power INTEGER NOT NULL,
                hp BIGINT NOT NULL,
                max_hp BIGINT NOT NULL,
                heroes TEXT NOT NULL,
                cleared_utc TEXT NOT NULL DEFAULT ''
            );
            CREATE INDEX IF NOT EXISTS ix_invasion_camp_alliance ON invasion_camp(alliance_id, run_key);
            """;
        cmd.ExecuteNonQuery();
    }

    static DateTime InvasionTime(string s) => DateTime.Parse(s, null, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime();

    /// <summary>True when the time is chosen now; false = it was chosen before.</summary>
    public bool ChooseInvasion(string runKey, string allianceId, DateTime start) => EventExec(
        InsertOrIgnore("invasion", "run_key, alliance_id, start_utc", "$r, $a, $s"), ("$r", runKey), ("$a", allianceId), ("$s", start.ToString("O"))) == 1;

    public void MoveInvasion(string runKey, string allianceId, DateTime start, InvasionState state) => EventExec(
        "UPDATE invasion SET start_utc = $s, state = $t WHERE run_key = $r AND alliance_id = $a", ("$s", start.ToString("O")), ("$t", (int)state), ("$r", runKey), ("$a", allianceId));

    /// <summary>An alliance's invasions, the latest first; unfinished: only those not over yet.</summary>
    public List<Invasion> Invasions(string allianceId, bool unfinished) => EventQuery(
        "SELECT run_key, alliance_id, start_utc, state FROM invasion WHERE alliance_id = $a" + (unfinished ? $" AND state < {(int)InvasionState.Over}" : "") + " ORDER BY start_utc DESC",
        r => new Invasion(r.GetString(0), r.GetString(1), InvasionTime(r.GetString(2)), (InvasionState)Convert.ToInt32(r.GetValue(3))), ("$a", allianceId));

    const string CampColumns = "id, run_key, alliance_id, kind, x, y, level, power, hp, max_hp, heroes, cleared_utc";
    static InvasionCamp ReadCamp(DbDataReader r) => new(r.GetString(0), r.GetString(1), r.GetString(2), (CampKind)Convert.ToInt32(r.GetValue(3)), r.GetInt32(4), r.GetInt32(5),
        r.GetInt32(6), r.GetInt32(7), Convert.ToInt64(r.GetValue(8)), Convert.ToInt64(r.GetValue(9)), r.GetString(10).Split(','), r.GetString(11));

    public void AddCamp(InvasionCamp c) => EventExec($"INSERT INTO invasion_camp ({CampColumns}) VALUES ($i, $r, $a, $k, $x, $y, $l, $p, $h, $m, $e, '')",
        ("$i", c.Id), ("$r", c.RunKey), ("$a", c.AllianceId), ("$k", (int)c.Kind), ("$x", c.X), ("$y", c.Y), ("$l", c.Level), ("$p", c.Power), ("$h", c.Hp), ("$m", c.MaxHp), ("$e", string.Join(",", c.Heroes)));

    public List<InvasionCamp> Camps(string runKey, string allianceId) => EventQuery(
        $"SELECT {CampColumns} FROM invasion_camp WHERE alliance_id = $a AND run_key = $r ORDER BY id", ReadCamp, ("$a", allianceId), ("$r", runKey));

    public InvasionCamp? Camp(string id) => EventQuery($"SELECT {CampColumns} FROM invasion_camp WHERE id = $i", ReadCamp, ("$i", id)).FirstOrDefault();

    /// <summary>A camp's HP after a rally.</summary>
    public void SetCampHp(string id, long hp) => EventExec("UPDATE invasion_camp SET hp = $h WHERE id = $i", ("$h", hp), ("$i", id));

    /// <summary>True for whoever clears it first.</summary>
    public bool ClearCamp(string id, DateTime at) => EventExec("UPDATE invasion_camp SET cleared_utc = $t, hp = 0 WHERE id = $i AND cleared_utc = ''", ("$t", at.ToString("O")), ("$i", id)) == 1;

    public void DropCamp(string id) => EventExec("DELETE FROM invasion_camp WHERE id = $i", ("$i", id));

    public void DropCamps(string runKey, string allianceId) => EventExec("DELETE FROM invasion_camp WHERE run_key = $r AND alliance_id = $a", ("$r", runKey), ("$a", allianceId));

    /// <summary>Development: an alliance's invasion of a day never happened.</summary>
    public void ForgetInvasion(string runKey, string allianceId)
    {
        DropCamps(runKey, allianceId);
        EventExec("DELETE FROM invasion WHERE run_key = $r AND alliance_id = $a", ("$r", runKey), ("$a", allianceId));
    }
}
