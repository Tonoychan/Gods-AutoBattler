using System.Text.Json;

sealed record SurgeItem(string kind, int points, string text = "", string unit = "");
sealed record SurgeTheme(string name, string tab, List<SurgeItem> items);

/// <summary>The schedule entry's config; a part it leaves out comes from <see cref="Default"/>.</summary>
sealed record SurgeConfig(List<SurgeTheme>? themes, List<EventTier>? dailyTiers, List<EventRankBand>? dailyRanks, List<EventRankBand>? totalRanks);

/// <summary>
/// Power Surge (event 23): each day of the run another theme gives points; chests at five point levels a day, a board for
/// the day and one for the whole run. Days after the last theme only show the results.
/// </summary>
sealed class PowerSurge(GameDatabase db, EventBoards boards)
{
    public const string Type = "powerSurge";
    const int BoardRows = 50;
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    static EventReward R(string kind, int amount) => new(kind, amount);

    static readonly SurgeConfig Default = new(
        [
            new("Building and research", "Build", [new(Activity.Build, 40, "Upgrade a building", "x its new level"), new(Activity.Research, 60, "Start a research", "x its tier")]),
            new("Summons and heroes", "Summon", [new(Activity.Summon, 50, "Each summon"), new(Activity.HeroLevel, 20, "Each hero level gained"), new(Activity.HeroStar, 200, "Each hero star up")]),
            new("Gurukul and Tirtha", "Train", [new(Activity.TrainHours, 40, "Each hour of hero training"), new(Activity.Pilgrimage, 150, "Each pilgrimage sent")]),
            new("Campaign and beasts", "Battle", [new(Activity.CampaignWin, 40, "Each campaign win"), new(Activity.BeastKill, 100, "Each beast beaten"), new(Activity.PointWin, 60, "Each resource point won")]),
            new("Skill upgrades", "Skills", [new(Activity.SkillUpgrade, 100, "Each skill upgrade")]),
            new("World Map fights", "Map", [new(Activity.BeastKill, 60, "Each beast beaten"), new(Activity.PointWin, 40, "Each resource point won"), new(Activity.BuildingWin, 120, "Each building fight won"),
                new(Activity.CastleWin, 150, "Each castle beaten"), new(Activity.DefenceWin, 100, "Each castle defence held"), new(Activity.RallyJoin, 150, "Each rally fought")]),
        ],
        [
            new(200, [R("tokens", 10), R("coins", 1000)]), new(500, [R("tokens", 20), R("coins", 2000), R("food", 2000)]),
            new(1000, [R("tokens", 30), R("coins", 3000), R("heroShards", 2), R("gems", 10)]),
            new(2000, [R("tokens", 40), R("coins", 5000), R("skillShards", 3), R("gems", 20)]), new(4000, [R("tokens", 60), R("coins", 10000), R("heroShards", 5), R("gems", 40)]),
        ],
        [new(1, [R("tokens", 100), R("gems", 100), R("coins", 10000)]), new(3, [R("tokens", 60), R("gems", 60), R("coins", 6000)]), new(10, [R("tokens", 40), R("gems", 30), R("coins", 3000)]),
            new(50, [R("tokens", 20), R("coins", 2000)])],
        [new(1, [R("tokens", 300), R("gems", 300), R("heroShards", 20)]), new(3, [R("tokens", 200), R("gems", 200), R("heroShards", 12)]), new(10, [R("tokens", 120), R("gems", 100), R("heroShards", 6)]),
            new(50, [R("tokens", 60), R("gems", 40), R("heroShards", 2)])]);

    static SurgeConfig Config(EventRun run)
    {
        SurgeConfig? c = null;
        if (run.Config.ValueKind == JsonValueKind.Object)
            try { c = run.Config.Deserialize<SurgeConfig>(Json); }
            catch (JsonException e) { Console.Error.WriteLine($"{run.Id}: config not read, the built-in numbers are used: {e.Message}"); }
        static List<T> Or<T>(List<T>? mine, List<T>? built) => mine is { Count: > 0 } ? mine : built!;
        return new SurgeConfig(Or(c?.themes, Default.themes), Or(c?.dailyTiers, Default.dailyTiers).OrderBy(t => t.points).ToList(),
            Or(c?.dailyRanks, Default.dailyRanks), Or(c?.totalRanks, Default.totalRanks));
    }

    /// <summary>The themes day by day: the running Power Surge's, else the built-in ones (the Alliance Duel uses the same).</summary>
    public static List<SurgeTheme> Themes(DateTime now) => EventSchedule.Active(Type, now) is { } run ? Config(run).themes! : Default.themes!;

    static int Day(EventRun run, DateTime now) => (int)(now - run.Start).TotalDays;
    static string DayKey(EventRun run, int day) => $"{run.Key}#d{day}";
    static string TotalKey(EventRun run) => $"{run.Key}#all";
    static DateTime DayEnd(EventRun run, int day) { var e = run.Start.AddDays(day + 1); return e < run.End ? e : run.End; }

