using System.Data.Common;

/// <summary>Kubera's Treasure Hunt (TreasureHunt.cs): the dig sites on the map, who dug them, and who scouted them.</summary>
partial class GameDatabase
{
    void InitDigSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS dig_site (
                id TEXT NOT NULL PRIMARY KEY,
                run_key TEXT NOT NULL,
                run_ends_utc TEXT NOT NULL,
                x INTEGER NOT NULL,
                y INTEGER NOT NULL,
                hint INTEGER NOT NULL,
                digger TEXT NOT NULL DEFAULT '',
                dig_day TEXT NOT NULL DEFAULT '',
                march_id TEXT NOT NULL DEFAULT '',
                dig_ends_utc TEXT NOT NULL DEFAULT '',
                paid INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS ix_dig_site_run ON dig_site(run_key);
            CREATE INDEX IF NOT EXISTS ix_dig_site_digger ON dig_site(digger);
            CREATE TABLE IF NOT EXISTS dig_scout (
                site_id TEXT NOT NULL,
                player_id TEXT NOT NULL,
                seen_utc TEXT NOT NULL,
                power INTEGER NOT NULL,
                level INTEGER NOT NULL,
                PRIMARY KEY (site_id, player_id)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    const string DigColumns = "id, run_key, run_ends_utc, x, y, hint, digger, dig_day, march_id, dig_ends_utc, paid";
    static DigSite ReadDig(DbDataReader r) => new(r.GetString(0), r.GetString(1), ParseUtc(r.GetString(2)), r.GetInt32(3), r.GetInt32(4), (DigHint)Convert.ToInt32(r.GetValue(5)),
        r.GetString(6), r.GetString(7), r.GetString(8), r.GetString(9).Length > 0 ? ParseUtc(r.GetString(9)) : null, Convert.ToInt32(r.GetValue(10)) != 0);

    public void AddDigSite(string id, EventRun run, int x, int y, DigHint hint) => EventExec(
        "INSERT INTO dig_site (id, run_key, run_ends_utc, x, y, hint) VALUES ($i, $r, $e, $x, $y, $h)",
        ("$i", id), ("$r", run.Key), ("$e", run.End.ToString("O")), ("$x", x), ("$y", y), ("$h", (int)hint));

    /// <summary>All of a run's sites, dug ones too.</summary>
    public List<DigSite> DigSites(string runKey) => EventQuery($"SELECT {DigColumns} FROM dig_site WHERE run_key = $r ORDER BY id", ReadDig, ("$r", runKey));
    public DigSite? DigSite(string id) => EventQuery($"SELECT {DigColumns} FROM dig_site WHERE id = $i", ReadDig, ("$i", id)).FirstOrDefault();
    /// <summary>The player's digs that aren't paid yet.</summary>
    public List<DigSite> OpenDigs(string playerId) => EventQuery($"SELECT {DigColumns} FROM dig_site WHERE digger = $p AND paid = 0", ReadDig, ("$p", playerId));
    public int DigsOn(string playerId, string day) => EventQuery("SELECT COUNT(*) FROM dig_site WHERE digger = $p AND dig_day = $d", r => Convert.ToInt32(r.GetValue(0)), ("$p", playerId), ("$d", day))[0];

    /// <summary>True for whoever starts digging first.</summary>
    public bool StartDig(string id, string playerId, string day, string marchId, DateTime ends) => EventExec(
        "UPDATE dig_site SET digger = $p, dig_day = $d, march_id = $m, dig_ends_utc = $e WHERE id = $i AND digger = ''",
        ("$p", playerId), ("$d", day), ("$m", marchId), ("$e", ends.ToString("O")), ("$i", id)) == 1;

    /// <summary>True once: the treasure may be given.</summary>
    public bool PayDig(string id) => EventExec("UPDATE dig_site SET paid = 1 WHERE id = $i AND paid = 0", ("$i", id)) == 1;

    /// <summary>Takes away the sites of earlier runs; one that is still being dug stays until it is paid.</summary>
    public void DropOldDigs(string runKey)
    {
        EventExec($"DELETE FROM dig_site WHERE run_key <> $r AND {Kingdom.Owns("run_key")} AND (digger = '' OR paid = 1)", ("$r", runKey));
        EventExec("DELETE FROM dig_scout WHERE site_id NOT IN (SELECT id FROM dig_site)");
    }

    /// <summary>What a player knows of a site: the guards' strength was set for them the first time.</summary>
    public void AddDigScout(string siteId, string playerId, DateTime seen, int power, int level) => EventExec(
        InsertOrIgnore("dig_scout", "site_id, player_id, seen_utc, power, level", "$s, $p, $t, $w, $l"),
        ("$s", siteId), ("$p", playerId), ("$t", seen.ToString("O")), ("$w", power), ("$l", level));
    public Dictionary<string, DigScout> DigScouts(string playerId) => EventQuery("SELECT site_id, seen_utc, power, level FROM dig_scout WHERE player_id = $p",
        r => (r.GetString(0), new DigScout(ParseUtc(r.GetString(1)), r.GetInt32(2), r.GetInt32(3))), ("$p", playerId)).ToDictionary(x => x.Item1, x => x.Item2);

    /// <summary>Tiles that events hold now: open dig sites, demon camps and barbarian camps.</summary>
    public List<(int x, int y)> EventSpots() => EventQuery(
        $"SELECT x, y FROM dig_site WHERE paid = 0 AND run_ends_utc > $n AND {Kingdom.Owns("run_key")} UNION ALL SELECT x, y FROM invasion_camp WHERE cleared_utc = '' AND {Kingdom.Owns("run_key")} UNION ALL SELECT x, y FROM siege WHERE x >= 0 AND state < 3 AND {Kingdom.Owns("run_key")}",
        r => (r.GetInt32(0), r.GetInt32(1)), ("$n", EventClock.Now.ToString("O")));

    /// <summary>Development: today's digs don't count any more.</summary>
    public void ForgetDigs(string playerId) => EventExec("UPDATE dig_site SET dig_day = '' WHERE digger = $p", ("$p", playerId));
    public void EndDig(string id, DateTime at) => EventExec("UPDATE dig_site SET dig_ends_utc = $e WHERE id = $i", ("$e", at.ToString("O")), ("$i", id));
}
