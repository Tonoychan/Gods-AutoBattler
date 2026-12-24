using System.Data.Common;

/// <summary>Daily and weekly quest counters (QuestRewards.cs): how often the player did each kind of thing in a period.</summary>
partial class GameDatabase
{
    void InitQuestSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS quest_count (
                player_id TEXT NOT NULL,
                period TEXT NOT NULL,
                kind TEXT NOT NULL,
                count INTEGER NOT NULL,
                PRIMARY KEY (player_id, period, kind)
            );
            """;
        cmd.ExecuteNonQuery();
        // the device's offset from UTC, last told: a period turns at the player's midnight, also for counts the server makes alone
        if (provider != GameDbProvider.Postgres && ColumnExists(c, "players", "tz_minutes")) return;
        using var alter = c.CreateCommand();
        alter.CommandText = "ALTER TABLE players ADD COLUMN " + (provider == GameDbProvider.Postgres ? "IF NOT EXISTS " : "") + "tz_minutes INTEGER NOT NULL DEFAULT 0";
        alter.ExecuteNonQuery();
    }

    public int QuestTz(string playerId) =>
        EventQuery("SELECT tz_minutes FROM players WHERE id = $p", r => r.GetInt32(0), ("$p", playerId)).FirstOrDefault();

    public void SetQuestTz(string playerId, int minutes) =>
        EventExec("UPDATE players SET tz_minutes = $t WHERE id = $p AND tz_minutes <> $t", ("$p", playerId), ("$t", minutes));

    public void AddQuestCount(string playerId, string period, string kind, int n) => EventExec("""
        INSERT INTO quest_count (player_id, period, kind, count) VALUES ($p, $d, $k, $n)
        ON CONFLICT (player_id, period, kind) DO UPDATE SET count = MIN(quest_count.count + excluded.count, 1000000000)
        """.Replace("MIN(", provider == GameDbProvider.Postgres ? "LEAST(" : "MIN("), ("$p", playerId), ("$d", period), ("$k", kind), ("$n", n));

    public List<(string kind, int count)> QuestCounts(string playerId, string period) =>
        EventQuery("SELECT kind, count FROM quest_count WHERE player_id = $p AND period = $d", r => (r.GetString(0), r.GetInt32(1)), ("$p", playerId), ("$d", period));

    /// <summary>Forgets the player's counts of periods before these (keys sort by date: "d20261224", "w20261221").</summary>
    public void DropOldQuestCounts(string playerId, string daily, string weekly) =>
        EventExec("DELETE FROM quest_count WHERE player_id = $p AND ((period LIKE 'd%' AND period < $d) OR (period LIKE 'w%' AND period < $w))",
            ("$p", playerId), ("$d", daily), ("$w", weekly));
}
