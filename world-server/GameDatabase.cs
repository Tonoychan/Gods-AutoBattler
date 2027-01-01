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
        if (provider == GameDbProvider.Sqlite)
        {
            // WAL (kept in the file): readers never wait for a writer, and no journal file is made and deleted per write,
            // which on Windows (antivirus / indexer) stalled writes for the whole 30 s busy timeout.
            using var wal = c.CreateCommand();
            wal.CommandText = "PRAGMA journal_mode=WAL;";
            wal.ExecuteNonQuery();
        }
        InitPlayersSchema(c);
        InitHeroesSchema(c);
        InitSkillsSchema(c);
        InitProgressSchema(c);
        InitWorldSchema(c);
        InitKingdomSchema(c);
        InitMarchSchema(c);
        InitNoticeSchema(c);
        InitEventSchema(c);
        InitInvasionSchema(c);
        InitSiegeSchema(c);
        InitKnockoutSchema(c);
        InitDigSchema(c);
        InitCaravanSchema(c);
        InitDuelSchema(c);
        InitMokshaSchema(c);
        InitBrawlSchema(c);
        InitDraftSchema(c);
        InitManthanSchema(c);
        InitKingdomWarSchema(c);
        InitFestivalSchema(c);
        InitMapCastleSchema(c);
        InitMapSiteSchema(c);
        InitMapBuildingSchema(c);
        InitMapBossSchema(c);
        InitShardChatSchema(c);
        InitPrivateChatSchema(c);
        InitAnalyticsSchema(c);
        InitIdleSchema(c);
        InitCivSchema(c);
        InitWorldShopSchema(c);
        InitAllianceSchema(c);
        InitAllianceHelpSchema(c);
        InitAllianceEconomySchema(c);
        InitReplaySchema(c);
        InitRewardSchema(c);
        InitArenaSchema(c);
        InitQuestSchema(c);
        InitStoreSchema(c);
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
        // Town resources (Docs/TownResources.md): spent on building upgrades and research
        foreach (var col in ResourceColumns)
        {
            if (provider == GameDbProvider.Sqlite) EnsurePlayersColumn(c, col, $"ALTER TABLE players ADD COLUMN {col} INTEGER NOT NULL DEFAULT 0");
            else { using var alter = c.CreateCommand(); alter.CommandText = $"ALTER TABLE players ADD COLUMN IF NOT EXISTS {col} INTEGER NOT NULL DEFAULT 0"; alter.ExecuteNonQuery(); }
        }
    }

    static readonly string[] ResourceColumns = { "food", "wood", "stone" };
    const string WalletCols = "coins, gems, wallet_seeded, food, wood, stone";

    /// <summary>The wallet column a change names, or null for an unknown kind (refused).</summary>
    static string? WalletColumn(string? kind) => kind switch
    {
        "coins" => "coins", "gems" => "gems", "food" => "food", "wood" => "wood", "stone" => "stone", _ => null,
    };

    static WalletRow ReadWallet(DbDataReader r) =>
        new(r.GetInt32(0), r.GetInt32(1), SeedFlag(r.GetValue(2)), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5));

    public WalletRow? GetWallet(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"SELECT {WalletCols} FROM players WHERE id = $id";
        SetParam(cmd, "$id", playerId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return ReadWallet(r);
    }

    /// <summary>One-time copy from the device save. Fails if this player already seeded.</summary>
    public (bool ok, WalletRow? wallet, string? error) Bootstrap(string playerId, int coins, int gems, int food = 0, int wood = 0, int stone = 0)
    {
        coins = Math.Max(0, coins);
        gems = Math.Max(0, gems);
        food = Math.Max(0, food); wood = Math.Max(0, wood); stone = Math.Max(0, stone);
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
                return (false, GetWallet(playerId), "already_seeded");   // the rolled-back transaction can't read any more
            }
        }

        using (var cmd = c.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO players (id, coins, gems, food, wood, stone, wallet_seeded, updated_utc)
                VALUES ($id, $coins, $gems, $food, $wood, $stone, 1, $utc)
                ON CONFLICT(id) DO UPDATE SET
                    coins = excluded.coins,
                    gems = excluded.gems,
                    food = excluded.food,
                    wood = excluded.wood,
                    stone = excluded.stone,
                    wallet_seeded = 1,
                    updated_utc = excluded.updated_utc
                WHERE players.wallet_seeded = 0;
                """;
            SetParam(cmd, "$id", playerId);
            SetParam(cmd, "$coins", coins);
            SetParam(cmd, "$gems", gems);
            SetParam(cmd, "$food", food);
            SetParam(cmd, "$wood", wood);
            SetParam(cmd, "$stone", stone);
            SetParam(cmd, "$utc", now);
            if (cmd.ExecuteNonQuery() == 0)
            {
                tx.Rollback();
                return (false, GetWallet(playerId), "already_seeded");   // the rolled-back transaction can't read any more
            }
        }

        tx.Commit();
        EnsureWorldCastleRow(playerId);
        log.LogInformation("Wallet bootstrapped for {PlayerId}: {Coins} coins, {Gems} gems", playerId, coins, gems);
        return (true, GetWallet(playerId), null);
    }

    public (bool ok, WalletRow? wallet) Spend(string playerId, string kind, int amount)
    {
        string? col = WalletColumn(kind);
        if (amount <= 0 || col == null) return (false, GetWallet(playerId));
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
        Track(playerId, Analytics.WalletCategory(kind), "spend", $"{kind}:-{amount}");
        return (true, GetWallet(playerId));
    }

    /// <summary>Takes Food, Wood, Stone and gems at once, all or nothing (a build or research cost, a speed-up).</summary>
    public (bool ok, WalletRow? wallet) SpendBundle(string playerId, int food, int wood, int stone, int gems)
    {
        food = Math.Max(0, food); wood = Math.Max(0, wood); stone = Math.Max(0, stone); gems = Math.Max(0, gems);
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            UPDATE players SET food = food - $f, wood = wood - $w, stone = stone - $s, gems = gems - $g, updated_utc = $utc
            WHERE id = $id AND wallet_seeded = 1 AND food >= $f AND wood >= $w AND stone >= $s AND gems >= $g;
            """;
        SetParam(cmd, "$f", food);
        SetParam(cmd, "$w", wood);
        SetParam(cmd, "$s", stone);
        SetParam(cmd, "$g", gems);
        SetParam(cmd, "$utc", DateTime.UtcNow.ToString("O"));
        SetParam(cmd, "$id", playerId);
        bool ok = cmd.ExecuteNonQuery() == 1;   // one statement: the row changes whole or not at all
        if (ok)
        {
            if (gems > 0) Track(playerId, Analytics.Currency, "spend", $"gems:-{gems}");
            foreach (var (k, n) in new[] { ("food", food), ("wood", wood), ("stone", stone) })
                if (n > 0) Track(playerId, Analytics.Resources, "spend", $"{k}:-{n}");
        }
        return (ok, GetWallet(playerId));
    }

    public WalletRow? Grant(string playerId, string kind, int amount)
    {
        string? col = WalletColumn(kind);
        if (amount <= 0 || col == null) return GetWallet(playerId);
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
        Track(playerId, Analytics.WalletCategory(kind), "earn", $"{kind}:+{amount}");
        return GetWallet(playerId);
    }

    static WalletRow? GetWalletInTx(DbConnection c, DbTransaction tx, string playerId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = $"SELECT {WalletCols} FROM players WHERE id = $id";
        SetParam(cmd, "$id", playerId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return ReadWallet(r);
    }

    public readonly record struct WalletRow(int Coins, int Gems, bool Seeded, int Food = 0, int Wood = 0, int Stone = 0);
}