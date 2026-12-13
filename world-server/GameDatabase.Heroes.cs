using Microsoft.Data.Sqlite;

partial class GameDatabase
{
    void InitHeroesSchema(SqliteConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS hero_owned (
                player_id TEXT NOT NULL,
                hero_id TEXT NOT NULL,
                PRIMARY KEY (player_id, hero_id)
            );
            CREATE TABLE IF NOT EXISTS hero_shards (
                player_id TEXT NOT NULL,
                hero_id TEXT NOT NULL,
                count INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (player_id, hero_id)
            );
            CREATE TABLE IF NOT EXISTS hero_progress (
                player_id TEXT NOT NULL,
                hero_id TEXT NOT NULL,
                level INTEGER NOT NULL DEFAULT 1,
                xp INTEGER NOT NULL DEFAULT 0,
                rarity INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (player_id, hero_id)
            );
            """;
        cmd.ExecuteNonQuery();

        if (!ColumnExists(c, "players", "heroes_seeded"))
        {
            using var alter = c.CreateCommand();
            alter.CommandText = "ALTER TABLE players ADD COLUMN heroes_seeded INTEGER NOT NULL DEFAULT 0";
            alter.ExecuteNonQuery();
        }
    }

    static bool ColumnExists(SqliteConnection c, string table, string column)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info({table})";
        using var r = cmd.ExecuteReader();
        while (r.Read())
            if (string.Equals(r.GetString(1), column, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public bool WalletReady(string playerId) =>
        GetWallet(playerId) is { Seeded: true };

    public HeroesSnapshot? GetHeroes(string playerId)
    {
        if (!PlayerHeroesSeeded(playerId)) return null;
        using var c = Open();
        return ReadHeroes(c, playerId, true);
    }

    bool PlayerHeroesSeeded(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT heroes_seeded FROM players WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", playerId);
        var o = cmd.ExecuteScalar();
        return o is long n && n != 0;
    }

    public (bool ok, HeroesSnapshot? snap, string? error) BootstrapHeroes(string playerId, HeroesBootstrap body)
    {
        if (!WalletReady(playerId)) return (false, null, "wallet_not_ready");
        if (PlayerHeroesSeeded(playerId)) return (false, GetHeroes(playerId), "already_seeded");

        using var c = Open();
        using var tx = c.BeginTransaction();

        ClearHeroRows(c, tx, playerId);
        foreach (var id in body.Owned.Distinct().Where(id => !string.IsNullOrWhiteSpace(id)))
            InsertOwned(c, tx, playerId, id.Trim());
        foreach (var s in body.Shards.Where(s => s.Count > 0 && !string.IsNullOrWhiteSpace(s.Id)))
            SetShards(c, tx, playerId, s.Id.Trim(), s.Count);
        foreach (var p in body.Progress.Where(p => !string.IsNullOrWhiteSpace(p.Hero)))
            UpsertProgress(c, tx, playerId, p.Hero.Trim(), p.Level, p.Xp, p.Rarity);

        SetHeroesSeeded(c, tx, playerId);
        tx.Commit();
        log.LogInformation("Heroes bootstrapped for {PlayerId}: {Owned} owned", playerId, body.Owned.Count);
        return (true, GetHeroes(playerId), null);
    }

    public HeroesSnapshot? GrantHero(string playerId, string heroId)
    {
        if (!PlayerHeroesSeeded(playerId) || string.IsNullOrWhiteSpace(heroId)) return null;
        heroId = heroId.Trim();
        using var c = Open();
        using var tx = c.BeginTransaction();
        if (IsOwned(c, tx, playerId, heroId))
            AddShards(c, tx, playerId, heroId, HeroProgression.ShardsPerUnit);
        else
        {
            InsertOwned(c, tx, playerId, heroId);
            EnsureProgress(c, tx, playerId, heroId);
        }
        TouchPlayer(c, tx, playerId);
        tx.Commit();
        return GetHeroes(playerId);
    }

    public HeroesSnapshot? GrantShards(string playerId, string heroId, int count)
    {
        if (count <= 0 || !PlayerHeroesSeeded(playerId)) return GetHeroes(playerId);
        using var c = Open();
        using var tx = c.BeginTransaction();
        AddShards(c, tx, playerId, heroId.Trim(), count);
        TouchPlayer(c, tx, playerId);
        tx.Commit();
        return GetHeroes(playerId);
    }

    public (bool ok, HeroesSnapshot? snap) SpendShards(string playerId, string heroId, int count)
    {
        if (count <= 0 || !PlayerHeroesSeeded(playerId)) return (false, GetHeroes(playerId));
        using var c = Open();
        using var tx = c.BeginTransaction();
        int have = GetShards(c, tx, playerId, heroId.Trim());
        if (have < count) { tx.Rollback(); return (false, GetHeroes(playerId)); }
        SetShards(c, tx, playerId, heroId.Trim(), have - count);
        TouchPlayer(c, tx, playerId);
        tx.Commit();
        return (true, GetHeroes(playerId));
    }

    public (bool ok, HeroesSnapshot? snap) CombineHero(string playerId, string heroId)
    {
        if (!PlayerHeroesSeeded(playerId)) return (false, null);
        heroId = heroId.Trim();
        using var c = Open();
        using var tx = c.BeginTransaction();
        if (IsOwned(c, tx, playerId, heroId)) { tx.Rollback(); return (false, GetHeroes(playerId)); }
        int have = GetShards(c, tx, playerId, heroId);
        if (have < HeroProgression.ShardsPerUnit) { tx.Rollback(); return (false, GetHeroes(playerId)); }
        SetShards(c, tx, playerId, heroId, have - HeroProgression.ShardsPerUnit);
        InsertOwned(c, tx, playerId, heroId);
        EnsureProgress(c, tx, playerId, heroId);
        TouchPlayer(c, tx, playerId);
        tx.Commit();
        return (true, GetHeroes(playerId));
    }

    public HeroesSnapshot? AddXp(string playerId, string heroId, int amount)
    {
        if (amount <= 0 || !PlayerHeroesSeeded(playerId)) return GetHeroes(playerId);
        heroId = heroId.Trim();
        using var c = Open();
        using var tx = c.BeginTransaction();
        EnsureProgress(c, tx, playerId, heroId);
        var (level, xp, rarity) = GetProgress(c, tx, playerId, heroId);
        int cap = HeroProgression.LevelCap(rarity);
        xp += amount;
        while (level < cap && xp >= HeroProgression.XpToNext(level))
        {
            xp -= HeroProgression.XpToNext(level);
            level++;
        }
        if (level >= cap) xp = Math.Min(xp, HeroProgression.XpToNext(level));
        UpsertProgress(c, tx, playerId, heroId, level, xp, rarity);
        TouchPlayer(c, tx, playerId);
        tx.Commit();
        return GetHeroes(playerId);
    }

    public (bool ok, HeroesSnapshot? snap) StarUp(string playerId, string heroId)
    {
        if (!PlayerHeroesSeeded(playerId)) return (false, null);
        heroId = heroId.Trim();
        using var c = Open();
        using var tx = c.BeginTransaction();
        if (!IsOwned(c, tx, playerId, heroId)) { tx.Rollback(); return (false, GetHeroes(playerId)); }
        var (level, xp, rarity) = GetProgress(c, tx, playerId, heroId);
        if (rarity >= HeroProgression.TopRarity) { tx.Rollback(); return (false, GetHeroes(playerId)); }
        int cost = HeroProgression.StarUpCost(rarity);
        int have = GetShards(c, tx, playerId, heroId);
        if (have < cost) { tx.Rollback(); return (false, GetHeroes(playerId)); }
        SetShards(c, tx, playerId, heroId, have - cost);
        rarity++;
        int cap = HeroProgression.LevelCap(rarity);
        while (level < cap && xp >= HeroProgression.XpToNext(level))
        {
            xp -= HeroProgression.XpToNext(level);
            level++;
        }
        UpsertProgress(c, tx, playerId, heroId, level, xp, rarity);
        TouchPlayer(c, tx, playerId);
        tx.Commit();
        return (true, GetHeroes(playerId));
    }

    static HeroesSnapshot ReadHeroes(SqliteConnection c, string playerId, bool seeded)
    {
        var owned = new List<string>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT hero_id FROM hero_owned WHERE player_id = $id ORDER BY hero_id";
            cmd.Parameters.AddWithValue("$id", playerId);
            using var r = cmd.ExecuteReader();
            while (r.Read()) owned.Add(r.GetString(0));
        }

        var shards = new List<ShardRow>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT hero_id, count FROM hero_shards WHERE player_id = $id AND count > 0";
            cmd.Parameters.AddWithValue("$id", playerId);
            using var r = cmd.ExecuteReader();
            while (r.Read()) shards.Add(new ShardRow(r.GetString(0), r.GetInt32(1)));
        }

        var progress = new List<ProgressRow>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT hero_id, level, xp, rarity FROM hero_progress WHERE player_id = $id";
            cmd.Parameters.AddWithValue("$id", playerId);
            using var r = cmd.ExecuteReader();
            while (r.Read()) progress.Add(new ProgressRow(r.GetString(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3)));
        }

        return new HeroesSnapshot(seeded, owned, shards, progress);
    }

    static void ClearHeroRows(SqliteConnection c, SqliteTransaction tx, string playerId)
    {
        foreach (var table in new[] { "hero_owned", "hero_shards", "hero_progress" })
        {
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = $"DELETE FROM {table} WHERE player_id = $id";
            cmd.Parameters.AddWithValue("$id", playerId);
            cmd.ExecuteNonQuery();
        }
    }

    static void SetHeroesSeeded(SqliteConnection c, SqliteTransaction tx, string playerId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "UPDATE players SET heroes_seeded = 1, updated_utc = $utc WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", playerId);
        cmd.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    static void TouchPlayer(SqliteConnection c, SqliteTransaction tx, string playerId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "UPDATE players SET updated_utc = $utc WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", playerId);
        cmd.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    static bool IsOwned(SqliteConnection c, SqliteTransaction tx, string playerId, string heroId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT 1 FROM hero_owned WHERE player_id = $p AND hero_id = $h";
        cmd.Parameters.AddWithValue("$p", playerId);
        cmd.Parameters.AddWithValue("$h", heroId);
        return cmd.ExecuteScalar() != null;
    }

    static void InsertOwned(SqliteConnection c, SqliteTransaction tx, string playerId, string heroId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT OR IGNORE INTO hero_owned (player_id, hero_id) VALUES ($p, $h)";
        cmd.Parameters.AddWithValue("$p", playerId);
        cmd.Parameters.AddWithValue("$h", heroId);
        cmd.ExecuteNonQuery();
    }

    static int GetShards(SqliteConnection c, SqliteTransaction tx, string playerId, string heroId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT count FROM hero_shards WHERE player_id = $p AND hero_id = $h";
        cmd.Parameters.AddWithValue("$p", playerId);
        cmd.Parameters.AddWithValue("$h", heroId);
        var o = cmd.ExecuteScalar();
        return o == null ? 0 : Convert.ToInt32(o);
    }

    static void SetShards(SqliteConnection c, SqliteTransaction tx, string playerId, string heroId, int count)
    {
        count = Math.Max(0, count);
        if (count == 0)
        {
            using var del = c.CreateCommand();
            del.Transaction = tx;
            del.CommandText = "DELETE FROM hero_shards WHERE player_id = $p AND hero_id = $h";
            del.Parameters.AddWithValue("$p", playerId);
            del.Parameters.AddWithValue("$h", heroId);
            del.ExecuteNonQuery();
            return;
        }
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO hero_shards (player_id, hero_id, count) VALUES ($p, $h, $c)
            ON CONFLICT(player_id, hero_id) DO UPDATE SET count = excluded.count;
            """;
        cmd.Parameters.AddWithValue("$p", playerId);
        cmd.Parameters.AddWithValue("$h", heroId);
        cmd.Parameters.AddWithValue("$c", count);
        cmd.ExecuteNonQuery();
    }

