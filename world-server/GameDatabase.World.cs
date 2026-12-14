using System.Data.Common;

partial class GameDatabase
{
    void InitWorldSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS world_player_castle (
                player_id TEXT NOT NULL PRIMARY KEY,
                shard_id TEXT NOT NULL DEFAULT 'dev-1',
                honor INTEGER NOT NULL DEFAULT 0,
                defence_points INTEGER NOT NULL DEFAULT 0,
                x INTEGER NOT NULL DEFAULT -1,
                y INTEGER NOT NULL DEFAULT -1,
                last_sim_utc TEXT,
                updated_utc TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public WorldCastleRow? GetWorldCastle(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT shard_id, honor, defence_points, x, y
            FROM world_player_castle WHERE player_id = $id
            """;
        SetParam(cmd, "$id", playerId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new WorldCastleRow(r.GetString(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4));
    }

    public void EnsureWorldCastleRow(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = provider == GameDbProvider.Postgres
            ? """
              INSERT INTO world_player_castle (player_id, updated_utc)
              VALUES ($id, $utc)
              ON CONFLICT (player_id) DO NOTHING
              """
            : """
              INSERT OR IGNORE INTO world_player_castle (player_id, updated_utc)
              VALUES ($id, $utc)
              """;
        SetParam(cmd, "$id", playerId);
        SetParam(cmd, "$utc", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Row ids of one shard's map table. table/idColumn are compile-time names from WorldMapService, never input.</summary>
    public List<string> ListMapIds(string table, string idColumn, string shardId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"SELECT {idColumn} FROM {table} WHERE shard_id = $sh";
        SetParam(cmd, "$sh", shardId);
        using var r = cmd.ExecuteReader();
        var ids = new List<string>();
        while (r.Read()) ids.Add(r.GetString(0));
        return ids;
    }

    public List<(int x, int y)> ListPlayerCastlePositions()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT x, y FROM world_player_castle WHERE x >= 0 AND y >= 0";
        using var r = cmd.ExecuteReader();
        var list = new List<(int, int)>();
        while (r.Read()) list.Add((r.GetInt32(0), r.GetInt32(1)));
        return list;
    }

    public readonly record struct WorldCastleRow(string ShardId, int Honor, int DefencePoints, int X, int Y);
}