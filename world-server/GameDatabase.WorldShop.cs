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

        if (provider == GameDbProvider.Sqlite && !ColumnExists(c, "world_player_castle", "shield_until_utc"))
        {
            using var alter = c.CreateCommand();
            alter.CommandText = "ALTER TABLE world_player_castle ADD COLUMN shield_until_utc TEXT";
            alter.ExecuteNonQuery();
        }
        else if (provider == GameDbProvider.Postgres)
        {
            using var alter = c.CreateCommand();
            alter.CommandText = "ALTER TABLE world_player_castle ADD COLUMN IF NOT EXISTS shield_until_utc TEXT";
            alter.ExecuteNonQuery();
        }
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

    public void ClearHeroesDown(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM world_hero_down WHERE player_id = $p";
        SetParam(cmd, "$p", playerId);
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
