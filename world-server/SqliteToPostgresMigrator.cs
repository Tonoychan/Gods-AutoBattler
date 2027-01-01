using System.Data.Common;
using Microsoft.Data.Sqlite;
using Npgsql;

/// <summary>One-off copy of step-4 save tables from SQLite file into PostgreSQL (step 5.2).</summary>
static class SqliteToPostgresMigrator
{
    static readonly string[] TableOrder =
    [
        "players",
        "hero_owned",
        "hero_shards",
        "hero_progress",
        "skill_owned",
        "skill_shards",
        "player_progress",
        "world_player_castle",
        "world_march",
        "world_map_castle",
        "world_map_site",
        "world_map_building",
        "world_map_boss",
        "shard_chat",
        "private_chat",
        "player_day",
        "player_event",
        "idle_chest",
    ];

    public static int Run(IConfiguration config)
    {
        string sqlitePath = Path.GetFullPath(config["Database:Path"] ?? "data/game.db");
        string pg = config.GetConnectionString("Game")
            ?? config["Database:ConnectionString"]
            ?? throw new InvalidOperationException("Set ConnectionStrings:Game for the Postgres target.");

        if (!File.Exists(sqlitePath))
            throw new FileNotFoundException("SQLite source not found", sqlitePath);

        using var src = new SqliteConnection($"Data Source={sqlitePath}");
        src.Open();
        using var dst = new NpgsqlConnection(pg);
        dst.Open();

        var pgConfig = new ConfigurationBuilder()
            .AddConfiguration(config)
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "Postgres",
                ["ConnectionStrings:Game"] = pg,
            })
            .Build();
        _ = new GameDatabase(pgConfig, Microsoft.Extensions.Logging.Abstractions.NullLogger<GameDatabase>.Instance);

        int rows = 0;
        foreach (var table in TableOrder)
        {
            if (!SqliteTableExists(src, table)) continue;
            Truncate(dst, table);
            rows += CopyTable(src, dst, table);
        }

        Console.WriteLine($"Migrated {rows} rows into Postgres ({TableOrder.Length} tables scanned).");
        return rows;
    }

    static bool SqliteTableExists(SqliteConnection c, string table)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = $n";
        cmd.Parameters.AddWithValue("$n", table);
        return cmd.ExecuteScalar() != null;
    }

    static void Truncate(NpgsqlConnection c, string table)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"TRUNCATE TABLE {table} CASCADE";
        try { cmd.ExecuteNonQuery(); }
        catch (PostgresException e) when (e.SqlState == "42P01") { /* table missing until first server start */ }
    }

    static int CopyTable(SqliteConnection src, NpgsqlConnection dst, string table)
    {
        using var read = src.CreateCommand();
        read.CommandText = $"SELECT * FROM {table}";
        using var r = read.ExecuteReader();
        int n = 0;
        var cols = Enumerable.Range(0, r.FieldCount).Select(r.GetName).ToArray();
        string colList = string.Join(", ", cols);
        string paramList = string.Join(", ", cols.Select(c => "@" + c));
        while (r.Read())
        {
            using var ins = dst.CreateCommand();
            ins.CommandText = $"INSERT INTO {table} ({colList}) VALUES ({paramList}) ON CONFLICT DO NOTHING";
            for (int i = 0; i < cols.Length; i++)
            {
                var p = ins.CreateParameter();
                p.ParameterName = "@" + cols[i];
                p.Value = r.IsDBNull(i) ? DBNull.Value : r.GetValue(i);
                ins.Parameters.Add(p);
            }
            ins.ExecuteNonQuery();
            n++;
        }
        if (n > 0) Console.WriteLine($"  {table}: {n} rows");
        return n;
    }
}