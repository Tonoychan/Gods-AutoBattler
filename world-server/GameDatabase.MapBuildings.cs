using System.Data.Common;
using System.Globalization;
using System.Text.Json;

partial class GameDatabase
{
    void InitMapBuildingSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS world_map_building (
                shard_id TEXT NOT NULL,
                building_id TEXT NOT NULL,
                name TEXT NOT NULL DEFAULT '',
                size INTEGER NOT NULL DEFAULT 0,
                x INTEGER NOT NULL,
                y INTEGER NOT NULL,
                owner_tag TEXT NOT NULL DEFAULT '',
                shield_until_utc TEXT,
                lock_until_utc TEXT,
                attacker_tag TEXT NOT NULL DEFAULT '',
                player_beat INTEGER NOT NULL DEFAULT 0,
                defenders_json TEXT NOT NULL DEFAULT '[]',
                PRIMARY KEY (shard_id, building_id)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public void UpsertMapBuildings(string shardId, IEnumerable<MapBuildingSnap> buildings)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        foreach (var b in buildings)
        {
            if (string.IsNullOrWhiteSpace(b.Id)) continue;
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO world_map_building (shard_id, building_id, name, size, x, y, owner_tag,
                    shield_until_utc, lock_until_utc, attacker_tag, player_beat, defenders_json)
                VALUES ($sh, $id, $nm, $sz, $x, $y, $own, $shld, $lk, $atk, $pb, $def)
                ON CONFLICT(shard_id, building_id) DO NOTHING; -- clients may only seed missing rows; the server owns live state
                """;
            SetParam(cmd, "$sh", shardId);
            SetParam(cmd, "$id", b.Id.Trim());
            SetParam(cmd, "$nm", b.Name ?? "");
            SetParam(cmd, "$sz", Math.Clamp((int)b.Size, 0, 3));
            SetParam(cmd, "$x", b.X);
            SetParam(cmd, "$y", b.Y);
            SetParam(cmd, "$own", b.OwnerTag ?? "");
            SetParam(cmd, "$shld", string.IsNullOrEmpty(b.ShieldUntilUtc) ? null : b.ShieldUntilUtc);
            SetParam(cmd, "$lk", string.IsNullOrEmpty(b.LockUntilUtc) ? null : b.LockUntilUtc);
            SetParam(cmd, "$atk", b.AttackerTag ?? "");
            SetParam(cmd, "$pb", b.PlayerBeat ? 1 : 0);
            SetParam(cmd, "$def", string.IsNullOrEmpty(b.DefendersJson) ? "[]" : b.DefendersJson);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public MapBuildingRow? GetMapBuilding(string shardId, string buildingId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT name, size, x, y, owner_tag, shield_until_utc, lock_until_utc, attacker_tag, player_beat, defenders_json
            FROM world_map_building WHERE shard_id = $sh AND building_id = $id
            """;
        SetParam(cmd, "$sh", shardId);
        SetParam(cmd, "$id", buildingId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        string json = r.GetString(9);
        var defenders = ParseDefendersJson(json);
        return new MapBuildingRow(
            buildingId,
            r.GetString(0),
            (MapBuildingSize)r.GetInt32(1),
            r.GetInt32(2),
            r.GetInt32(3),
            r.GetString(4),
            r.IsDBNull(5) ? null : r.GetString(5),
            r.IsDBNull(6) ? null : r.GetString(6),
            r.GetString(7),
            r.GetInt32(8) != 0,
            defenders) { Window = ParseWindowJson(json) };
    }

    public void SaveMapBuilding(MapBuildingRow row, string shardId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            UPDATE world_map_building SET name = $nm, size = $sz, x = $x, y = $y, owner_tag = $own,
                shield_until_utc = $shld, lock_until_utc = $lk, attacker_tag = $atk, player_beat = $pb, defenders_json = $def
            WHERE shard_id = $sh AND building_id = $id
            """;
        SetParam(cmd, "$sh", shardId);
        SetParam(cmd, "$id", row.Id);
        SetParam(cmd, "$nm", row.Name);
        SetParam(cmd, "$sz", (int)row.Size);
        SetParam(cmd, "$x", row.X);
        SetParam(cmd, "$y", row.Y);
        SetParam(cmd, "$own", row.OwnerTag);
        SetParam(cmd, "$shld", row.ShieldUntilUtc);
        SetParam(cmd, "$lk", row.LockUntilUtc);
        SetParam(cmd, "$atk", row.AttackerTag);
        SetParam(cmd, "$pb", row.PlayerBeat ? 1 : 0);
        SetParam(cmd, "$def", JsonSerializer.Serialize(new DefendersJsonRoot { defenders = row.Defenders, window = row.Window }));
        cmd.ExecuteNonQuery();
    }

    static List<BuildingDefenderSnap> ParseDefendersJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            var wrapped = JsonSerializer.Deserialize<DefendersJsonRoot>(json);
            if (wrapped?.defenders != null && wrapped.defenders.Count > 0) return wrapped.defenders;
            return JsonSerializer.Deserialize<List<BuildingDefenderSnap>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    static BuildingWindowSnap ParseWindowJson(string? json)
    {
        try { return (string.IsNullOrWhiteSpace(json) || json.TrimStart().StartsWith('[') ? null : JsonSerializer.Deserialize<DefendersJsonRoot>(json)?.window) ?? new(); }
        catch { return new(); }
    }

    sealed class DefendersJsonRoot
    {
        public List<BuildingDefenderSnap> defenders { get; set; } = [];
        public BuildingWindowSnap? window { get; set; }
    }
}

/// <summary>The current 2 h fight window's tallies (kept with the defenders).</summary>
public sealed class BuildingWindowSnap
{
    /// <summary>Seconds each alliance held slots: the tie-break of an unowned building.</summary>
    public Dictionary<string, double> Held { get; set; } = new();
    /// <summary>Lineups each player beat, at most WorldBuildingRules.MaxDefeatsPerLock.</summary>
    public Dictionary<string, int> Beats { get; set; } = new();
    /// <summary>Players who took part: they get the result notice.</summary>
    public List<string> Players { get; set; } = [];
}

public enum MapBuildingSize { Small = 0, Medium = 1, Big = 2, Throne = 3 }

public sealed class MapBuildingSnap
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public MapBuildingSize Size { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public string OwnerTag { get; set; } = "";
    public string ShieldUntilUtc { get; set; } = "";
    public string LockUntilUtc { get; set; } = "";
    public string AttackerTag { get; set; } = "";
    public bool PlayerBeat { get; set; }
    public string DefendersJson { get; set; } = "[]";
}

public sealed class BuildingDefenderSnap
{
    public string Name { get; set; } = "";
    /// <summary>Its alliance ("" = the bot guards of an unowned building).</summary>
    public string Tag { get; set; } = "";
    public bool IsPlayer { get; set; }
    public int Power { get; set; }
    /// <summary>A squad holding the slot in a fight window: its march id (empty = a defence lineup).</summary>
    public string MarchId { get; set; } = "";
    /// <summary>When it took the slot, or when the window started (hold time).</summary>
    public DateTime SinceUtc { get; set; }
    /// <summary>A real player's lineup: their id and heroes (built from the server's hero progress at fight time). Empty for garrisons.</summary>
    public string PlayerId { get; set; } = "";
    public List<SquadHeroLoadout> Lineup { get; set; } = [];
}

public sealed class MapBuildingRow
{
    public string Id { get; }
    public string Name { get; set; }
    public MapBuildingSize Size { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public string OwnerTag { get; set; }
    public string? ShieldUntilUtc { get; set; }
    public string? LockUntilUtc { get; set; }
    public string AttackerTag { get; set; }
    public bool PlayerBeat { get; set; }
    public List<BuildingDefenderSnap> Defenders { get; set; }
    public BuildingWindowSnap Window { get; set; } = new();

    public MapBuildingRow(string id, string name, MapBuildingSize size, int x, int y, string ownerTag,
        string? shieldUntilUtc, string? lockUntilUtc, string attackerTag, bool playerBeat, List<BuildingDefenderSnap> defenders)
    {
        Id = id;
        Name = name;
        Size = size;
        X = x;
        Y = y;
        OwnerTag = ownerTag;
        ShieldUntilUtc = shieldUntilUtc;
        LockUntilUtc = lockUntilUtc;
        AttackerTag = attackerTag;
        PlayerBeat = playerBeat;
        Defenders = defenders;
    }

    public bool Shielded(DateTime atUtc)
    {
        if (string.IsNullOrEmpty(ShieldUntilUtc)) return false;
        var until = DateTime.Parse(ShieldUntilUtc, null, DateTimeStyles.RoundtripKind).ToUniversalTime();
        return until > atUtc;
    }

    public bool Locked(DateTime atUtc)
    {
        if (string.IsNullOrEmpty(LockUntilUtc)) return false;
        var until = DateTime.Parse(LockUntilUtc, null, DateTimeStyles.RoundtripKind).ToUniversalTime();
        return until > atUtc;
    }
}