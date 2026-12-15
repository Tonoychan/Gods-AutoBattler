using System.Data.Common;

/// <summary>Step 6.1: alliances, members (rank), applications and the leave cooldown. The member's tag is copied
/// onto world_player_castle.tag, which every map rule reads.</summary>
partial class GameDatabase
{
    void InitAllianceSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS alliance (
                id TEXT NOT NULL PRIMARY KEY,
                shard_id TEXT NOT NULL,
                name TEXT NOT NULL,
                name_key TEXT NOT NULL,
                tag TEXT NOT NULL,
                motto TEXT NOT NULL DEFAULT '',
                notice TEXT NOT NULL DEFAULT '',
                emblem INTEGER NOT NULL DEFAULT 0,
                color INTEGER NOT NULL DEFAULT 0,
                approval INTEGER NOT NULL DEFAULT 0,
                min_power INTEGER NOT NULL DEFAULT 0,
                level INTEGER NOT NULL DEFAULT 1,
                xp INTEGER NOT NULL DEFAULT 0,
                created_utc TEXT NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS ux_alliance_tag ON alliance(shard_id, tag);
            CREATE UNIQUE INDEX IF NOT EXISTS ux_alliance_name ON alliance(shard_id, name_key);
            CREATE TABLE IF NOT EXISTS alliance_member (
                player_id TEXT NOT NULL PRIMARY KEY,
                alliance_id TEXT NOT NULL,
                rank INTEGER NOT NULL DEFAULT 0,
                joined_utc TEXT NOT NULL,
                last_seen_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_alliance_member_alliance ON alliance_member(alliance_id);
            CREATE TABLE IF NOT EXISTS alliance_application (
                player_id TEXT NOT NULL PRIMARY KEY,
                alliance_id TEXT NOT NULL,
                created_utc TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS alliance_left (
                player_id TEXT NOT NULL PRIMARY KEY,
                left_utc TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public sealed class AllianceRow
    {
        public string Id = "", ShardId = "", Name = "", Tag = "", Motto = "", Notice = "";
        public int Emblem, Color, MinPower, Level = 1, Xp;
        public bool Approval;
    }

    public sealed record AllianceMemberRow(string PlayerId, string AllianceId, int Rank, string JoinedUtc, string LastSeenUtc);

    const string AllianceCols = "id, shard_id, name, tag, motto, notice, emblem, color, approval, min_power, level, xp";

    static AllianceRow ReadAlliance(DbDataReader r) => new()
    {
        Id = r.GetString(0), ShardId = r.GetString(1), Name = r.GetString(2), Tag = r.GetString(3), Motto = r.GetString(4),
        Notice = r.GetString(5), Emblem = r.GetInt32(6), Color = r.GetInt32(7), Approval = r.GetInt32(8) != 0,
        MinPower = r.GetInt32(9), Level = r.GetInt32(10), Xp = r.GetInt32(11),
    };

    public AllianceRow? GetAlliance(string id) => QueryAlliances("WHERE id = $a", ("$a", id)).FirstOrDefault();
    public List<AllianceRow> ListAlliances(string shard) => QueryAlliances("WHERE shard_id = $s ORDER BY name", ("$s", shard));
    public bool AllianceTagTaken(string shard, string tag) => QueryAlliances("WHERE shard_id = $s AND tag = $t", ("$s", shard), ("$t", tag)).Count > 0;
    public bool AllianceNameTaken(string shard, string name) =>
        QueryAlliances("WHERE shard_id = $s AND name_key = $n", ("$s", shard), ("$n", name.Trim().ToLowerInvariant())).Count > 0;

    List<AllianceRow> QueryAlliances(string where, params (string name, object value)[] ps)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"SELECT {AllianceCols} FROM alliance {where}";
        foreach (var (n, v) in ps) SetParam(cmd, n, v);
        using var r = cmd.ExecuteReader();
        var list = new List<AllianceRow>();
        while (r.Read()) list.Add(ReadAlliance(r));
        return list;
    }

    public void InsertAlliance(AllianceRow a)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            INSERT INTO alliance (id, shard_id, name, name_key, tag, motto, notice, emblem, color, approval, min_power, level, xp, created_utc)
            VALUES ($id, $s, $n, $k, $t, $m, $no, $e, $c, $ap, $mp, $l, $x, $u)
            """;
        SetAllianceParams(cmd, a);
        SetParam(cmd, "$u", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public void UpdateAlliance(AllianceRow a)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            UPDATE alliance SET name = $n, name_key = $k, tag = $t, motto = $m, notice = $no, emblem = $e, color = $c,
                approval = $ap, min_power = $mp, level = $l, xp = $x WHERE id = $id
            """;
        SetAllianceParams(cmd, a);
        cmd.ExecuteNonQuery();
    }

    void SetAllianceParams(DbCommand cmd, AllianceRow a)
    {
        SetParam(cmd, "$id", a.Id);
        SetParam(cmd, "$s", a.ShardId);
        SetParam(cmd, "$n", a.Name);
        SetParam(cmd, "$k", a.Name.Trim().ToLowerInvariant());
        SetParam(cmd, "$t", a.Tag);
        SetParam(cmd, "$m", a.Motto);
        SetParam(cmd, "$no", a.Notice);
        SetParam(cmd, "$e", a.Emblem);
        SetParam(cmd, "$c", a.Color);
        SetParam(cmd, "$ap", a.Approval ? 1 : 0);
        SetParam(cmd, "$mp", a.MinPower);
        SetParam(cmd, "$l", a.Level);
        SetParam(cmd, "$x", a.Xp);
    }

    public void DeleteAlliance(string id)
    {
        Exec("DELETE FROM alliance WHERE id = $a", ("$a", id));
        Exec("DELETE FROM alliance_application WHERE alliance_id = $a", ("$a", id));
        Exec("DELETE FROM alliance_shared WHERE alliance_id = $a", ("$a", id));
    }

    public AllianceMemberRow? GetAllianceMember(string playerId) => QueryMembers("WHERE player_id = $p", ("$p", playerId)).FirstOrDefault();
    public List<AllianceMemberRow> ListAllianceMembers(string allianceId) => QueryMembers("WHERE alliance_id = $a", ("$a", allianceId));

    List<AllianceMemberRow> QueryMembers(string where, params (string name, object value)[] ps)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"SELECT player_id, alliance_id, rank, joined_utc, last_seen_utc FROM alliance_member {where}";
        foreach (var (n, v) in ps) SetParam(cmd, n, v);
        using var r = cmd.ExecuteReader();
        var list = new List<AllianceMemberRow>();
        while (r.Read()) list.Add(new AllianceMemberRow(r.GetString(0), r.GetString(1), r.GetInt32(2), r.GetString(3), r.GetString(4)));
        return list;
    }

    /// <summary>Puts the player in the alliance (or changes nothing but the rank if already in it) and sets their map tag.</summary>
    /// <summary>A bot castle in a bot alliance: a member row only (no player castle, no map tag change).</summary>
    public void AddBotAllianceMember(string castleId, string allianceId, int rank)
    {
        string now = DateTime.UtcNow.ToString("O");
        Exec("DELETE FROM alliance_member WHERE player_id = $p", ("$p", castleId));
        Exec("INSERT INTO alliance_member (player_id, alliance_id, rank, joined_utc, last_seen_utc) VALUES ($p, $a, $r, $u, $u)",
            ("$p", castleId), ("$a", allianceId), ("$r", rank), ("$u", now));
    }

    public void SetAllianceMember(string playerId, string allianceId, int rank, string tag)
    {
        string now = DateTime.UtcNow.ToString("O");
        Exec("DELETE FROM alliance_member WHERE player_id = $p", ("$p", playerId));
        Exec("INSERT INTO alliance_member (player_id, alliance_id, rank, joined_utc, last_seen_utc) VALUES ($p, $a, $r, $u, $u)",
            ("$p", playerId), ("$a", allianceId), ("$r", rank), ("$u", now));
        Exec("DELETE FROM alliance_application WHERE player_id = $p", ("$p", playerId));
        SetPlayerTag(playerId, tag);
    }

    public void SetAllianceRank(string playerId, int rank) =>
        Exec("UPDATE alliance_member SET rank = $r WHERE player_id = $p", ("$r", rank), ("$p", playerId));

    public void TouchAllianceMember(string playerId) =>
        Exec("UPDATE alliance_member SET last_seen_utc = $u WHERE player_id = $p", ("$u", DateTime.UtcNow.ToString("O")), ("$p", playerId));

    /// <summary>Takes the player out of their alliance: no tag on the map; `cooldown` starts the wait before joining again.</summary>
    public void RemoveAllianceMember(string playerId, bool cooldown)
    {
        Exec("DELETE FROM alliance_member WHERE player_id = $p", ("$p", playerId));
        SetPlayerTag(playerId, "");
        if (!cooldown) return;
        Exec("DELETE FROM alliance_left WHERE player_id = $p", ("$p", playerId));
        Exec("INSERT INTO alliance_left (player_id, left_utc) VALUES ($p, $u)", ("$p", playerId), ("$u", DateTime.UtcNow.ToString("O")));
    }

    public DateTime? AllianceLeftAt(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT left_utc FROM alliance_left WHERE player_id = $p";
        SetParam(cmd, "$p", playerId);
        var v = cmd.ExecuteScalar() as string;
        return v == null ? null : DateTime.Parse(v, null, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime();
    }

    public (string allianceId, string createdUtc)? GetAllianceApplication(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT alliance_id, created_utc FROM alliance_application WHERE player_id = $p";
        SetParam(cmd, "$p", playerId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? (r.GetString(0), r.GetString(1)) : null;
    }

    public List<string> ListAllianceApplicants(string allianceId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT player_id FROM alliance_application WHERE alliance_id = $a ORDER BY created_utc";
        SetParam(cmd, "$a", allianceId);
        using var r = cmd.ExecuteReader();
        var list = new List<string>();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    public void SetAllianceApplication(string playerId, string allianceId)
    {
        Exec("DELETE FROM alliance_application WHERE player_id = $p", ("$p", playerId));
        Exec("INSERT INTO alliance_application (player_id, alliance_id, created_utc) VALUES ($p, $a, $u)",
            ("$p", playerId), ("$a", allianceId), ("$u", DateTime.UtcNow.ToString("O")));
    }

    public bool DeleteAllianceApplication(string playerId, string allianceId) =>
        Exec("DELETE FROM alliance_application WHERE player_id = $p AND alliance_id = $a", ("$p", playerId), ("$a", allianceId)) > 0;

    /// <summary>The tag of the player's alliance on the server ("" = none): the only tag map rules and chat trust.</summary>
    public string AllianceTagOf(string playerId)
    {
        var m = GetAllianceMember(playerId);
        return m == null ? "" : GetAlliance(m.AllianceId)?.Tag ?? "";
    }

    void SetPlayerTag(string playerId, string tag) =>
        Exec("UPDATE world_player_castle SET tag = $t WHERE player_id = $p", ("$t", tag), ("$p", playerId));

    int Exec(string sql, params (string name, object value)[] ps)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in ps) SetParam(cmd, n, v);
        return cmd.ExecuteNonQuery();
    }
}
