using System.Data.Common;
using System.Globalization;

partial class GameDatabase
{
    void InitMapBossSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS world_map_boss (
                shard_id TEXT NOT NULL,
                boss_id TEXT NOT NULL,
                name TEXT NOT NULL DEFAULT '',
                level INTEGER NOT NULL DEFAULT 1,
                x INTEGER NOT NULL,
                y INTEGER NOT NULL,
                look TEXT NOT NULL DEFAULT '',
                spawn INTEGER NOT NULL DEFAULT 0,
                hp INTEGER NOT NULL DEFAULT 0,
                max_hp INTEGER NOT NULL DEFAULT 0,
                leave_until_utc TEXT,
                respawn_until_utc TEXT,
                PRIMARY KEY (shard_id, boss_id)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public void UpsertMapBosses(string shardId, IEnumerable<MapBossSnap> bosses)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        foreach (var b in bosses)
        {
            if (string.IsNullOrWhiteSpace(b.Id)) continue;
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO world_map_boss (shard_id, boss_id, name, level, x, y, look, spawn, hp, max_hp,
                    leave_until_utc, respawn_until_utc)
                VALUES ($sh, $id, $nm, $lv, $x, $y, $lk, $sp, $hp, $mx, $lvu, $rs)
                ON CONFLICT(shard_id, boss_id) DO UPDATE SET
                    name = excluded.name,
                    level = excluded.level,
                    x = excluded.x,
                    y = excluded.y,
                    look = excluded.look,
                    spawn = excluded.spawn,
                    hp = excluded.hp,
                    max_hp = excluded.max_hp,
                    leave_until_utc = excluded.leave_until_utc,
                    respawn_until_utc = excluded.respawn_until_utc;
                """;
            SetParam(cmd, "$sh", shardId);
            SetParam(cmd, "$id", b.Id.Trim());
            SetParam(cmd, "$nm", b.Name ?? "");
            SetParam(cmd, "$lv", Math.Max(1, b.Level));
            SetParam(cmd, "$x", b.X);
            SetParam(cmd, "$y", b.Y);
            SetParam(cmd, "$lk", b.Look ?? "");
            SetParam(cmd, "$sp", Math.Max(0, b.Spawn));
            SetParam(cmd, "$hp", Math.Max(0, b.Hp));
            SetParam(cmd, "$mx", Math.Max(0, b.MaxHp));
            SetParam(cmd, "$lvu", string.IsNullOrEmpty(b.LeaveUntilUtc) ? null : b.LeaveUntilUtc);
            SetParam(cmd, "$rs", string.IsNullOrEmpty(b.RespawnUntilUtc) ? null : b.RespawnUntilUtc);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public MapBossRow? GetMapBoss(string shardId, string bossId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT name, level, x, y, look, spawn, hp, max_hp, leave_until_utc, respawn_until_utc
            FROM world_map_boss WHERE shard_id = $sh AND boss_id = $id
            """;
        SetParam(cmd, "$sh", shardId);
        SetParam(cmd, "$id", bossId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new MapBossRow(
            bossId,
            r.GetString(0),
            r.GetInt32(1),
            r.GetInt32(2),
            r.GetInt32(3),
            r.GetString(4),
            r.GetInt32(5),
            r.GetInt64(6),
            r.GetInt64(7),
            r.IsDBNull(8) ? null : r.GetString(8),
            r.IsDBNull(9) ? null : r.GetString(9));
    }

    public void SaveMapBoss(MapBossRow row, string shardId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            UPDATE world_map_boss SET name = $nm, level = $lv, x = $x, y = $y, look = $lk, spawn = $sp,
                hp = $hp, max_hp = $mx, leave_until_utc = $lvu, respawn_until_utc = $rs
            WHERE shard_id = $sh AND boss_id = $id
            """;
        SetParam(cmd, "$sh", shardId);
        SetParam(cmd, "$id", row.Id);
        SetParam(cmd, "$nm", row.Name);
        SetParam(cmd, "$lv", row.Level);
        SetParam(cmd, "$x", row.X);
        SetParam(cmd, "$y", row.Y);
        SetParam(cmd, "$lk", row.Look);
        SetParam(cmd, "$sp", row.Spawn);
        SetParam(cmd, "$hp", row.Hp);
        SetParam(cmd, "$mx", row.MaxHp);
        SetParam(cmd, "$lvu", row.LeaveUntilUtc);
        SetParam(cmd, "$rs", row.RespawnUntilUtc);
        cmd.ExecuteNonQuery();
    }
}

public sealed class MapBossSnap
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Level { get; set; } = 1;
    public int X { get; set; }
    public int Y { get; set; }
    public string Look { get; set; } = "";
    public int Spawn { get; set; }
    public long Hp { get; set; }
    public long MaxHp { get; set; }
    public string LeaveUntilUtc { get; set; } = "";
    public string RespawnUntilUtc { get; set; } = "";
}

public sealed class MapBossRow
{
    public string Id { get; }
    public string Name { get; set; }
    public int Level { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public string Look { get; set; }
    public int Spawn { get; set; }
    public long Hp { get; set; }
    public long MaxHp { get; set; }
    public string? LeaveUntilUtc { get; set; }
    public string? RespawnUntilUtc { get; set; }

    public MapBossRow(string id, string name, int level, int x, int y, string look, int spawn, long hp, long maxHp,
        string? leaveUntilUtc, string? respawnUntilUtc)
    {
        Id = id;
        Name = name;
        Level = level;
        X = x;
        Y = y;
        Look = look;
        Spawn = spawn;
        Hp = hp;
        MaxHp = maxHp;
        LeaveUntilUtc = leaveUntilUtc;
        RespawnUntilUtc = respawnUntilUtc;
    }

    public bool Gone(DateTime atUtc)
    {
        if (string.IsNullOrEmpty(RespawnUntilUtc)) return false;
        var until = DateTime.Parse(RespawnUntilUtc, null, DateTimeStyles.RoundtripKind).ToUniversalTime();
        return until > atUtc;
    }
}