using System.Data.Common;
using System.Globalization;

partial class GameDatabase
{
    void InitMapSiteSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS world_map_site (
                shard_id TEXT NOT NULL,
                site_id TEXT NOT NULL,
                kind INTEGER NOT NULL,
                name TEXT NOT NULL DEFAULT '',
                level INTEGER NOT NULL DEFAULT 1,
                x INTEGER NOT NULL,
                y INTEGER NOT NULL,
                look TEXT NOT NULL DEFAULT '',
                spawn INTEGER NOT NULL DEFAULT 0,
                respawn_until_utc TEXT,
                PRIMARY KEY (shard_id, site_id)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public void UpsertMapSites(string shardId, IEnumerable<MapSiteSnap> sites)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        foreach (var s in sites)
        {
            if (string.IsNullOrWhiteSpace(s.Id)) continue;
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO world_map_site (shard_id, site_id, kind, name, level, x, y, look, spawn, respawn_until_utc)
                VALUES ($sh, $id, $k, $nm, $lv, $x, $y, $lk, $sp, $rs)
                ON CONFLICT(shard_id, site_id) DO UPDATE SET
                    kind = excluded.kind,
                    name = excluded.name,
                    level = excluded.level,
                    x = excluded.x,
                    y = excluded.y,
                    look = excluded.look,
                    spawn = excluded.spawn,
                    respawn_until_utc = excluded.respawn_until_utc;
                """;
            SetParam(cmd, "$sh", shardId);
            SetParam(cmd, "$id", s.Id.Trim());
            SetParam(cmd, "$k", (int)s.Kind);
            SetParam(cmd, "$nm", s.Name ?? "");
            SetParam(cmd, "$lv", Math.Max(1, s.Level));
            SetParam(cmd, "$x", s.X);
            SetParam(cmd, "$y", s.Y);
            SetParam(cmd, "$lk", s.Look ?? "");
            SetParam(cmd, "$sp", Math.Max(0, s.Spawn));
            SetParam(cmd, "$rs", string.IsNullOrEmpty(s.RespawnUntilUtc) ? null : s.RespawnUntilUtc);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public MapSiteRow? GetMapSite(string shardId, string siteId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT kind, name, level, x, y, look, spawn, respawn_until_utc
            FROM world_map_site WHERE shard_id = $sh AND site_id = $id
            """;
        SetParam(cmd, "$sh", shardId);
        SetParam(cmd, "$id", siteId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new MapSiteRow(
            siteId,
            (MapSiteKind)r.GetInt32(0),
            r.GetString(1),
            r.GetInt32(2),
            r.GetInt32(3),
            r.GetInt32(4),
            r.GetString(5),
            r.GetInt32(6),
            r.IsDBNull(7) ? null : r.GetString(7));
    }

    public void SaveMapSite(MapSiteRow row, string shardId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            UPDATE world_map_site SET kind = $k, name = $nm, level = $lv, x = $x, y = $y, look = $lk,
                spawn = $sp, respawn_until_utc = $rs
            WHERE shard_id = $sh AND site_id = $id
            """;
        SetParam(cmd, "$sh", shardId);
        SetParam(cmd, "$id", row.Id);
        SetParam(cmd, "$k", (int)row.Kind);
        SetParam(cmd, "$nm", row.Name);
        SetParam(cmd, "$lv", row.Level);
        SetParam(cmd, "$x", row.X);
        SetParam(cmd, "$y", row.Y);
        SetParam(cmd, "$lk", row.Look);
        SetParam(cmd, "$sp", row.Spawn);
        SetParam(cmd, "$rs", row.RespawnUntilUtc);
        cmd.ExecuteNonQuery();
    }
}

public enum MapSiteKind { Beast = 0, CoinPoint = 1 }

public sealed class MapSiteSnap
{
    public string Id { get; set; } = "";
    public MapSiteKind Kind { get; set; }
    public string Name { get; set; } = "";
    public int Level { get; set; } = 1;
    public int X { get; set; }
    public int Y { get; set; }
    public string Look { get; set; } = "";
    public int Spawn { get; set; }
    public string RespawnUntilUtc { get; set; } = "";
}

public sealed class MapSiteRow
{
    public string Id { get; }
    public MapSiteKind Kind { get; set; }
    public string Name { get; set; }
    public int Level { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public string Look { get; set; }
    public int Spawn { get; set; }
    public string? RespawnUntilUtc { get; set; }

    public MapSiteRow(string id, MapSiteKind kind, string name, int level, int x, int y, string look, int spawn, string? respawnUntilUtc)
    {
        Id = id;
        Kind = kind;
        Name = name;
        Level = level;
        X = x;
        Y = y;
        Look = look;
        Spawn = spawn;
        RespawnUntilUtc = respawnUntilUtc;
    }

    public bool Gone(DateTime atUtc)
    {
        if (string.IsNullOrEmpty(RespawnUntilUtc)) return false;
        var until = DateTime.Parse(RespawnUntilUtc, null, DateTimeStyles.RoundtripKind).ToUniversalTime();
        return until > atUtc;
    }
}