using System.Data.Common;

/// <summary>Server-owned player save (step 4) and world castle rows (step 5.2). SQLite locally or PostgreSQL when hosted.</summary>
partial class GameDatabase
{
    readonly ILogger<GameDatabase> log;

    public GameDatabase(IConfiguration config, ILogger<GameDatabase> log)
    {
        this.log = log;
        var prov = config["Database:Provider"]?.Trim();
        provider = string.Equals(prov, "Postgres", StringComparison.OrdinalIgnoreCase)
            ? GameDbProvider.Postgres
            : GameDbProvider.Sqlite;

        if (provider == GameDbProvider.Postgres)
        {
            connectionString = config.GetConnectionString("Game")
                ?? config["Database:ConnectionString"]
                ?? throw new InvalidOperationException("Set ConnectionStrings:Game when Database:Provider is Postgres.");
            sqliteFilePath = null;
        }
        else
        {
            sqliteFilePath = Path.GetFullPath(config["Database:Path"] ?? "data/game.db");
            Directory.CreateDirectory(Path.GetDirectoryName(sqliteFilePath)!);
            connectionString = $"Data Source={sqliteFilePath}";
        }

        Init();
        log.LogInformation("Game database: {Provider} ({Detail})", ProviderName,
            provider == GameDbProvider.Postgres ? "connection string" : sqliteFilePath);
    }

    void Init()
    {
        using var c = Open();
        InitPlayersSchema(c);
        InitHeroesSchema(c);
        InitSkillsSchema(c);
        InitProgressSchema(c);
        InitWorldSchema(c);
        InitMarchSchema(c);
        InitNoticeSchema(c);
        InitMapCastleSchema(c);
        InitMapSiteSchema(c);
        InitMapBuildingSchema(c);
        InitMapBossSchema(c);
        InitShardChatSchema(c);
        InitWorldShopSchema(c);
        InitAllianceSchema(c);
        InitAllianceHelpSchema(c);
        InitAllianceEconomySchema(c);
    }

    void InitPlayersSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        if (provider == GameDbProvider.Postgres)
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS players (
                    id TEXT NOT NULL PRIMARY KEY,
                    coins INTEGER NOT NULL DEFAULT 0,
                    gems INTEGER NOT NULL DEFAULT 0,
                    wallet_seeded INTEGER NOT NULL DEFAULT 0,
                    heroes_seeded INTEGER NOT NULL DEFAULT 0,
                    skills_seeded INTEGER NOT NULL DEFAULT 0,
                    progress_seeded INTEGER NOT NULL DEFAULT 0,
                    updated_utc TEXT NOT NULL
                );
                """;
        }
        else
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS players (
                    id TEXT NOT NULL PRIMARY KEY,
                    coins INTEGER NOT NULL DEFAULT 0,
                    gems INTEGER NOT NULL DEFAULT 0,
                    wallet_seeded INTEGER NOT NULL DEFAULT 0,
                    updated_utc TEXT NOT NULL
                );
                """;
        }
        cmd.ExecuteNonQuery();

        if (provider == GameDbProvider.Sqlite)
        {
            EnsurePlayersColumn(c, "heroes_seeded", "ALTER TABLE players ADD COLUMN heroes_seeded INTEGER NOT NULL DEFAULT 0");
            EnsurePlayersColumn(c, "skills_seeded", "ALTER TABLE players ADD COLUMN skills_seeded INTEGER NOT NULL DEFAULT 0");
            EnsurePlayersColumn(c, "progress_seeded", "ALTER TABLE players ADD COLUMN progress_seeded INTEGER NOT NULL DEFAULT 0");
        }
    }

    public WalletRow? GetWallet(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT coins, gems, wallet_seeded FROM players WHERE id = $id";
        SetParam(cmd, "$id", playerId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new WalletRow(r.GetInt32(0), r.GetInt32(1), SeedFlag(r.GetValue(2)));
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
            SetParam(check, "$id", playerId);
            if (SeedFlag(check.ExecuteScalar()))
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
            SetParam(cmd, "$id", playerId);
            SetParam(cmd, "$coins", coins);
            SetParam(cmd, "$gems", gems);
            SetParam(cmd, "$utc", now);
            if (cmd.ExecuteNonQuery() == 0)
            {
                tx.Rollback();
                return (false, GetWalletInTx(c, tx, playerId), "already_seeded");
            }
        }

        tx.Commit();
        EnsureWorldCastleRow(playerId);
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
        SetParam(cmd, "$amt", amount);
        SetParam(cmd, "$utc", now);
        SetParam(cmd, "$id", playerId);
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
        SetParam(cmd, "$amt", amount);
        SetParam(cmd, "$utc", now);
        SetParam(cmd, "$id", playerId);
        if (cmd.ExecuteNonQuery() != 1) return null;
        return GetWallet(playerId);
    }

    static WalletRow? GetWalletInTx(DbConnection c, DbTransaction tx, string playerId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT coins, gems, wallet_seeded FROM players WHERE id = $id";
        SetParam(cmd, "$id", playerId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new WalletRow(r.GetInt32(0), r.GetInt32(1), SeedFlag(r.GetValue(2)));
    }

    public readonly record struct WalletRow(int Coins, int Gems, bool Seeded);
}