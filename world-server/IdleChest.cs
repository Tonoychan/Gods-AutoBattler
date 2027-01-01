using System.Data.Common;

/// <summary>
/// The idle chest (Docs/RetentionPlan.md step 2): loot fills while the player is away, faster the further they are in
/// the campaign, up to a cap (8 hours), so there is a reason to come back 2-3 times a day. The server decides and pays:
/// one claim per fill (the reward ledger), numbers from the blueprint's "idle" section.
/// </summary>
sealed class IdleChest
{
    readonly GameDatabase db;
    public IdleChest(GameDatabase db) => this.db = db;

    static float Cfg(string field, float fallback) => Blueprint.Raw("idle", field) ?? fallback;
    public static float CapHours => Math.Max(1f, Cfg("capHours", 8f));

    public sealed record IdleState(double hours, double capHours, bool full, Dictionary<string, int> rewards, string since);

    /// <summary>How full the chest is now (starts the clock the first time it is asked).</summary>
    public IdleState State(string playerId, DateTime nowUtc)
    {
        var since = db.IdleSince(playerId) ?? db.StartIdle(playerId, nowUtc);
        double hours = Math.Clamp((nowUtc - since).TotalHours, 0, CapHours);
        return new IdleState(Math.Round(hours, 3), CapHours, hours >= CapHours, Rewards(playerId, hours), since.ToString("O"));
    }

    /// <summary>Everything in the chest per hour, for the player's campaign progress.</summary>
    Dictionary<string, int> Rewards(string playerId, double hours)
    {
        int stage = Math.Max(0, (db.GetProgress(playerId)?.HighestCleared ?? -1) + 1);
        int Amount(string kind, float baseRate, float perStage) =>
            (int)Math.Floor(hours * (Cfg(kind + "PerHour", baseRate) + Cfg(kind + "PerHourPerStage", perStage) * stage));
        var r = new Dictionary<string, int>
        {
            ["coins"] = Amount("coins", 60, 8),
            ["food"] = Amount("food", 30, 4),
            ["wood"] = Amount("wood", 30, 4),
            ["stone"] = Amount("stone", 30, 4),
            ["gems"] = (int)Math.Floor(hours * Cfg("gemsPerHour", 0.5f)),
        };
        foreach (var k in r.Where(kv => kv.Value <= 0).Select(kv => kv.Key).ToList()) r.Remove(k);
        return r;
    }

    /// <summary>Pays what is in the chest and starts it filling again. Errors: too_soon (under a minute), claimed.</summary>
    public (IdleState? paid, GameDatabase.WalletRow? wallet, string? error) Claim(string playerId, DateTime nowUtc)
    {
        var state = State(playerId, nowUtc);
        if (state.hours < 1.0 / 60) return (null, null, "too_soon");
        if (!db.TryClaim(playerId, "idle", state.since)) return (null, null, "claimed");   // one claim per fill, even two at once
        GameDatabase.WalletRow? wallet = null;
        foreach (var (kind, amount) in state.rewards) wallet = db.Grant(playerId, kind, amount);
        db.StartIdle(playerId, nowUtc);
        db.LogEvent(playerId, "idle_claim", $"{state.hours:0.0}h");
        QuestRewards.Count(db, playerId, QuestRewards.Idle);   // the daily "open the idle chest"
        return (state, wallet ?? db.GetWallet(playerId), null);
    }
}

partial class GameDatabase
{
    void InitIdleSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS idle_chest (player_id TEXT NOT NULL PRIMARY KEY, since_utc TEXT NOT NULL);";
        cmd.ExecuteNonQuery();
    }

    public DateTime? IdleSince(string playerId) =>
        EventQuery("SELECT since_utc FROM idle_chest WHERE player_id = $p", r => r.GetString(0), ("$p", playerId)).FirstOrDefault() is { } s
            ? DateTime.Parse(s, null, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime() : null;

    public DateTime StartIdle(string playerId, DateTime nowUtc)
    {
        EventExec(provider == GameDbProvider.Postgres
                ? "INSERT INTO idle_chest (player_id, since_utc) VALUES ($p, $t) ON CONFLICT (player_id) DO UPDATE SET since_utc = excluded.since_utc"
                : "INSERT OR REPLACE INTO idle_chest (player_id, since_utc) VALUES ($p, $t)",
            ("$p", playerId), ("$t", nowUtc.ToString("O")));
        return nowUtc;
    }
}
