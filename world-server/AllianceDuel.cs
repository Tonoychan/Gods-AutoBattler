using System.Text.Json;

/// <summary>An alliance's rival of the week. FoeId starting with "bot:" is made up and gets about BotDaily points a day.</summary>
sealed record DuelPair(string AllianceId, string FoeId, string FoeName, string FoeTag, int FoeEmblem, int FoeColor, int BotDaily)
{
    public bool Bot => FoeId.StartsWith(AllianceDuel.BotFoe);
}

/// <summary>The schedule entry's config; a part it leaves out (0) is the built-in one. themes: Power Surge's when left out.
/// A made-up rival gets botPerMember points a day for each of the alliance's players, and one more for every botPowerPerPoint of their best squad.</summary>
sealed record DuelConfig(List<SurgeTheme>? themes, int dailyCapPerPlayer, List<EventTier>? tiers, List<EventReward>? dayWon, List<EventReward>? weekWon, List<EventReward>? weekLost,
    int botPerMember, int botPowerPerPoint);

/// <summary>What the days and the week pay; kept with their boards, so they are paid as announced however late somebody asks.</summary>
sealed record DuelPays(string name, int days, List<EventReward> dayWon, List<EventReward> weekWon, List<EventReward> weekLost);

/// <summary>
/// Alliance Duel (event 20): each week an alliance is paired with one of about its strength. Each of six days has Power Surge's theme;
/// the members' points (at most a cap a day each) are the alliance's. More points win the day, more days the week; the seventh day shows
/// the result. A player's points belong to the first alliance they scored for in the week (GameDatabase.TieAlliance), and somebody who
/// just joined scores from the next day.
/// </summary>
sealed class AllianceDuel(GameDatabase db, EventBoards boards, HeroCombatData heroes, ILogger<AllianceDuel> log)
{
    public const string Type = "allianceDuel", BotFoe = "bot:";
    /// <summary>Ends the keys of the boards <see cref="Settle"/> pays.</summary>
    public const string BoardEnd = "#duel";
    const int TopMembers = 20;
    static readonly object Gate = new();
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    static readonly string[] Rivals = ["River Kings", "Lotus Guard", "Storm Riders", "Golden Garuda", "Iron Temple", "Sun Archers", "Night Nagas", "Thunder Peak"];

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);
    static readonly DuelConfig Default = new(null, 5000,
        [new(500, [R("tokens", 10), R("coins", 2000)]), new(1500, [R("tokens", 20), R("coins", 3000), R("heroShards", 3)]), new(3000, [R("tokens", 30), R("skillShards", 3), R("gems", 30)])],
        [R("tokens", 20), R("coins", 3000)], [R("chest", 1, "epic"), R("gems", 100), R("tokens", 150)], [R("chest", 1, "common"), R("tokens", 50)], 300, 8);

    static DuelConfig Config(EventRun run, DateTime now)
    {
        DuelConfig? c = null;
        if (run.Config.ValueKind == JsonValueKind.Object)
            try { c = run.Config.Deserialize<DuelConfig>(Json); }
            catch (JsonException e) { Console.Error.WriteLine($"{run.Id}: config not read, the built-in numbers are used: {e.Message}"); }
        static List<T> Or<T>(List<T>? mine, List<T>? built) => mine is { Count: > 0 } ? mine : built!;
        static int Num(int? mine, int built) => mine > 0 ? mine.Value : built;
        var d = Default;
        return new DuelConfig(Or(c?.themes, PowerSurge.Themes(now)), Num(c?.dailyCapPerPlayer, d.dailyCapPerPlayer), Or(c?.tiers, d.tiers).OrderBy(t => t.points).ToList(),
            Or(c?.dayWon, d.dayWon), Or(c?.weekWon, d.weekWon), Or(c?.weekLost, d.weekLost), Num(c?.botPerMember, d.botPerMember), Num(c?.botPowerPerPoint, d.botPowerPerPoint));
    }

    static int Day(EventRun run, DateTime now) => (int)(now - run.Start).TotalDays;
    static DateTime DayEnd(EventRun run, int day) { var e = run.Start.AddDays(day + 1); return e < run.End ? e : run.End; }
    /// <summary>Points of the players on a day, with their chests.</summary>
    static string PlayersKey(EventRun run, int day) => $"{run.Key}#d{day}#players";
    /// <summary>Points of the alliances on a day.</summary>
    static string DayKey(string runKey, int day) => $"{runKey}#d{day}{BoardEnd}";
    static EventPays PlayerPays(EventRun run, DuelConfig c, int day) => new($"{run.Name}, {c.themes![day].name}", c.tiers!, []);

    // ---------------------------------------------------------------- pairing

    static bool Real(GameDatabase db, GameDatabase.AllianceMemberRow m) => db.GetPlayerCastle(m.PlayerId) != null;

    /// <summary>The alliance's rival; the first to ask in a week pairs every alliance. One founded later gets a made-up rival.</summary>
    DuelPair Pair(EventRun run, DuelConfig c, GameDatabase.AllianceRow mine)
    {
        if (db.Duels(run.Key).FirstOrDefault(d => d.AllianceId == mine.Id) is { } had) return had;
        lock (Gate)
        {
            var duels = db.Duels(run.Key);
            if (duels.FirstOrDefault(d => d.AllianceId == mine.Id) is { } now) return now;
            var pays = JsonSerializer.Serialize(new DuelPays(run.Name, c.themes!.Count, c.dayWon!, c.weekWon!, c.weekLost!), Json);
            for (int day = 0; day < c.themes.Count; day++) db.PutEventBoard(DayKey(run.Key, day), DayEnd(run, day), pays);
            db.PutEventBoard($"{run.Key}#week{BoardEnd}", DayEnd(run, c.themes.Count - 1), pays);

            // shortcut: every alliance's strength in one request, once a week; do it in the background when there are thousands
            var all = duels.Count > 0 ? [mine] : db.ListAlliances(GameDatabase.DefaultShardId).Where(a => a.Id == mine.Id || db.ListAllianceMembers(a.Id).Any(m => Real(db, m))).ToList();
            var strong = all.Select(a => (a, powers: Powers(a.Id))).OrderByDescending(x => x.powers.Sum()).ThenBy(x => x.a.Id, StringComparer.Ordinal).ToList();
            for (int i = 0; i < strong.Count; i += 2)
            {
                var (a, powers) = strong[i];
                if (i + 1 < strong.Count)
                {
                    var b = strong[i + 1].a;
                    db.AddDuel(run.Key, new DuelPair(a.Id, b.Id, b.Name, b.Tag, b.Emblem, b.Color, 0));
                    db.AddDuel(run.Key, new DuelPair(b.Id, a.Id, a.Name, a.Tag, a.Emblem, a.Color, 0));
                    continue;
                }
                int roll = Roll(run.Key + a.Id);
                string name = Rivals[roll % Rivals.Length];
                int daily = Math.Max(1, powers.Count) * c.botPerMember + powers.Sum() / c.botPowerPerPoint;
                db.AddDuel(run.Key, new DuelPair(a.Id, BotFoe + a.Id, name, string.Concat(name.Split(' ').Select(w => w[0])), roll / 8 % 8, roll / 64 % 8, daily));
            }
            log.LogInformation("Alliance Duel {Run}: {Count} alliances paired", run.Key, strong.Count);
            return db.Duels(run.Key).First(d => d.AllianceId == mine.Id);
        }
    }

    /// <summary>The best squads of its strongest members. Bot castles of a Development alliance don't count.</summary>
    List<int> Powers(string allianceId) => db.ListAllianceMembers(allianceId).Where(m => Real(db, m))
        .Select(m => WorldCastleRules.BestFivePower(db, heroes.Catalog, m.PlayerId)).OrderByDescending(p => p).Take(TopMembers).ToList();

    /// <summary>A number from a text, the same after a restart (string.GetHashCode is not).</summary>
    static int Roll(string text) => (int)(text.Aggregate(2166136261u, (h, ch) => (h ^ ch) * 16777619u) >> 4);

    // ---------------------------------------------------------------- points

    /// <summary>Points for an action, when today's theme has it.</summary>
    public static void Count(GameDatabase db, string playerId, string kind, int amount, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return;
        var c = Config(run, now);
        int day = Day(run, now);
        if (day >= c.themes!.Count) return;
        long points = (long)amount * (c.themes[day].items.FirstOrDefault(i => i.kind == kind)?.points ?? 0);
        if (points > 0) Add(db, run, c, day, playerId, points, now);
    }

    static void Add(GameDatabase db, EventRun run, DuelConfig c, int day, string playerId, long points, DateTime now)
    {
        if (db.AllianceOf(playerId) is not { } a || JoinedToday(db, run, day, playerId) || !db.TieAlliance(playerId, run.Key, a, run.End, now)) return;
        lock (Gate)   // two actions at once must not both fit under the cap
        {
            points = Math.Min(points, c.dailyCapPerPlayer - db.EventStanding(PlayersKey(run, day), playerId).score);
            if (points <= 0) return;
            db.PutEventBoard(PlayersKey(run, day), DayEnd(run, day), EventBoards.ToJson(PlayerPays(run, c, day)));
            db.AddEventScore(PlayersKey(run, day), playerId, points, now);
            db.AddEventScore(DayKey(run.Key, day), a.Id, points, now);
        }
    }

    static bool JoinedToday(GameDatabase db, EventRun run, int day, string playerId) =>
        db.GetAllianceMember(playerId) is { } m && DateTime.TryParse(m.JoinedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var at) && at.ToUniversalTime() > run.Start.AddDays(day);

    /// <summary>A made-up rival's points on a day: some days good, some bad. part: how much of the day is over, 0-1 (slow, fast, slow).</summary>
    static long BotPoints(string runKey, DuelPair d, int day, double part)
    {
        double luck = 0.5 + 0.8 * (Roll($"{runKey}{d.FoeId}{day}") % 1000) / 1000;
        part = Math.Clamp(part, 0, 1);
        return (long)(d.BotDaily * luck * part * part * (3 - 2 * part)) / 10 * 10;
    }

    (long mine, long foe) Score(string runKey, DuelPair d, int day, double part = 1) =>
        (db.EventStanding(DayKey(runKey, day), d.AllianceId).score, d.Bot ? BotPoints(runKey, d, day, part) : db.EventStanding(DayKey(runKey, day), d.FoeId).score);

    // ---------------------------------------------------------------- results

    /// <summary>Pays a day or the week that is over (EventBoards.Settle): a day's win everybody who scored on it, the week everybody who scored in it.</summary>
    public void Settle(string key, string json)
    {
        if (JsonSerializer.Deserialize<DuelPays>(json, Json) is not { } pays) return;
        string runKey = key[..key.IndexOf('#')];
        bool week = key == $"{runKey}#week{BoardEnd}";
        foreach (var d in db.Duels(runKey))
        {
            var part = db.TiedPlayers(runKey, d.AllianceId);
            if (week)
            {
                var (mine, foe, won) = Week(runKey, d, pays.days);
                foreach (string p in part)
                    Pay(key, p, won ? pays.weekWon : pays.weekLost, won ? $"{pays.name}: you won the week!" : $"{pays.name}: the week is over",
                        $"Days won: {mine} to {foe} against {d.FoeName}." + (won ? " Well done, all of you!" : " Next week brings another rival."));
                continue;
            }
            int day = int.Parse(key[(runKey.Length + 2)..^BoardEnd.Length]);
            var (us, them) = Score(runKey, d, day);
            if (us <= them) continue;
            var scored = db.EventScores($"{runKey}#d{day}#players").Select(s => s.owner).ToHashSet();
            foreach (string p in part.Where(scored.Contains)) Pay(key, p, pays.dayWon, $"{pays.name}: day {day + 1} won!", $"Your alliance beat {d.FoeName} with {us:N0} to {them:N0} points.");
        }
    }

    /// <summary>Days won by both; as many each: more points in the whole week win it.</summary>
    (int mine, int foe, bool won) Week(string runKey, DuelPair d, int days)
    {
        var all = Enumerable.Range(0, days).Select(i => Score(runKey, d, i)).ToList();
        int mine = all.Count(s => s.mine > s.foe), foe = all.Count(s => s.foe > s.mine);
        return (mine, foe, mine > foe || mine == foe && all.Sum(s => s.mine) > all.Sum(s => s.foe));
    }

    void Pay(string key, string playerId, List<EventReward> rewards, string title, string body)
    {
        if (db.TryEventClaim(key, playerId, "paid")) db.AddEventMail(playerId, title, body, JsonSerializer.Serialize(EventBoards.Merge(boards.Give(playerId, rewards)), Json));
    }

    // ---------------------------------------------------------------- what the game shows

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run, now);
        int day = Day(run, now), days = c.themes!.Count;
        bool results = day >= days;
        var a = db.AllianceOf(playerId);
        var d = a == null ? null : Pair(run, c, a);
        double part = (now - run.Start).TotalDays - day;
        var scores = Enumerable.Range(0, days).Select(i => d == null || i > day ? (mine: 0L, foe: 0L) : Score(run.Key, d, i, i < day ? 1 : part)).ToList();
        var done = scores.Take(day).ToList();
        var tie = db.AllianceTie(playerId, run.Key, now);
        string players = PlayersKey(run, day);
        var claims = db.EventClaims(players, playerId);
        return new
        {
            name = run.Name, day, results, dayEndsUtc = DayEnd(run, day).ToString("O"), endsUtc = run.End.ToString("O"), inAlliance = a != null,
            mine = a == null ? null : new { name = a.Name, tag = a.Tag, emblem = a.Emblem, color = a.Color, score = results ? scores.Sum(s => s.mine) : scores[day].mine },
            foe = d == null ? null : new { name = d.FoeName, tag = d.FoeTag, emblem = d.FoeEmblem, color = d.FoeColor, score = results ? scores.Sum(s => s.foe) : scores[day].foe },
            wins = done.Count(s => s.mine > s.foe), foeWins = done.Count(s => s.foe > s.mine), weekWon = results && d != null && Week(run.Key, d, days).won,
            days = c.themes.Select((t, i) => new { weekday = run.Start.AddDays(i).ToString("ddd", System.Globalization.CultureInfo.InvariantCulture), t.name, t.tab, mine = scores[i].mine, foe = scores[i].foe }),
            items = results ? [] : c.themes[day].items,
            note = a == null ? "Join an alliance to take part." : tie is { } t && t.id != a.Id ? $"You took part with {t.name} this week. Your points only count while you are with them."
                : !results && JoinedToday(db, run, day, playerId) ? "You joined today: your points count from tomorrow." : "",
            score = results ? 0 : db.EventStanding(players, playerId).score, cap = c.dailyCapPerPlayer,
            tiers = c.tiers!.Select(x => new { x.points, x.rewards, claimed = EventBoards.Claimed(claims, x) }),
            c.dayWon, weekWonPays = c.weekWon, weekLostPays = c.weekLost,
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        if (db.AllianceOf(playerId) is not { } a) return ("Join an alliance to take part", 0, 0, 0);
        var c = Config(run, now);
        var d = Pair(run, c, a);
        int day = Day(run, now);
        if (day >= c.themes!.Count) return (Week(run.Key, d, c.themes.Count).won ? $"You beat {d.FoeName}!" : $"{d.FoeName} won the week", 0, 0, 0);
        long score = db.EventStanding(PlayersKey(run, day), playerId).score;
        var claims = db.EventClaims(PlayersKey(run, day), playerId);
        return ($"Against {d.FoeName}. Today: {c.themes[day].name}", score, (c.tiers!.FirstOrDefault(t => t.points > score) ?? c.tiers!.Last()).points, c.tiers!.Count(t => t.points <= score && !EventBoards.Claimed(claims, t)));
    }

    public (List<EventReward>? given, string? error) Claim(string playerId, int points, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return (null, "The Alliance Duel is over");
        var c = Config(run, now);
        int day = Day(run, now);
        return day >= c.themes!.Count ? (null, "Today only shows the result") : boards.Claim(PlayersKey(run, day), playerId, PlayerPays(run, c, day), points);
    }

    /// <summary>Development: points for today without doing anything.</summary>
    public string? Debug(string playerId, int points, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "not_running";
        var c = Config(run, now);
        if (Day(run, now) >= c.themes!.Count || points <= 0) return "nothing_to_add";
        Add(db, run, c, Day(run, now), playerId, points, now);
        return null;
    }
}
