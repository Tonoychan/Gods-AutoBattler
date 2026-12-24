using System.Data.Common;

/// <summary>The Store and Deals per player (StoreService.cs): one JSON each.</summary>
partial class GameDatabase
{
    void InitStoreSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS store_state (player_id TEXT NOT NULL PRIMARY KEY, json TEXT NOT NULL);";
        cmd.ExecuteNonQuery();
    }

    public string? StoreGet(string playerId) => EventQuery("SELECT json FROM store_state WHERE player_id = $p", r => r.GetString(0), ("$p", playerId)).FirstOrDefault();

    public void StorePut(string playerId, string json) => EventExec("""
        INSERT INTO store_state (player_id, json) VALUES ($p, $j)
        ON CONFLICT (player_id) DO UPDATE SET json = excluded.json
        """, ("$p", playerId), ("$j", json));
}
