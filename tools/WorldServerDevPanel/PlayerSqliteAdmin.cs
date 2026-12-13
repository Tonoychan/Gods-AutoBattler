using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Gods.WorldServerDevPanel;

/// <summary>Local SQLite helpers for dev panel (full file backup + wipe one player).</summary>
static class PlayerSqliteAdmin
{
    static readonly string[] PlayerTablesByPlayerId =
    [
        "shard_chat",
        "world_march",
        "hero_shards",
        "hero_progress",
        "hero_owned",
        "skill_shards",
        "skill_owned",
        "player_progress",
        "world_player_castle",
        "players",
    ];

    public static string ResolveSqlitePath(string worldServerDir)
    {
        string appsettings = Path.Combine(worldServerDir, "appsettings.json");
        if (!File.Exists(appsettings))
            return Path.GetFullPath(Path.Combine(worldServerDir, "data", "game.db"));

        using var doc = JsonDocument.Parse(File.ReadAllText(appsettings));
        string provider = doc.RootElement.GetProperty("Database").TryGetProperty("Provider", out var p)
            ? p.GetString() ?? "Sqlite"
            : "Sqlite";
        if (!provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Dev panel player backup/delete supports SQLite only. Your appsettings uses: " + provider);

        string rel = "data/game.db";
        if (doc.RootElement.GetProperty("Database").TryGetProperty("Path", out var pathEl))
            rel = pathEl.GetString() ?? rel;
        return Path.GetFullPath(Path.Combine(worldServerDir, rel));
    }

    public static string BackupsDirectory(string worldServerDir) =>
        Path.Combine(Path.GetDirectoryName(ResolveSqlitePath(worldServerDir))!, "backups");

    public static string BackupDatabaseFile(string worldServerDir)
    {
        string db = ResolveSqlitePath(worldServerDir);
        if (!File.Exists(db))
            throw new FileNotFoundException("Database file not found. Start the server once to create it.", db);

        string destDir = BackupsDirectory(worldServerDir);
        Directory.CreateDirectory(destDir);
        string name = $"game_{DateTime.Now:yyyyMMdd_HHmmss}.db";
        string dest = Path.Combine(destDir, name);
        File.Copy(db, dest, overwrite: false);
        return dest;
    }

    public static IReadOnlyList<string> ListPlayerIds(string worldServerDir)
    {
        string db = ResolveSqlitePath(worldServerDir);
        if (!File.Exists(db)) return [];

        var ids = new List<string>();
        using var conn = Open(db);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id FROM players ORDER BY id";
        using var r = cmd.ExecuteReader();
        while (r.Read()) ids.Add(r.GetString(0));
        return ids;
    }

    public static int DeletePlayer(string worldServerDir, string playerId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
            throw new ArgumentException("Player id is required.");

        playerId = playerId.Trim();
        string db = ResolveSqlitePath(worldServerDir);
        if (!File.Exists(db))
            throw new FileNotFoundException("Database file not found.", db);

        int total = 0;
        using var conn = Open(db);
        using var tx = conn.BeginTransaction();
        foreach (var table in PlayerTablesByPlayerId)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = table == "players"
                ? "DELETE FROM players WHERE id = $id"
                : "DELETE FROM " + table + " WHERE player_id = $id";
            cmd.Parameters.AddWithValue("$id", playerId);
            try
            {
                total += cmd.ExecuteNonQuery();
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 1 && ex.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase))
            {
                // older db before a slice
            }
        }
        tx.Commit();
        return total;
    }

    public static int WipeAllPlayerData(string worldServerDir)
    {
        string db = ResolveSqlitePath(worldServerDir);
        if (!File.Exists(db))
            throw new FileNotFoundException("Database file not found.", db);

        int total = 0;
        using var conn = Open(db);
        using var tx = conn.BeginTransaction();
        foreach (var table in PlayerTablesByPlayerId)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM " + table;
            try
            {
                total += cmd.ExecuteNonQuery();
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 1 && ex.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase))
            {
            }
        }
        tx.Commit();
        return total;
    }

    static SqliteConnection Open(string path)
    {
        var conn = new SqliteConnection("Data Source=" + path);
        conn.Open();
        return conn;
    }
}