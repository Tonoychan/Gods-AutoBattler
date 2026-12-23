using System.Data.Common;
using System.Globalization;

/// <summary>Heroes that lost a World Map fight (down for 15 min) and the player's castle shield.</summary>
partial class GameDatabase
{
    void InitWorldShopSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS world_hero_down (
                player_id TEXT NOT NULL,
                hero_id TEXT NOT NULL,
                until_utc TEXT NOT NULL,
                PRIMARY KEY (player_id, hero_id)
            );
            """;
        cmd.ExecuteNonQuery();

        AddCastleColumn(c, "shield_until_utc", "TEXT");
        // the castle as other players see it, and its defence lineup (hero + equipped skills, JSON)
        AddCastleColumn(c, "name", "TEXT NOT NULL DEFAULT ''");
        AddCastleColumn(c, "avatar", "TEXT NOT NULL DEFAULT ''");
        AddCastleColumn(c, "tag", "TEXT NOT NULL DEFAULT ''");
        AddCastleColumn(c, "power", "INTEGER NOT NULL DEFAULT 0");
        AddCastleColumn(c, "defence_json", "TEXT NOT NULL DEFAULT '[]'");
        AddCastleColumn(c, "hits_json", "TEXT NOT NULL DEFAULT '[]'");
        AddCastleColumn(c, "doused_utc", "TEXT NOT NULL DEFAULT ''");   // hits before it no longer burn
        // the Player card others see (level, Town Hall, most used heroes...), as the client sent it
        AddCastleColumn(c, "card_json", "TEXT NOT NULL DEFAULT ''");
    }

    void AddCastleColumn(DbConnection c, string column, string type)
    {
        if (provider == GameDbProvider.Sqlite && ColumnExists(c, "world_player_castle", column)) return;
        using var alter = c.CreateCommand();
        alter.CommandText = provider == GameDbProvider.Postgres
            ? $"ALTER TABLE world_player_castle ADD COLUMN IF NOT EXISTS {column} {type}"
            : $"ALTER TABLE world_player_castle ADD COLUMN {column} {type}";
        alter.ExecuteNonQuery();
    }

    public void SaveCastleProfile(string playerId, string name, string avatar, string tag, int power, string defenceJson, string cardJson)
    {
        EnsureWorldCastleRow(playerId);
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            UPDATE world_player_castle SET name = $n, avatar = $a, tag = $t, power = $pw, defence_json = $d, card_json = $cj, updated_utc = $u
            WHERE player_id = $p
            """;
        SetParam(cmd, "$n", name);
        SetParam(cmd, "$a", avatar);
        SetParam(cmd, "$t", tag);
        SetParam(cmd, "$pw", power);
        SetParam(cmd, "$d", defenceJson);
        SetParam(cmd, "$cj", cardJson);
        SetParam(cmd, "$u", DateTime.UtcNow.ToString("O"));
        SetParam(cmd, "$p", playerId);
        cmd.ExecuteNonQuery();
    }

    public sealed record PlayerCastle(string PlayerId, string Name, string Avatar, string Tag, int Power, int X, int Y,
        DateTime? ShieldUntil, string DefenceJson, string HitsJson, int Honor, string CardJson, string DousedUtc);

    /// <summary>The kingdom's real players' castles (one asked for by id: of any kingdom): named ones (a player shows up once they sent a profile), placed on the map or not yet
    /// (a castle is placed when its player first opens the World Map; the map itself lists placed ones only).</summary>
    public List<PlayerCastle> ListPlayerCastles(string? onlyPlayerId = null)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT player_id, name, avatar, tag, power, x, y, shield_until_utc, defence_json, hits_json, honor, card_json, doused_utc
            FROM world_player_castle WHERE name <> ''
            """ + (onlyPlayerId != null ? " AND player_id = $p" : " AND shard_id = $sh");
        if (onlyPlayerId != null) SetParam(cmd, "$p", onlyPlayerId);
        else SetParam(cmd, "$sh", Kingdom.Id);
        using var r = cmd.ExecuteReader();
        var list = new List<PlayerCastle>();
        while (r.Read())
            list.Add(new PlayerCastle(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(4),
                r.GetInt32(5), r.GetInt32(6),
                r.IsDBNull(7) || r.GetString(7).Length == 0 ? null : DateTime.Parse(r.GetString(7), null, DateTimeStyles.RoundtripKind).ToUniversalTime(),
                r.GetString(8), r.GetString(9), r.GetInt32(10), r.GetString(11), r.GetString(12)));
        return list;
    }

    public PlayerCastle? GetPlayerCastle(string playerId) => ListPlayerCastles(playerId).FirstOrDefault();
    /// <summary>A castle that can be reached: on this kingdom's map.</summary>
    public PlayerCastle? CastleHere(string playerId) => GetWorldCastle(playerId)?.ShardId == Kingdom.Id ? GetPlayerCastle(playerId) : null;

    public void SetCastleHits(string playerId, string hitsJson)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE world_player_castle SET hits_json = $h WHERE player_id = $p";
        SetParam(cmd, "$h", hitsJson);
        SetParam(cmd, "$p", playerId);
        cmd.ExecuteNonQuery();
    }

    /// <summary>The player put their castle's fire out.</summary>
    public void SetCastleDoused(string playerId, DateTime atUtc)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE world_player_castle SET doused_utc = $d WHERE player_id = $p";
        SetParam(cmd, "$d", atUtc.ToString("O"));
        SetParam(cmd, "$p", playerId);
        cmd.ExecuteNonQuery();
    }

    public void AddDefencePoints(string playerId, int points)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE world_player_castle SET defence_points = defence_points + $d WHERE player_id = $p";
        SetParam(cmd, "$d", points);
        SetParam(cmd, "$p", playerId);
        cmd.ExecuteNonQuery();
    }

    public void SetHeroesDown(string playerId, IEnumerable<string> heroes, DateTime untilUtc)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        foreach (var h in heroes.Where(h => !string.IsNullOrWhiteSpace(h)))
        {
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO world_hero_down (player_id, hero_id, until_utc) VALUES ($p, $h, $u)
                ON CONFLICT(player_id, hero_id) DO UPDATE SET until_utc = excluded.until_utc
                """;
            SetParam(cmd, "$p", playerId);
            SetParam(cmd, "$h", h.Trim());
            SetParam(cmd, "$u", untilUtc.ToString("O"));
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    /// <summary>Heroes still down at <paramref name="nowUtc"/>, with when they get back up.</summary>
    public Dictionary<string, DateTime> HeroesDown(string playerId, DateTime nowUtc)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT hero_id, until_utc FROM world_hero_down WHERE player_id = $p";
        SetParam(cmd, "$p", playerId);
        using var r = cmd.ExecuteReader();
        var down = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        while (r.Read())
        {
            var until = DateTime.Parse(r.GetString(1), null, DateTimeStyles.RoundtripKind).ToUniversalTime();
            if (until > nowUtc) down[r.GetString(0)] = until;
        }
        return down;
    }

    public void ClearHeroesDown(string playerId, string? hero = null)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM world_hero_down WHERE player_id = $p" + (hero == null ? "" : " AND lower(hero_id) = lower($h)");
        SetParam(cmd, "$p", playerId);
        if (hero != null) SetParam(cmd, "$h", hero.Trim());
        cmd.ExecuteNonQuery();
    }

    public DateTime? CastleShieldUntil(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT shield_until_utc FROM world_player_castle WHERE player_id = $p";
        SetParam(cmd, "$p", playerId);
        var v = cmd.ExecuteScalar();
        return v is string s && s.Length > 0 ? DateTime.Parse(s, null, DateTimeStyles.RoundtripKind).ToUniversalTime() : null;
    }

    /// <summary>null clears the shield (attacking breaks your own shield).</summary>
    public void SetCastleShield(string playerId, DateTime? untilUtc)
    {
        EnsureWorldCastleRow(playerId);
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE world_player_castle SET shield_until_utc = $s WHERE player_id = $p";
        SetParam(cmd, "$s", untilUtc?.ToString("O"));
        SetParam(cmd, "$p", playerId);
        cmd.ExecuteNonQuery();
    }
}
