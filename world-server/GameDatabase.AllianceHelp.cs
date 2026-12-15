using System.Data.Common;

/// <summary>Step 6.2: alliance help requests (builds and research) and shard requests / donations, plus each player's
/// daily help count and request / donation clocks.</summary>
partial class GameDatabase
{
    void InitAllianceHelpSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS alliance_help (
                id TEXT NOT NULL PRIMARY KEY,
                alliance_id TEXT NOT NULL,
                player_id TEXT NOT NULL,
                kind TEXT NOT NULL,
                target TEXT NOT NULL,
                label TEXT NOT NULL,
                helps INTEGER NOT NULL DEFAULT 0,
                max_helps INTEGER NOT NULL,
                created_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_alliance_help_alliance ON alliance_help(alliance_id);
            CREATE TABLE IF NOT EXISTS alliance_help_by (
                help_id TEXT NOT NULL,
                helper_id TEXT NOT NULL,
                PRIMARY KEY (help_id, helper_id)
            );
            CREATE TABLE IF NOT EXISTS alliance_shard_request (
                id TEXT NOT NULL PRIMARY KEY,
                alliance_id TEXT NOT NULL,
                player_id TEXT NOT NULL,
                item TEXT NOT NULL,
                skill INTEGER NOT NULL,
                got INTEGER NOT NULL DEFAULT 0,
                max_got INTEGER NOT NULL,
                created_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_alliance_shard_request_alliance ON alliance_shard_request(alliance_id);
            CREATE TABLE IF NOT EXISTS alliance_shard_donor (
                request_id TEXT NOT NULL,
                donor_id TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS alliance_clock (
                player_id TEXT NOT NULL PRIMARY KEY,
                help_day TEXT NOT NULL DEFAULT '',
                helps_today INTEGER NOT NULL DEFAULT 0,
                last_request_utc TEXT NOT NULL DEFAULT '',
                last_donation_utc TEXT NOT NULL DEFAULT ''
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public sealed record HelpRow(string Id, string AllianceId, string PlayerId, string Kind, string Target, string Label, int Helps, int MaxHelps, string CreatedUtc);
    public sealed record ShardRequestRow(string Id, string AllianceId, string PlayerId, string Item, bool Skill, int Got, int Max, string CreatedUtc);
    public sealed record AllianceClockRow(string HelpDay, int HelpsToday, string LastRequestUtc, string LastDonationUtc);

    List<T> Query<T>(string sql, Func<DbDataReader, T> read, params (string name, object value)[] ps)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in ps) SetParam(cmd, n, v);
        using var r = cmd.ExecuteReader();
        var list = new List<T>();
        while (r.Read()) list.Add(read(r));
        return list;
    }

    // ---------------------------------------------------------------- help

    const string HelpCols = "id, alliance_id, player_id, kind, target, label, helps, max_helps, created_utc";
    static HelpRow ReadHelp(DbDataReader r) => new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetInt32(6), r.GetInt32(7), r.GetString(8));

    public List<HelpRow> ListHelps(string allianceId) =>
        Query($"SELECT {HelpCols} FROM alliance_help WHERE alliance_id = $a ORDER BY created_utc", ReadHelp, ("$a", allianceId));
    public HelpRow? GetHelp(string id) => Query($"SELECT {HelpCols} FROM alliance_help WHERE id = $id", ReadHelp, ("$id", id)).FirstOrDefault();
    public List<string> ListHelpers(string helpId) => Query("SELECT helper_id FROM alliance_help_by WHERE help_id = $h", r => r.GetString(0), ("$h", helpId));

    public void InsertHelp(HelpRow h) =>
        Exec($"INSERT INTO alliance_help ({HelpCols}) VALUES ($id, $a, $p, $k, $t, $l, 0, $m, $u)",
            ("$id", h.Id), ("$a", h.AllianceId), ("$p", h.PlayerId), ("$k", h.Kind), ("$t", h.Target), ("$l", h.Label), ("$m", h.MaxHelps), ("$u", DateTime.UtcNow.ToString("O")));

    public void AddHelper(string helpId, string helperId)
    {
        Exec("INSERT INTO alliance_help_by (help_id, helper_id) VALUES ($h, $p)", ("$h", helpId), ("$p", helperId));
        Exec("UPDATE alliance_help SET helps = helps + 1 WHERE id = $h", ("$h", helpId));
    }

    public void DeleteHelp(string id)
    {
        Exec("DELETE FROM alliance_help WHERE id = $id", ("$id", id));
        Exec("DELETE FROM alliance_help_by WHERE help_id = $id", ("$id", id));
    }

    // ---------------------------------------------------------------- shard requests

    const string ShardReqCols = "id, alliance_id, player_id, item, skill, got, max_got, created_utc";
    static ShardRequestRow ReadShardReq(DbDataReader r) => new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(4) != 0, r.GetInt32(5), r.GetInt32(6), r.GetString(7));

