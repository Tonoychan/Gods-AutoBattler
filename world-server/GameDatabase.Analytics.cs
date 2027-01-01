using System.Collections.Concurrent;
using System.Data.Common;

/// <summary>
/// Server event log (Docs/RetentionPlan.md step 1): which days each player used the game (D1/D7 retention, daily
/// actives) and key facts only the server can vouch for (fights, summons, gems, purchases, rewards). Device-side
/// analytics (Firebase) covers the rest; these numbers can't be faked by a modified game.
/// </summary>
partial class GameDatabase
{
    void InitAnalyticsSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = $$"""
            CREATE TABLE IF NOT EXISTS player_day (
                player_id TEXT NOT NULL,
                day TEXT NOT NULL,
                PRIMARY KEY (player_id, day)
            );
            CREATE INDEX IF NOT EXISTS idx_player_day_day ON player_day(day);
            CREATE TABLE IF NOT EXISTS player_event (
                id {{(provider == GameDbProvider.Postgres ? "BIGSERIAL PRIMARY KEY" : "INTEGER PRIMARY KEY AUTOINCREMENT")}},
                player_id TEXT NOT NULL,
                kind TEXT NOT NULL,
                data TEXT NOT NULL DEFAULT '',
                created_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_player_event_kind ON player_event(kind, created_utc);
            """;
        cmd.ExecuteNonQuery();
    }

    static string Day(DateTime utc) => utc.ToString("yyyyMMdd");

    readonly ConcurrentDictionary<string, string> seenToday = new();

    /// <summary>Notes that the player used the game today (UTC day); one write per player per day.</summary>
    public void MarkSeen(string playerId, DateTime nowUtc)
    {
        string day = Day(nowUtc);
        if (seenToday.TryGetValue(playerId, out var had) && had == day) return;
        EventExec(InsertOrIgnore("player_day", "player_id, day", "$p, $d"), ("$p", playerId), ("$d", day));
        seenToday[playerId] = day;
    }

    /// <summary>One server-side analytics event (short kind, small data string).</summary>
    public void LogEvent(string playerId, string kind, string data = "")
    {
        try
        {
            EventExec("INSERT INTO player_event (player_id, kind, data, created_utc) VALUES ($p, $k, $d, $t)",
                ("$p", playerId), ("$k", kind), ("$d", data.Length > 200 ? data[..200] : data), ("$t", DateTime.UtcNow.ToString("O")));
        }
        catch (Exception) { }   // analytics never breaks a request
    }

    public sealed record RetentionRow(string day, int newPlayers, int d1, int d3, int d7, int active);

    /// <summary>For each of the last <paramref name="days"/> UTC days: players first seen that day, how many came back
    /// 1, 3 and 7 days later, and how many were active that day.</summary>
    public List<RetentionRow> Retention(DateTime nowUtc, int days)
    {
        var seen = EventQuery("SELECT player_id, day FROM player_day", r => (id: r.GetString(0), day: r.GetString(1)));
        var byPlayer = seen.GroupBy(x => x.id).ToDictionary(g => g.Key, g => g.Select(x => x.day).ToHashSet());
        var first = byPlayer.ToDictionary(kv => kv.Key, kv => kv.Value.Min()!);
        var rows = new List<RetentionRow>();
        for (int i = days - 1; i >= 0; i--)
        {
            var date = nowUtc.Date.AddDays(-i);
            string d = Day(date);
            var cohort = first.Where(kv => kv.Value == d).Select(kv => kv.Key).ToList();
            int Back(int n) => cohort.Count(p => byPlayer[p].Contains(Day(date.AddDays(n))));
            rows.Add(new RetentionRow(d, cohort.Count, Back(1), Back(3), Back(7), byPlayer.Count(kv => kv.Value.Contains(d))));
        }
        return rows;
    }

    /// <summary>Event counts by kind since a time (the admin tool's totals).</summary>
    public sealed record EconomyRow(string currency, string source, long earned, long spent, int events);

    /// <summary>Every currency's sources and sinks since then, from the earn / spend events (Analytics.cs): "coins:+100
    /// @/quests/chest" counts 100 coins earned from /quests/chest. Shards are summed over all heroes (or skills).</summary>
    public List<EconomyRow> Economy(DateTime sinceUtc)
    {
        var rows = EventQuery("SELECT kind, data FROM player_event WHERE created_utc >= $s AND kind IN ('earn', 'spend')",
            r => (kind: r.GetString(0), data: r.GetString(1)), ("$s", sinceUtc.ToString("O")));
        var sums = new Dictionary<(string, string), (long earned, long spent, int n)>();
        foreach (var (kind, data) in rows)
        {
            int at = data.IndexOf(" @", StringComparison.Ordinal);
            string body = at >= 0 ? data[..at] : data, source = at >= 0 ? data[(at + 2)..] : "(background)";
            var parts = body.Split(':');
            string currency = parts[0];
            var num = parts.Select(p => p.Length > 1 && (p[0] == '+' || p[0] == '-') && long.TryParse(p[1..], out long v) ? v : -1).FirstOrDefault(v => v >= 0, -1);
            if (num < 0) continue;
            var key = (currency, source);
            sums.TryGetValue(key, out var s);
            sums[key] = kind == "earn" ? (s.earned + num, s.spent, s.n + 1) : (s.earned, s.spent + num, s.n + 1);
        }
        return sums.OrderBy(kv => kv.Key.Item1).ThenByDescending(kv => kv.Value.earned + kv.Value.spent)
            .Select(kv => new EconomyRow(kv.Key.Item1, kv.Key.Item2, kv.Value.earned, kv.Value.spent, kv.Value.n)).ToList();
    }

    public List<(string kind, int count, int players)> EventCounts(DateTime sinceUtc) =>
        EventQuery("SELECT kind, COUNT(*), COUNT(DISTINCT player_id) FROM player_event WHERE created_utc >= $s GROUP BY kind ORDER BY COUNT(*) DESC",
            r => (r.GetString(0), Convert.ToInt32(r.GetValue(1)), Convert.ToInt32(r.GetValue(2))), ("$s", sinceUtc.ToString("O")));
}
