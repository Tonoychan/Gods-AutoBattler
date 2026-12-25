using System.Data.Common;

/// <summary>What events store (Docs/Events.md F4): boards with a score per player, what was claimed on them, and what the
/// game itself reported today. A board key is an event run plus its part ("power_surge@202612210000#d2").</summary>
partial class GameDatabase
{
    void InitEventSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS event_board (
                board_key TEXT NOT NULL PRIMARY KEY,
                ends_utc TEXT NOT NULL,
                settled INTEGER NOT NULL DEFAULT 0,
                pays_json TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS event_score (
                board_key TEXT NOT NULL,
                owner_id TEXT NOT NULL,
                score INTEGER NOT NULL,
                updated_utc TEXT NOT NULL,
                PRIMARY KEY (board_key, owner_id)
            );
            CREATE TABLE IF NOT EXISTS event_claim (
                board_key TEXT NOT NULL,
                owner_id TEXT NOT NULL,
                claim TEXT NOT NULL,
                PRIMARY KEY (board_key, owner_id, claim)
            );
            CREATE TABLE IF NOT EXISTS activity_day (
                player_id TEXT NOT NULL,
                day TEXT NOT NULL,
                kind TEXT NOT NULL,
                amount INTEGER NOT NULL,
                PRIMARY KEY (player_id, day, kind)
            );
            CREATE TABLE IF NOT EXISTS event_mail (
                id TEXT NOT NULL PRIMARY KEY,
                player_id TEXT NOT NULL,
                title TEXT NOT NULL,
                body TEXT NOT NULL,
                rewards_json TEXT NOT NULL,
                created_utc TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS event_note (
                id TEXT NOT NULL PRIMARY KEY,
                run_key TEXT NOT NULL,
                player_id TEXT NOT NULL,
                text TEXT NOT NULL,
                points INTEGER NOT NULL,
                created_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_event_note_player ON event_note(player_id, run_key);
            CREATE TABLE IF NOT EXISTS new_player (
                player_id TEXT NOT NULL PRIMARY KEY,
                start_utc TEXT NOT NULL,
                closed INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS kingdom_goal (
                run_key TEXT NOT NULL PRIMARY KEY,
                ends_utc TEXT NOT NULL,
                goal BIGINT NOT NULL,
                pays_json TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_event_mail_player ON event_mail(player_id);
            """;
        cmd.ExecuteNonQuery();
        foreach (var col in new[] { "event_tokens INTEGER NOT NULL DEFAULT 0", "tokens_week TEXT NOT NULL DEFAULT ''" })
        {
            if (provider != GameDbProvider.Postgres && ColumnExists(c, "players", col.Split(' ')[0])) continue;
            using var alter = c.CreateCommand();
            alter.CommandText = "ALTER TABLE players ADD COLUMN " + (provider == GameDbProvider.Postgres ? "IF NOT EXISTS " : "") + col;
            alter.ExecuteNonQuery();
        }
        // held = 1: the prize is in the letter, not yet in the account; the player claims it (/events/mail/claim)
        if (provider == GameDbProvider.Postgres || !ColumnExists(c, "event_mail", "held"))
        {
            using var alter = c.CreateCommand();
            alter.CommandText = "ALTER TABLE event_mail ADD COLUMN " + (provider == GameDbProvider.Postgres ? "IF NOT EXISTS " : "") + "held INTEGER NOT NULL DEFAULT 0";
            alter.ExecuteNonQuery();
        }
    }

    /// <summary>What the whole kingdom must reach in a run (LiftGovardhan.cs); the first to set it wins.</summary>
    public void PutKingdomGoal(string key, DateTime ends, long goal, string paysJson) => EventExec(
        InsertOrIgnore("kingdom_goal", "run_key, ends_utc, goal, pays_json", "$k, $e, $g, $p"), ("$k", key), ("$e", ends.ToString("O")), ("$g", goal), ("$p", paysJson));

    public (long goal, string paysJson)? KingdomGoal(string key)
    {
        var r = EventQuery("SELECT goal, pays_json FROM kingdom_goal WHERE run_key = $k", r => (r.GetInt64(0), r.GetString(1)), ("$k", key));
        return r.Count > 0 ? r[0] : null;
    }

    /// <summary>The goals that run or ended after a time.</summary>
    public List<(string key, long goal, string paysJson)> KingdomGoals(DateTime endedAfter) => EventQuery(
        $"SELECT run_key, goal, pays_json FROM kingdom_goal WHERE ends_utc > $e AND {Kingdom.Owns("run_key")} ORDER BY ends_utc", r => (r.GetString(0), r.GetInt64(1), r.GetString(2)), ("$e", endedAfter.ToString("O")));

    /// <summary>Development: the run's boards are over now.</summary>
    public void EndEventBoards(string runKey, DateTime now) =>
        EventExec("UPDATE event_board SET ends_utc = $n WHERE settled = 0 AND ends_utc > $n AND board_key LIKE $k", ("$n", now.ToString("O")), ("$k", runKey + "%"));

    /// <summary>Development: forgets what counts today of a kind.</summary>
    public void ForgetActivity(string playerId, string kind, DateTime now) =>
        EventExec("DELETE FROM activity_day WHERE player_id = $p AND kind = $k AND day = $d", ("$p", playerId), ("$k", kind), ("$d", now.ToString("yyyyMMdd")));

    /// <summary>Development: the player's part in every event, the made-up players and the kingdom's meters. First 7 days stay.</summary>
    public void ForgetEvents(string playerId, string rivals)
    {
        foreach (string table in new[] { "event_claim", "event_score" })
            EventExec($"DELETE FROM {table} WHERE (owner_id = $p AND board_key NOT LIKE 'new_player%') OR owner_id LIKE $r", ("$p", playerId), ("$r", rivals + "%"));
        EventExec("DELETE FROM activity_day WHERE player_id = $p", ("$p", playerId));
        EventExec("DELETE FROM kingdom_goal");
        EventExec("DELETE FROM event_note WHERE player_id = $p", ("$p", playerId));
        EventExec("DELETE FROM alliance_tie WHERE player_id = $p AND activity LIKE '%@%'", ("$p", playerId));   // the runs' keys
    }

    /// <summary>A line of what gave the player points in a run.</summary>
    public void AddEventNote(string runKey, string playerId, string text, int points, DateTime now) => EventExec(
        "INSERT INTO event_note (id, run_key, player_id, text, points, created_utc) VALUES ($i, $r, $p, $t, $n, $c)",
        ("$i", Guid.NewGuid().ToString("N")), ("$r", runKey), ("$p", playerId), ("$t", text), ("$n", points), ("$c", now.ToString("O")));

    /// <summary>The newest first.</summary>
    public List<(string text, int points)> EventNotes(string runKey, string playerId, int limit) => EventQuery(
        $"SELECT text, points FROM event_note WHERE player_id = $p AND run_key = $r ORDER BY created_utc DESC LIMIT {limit}", r => (r.GetString(0), r.GetInt32(1)), ("$p", playerId), ("$r", runKey));

    /// <summary>All scores of a board together.</summary>
    // shortcut: added up on every ask; keep a running total when a board has tens of thousands of players
    public long EventTotal(string key) =>
        EventQuery("SELECT COALESCE(SUM(score), 0) FROM event_score WHERE board_key = $k", r => Convert.ToInt64(r.GetValue(0)), ("$k", key))[0];

    /// <summary>The kingdom's players whose account changed since then.</summary>
    public int ActivePlayers(DateTime since) =>
        EventQuery("SELECT COUNT(*) FROM players WHERE updated_utc >= $s AND id IN (SELECT player_id FROM world_player_castle WHERE shard_id = $k)", r => Convert.ToInt32(r.GetValue(0)), ("$s", since.ToString("O")), ("$k", Kingdom.Id))[0];

    /// <summary>The player's first seven days (NewPlayer.cs), or null when they never started.</summary>
    public (DateTime start, bool closed)? NewPlayerRun(string playerId)
    {
        var r = EventQuery("SELECT start_utc, closed FROM new_player WHERE player_id = $p",
            r => (DateTime.Parse(r.GetString(0), null, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime(), SeedFlag(r.GetValue(1))), ("$p", playerId));
        return r.Count > 0 ? r[0] : null;
    }

    /// <summary>Starts them, or (debug) moves their start.</summary>
    public void StartNewPlayer(string playerId, DateTime start) => EventExec(
        "INSERT INTO new_player (player_id, start_utc) VALUES ($p, $s) ON CONFLICT (player_id) DO UPDATE SET start_utc = excluded.start_utc", ("$p", playerId), ("$s", start.ToString("O")));

    public void CloseNewPlayer(string playerId) => EventExec("UPDATE new_player SET closed = 1 WHERE player_id = $p", ("$p", playerId));

    public void ForgetNewPlayer(string playerId, string claims)
    {
        EventExec("DELETE FROM new_player WHERE player_id = $p", ("$p", playerId));
        EventExec("DELETE FROM event_claim WHERE owner_id = $p AND board_key = $k", ("$p", playerId), ("$k", claims));
        EventExec("DELETE FROM event_score WHERE owner_id = $p AND board_key LIKE $k", ("$p", playerId), ("$k", claims + "#%"));
    }

    public int EventTokens(string playerId) =>
        EventQuery("SELECT event_tokens FROM players WHERE id = $p", r => r.GetInt32(0), ("$p", playerId)).FirstOrDefault();

    /// <summary>Tokens kept from another week than this one: taken away and returned (0 = none). The last to change the row wins once.</summary>
    public int TakeOldTokens(string playerId, string week)
    {
        var had = EventQuery("SELECT event_tokens, tokens_week FROM players WHERE id = $p", r => (n: r.GetInt32(0), week: r.GetString(1)), ("$p", playerId)).FirstOrDefault();
        if (had.n <= 0 || had.week == week) return 0;
        return EventExec("UPDATE players SET event_tokens = 0, tokens_week = $w WHERE id = $p AND event_tokens = $n AND tokens_week = $o",
            ("$w", week), ("$p", playerId), ("$n", had.n), ("$o", had.week)) == 1 ? had.n : 0;
    }

    public bool AddEventTokens(string playerId, int amount, string week) => amount > 0 && EventExec(
        "UPDATE players SET event_tokens = event_tokens + $a, tokens_week = $w WHERE id = $p", ("$a", amount), ("$w", week), ("$p", playerId)) == 1;

    public bool SpendEventTokens(string playerId, int amount) => amount > 0 && EventExec(
        "UPDATE players SET event_tokens = event_tokens - $a WHERE id = $p AND event_tokens >= $a", ("$a", amount), ("$p", playerId)) == 1;

    int EventExec(string sql, params (string name, object? value)[] args)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args) SetParam(cmd, name, value);
        return cmd.ExecuteNonQuery();
    }

    List<T> EventQuery<T>(string sql, Func<DbDataReader, T> read, params (string name, object? value)[] args)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args) SetParam(cmd, name, value);
        using var r = cmd.ExecuteReader();
        var list = new List<T>();
        while (r.Read()) list.Add(read(r));
        return list;
    }

    /// <summary>Makes the board, or brings what it pays and when it ends up to date while it isn't settled.</summary>
    public void PutEventBoard(string key, DateTime ends, string paysJson) => EventExec("""
        INSERT INTO event_board (board_key, ends_utc, pays_json) VALUES ($k, $e, $p)
        ON CONFLICT (board_key) DO UPDATE SET ends_utc = excluded.ends_utc, pays_json = excluded.pays_json WHERE event_board.settled = 0
        """, ("$k", key), ("$e", ends.ToString("O")), ("$p", paysJson));

    public List<(string key, string paysJson)> EndedEventBoards(DateTime now) => EventQuery(
        $"SELECT board_key, pays_json FROM event_board WHERE settled = 0 AND ends_utc <= $n AND {Kingdom.Owns("board_key")}", r => (r.GetString(0), r.GetString(1)), ("$n", now.ToString("O")));

    public void SettleEventBoard(string key) => EventExec("UPDATE event_board SET settled = 1 WHERE board_key = $k", ("$k", key));

    public void AddEventScore(string key, string ownerId, long points, DateTime now) => EventExec("""
        INSERT INTO event_score (board_key, owner_id, score, updated_utc) VALUES ($k, $o, $s, $u)
        ON CONFLICT (board_key, owner_id) DO UPDATE SET score = event_score.score + excluded.score, updated_utc = excluded.updated_utc
        """, ("$k", key), ("$o", ownerId), ("$s", points), ("$u", now.ToString("O")));

    /// <summary>Keeps the better of the old and the new score; returns how much it rose (0 = not better).</summary>
    public long RaiseEventScore(string key, string ownerId, long score, DateTime now)
    {
        lock (reportGate)   // read, then write
        {
            long more = score - EventStanding(key, ownerId).score;
            if (more <= 0) return 0;
            AddEventScore(key, ownerId, more, now);
            return more;
        }
    }

    /// <summary>The best first; equal scores: who got there first. limit 0 = everybody.</summary>
    public List<(string owner, long score)> EventScores(string key, int limit = 0) => EventQuery(
        "SELECT owner_id, score FROM event_score WHERE board_key = $k ORDER BY score DESC, updated_utc, owner_id" + (limit > 0 ? $" LIMIT {limit}" : ""),
        r => (r.GetString(0), r.GetInt64(1)), ("$k", key));

    /// <summary>A player's score and rank on a board (0, 0 = not on it).</summary>
    public (long score, int rank) EventStanding(string key, string ownerId)
    {
        var mine = EventQuery("SELECT score, updated_utc FROM event_score WHERE board_key = $k AND owner_id = $o",
            r => (score: r.GetInt64(0), at: r.GetString(1)), ("$k", key), ("$o", ownerId));
        if (mine.Count == 0) return (0, 0);
        int ahead = EventQuery("""
            SELECT COUNT(*) FROM event_score WHERE board_key = $k
              AND (score > $s OR (score = $s AND (updated_utc < $u OR (updated_utc = $u AND owner_id < $o))))
            """, r => Convert.ToInt32(r.GetValue(0)), ("$k", key), ("$s", mine[0].score), ("$u", mine[0].at), ("$o", ownerId))[0];
        return (mine[0].score, ahead + 1);
    }

    /// <summary>True only the first time: whoever gets true pays it.</summary>
    public bool TryEventClaim(string key, string ownerId, string claim) => EventExec(
        InsertOrIgnore("event_claim", "board_key, owner_id, claim", "$k, $o, $c"), ("$k", key), ("$o", ownerId), ("$c", claim)) == 1;

    public HashSet<string> EventClaims(string key, string ownerId) => EventQuery(
        "SELECT claim FROM event_claim WHERE board_key = $k AND owner_id = $o", r => r.GetString(0), ("$k", key), ("$o", ownerId)).ToHashSet();

    public void ForgetEventClaims(string key, string ownerId, string startsWith = "") =>
        EventExec("DELETE FROM event_claim WHERE board_key = $k AND owner_id = $o AND claim LIKE $c", ("$k", key), ("$o", ownerId), ("$c", startsWith + "%"));

    public void ForgetEventScore(string key, string ownerId) => EventExec("DELETE FROM event_score WHERE board_key = $k AND owner_id = $o", ("$k", key), ("$o", ownerId));

    /// <summary>How much of a kind counts today already.</summary>
    public int ReportedActivity(string playerId, string kind, DateTime now) => EventQuery("SELECT amount FROM activity_day WHERE player_id = $p AND day = $d AND kind = $k",
        r => r.GetInt32(0), ("$p", playerId), ("$d", now.ToString("yyyyMMdd")), ("$k", kind)).FirstOrDefault();

    /// <summary>Adds what the game reports, up to a cap a day; returns how much of it counts.</summary>
    public int AddReportedActivity(string playerId, string kind, int amount, int capPerDay, DateTime now)
    {
        string day = now.ToString("yyyyMMdd");
        lock (reportGate)   // read, then write: two reports at once must not both fit under the cap
        {
            int had = EventQuery("SELECT amount FROM activity_day WHERE player_id = $p AND day = $d AND kind = $k",
                r => r.GetInt32(0), ("$p", playerId), ("$d", day), ("$k", kind)).FirstOrDefault();
            int counts = Math.Clamp(amount, 0, Math.Max(0, capPerDay - had));
            if (counts > 0) EventExec("""
                INSERT INTO activity_day (player_id, day, kind, amount) VALUES ($p, $d, $k, $a)
                ON CONFLICT (player_id, day, kind) DO UPDATE SET amount = activity_day.amount + excluded.amount
                """, ("$p", playerId), ("$d", day), ("$k", kind), ("$a", counts));
            return counts;
        }
    }
    readonly object reportGate = new();

    /// <summary>A letter about rewards already in the player's account; /events/active hands it over once.</summary>
    public void AddEventMail(string playerId, string title, string body, string rewardsJson) => EventExec(
        "INSERT INTO event_mail (id, player_id, title, body, rewards_json, created_utc) VALUES ($id, $p, $t, $b, $r, $c)",
        ("$id", Guid.NewGuid().ToString("N")), ("$p", playerId), ("$t", title), ("$b", body), ("$r", rewardsJson), ("$c", DateTime.UtcNow.ToString("O")));

    /// <summary>A letter holding a prize: it stays (sent again with every /events/active) until the player claims it.</summary>
    public void AddHeldMail(string playerId, string title, string body, string rewardsJson) => EventExec(
        "INSERT INTO event_mail (id, player_id, title, body, rewards_json, created_utc, held) VALUES ($id, $p, $t, $b, $r, $c, 1)",
        ("$id", Guid.NewGuid().ToString("N")), ("$p", playerId), ("$t", title), ("$b", body), ("$r", rewardsJson), ("$c", DateTime.UtcNow.ToString("O")));

    /// <summary>The player's letters: the plain ones are handed over once (deleted), the held ones stay until claimed.</summary>
    public List<(string id, string title, string body, string rewardsJson, bool held)> TakeEventMail(string playerId)
    {
        var list = EventQuery("SELECT id, title, body, rewards_json, held FROM event_mail WHERE player_id = $p ORDER BY created_utc",
            r => (id: r.GetString(0), title: r.GetString(1), body: r.GetString(2), rewards: r.GetString(3), held: r.GetInt32(4) == 1), ("$p", playerId));
        foreach (var m in list.Where(m => !m.held)) EventExec("DELETE FROM event_mail WHERE id = $i", ("$i", m.id));
        return list.Select(m => (m.id, m.title, m.body, m.rewards, m.held)).ToList();
    }

    /// <summary>Takes a held letter's prize out of the letter (once: a second claim finds nothing). Null = no such letter.</summary>
    public string? TakeHeldMail(string playerId, string id)
    {
        var json = EventQuery("SELECT rewards_json FROM event_mail WHERE id = $i AND player_id = $p AND held = 1", r => r.GetString(0), ("$i", id), ("$p", playerId)).FirstOrDefault();
        if (json == null) return null;
        return EventExec("DELETE FROM event_mail WHERE id = $i AND player_id = $p AND held = 1", ("$i", id), ("$p", playerId)) == 1 ? json : null;
    }
}
