using System.Data.Common;
using System.Text.Json;

partial class GameDatabase
{
    /// <summary>The kingdom of this request's player.</summary>
    public static string DefaultShardId => Kingdom.Id;

    /// <summary>Removes the map's bot castles (world_map_castle: generated ones; players' castles are world_player_castle).</summary>
    public void ClearMapCastles(string shardId) => Exec("DELETE FROM world_map_castle WHERE shard_id = $s", ("$s", shardId));

    void InitMapCastleSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS world_map_castle (
                shard_id TEXT NOT NULL,
                castle_id TEXT NOT NULL,
                name TEXT NOT NULL DEFAULT '',
                power INTEGER NOT NULL DEFAULT 0,
                x INTEGER NOT NULL,
                y INTEGER NOT NULL,
                tag TEXT NOT NULL DEFAULT '',
                shield_until_utc TEXT,
                hits_json TEXT NOT NULL DEFAULT '[]',
                PRIMARY KEY (shard_id, castle_id)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public void UpsertMapCastles(string shardId, IEnumerable<MapCastleSnap> castles)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        foreach (var snap in castles)
        {
            if (string.IsNullOrWhiteSpace(snap.Id) || snap.IsPlayer) continue;
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO world_map_castle (shard_id, castle_id, name, power, x, y, tag, shield_until_utc, hits_json)
                VALUES ($sh, $id, $nm, $pw, $x, $y, $tg, $shield, $hits)
                ON CONFLICT(shard_id, castle_id) DO NOTHING; -- clients may only seed missing rows; the server owns live state
                """;
            SetParam(cmd, "$sh", shardId);
            SetParam(cmd, "$id", snap.Id.Trim());
            SetParam(cmd, "$nm", snap.Name ?? "");
            SetParam(cmd, "$pw", Math.Max(0, snap.Power));
            SetParam(cmd, "$x", snap.X);
            SetParam(cmd, "$y", snap.Y);
            SetParam(cmd, "$tg", snap.Tag ?? "");
            SetParam(cmd, "$shield", string.IsNullOrEmpty(snap.ShieldUntilUtc) ? null : snap.ShieldUntilUtc);
            SetParam(cmd, "$hits", string.IsNullOrEmpty(snap.HitsJson) ? "[]" : snap.HitsJson);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public MapCastleRow? GetMapCastle(string shardId, string castleId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT name, power, x, y, tag, shield_until_utc, hits_json
            FROM world_map_castle WHERE shard_id = $sh AND castle_id = $id
            """;
        SetParam(cmd, "$sh", shardId);
        SetParam(cmd, "$id", castleId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new MapCastleRow(
            castleId,
            r.GetString(0),
            r.GetInt32(1),
            r.GetInt32(2),
            r.GetInt32(3),
            r.GetString(4),
            r.IsDBNull(5) ? null : r.GetString(5),
            r.GetString(6));
    }

    public void SaveMapCastle(MapCastleRow row, string shardId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            UPDATE world_map_castle SET name = $nm, power = $pw, x = $x, y = $y, tag = $tg,
                shield_until_utc = $shield, hits_json = $hits
            WHERE shard_id = $sh AND castle_id = $id
            """;
        SetParam(cmd, "$sh", shardId);
        SetParam(cmd, "$id", row.Id);
        SetParam(cmd, "$nm", row.Name);
        SetParam(cmd, "$pw", row.Power);
        SetParam(cmd, "$x", row.X);
        SetParam(cmd, "$y", row.Y);
        SetParam(cmd, "$tg", row.Tag);
        SetParam(cmd, "$shield", row.ShieldUntilUtc);
        SetParam(cmd, "$hits", row.HitsJson);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Takes Honor only if the player has enough; false = not enough.</summary>
    public bool SpendPlayerHonor(string playerId, int honor)
    {
        if (honor <= 0) return false;
        EnsureWorldCastleRow(playerId);
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE world_player_castle SET honor = honor - $h, updated_utc = $utc WHERE player_id = $id AND honor >= $h";
        SetParam(cmd, "$h", honor);
        SetParam(cmd, "$utc", DateTime.UtcNow.ToString("O"));
        SetParam(cmd, "$id", playerId);
        return cmd.ExecuteNonQuery() == 1;
    }

    public void AddPlayerHonor(string playerId, int honor)
    {
        if (honor == 0) return;
        EnsureWorldCastleRow(playerId);
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            UPDATE world_player_castle SET honor = honor + $h, updated_utc = $utc WHERE player_id = $id
            """;
        SetParam(cmd, "$h", honor);
        SetParam(cmd, "$utc", DateTime.UtcNow.ToString("O"));
        SetParam(cmd, "$id", playerId);
        cmd.ExecuteNonQuery();
    }
}

public sealed class MapCastleSnap
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Power { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public string Tag { get; set; } = "";
    public string ShieldUntilUtc { get; set; } = "";
    public string HitsJson { get; set; } = "[]";
    public bool IsPlayer { get; set; }
}

public sealed class MapCastleRow
{
    public string Id { get; }
    public string Name { get; set; }
    public int Power { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public string Tag { get; set; }
    public string? ShieldUntilUtc { get; set; }
    public string HitsJson { get; set; }

    public MapCastleRow(string id, string name, int power, int x, int y, string tag, string? shieldUntilUtc, string hitsJson)
    {
        Id = id;
        Name = name;
        Power = power;
        X = x;
        Y = y;
        Tag = tag;
        ShieldUntilUtc = shieldUntilUtc;
        HitsJson = hitsJson;
    }

    public bool Shielded(DateTime at) =>
        !string.IsNullOrEmpty(ShieldUntilUtc)
        && DateTime.Parse(ShieldUntilUtc, null, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime() > at;
}