    static void AddShards(SqliteConnection c, SqliteTransaction tx, string playerId, string heroId, int delta)
    {
        int n = GetShards(c, tx, playerId, heroId) + delta;
        SetShards(c, tx, playerId, heroId, n);
    }

    static (int level, int xp, int rarity) GetProgress(SqliteConnection c, SqliteTransaction tx, string playerId, string heroId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT level, xp, rarity FROM hero_progress WHERE player_id = $p AND hero_id = $h";
        cmd.Parameters.AddWithValue("$p", playerId);
        cmd.Parameters.AddWithValue("$h", heroId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return (1, 0, 0);
        return (r.GetInt32(0), r.GetInt32(1), r.GetInt32(2));
    }

    static void EnsureProgress(SqliteConnection c, SqliteTransaction tx, string playerId, string heroId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT OR IGNORE INTO hero_progress (player_id, hero_id, level, xp, rarity) VALUES ($p, $h, 1, 0, 0)";
        cmd.Parameters.AddWithValue("$p", playerId);
        cmd.Parameters.AddWithValue("$h", heroId);
        cmd.ExecuteNonQuery();
    }

    static void UpsertProgress(SqliteConnection c, SqliteTransaction tx, string playerId, string heroId, int level, int xp, int rarity)
    {
        rarity = Math.Clamp(rarity, 0, HeroProgression.TopRarity);
        level = Math.Clamp(level, 1, HeroProgression.LevelCap(rarity));
        xp = Math.Max(0, xp);
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO hero_progress (player_id, hero_id, level, xp, rarity) VALUES ($p, $h, $l, $x, $r)
            ON CONFLICT(player_id, hero_id) DO UPDATE SET level = excluded.level, xp = excluded.xp, rarity = excluded.rarity;
            """;
        cmd.Parameters.AddWithValue("$p", playerId);
        cmd.Parameters.AddWithValue("$h", heroId);
        cmd.Parameters.AddWithValue("$l", level);
        cmd.Parameters.AddWithValue("$x", xp);
        cmd.Parameters.AddWithValue("$r", rarity);
        cmd.ExecuteNonQuery();
    }

    public readonly record struct ShardRow(string Id, int Count);
    public readonly record struct ProgressRow(string Hero, int Level, int Xp, int Rarity);

    public readonly record struct HeroesSnapshot(
        bool Seeded,
        List<string> Owned,
        List<ShardRow> Shards,
        List<ProgressRow> Progress);

    public sealed class HeroesBootstrap
    {
        public List<string> Owned { get; set; } = [];
        public List<ShardRowDto> Shards { get; set; } = [];
        public List<ProgressRowDto> Progress { get; set; } = [];
    }

    public sealed class ShardRowDto
    {
        public string Id { get; set; } = "";
        public int Count { get; set; }
    }

    public sealed class ProgressRowDto
    {
        public string Hero { get; set; } = "";
        public int Level { get; set; } = 1;
        public int Xp { get; set; }
        public int Rarity { get; set; }
    }
}