    public List<ShardRequestRow> ListShardRequests(string allianceId) =>
        Query($"SELECT {ShardReqCols} FROM alliance_shard_request WHERE alliance_id = $a ORDER BY created_utc", ReadShardReq, ("$a", allianceId));
    public ShardRequestRow? GetShardRequest(string id) => Query($"SELECT {ShardReqCols} FROM alliance_shard_request WHERE id = $id", ReadShardReq, ("$id", id)).FirstOrDefault();
    public List<string> ListShardDonors(string requestId) => Query("SELECT donor_id FROM alliance_shard_donor WHERE request_id = $r", r => r.GetString(0), ("$r", requestId));

    public void InsertShardRequest(ShardRequestRow s) =>
        Exec($"INSERT INTO alliance_shard_request ({ShardReqCols}) VALUES ($id, $a, $p, $i, $s, 0, $m, $u)",
            ("$id", s.Id), ("$a", s.AllianceId), ("$p", s.PlayerId), ("$i", s.Item), ("$s", s.Skill ? 1 : 0), ("$m", s.Max), ("$u", DateTime.UtcNow.ToString("O")));

    public void AddShardDonor(string requestId, string donorId)
    {
        Exec("INSERT INTO alliance_shard_donor (request_id, donor_id) VALUES ($r, $p)", ("$r", requestId), ("$p", donorId));
        Exec("UPDATE alliance_shard_request SET got = got + 1 WHERE id = $r", ("$r", requestId));
    }

    public void DeleteShardRequest(string id)
    {
        Exec("DELETE FROM alliance_shard_request WHERE id = $id", ("$id", id));
        Exec("DELETE FROM alliance_shard_donor WHERE request_id = $id", ("$id", id));
    }

    /// <summary>A player leaving or kicked takes their help and shard requests along.</summary>
    public void DeletePlayerRequests(string playerId)
    {
        foreach (var h in Query("SELECT id FROM alliance_help WHERE player_id = $p", r => r.GetString(0), ("$p", playerId))) DeleteHelp(h);
        foreach (var s in Query("SELECT id FROM alliance_shard_request WHERE player_id = $p", r => r.GetString(0), ("$p", playerId))) DeleteShardRequest(s);
    }

    public bool ShardsReady(string playerId, bool skill) => skill ? PlayerSkillsSeeded(playerId) : PlayerHeroesSeeded(playerId);

    // ---------------------------------------------------------------- clocks

    public AllianceClockRow GetAllianceClock(string playerId) =>
        Query("SELECT help_day, helps_today, last_request_utc, last_donation_utc FROM alliance_clock WHERE player_id = $p",
            r => new AllianceClockRow(r.GetString(0), r.GetInt32(1), r.GetString(2), r.GetString(3)), ("$p", playerId)).FirstOrDefault()
        ?? new AllianceClockRow("", 0, "", "");

    public void SetAllianceClock(string playerId, AllianceClockRow k)
    {
        Exec("DELETE FROM alliance_clock WHERE player_id = $p", ("$p", playerId));
        Exec("INSERT INTO alliance_clock (player_id, help_day, helps_today, last_request_utc, last_donation_utc) VALUES ($p, $d, $n, $r, $o)",
            ("$p", playerId), ("$d", k.HelpDay), ("$n", k.HelpsToday), ("$r", k.LastRequestUtc), ("$o", k.LastDonationUtc));
    }
}
