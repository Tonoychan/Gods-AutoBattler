using System.Data.Common;
using System.Globalization;

partial class GameDatabase
{
    void InitMarchSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS world_march (
                id TEXT NOT NULL PRIMARY KEY,
                player_id TEXT NOT NULL,
                squad INTEGER NOT NULL,
                target_id TEXT NOT NULL,
                from_x INTEGER NOT NULL,
                from_y INTEGER NOT NULL,
                to_x INTEGER NOT NULL,
                to_y INTEGER NOT NULL,
                start_utc TEXT NOT NULL,
                arrive_utc TEXT NOT NULL,
                back_utc TEXT NOT NULL,
                fought INTEGER NOT NULL DEFAULT 0,
                rally INTEGER NOT NULL DEFAULT 0,
                heroes_json TEXT NOT NULL,
                joined_json TEXT NOT NULL DEFAULT '[]',
                meta_json TEXT NOT NULL DEFAULT '{}',
                rally_of TEXT NOT NULL DEFAULT '',
                result_json TEXT NOT NULL DEFAULT ''
            );
            CREATE INDEX IF NOT EXISTS ix_world_march_player ON world_march(player_id);
            """;
        cmd.ExecuteNonQuery();

        if (provider == GameDbProvider.Sqlite && !ColumnExists(c, "world_march", "meta_json"))
        {
            using var alterM = c.CreateCommand();
            alterM.CommandText = "ALTER TABLE world_march ADD COLUMN meta_json TEXT NOT NULL DEFAULT '{}'";
            alterM.ExecuteNonQuery();
        }

        foreach (string col in new[] { "rally_of", "result_json" })
        {
            if (provider != GameDbProvider.Postgres && ColumnExists(c, "world_march", col)) continue;
            using var alterR = c.CreateCommand();
            alterR.CommandText = $"ALTER TABLE world_march ADD COLUMN {(provider == GameDbProvider.Postgres ? "IF NOT EXISTS " : "")}{col} TEXT NOT NULL DEFAULT ''";
            alterR.ExecuteNonQuery();
        }

        if (provider == GameDbProvider.Sqlite && !ColumnExists(c, "world_player_castle", "last_sim_utc"))
        {
            using var alter = c.CreateCommand();
            alter.CommandText = "ALTER TABLE world_player_castle ADD COLUMN last_sim_utc TEXT";
            alter.ExecuteNonQuery();
        }
        else if (provider == GameDbProvider.Postgres)
        {
            using var alter = c.CreateCommand();
            alter.CommandText = "ALTER TABLE world_player_castle ADD COLUMN IF NOT EXISTS last_sim_utc TEXT";
            try { alter.ExecuteNonQuery(); } catch { /* already exists */ }
        }
    }

    public List<WorldMarchRow> ListMarches(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT id, player_id, squad, target_id, from_x, from_y, to_x, to_y,
                   start_utc, arrive_utc, back_utc, fought, rally, heroes_json, joined_json, meta_json, rally_of, result_json
            FROM world_march WHERE player_id = $id ORDER BY arrive_utc
            """;
        SetParam(cmd, "$id", playerId);
        using var r = cmd.ExecuteReader();
        var list = new List<WorldMarchRow>();
        while (r.Read()) list.Add(ReadMarch(r));
        return list;
    }

    /// <summary>Every march going to one target, whoever sent it (a caravan's guard can be an ally's).</summary>
    public List<WorldMarchRow> MarchesTo(string targetId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT id, player_id, squad, target_id, from_x, from_y, to_x, to_y,
                   start_utc, arrive_utc, back_utc, fought, rally, heroes_json, joined_json, meta_json, rally_of, result_json
            FROM world_march WHERE target_id = $t ORDER BY arrive_utc
            """;
        SetParam(cmd, "$t", targetId);
        using var r = cmd.ExecuteReader();
        var list = new List<WorldMarchRow>();
        while (r.Read()) list.Add(ReadMarch(r));
        return list;
    }

    /// <summary>A rally's squads: its leader's march and the marches of the players who joined it.</summary>
    public List<WorldMarchRow> ListRally(string leaderMarchId) => EventQuery("""
        SELECT id, player_id, squad, target_id, from_x, from_y, to_x, to_y,
               start_utc, arrive_utc, back_utc, fought, rally, heroes_json, joined_json, meta_json, rally_of, result_json
        FROM world_march WHERE id = $id OR rally_of = $id
        """, ReadMarch, ("$id", leaderMarchId));

    /// <summary>Keeps a rally's outcome for one of its squads until its player asks, and sends the squad home to its own castle.</summary>
    public void SetRallyResult(string marchId, string resultJson, int homeX, int homeY, DateTime startUtc) => EventExec(
        "UPDATE world_march SET result_json = $r, from_x = $x, from_y = $y, start_utc = $s WHERE id = $id",
        ("$r", resultJson), ("$x", homeX), ("$y", homeY), ("$s", startUtc.ToString("O")), ("$id", marchId));

    /// <summary>Every other player of the kingdom's march still on the map (not yet home), for drawing.</summary>
    public List<WorldMarchRow> ListOtherActiveMarches(string playerId, DateTime now)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT id, player_id, squad, target_id, from_x, from_y, to_x, to_y,
                   start_utc, arrive_utc, back_utc, fought, rally, heroes_json, joined_json, meta_json, rally_of, result_json
            FROM world_march WHERE player_id <> $id AND player_id IN (SELECT player_id FROM world_player_castle WHERE shard_id = $sh)
            """;
        SetParam(cmd, "$id", playerId);
        SetParam(cmd, "$sh", Kingdom.Id);
        using var r = cmd.ExecuteReader();
        var list = new List<WorldMarchRow>();
        while (r.Read()) { var m = ReadMarch(r); if (m.BackUtc > now) list.Add(m); }
        return list;
    }

    static WorldMarchRow ReadMarch(System.Data.Common.DbDataReader r) => new()
    {
        Id = r.GetString(0),
        PlayerId = r.GetString(1),
        Squad = r.GetInt32(2),
        TargetId = r.GetString(3),
        FromX = r.GetInt32(4),
        FromY = r.GetInt32(5),
        ToX = r.GetInt32(6),
        ToY = r.GetInt32(7),
        StartUtc = ParseUtc(r.GetString(8)),
        ArriveUtc = ParseUtc(r.GetString(9)),
        BackUtc = ParseUtc(r.GetString(10)),
        Fought = SeedFlag(r.GetValue(11)),
        Rally = SeedFlag(r.GetValue(12)),
        HeroesJson = r.GetString(13),
        JoinedJson = r.GetString(14),
        MetaJson = r.FieldCount > 15 && !r.IsDBNull(15) ? r.GetString(15) : "{}",
        RallyOf = r.GetString(16),
        ResultJson = r.GetString(17),
    };

    static DateTime ParseUtc(string s) =>
        DateTime.Parse(s, null, DateTimeStyles.RoundtripKind).ToUniversalTime();

    public void InsertMarch(WorldMarchRow row)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            INSERT INTO world_march (
                id, player_id, squad, target_id, from_x, from_y, to_x, to_y,
                start_utc, arrive_utc, back_utc, fought, rally, heroes_json, joined_json, meta_json, rally_of)
            VALUES ($id, $pid, $sq, $tid, $fx, $fy, $tx, $ty, $st, $ar, $bk, $fo, $ra, $hj, $jj, $meta, $ro)
            """;
        SetParam(cmd, "$id", row.Id);
        SetParam(cmd, "$pid", row.PlayerId);
        SetParam(cmd, "$sq", row.Squad);
        SetParam(cmd, "$tid", row.TargetId);
        SetParam(cmd, "$fx", row.FromX);
        SetParam(cmd, "$fy", row.FromY);
        SetParam(cmd, "$tx", row.ToX);
        SetParam(cmd, "$ty", row.ToY);
        SetParam(cmd, "$st", row.StartUtc.ToString("O"));
        SetParam(cmd, "$ar", row.ArriveUtc.ToString("O"));
        SetParam(cmd, "$bk", row.BackUtc.ToString("O"));
        SetParam(cmd, "$fo", row.Fought ? 1 : 0);
        SetParam(cmd, "$ra", row.Rally ? 1 : 0);
        SetParam(cmd, "$hj", row.HeroesJson);
        SetParam(cmd, "$jj", row.JoinedJson);
        SetParam(cmd, "$meta", row.MetaJson);
        SetParam(cmd, "$ro", row.RallyOf);
        cmd.ExecuteNonQuery();
    }

    public void SetMarchFought(string marchId, bool fought)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE world_march SET fought = $f WHERE id = $id";
        SetParam(cmd, "$f", fought ? 1 : 0);
        SetParam(cmd, "$id", marchId);
        cmd.ExecuteNonQuery();
    }

    /// <summary>When the squad is home again (a squad holding a building slot leaves at the window end, or when beaten).</summary>
    public void SetMarchBack(string marchId, DateTime backUtc)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE world_march SET back_utc = $bk WHERE id = $id";
        SetParam(cmd, "$bk", backUtc.ToString("O"));
        SetParam(cmd, "$id", marchId);
        cmd.ExecuteNonQuery();
    }

    public void DeleteMarch(string marchId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM world_march WHERE id = $id";
        SetParam(cmd, "$id", marchId);
        cmd.ExecuteNonQuery();
    }

    public void UpdateCastlePosition(string playerId, int x, int y)
    {
        EnsureWorldCastleRow(playerId);
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            UPDATE world_player_castle SET x = $x, y = $y, updated_utc = $utc
            WHERE player_id = $id
            """;
        SetParam(cmd, "$x", x);
        SetParam(cmd, "$y", y);
        SetParam(cmd, "$utc", DateTime.UtcNow.ToString("O"));
        SetParam(cmd, "$id", playerId);
        cmd.ExecuteNonQuery();
    }

    public void SetLastWorldSimUtc(string playerId, DateTime utc)
    {
        EnsureWorldCastleRow(playerId);
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE world_player_castle SET last_sim_utc = $sim, updated_utc = $utc WHERE player_id = $id";
        SetParam(cmd, "$sim", utc.ToString("O"));
        SetParam(cmd, "$utc", utc.ToString("O"));
        SetParam(cmd, "$id", playerId);
        cmd.ExecuteNonQuery();
    }
}