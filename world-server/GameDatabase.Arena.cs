using System.Data.Common;

/// <summary>The server Arena's state (ArenaService): one JSON per kingdom season and one per player.</summary>
partial class GameDatabase
{
    void InitArenaSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS arena_state (state_key TEXT NOT NULL PRIMARY KEY, json TEXT NOT NULL);";
        cmd.ExecuteNonQuery();
    }

    public string? ArenaGet(string key) => EventQuery("SELECT json FROM arena_state WHERE state_key = $k", r => r.GetString(0), ("$k", key)).FirstOrDefault();

    public void ArenaPut(string key, string json) => EventExec("""
        INSERT INTO arena_state (state_key, json) VALUES ($k, $j)
        ON CONFLICT (state_key) DO UPDATE SET json = excluded.json
        """, ("$k", key), ("$j", json));
}
