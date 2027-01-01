using System.Data.Common;

/// <summary>Rewards the server decides (Docs/ServerRewards.md): each one is paid once, by its source and key.</summary>
partial class GameDatabase
{
    void InitRewardSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS reward_claim (
                player_id TEXT NOT NULL,
                source TEXT NOT NULL,
                claim_key TEXT NOT NULL,
                created_utc TEXT NOT NULL,
                PRIMARY KEY (player_id, source, claim_key)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    /// <summary>Marks a reward as paid; false when it already was (a second claim, or two at once: only one wins).</summary>
    public bool TryClaim(string playerId, string source, string key)
    {
        bool paid = EventExec(InsertOrIgnore("reward_claim", "player_id, source, claim_key, created_utc", "$p, $s, $k, $t"),
            ("$p", playerId), ("$s", source), ("$k", key), ("$t", DateTime.UtcNow.ToString("O"))) == 1;
        if (paid) LogEvent(playerId, "reward", source + ":" + key);
        return paid;
    }

    /// <summary>Takes a claim back when the reward couldn't be paid after all.</summary>
    public void Unclaim(string playerId, string source, string key) =>
        EventExec("DELETE FROM reward_claim WHERE player_id = $p AND source = $s AND claim_key = $k", ("$p", playerId), ("$s", source), ("$k", key));

    /// <summary>The keys of a source claimed so far that start with prefix (e.g. this month's sign-in days).</summary>
    public List<string> Claimed(string playerId, string source, string prefix) =>
        EventQuery("SELECT claim_key FROM reward_claim WHERE player_id = $p AND source = $s AND claim_key LIKE $k ORDER BY claim_key",
            r => r.GetString(0), ("$p", playerId), ("$s", source), ("$k", prefix + "%"));
}
