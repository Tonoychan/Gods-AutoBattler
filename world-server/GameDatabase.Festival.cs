using System.Data.Common;

/// <summary>The summon festival (SummonFestival.cs): summons since the last festival hero, kept from one festival to the next.</summary>
partial class GameDatabase
{
    void InitFestivalSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS festival_count (player_id TEXT NOT NULL PRIMARY KEY, summons INTEGER NOT NULL);";
        cmd.ExecuteNonQuery();
    }

    public int FestivalCount(string playerId) => EventQuery("SELECT summons FROM festival_count WHERE player_id = $p", r => r.GetInt32(0), ("$p", playerId)).FirstOrDefault();
    public void SetFestivalCount(string playerId, int summons) => EventExec("""
        INSERT INTO festival_count (player_id, summons) VALUES ($p, $n)
        ON CONFLICT (player_id) DO UPDATE SET summons = excluded.summons
        """, ("$p", playerId), ("$n", summons));
}
