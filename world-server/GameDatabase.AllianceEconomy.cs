using System.Data.Common;
using System.Text.Json;

/// <summary>Step 6.3+: each player's alliance economy (alliance coins, check-in, shop, quest claims, clocks, gifts,
/// lending) and each alliance's shared state (quests, boss, expedition, research, war, ranking totals), one JSON row each.</summary>
partial class GameDatabase
{
    void InitAllianceEconomySchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS alliance_player (
                player_id TEXT NOT NULL PRIMARY KEY,
                json TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS alliance_shared (
                alliance_id TEXT NOT NULL PRIMARY KEY,
                json TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS alliance_tie (
                player_id TEXT NOT NULL,
                activity TEXT NOT NULL,
                alliance_id TEXT NOT NULL,
                alliance_name TEXT NOT NULL,
                until_utc TEXT NOT NULL,
                PRIMARY KEY (player_id, activity)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public AllianceRow? AllianceOf(string playerId) => GetAllianceMember(playerId) is { } m ? GetAlliance(m.AllianceId) : null;

    /// <summary>Everybody whose part in an activity belongs to an alliance, also when they left it since.</summary>
    public List<string> TiedPlayers(string activity, string allianceId) =>
        EventQuery("SELECT player_id FROM alliance_tie WHERE activity = $a AND alliance_id = $i", r => r.GetString(0), ("$a", activity), ("$i", allianceId));

    /// <summary>The one alliance a player's part in an activity belongs to until it ends, or null when they took no part yet.
    /// activity: "quests", "boss", "expedition", "war", or an event run's key.</summary>
    public (string id, string name)? AllianceTie(string playerId, string activity, DateTime now)
    {
        var r = EventQuery("SELECT alliance_id, alliance_name FROM alliance_tie WHERE player_id = $p AND activity = $a AND until_utc > $n",
            r => (r.GetString(0), r.GetString(1)), ("$p", playerId), ("$a", activity), ("$n", now.ToString("O")));
        return r.Count > 0 ? r[0] : null;
    }

    /// <summary>Ties the player's part to this alliance; false when another alliance has it already. The first one counts.</summary>
    public bool TieAlliance(string playerId, string activity, AllianceRow a, DateTime until, DateTime now)
    {
        EventExec("DELETE FROM alliance_tie WHERE player_id = $p AND activity = $a AND until_utc <= $n", ("$p", playerId), ("$a", activity), ("$n", now.ToString("O")));
        EventExec(InsertOrIgnore("alliance_tie", "player_id, activity, alliance_id, alliance_name, until_utc", "$p, $a, $i, $m, $u"),
            ("$p", playerId), ("$a", activity), ("$i", a.Id), ("$m", $"[{a.Tag}] {a.Name}"), ("$u", until.ToString("O")));
        return AllianceTie(playerId, activity, now)?.id == a.Id;
    }

    public AlliancePlayerState GetAlliancePlayer(string playerId) =>
        Query("SELECT json FROM alliance_player WHERE player_id = $p", r => r.GetString(0), ("$p", playerId))
            .Select(j => JsonSerializer.Deserialize<AlliancePlayerState>(j)).FirstOrDefault() ?? new AlliancePlayerState();

    public void SetAlliancePlayer(string playerId, AlliancePlayerState s)
    {
        Exec("DELETE FROM alliance_player WHERE player_id = $p", ("$p", playerId));
        Exec("INSERT INTO alliance_player (player_id, json) VALUES ($p, $j)", ("$p", playerId), ("$j", JsonSerializer.Serialize(s)));
    }

    public AllianceSharedState GetAllianceShared(string allianceId) =>
        Query("SELECT json FROM alliance_shared WHERE alliance_id = $a", r => r.GetString(0), ("$a", allianceId))
            .Select(j => JsonSerializer.Deserialize<AllianceSharedState>(j)).FirstOrDefault() ?? new AllianceSharedState();

    public void SetAllianceShared(string allianceId, AllianceSharedState s)
    {
        Exec("DELETE FROM alliance_shared WHERE alliance_id = $a", ("$a", allianceId));
        Exec("INSERT INTO alliance_shared (alliance_id, json) VALUES ($a, $j)", ("$a", allianceId), ("$j", JsonSerializer.Serialize(s)));
    }
}
