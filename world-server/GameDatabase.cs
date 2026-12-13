using Microsoft.Data.Sqlite;

/// <summary>SQLite store for server-owned player data (step 4). File: data/game.db next to the app.</summary>
partial class GameDatabase
{
    readonly string path;
    readonly ILogger<GameDatabase> log;

    public GameDatabase(IConfiguration config, ILogger<GameDatabase> log)
    {
        path = Path.GetFullPath(config["Database:Path"] ?? "data/game.db");
        this.log = log;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Init();
    }

    void Init()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS players (
                id TEXT NOT NULL PRIMARY KEY,
                coins INTEGER NOT NULL DEFAULT 0,
                gems INTEGER NOT NULL DEFAULT 0,
                wallet_seeded INTEGER NOT NULL DEFAULT 0,
                updated_utc TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
        InitHeroesSchema(c);
        InitSkillsSchema(c);
        InitProgressSchema(c);
    }

    SqliteConnection Open()
    {
        var c = new SqliteConnection($"Data Source={path}");
        c.Open();
        return c;
    }

    public WalletRow? GetWallet(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT coins, gems, wallet_seeded FROM players WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", playerId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new WalletRow(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2) != 0);
    }

    /// <summary>One-time copy from the device save. Fails if this player already seeded.</summary>
    public (bool ok, WalletRow? wallet, string? error) Bootstrap(string playerId, int coins, int gems)
    {
        coins = Math.Max(0, coins);
        gems = Math.Max(0, gems);
        var now = DateTime.UtcNow.ToString("O");
        using var c = Open();
        using var tx = c.BeginTransaction();
        using (var check = c.CreateCommand())
        {
            check.Transaction = tx;
            check.CommandText = "SELECT wallet_seeded FROM players WHERE id = $id";
            check.Parameters.AddWithValue("$id", playerId);
            var seeded = check.ExecuteScalar();
            if (seeded is long s && s != 0)
            {
                tx.Rollback();
                return (false, GetWalletInTx(c, tx, playerId), "already_seeded");
            }
        }

        using (var cmd = c.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO players (id, coins, gems, wallet_seeded, updated_utc)
                VALUES ($id, $coins, $gems, 1, $utc)
                ON CONFLICT(id) DO UPDATE SET
                    coins = excluded.coins,
                    gems = excluded.gems,
                    wallet_seeded = 1,
                    updated_utc = excluded.updated_utc
                WHERE wallet_seeded = 0;
                """;
            cmd.Parameters.AddWithValue("$id", playerId);
            cmd.Parameters.AddWithValue("$coins", coins);
            cmd.Parameters.AddWithValue("$gems", gems);
            cmd.Parameters.AddWithValue("$utc", now);
            if (cmd.ExecuteNonQuery() == 0)
            {
                tx.Rollback();
                return (false, GetWalletInTx(c, tx, playerId), "already_seeded");
            }
        }

        tx.Commit();
        log.LogInformation("Wallet bootstrapped for {PlayerId}: {Coins} coins, {Gems} gems", playerId, coins, gems);
        return (true, GetWallet(playerId), null);
    }

    public (bool ok, WalletRow? wallet) Spend(string playerId, string kind, int amount)
    {
        if (amount <= 0) return (false, GetWallet(playerId));
        string col = kind == "gems" ? "gems" : "coins";
        var now = DateTime.UtcNow.ToString("O");
        using var c = Open();
        using var tx = c.BeginTransaction();
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = $"""
            UPDATE players SET {col} = {col} - $amt, updated_utc = $utc
            WHERE id = $id AND wallet_seeded = 1 AND {col} >= $amt;
            """;
        cmd.Parameters.AddWithValue("$amt", amount);
        cmd.Parameters.AddWithValue("$utc", now);
        cmd.Parameters.AddWithValue("$id", playerId);
        if (cmd.ExecuteNonQuery() != 1)
        {
            tx.Rollback();
            return (false, GetWallet(playerId));
        }
        tx.Commit();
        return (true, GetWallet(playerId));
    }

    public WalletRow? Grant(string playerId, string kind, int amount)
    {
        if (amount <= 0) return GetWallet(playerId);
        string col = kind == "gems" ? "gems" : "coins";
        var now = DateTime.UtcNow.ToString("O");
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"""
            UPDATE players SET {col} = {col} + $amt, updated_utc = $utc
            WHERE id = $id AND wallet_seeded = 1;
            """;
        cmd.Parameters.AddWithValue("$amt", amount);
        cmd.Parameters.AddWithValue("$utc", now);
        cmd.Parameters.AddWithValue("$id", playerId);
        if (cmd.ExecuteNonQuery() != 1) return null;
        return GetWallet(playerId);
    }

    static WalletRow? GetWalletInTx(SqliteConnection c, SqliteTransaction tx, string playerId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT coins, gems, wallet_seeded FROM players WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", playerId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new WalletRow(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2) != 0);
    }

    public readonly record struct WalletRow(int Coins, int Gems, bool Seeded);
}