    static EventPays DayPays(EventRun run, SurgeConfig c, int day) => new($"{run.Name}, {c.themes![day].name}", c.dailyTiers!, c.dailyRanks!);
    /// <summary>The whole run's board ends with the last theme, so the prizes come on the results day.</summary>
    static DateTime TotalEnd(EventRun run, SurgeConfig c) => DayEnd(run, c.themes!.Count - 1);

    /// <summary>Points for an action, when today's theme has it.</summary>
    public static void Count(GameDatabase db, string playerId, string kind, int amount, DateTime now)
    {
        // on its day of a kingdom war everything any theme counts is worth points for the kingdom
        KingdomWar.Count(db, playerId, Type, (long)amount * Default.themes!.SelectMany(t => t.items).Where(i => i.kind == kind).Select(i => i.points).DefaultIfEmpty(0).Max(), now);
        if (EventSchedule.Active(Type, now) is not { } run) return;
        var c = Config(run);
        int day = Day(run, now);
        if (day >= c.themes!.Count) return;
        long points = (long)amount * (c.themes[day].items.FirstOrDefault(i => i.kind == kind)?.points ?? 0);
        if (points > 0) Add(db, run, c, day, playerId, points, now);
    }

    static void Add(GameDatabase db, EventRun run, SurgeConfig c, int day, string playerId, long points, DateTime now)
    {
        db.PutEventBoard(DayKey(run, day), DayEnd(run, day), EventBoards.ToJson(DayPays(run, c, day)));
        db.PutEventBoard(TotalKey(run), TotalEnd(run, c), EventBoards.ToJson(new EventPays($"{run.Name}, whole week", [], c.totalRanks!)));
        db.AddEventScore(DayKey(run, day), playerId, points, now);
        db.AddEventScore(TotalKey(run), playerId, points, now);
    }

    /// <summary>Everything the event's screen shows, or null while it doesn't run.</summary>
    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run);
        int day = Day(run, now), themes = c.themes!.Count;
        bool results = day >= themes;
        var claims = db.EventClaims(DayKey(run, day), playerId);
        return new
        {
            name = run.Name, day, results, dayEndsUtc = DayEnd(run, day).ToString("O"), endsUtc = run.End.ToString("O"),
            days = c.themes.Select((t, i) => new { t.name, t.tab, t.items, score = i <= day ? db.EventStanding(DayKey(run, i), playerId).score : 0 }),
            tiers = c.dailyTiers!.Select(t => new { t.points, t.rewards, claimed = EventBoards.Claimed(claims, t) }),
            today = boards.Board(DayKey(run, Math.Min(day, themes - 1)), playerId, BoardRows),
            total = boards.Board(TotalKey(run), playerId, BoardRows),
            dailyRanks = c.dailyRanks, totalRanks = c.totalRanks,
        };
    }

    /// <summary>For the event's card: today's points, the next chest, and how many can be opened.</summary>
    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var c = Config(run);
        int day = Day(run, now);
        if (day >= c.themes!.Count) return ("The results are in", 0, 0, 0);
        var claims = db.EventClaims(DayKey(run, day), playerId);
        long score = db.EventStanding(DayKey(run, day), playerId).score;
        var next = c.dailyTiers!.FirstOrDefault(t => t.points > score) ?? c.dailyTiers!.Last();
        return ($"Today: {c.themes[day].name}", score, next.points, c.dailyTiers!.Count(t => t.points <= score && !EventBoards.Claimed(claims, t)));
    }

    public (List<EventReward>? given, string? error) Claim(string playerId, int points, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return (null, "Power Surge is over");
        var c = Config(run);
        int day = Day(run, now);
        return day >= c.themes!.Count ? (null, "Today only shows the results") : boards.Claim(DayKey(run, day), playerId, DayPays(run, c, day), points);
    }

    /// <summary>For the made-up players: the boards, the player's score, and a score near it.</summary>
    public IEnumerable<(string key, long mine, Func<long, long> near)> Boards(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run || Day(run, now) >= Config(run).themes!.Count) yield break;
        foreach (string key in new[] { DayKey(run, Day(run, now)), TotalKey(run) })
            yield return (key, db.EventStanding(key, playerId).score, m => (long)(Math.Max(m, 1000) * (0.3 + 1.2 * Random.Shared.NextDouble())));
    }

    /// <summary>Development: points for today without doing anything.</summary>
    public string? Debug(string playerId, int points, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "not_running";
        var c = Config(run);
        if (Day(run, now) >= c.themes!.Count || points <= 0) return "nothing_to_add";
        Add(db, run, c, Day(run, now), playerId, points, now);
        return null;
    }
}

sealed record EventPointsBody(int points);
