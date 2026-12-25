using System.Text.Json;

/// <summary>kind: something counted since day 1, or a state read from the account (<see cref="NewPlayer.StateOf"/>).</summary>
sealed record NewPlayerTask(string kind, int goal, int points, string text);
sealed record NewPlayerDay(string name, List<NewPlayerTask> tasks);
/// <summary>events.newPlayer in the blueprint; a part left out is the built-in one. The last chest holds the hero.</summary>
sealed record NewPlayerConfig(List<NewPlayerDay>? days, List<EventTier>? chests);

/// <summary>
/// The new player's first seven days (event 32): each day opens a set of tasks, tasks give points, points open chests, the
/// last one holds a hero. Once per account, from the end of the tutorial. It closes when the last day is over: finished
/// tasks and unopened chests are then paid by Mail.
/// </summary>
sealed class NewPlayer(GameDatabase db, EventBoards boards)
{
    public const string Type = "newPlayer";
    /// <summary>An account with a higher Town Hall played before this event existed.</summary>
    const int MaxStartTownHall = 2;
    const string Claims = "newplayer";
    static string CounterKey(string kind) => "newplayer#" + kind;
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    static readonly object Closing = new();

    // read from the account, not counted
    const string Campaign = "campaign", TownHall = "townHall", HeroTop = "heroTop", InAlliance = "inAlliance", Rebuilt = "rebuilt", DaysDone = "daysDone";
    /// <summary>Any fight won on the World Map.</summary>
    const string MapWin = "mapWin";

    static EventReward R(string kind, int amount) => new(kind, amount);
    static NewPlayerTask T(string kind, int goal, int points, string text) => new(kind, goal, points, text);

    static readonly NewPlayerConfig Default = new(
        [
            new("First steps", [T(Campaign, 3, 30, "Clear campaign 1-3"), T(Activity.Summon, 2, 30, "Summon 2 times"), T(Activity.HeroLevel, 3, 30, "Gain 3 hero levels"),
                T(Activity.Build, 2, 30, "Start 2 building upgrades"), T(Activity.Collect, 3, 30, "Collect from producers 3 times")]),
            new("Build your town", [T(TownHall, 2, 40, "Reach Town Hall II"), T(Rebuilt, 1, 30, "Rebuild the Workshop or Storehouse"), T(Campaign, 6, 40, "Clear campaign 1-6"), T(Activity.Summon, 5, 40, "Summon 5 times")]),
            new("Grow stronger", [T(TownHall, 3, 50, "Reach Town Hall III"), T(Campaign, 10, 40, "Clear campaign 1-10"), T(Activity.SkillUpgrade, 3, 30, "Upgrade skills 3 times"), T(Activity.CoinsSpent, 5000, 30, "Spend 5,000 coins")]),
            new("Join others", [T(InAlliance, 1, 50, "Join an alliance"), T(Activity.Help, 5, 40, "Help alliance members 5 times"), T(Activity.Research, 1, 30, "Start a research"), T(Campaign, 13, 40, "Clear campaign 2-3")]),
            new("Into the world", [T(Activity.BeastKill, 3, 50, "Beat 3 beasts"), T(Activity.PointWin, 2, 40, "Win 2 resource points"), T(Activity.Scout, 1, 30, "Scout a place on the World Map"), T(HeroTop, 10, 40, "Get a hero to level 10")]),
            new("Prove yourself", [T(Activity.ArenaFight, 5, 50, "Fight 5 Arena battles"), T(Activity.TrainHours, 2, 40, "Train heroes at the Gurukul 2 times"), T(Activity.HeroStar, 1, 40, "Star up a hero"), T(Campaign, 15, 30, "Clear campaign 2-5")]),
            new("Rise to glory", [T(Activity.Summon, 20, 50, "Summon 20 times"), T(MapWin, 8, 50, "Win 8 World Map fights"), T(Campaign, 18, 40, "Clear campaign 2-8"), T(DaysDone, 3, 30, "Finish all tasks of days 1 to 3")]),
        ],
        [
            new(150, [R("coins", 2000), R("tokens", 50)]), new(350, [R("food", 5000), R("wood", 5000), R("heroShards", 5)]), new(600, [R("gems", 100), R("skillShards", 5)]),
            new(800, [R("coins", 5000), R("heroShards", 10), R("tokens", 100)]), new(1000, [new("hero", 20, "Durga")]),
        ]);

    static NewPlayerConfig Config()
    {
        NewPlayerConfig? c = null;
        if (Blueprint.Root is { } root && root.TryGetProperty("events", out var ev) && ev.ValueKind == JsonValueKind.Object && ev.TryGetProperty("newPlayer", out var mine))
            try { c = mine.Deserialize<NewPlayerConfig>(Json); }
            catch (JsonException e) { Console.Error.WriteLine($"events.newPlayer not read, the built-in tasks are used: {e.Message}"); }
        return new NewPlayerConfig(c?.days is { Count: > 0 } ? c.days : Default.days, (c?.chests is { Count: > 0 } ? c.chests : Default.chests)!.OrderBy(t => t.points).ToList());
    }

    static string TaskClaim(int day, NewPlayerTask t) => $"task:{day}:{t.kind}:{t.goal}";
    static string ChestClaim(int points) => "chest:" + points;

    // ---------------------------------------------------------------- counting

    /// <summary>Counts for a player whose seven days run.</summary>
    public static void Count(GameDatabase db, string playerId, string kind, int amount, DateTime now)
    {
        if (db.NewPlayerRun(playerId) is not { closed: false } run || now >= run.start.AddDays(Config().days!.Count)) return;
        // these come with a size (levels, tiers, hours): here one is one
        if (kind is Activity.Build or Activity.Research or Activity.TrainHours) amount = 1;
        db.AddEventScore(CounterKey(kind), playerId, amount, now);
        if (kind is Activity.BeastKill or Activity.PointWin or Activity.BuildingWin or Activity.CastleWin) db.AddEventScore(CounterKey(MapWin), playerId, amount, now);
    }

    /// <summary>What the account shows now, for the kinds that aren't counted; null = a counted kind.</summary>
    long? StateOf(string playerId, string kind) => kind switch
    {
        Campaign => (db.GetProgress(playerId)?.HighestCleared ?? -1) + 1,
        TownHall => Town.BuildingLevel(db, playerId, Town.TownHall),
        HeroTop => (db.GetHeroes(playerId)?.Progress ?? []).Select(p => p.Level).DefaultIfEmpty(0).Max(),
        InAlliance => db.GetAllianceMember(playerId) != null ? 1 : 0,
        Rebuilt => Town.Stands(db, playerId, "Workshop") || Town.Stands(db, playerId, "Storehouse") ? 1 : 0,
        _ => null,
    };

    /// <summary>How far every task is, each kind read once.</summary>
    Func<NewPlayerTask, long> Progress(string playerId, NewPlayerConfig c)
    {
        var known = new Dictionary<string, long>();
        long Of(NewPlayerTask t)
        {
            if (t.kind == DaysDone) return c.days!.Take(t.goal).TakeWhile(d => d.tasks.All(x => x.kind == DaysDone || Of(x) >= x.goal)).Count();
            if (!known.TryGetValue(t.kind, out long n)) known[t.kind] = n = StateOf(playerId, t.kind) ?? db.EventStanding(CounterKey(t.kind), playerId).score;
            return n;
        }
        return Of;
    }

    // ---------------------------------------------------------------- the run

    /// <summary>The device says the tutorial is finished. The server decides that itself: the run starts when it pays the
    /// tutorial's finish gift (<see cref="StartAfterTutorial"/>), so this only starts it for an account that already got
    /// that gift (an older one, from before). A stale note from an old save can't end a new account's tutorial.</summary>
    public string? Start(string playerId, DateTime now)
    {
        if (db.NewPlayerRun(playerId) != null) return "already_started";
        if (!db.Claimed(playerId, TutorialRewards.Source, "finish_gift").Contains("finish_gift")) return "tutorial_not_done";
        return StartAfterTutorial(db, playerId, now);
    }

    /// <summary>The tutorial's finish gift is paid: the new player's 7 days begin (not for an account already grown).</summary>
    public static string? StartAfterTutorial(GameDatabase db, string playerId, DateTime now)
    {
        if (db.NewPlayerRun(playerId) != null) return "already_started";
        if (Town.BuildingLevel(db, playerId, Town.TownHall) > MaxStartTownHall) return "not_new";
        db.StartNewPlayer(playerId, now);
        return null;
    }

    (DateTime start, NewPlayerConfig c, int day, DateTime end)? Running(string playerId, DateTime now)
    {
        if (db.NewPlayerRun(playerId) is not { closed: false } run) return null;
        var c = Config();
        var end = run.start.AddDays(c.days!.Count);
        return now < end ? (run.start, c, Math.Clamp((int)(now - run.start).TotalDays, 0, c.days.Count - 1), end) : null;
    }

    static int Points(NewPlayerConfig c, HashSet<string> claims) => c.days!.Select((d, i) => d.tasks.Where(t => claims.Contains(TaskClaim(i, t))).Sum(t => t.points)).Sum();

    public object? State(string playerId, DateTime now)
    {
        if (Running(playerId, now) is not { } run) return null;
        var claims = db.EventClaims(Claims, playerId);
        var progress = Progress(playerId, run.c);
        return new
        {
            run.day, points = Points(run.c, claims), endsUtc = run.end.ToString("O"), nextDayUtc = run.start.AddDays(run.day + 1).ToString("O"),
            days = run.c.days!.Select((d, i) => new
            {
                d.name, open = i <= run.day, opensUtc = run.start.AddDays(i).ToString("O"),
                tasks = d.tasks.Select(t => new { id = TaskClaim(i, t), t.kind, t.text, t.goal, t.points, progress = Math.Min(t.goal, progress(t)), claimed = claims.Contains(TaskClaim(i, t)) }),
            }),
            chests = run.c.chests!.Select(t => new { t.points, t.rewards, claimed = claims.Contains(ChestClaim(t.points)) }),
        };
    }

    /// <summary>For the card on the Live tab, or null when it doesn't run for this player.</summary>
    public (DateTime start, DateTime end, string note, long score, long goal, int claimable, string hero)? Card(string playerId, DateTime now)
    {
        if (Running(playerId, now) is not { } run) return null;
        var claims = db.EventClaims(Claims, playerId);
        var progress = Progress(playerId, run.c);
        int points = Points(run.c, claims);
        int ready = run.c.days!.Take(run.day + 1).SelectMany((d, i) => d.tasks.Where(t => !claims.Contains(TaskClaim(i, t)) && progress(t) >= t.goal)).Count()
                    + run.c.chests!.Count(t => t.points <= points && !claims.Contains(ChestClaim(t.points)));
        return (run.start, run.end, $"Day {run.day + 1}: {run.c.days![run.day].name}", points, run.c.chests!.Last().points, ready,
            run.c.chests!.Last().rewards.FirstOrDefault(r => r.kind == "hero")?.id ?? "");
    }

    public string? ClaimTask(string playerId, string id, DateTime now)
    {
        if (Running(playerId, now) is not { } run) return "Your first 7 days are over";
        for (int i = 0; i < run.c.days!.Count; i++)
            foreach (var t in run.c.days[i].tasks)
            {
                if (TaskClaim(i, t) != id) continue;
                if (i > run.day) return $"Opens on day {i + 1}";
                if (Progress(playerId, run.c)(t) < t.goal) return "Not finished yet";
                return db.TryEventClaim(Claims, playerId, id) ? null : "Already claimed";
            }
        return "No such task";
    }

    public (List<EventReward>? given, string? error) ClaimChest(string playerId, int points, DateTime now)
    {
        if (Running(playerId, now) is not { } run) return (null, "Your first 7 days are over");
        if (run.c.chests!.FirstOrDefault(t => t.points == points) is not { } chest) return (null, "No such chest");
        if (Points(run.c, db.EventClaims(Claims, playerId)) < points) return (null, "Not enough points yet");
        return db.TryEventClaim(Claims, playerId, ChestClaim(points)) ? (boards.Give(playerId, chest.rewards), null) : (null, "Already claimed");
    }

    /// <summary>After the last day: claims what was finished, opens the chests it reaches, and sends them by Mail. Once.</summary>
    public void Close(string playerId, DateTime now)
    {
        if (db.NewPlayerRun(playerId) is not { closed: false } run) return;
        var c = Config();
        if (now < run.start.AddDays(c.days!.Count)) return;
        lock (Closing)
        {
            if (db.NewPlayerRun(playerId) is not { closed: false }) return;
            var progress = Progress(playerId, c);
            for (int i = 0; i < c.days.Count; i++)
                foreach (var t in c.days[i].tasks.Where(t => progress(t) >= t.goal)) db.TryEventClaim(Claims, playerId, TaskClaim(i, t));
            int points = Points(c, db.EventClaims(Claims, playerId));
            var owed = c.chests!.Where(t => t.points <= points && db.TryEventClaim(Claims, playerId, ChestClaim(t.points))).SelectMany(t => t.rewards).ToList();
            var given = boards.Give(playerId, EventBoards.Merge(owed));
            db.CloseNewPlayer(playerId);
            if (given.Count > 0)
                db.AddEventMail(playerId, "Your first 7 days: your chests", $"Your first 7 days are over. You collected {points:N0} points. Here is what was in the chests you hadn't opened.", JsonSerializer.Serialize(given, Json));
        }
    }

    /// <summary>Development: "start" (again, from nothing), "nextDay", "finishDay" (claims every open task), "end".</summary>
    public string? Debug(string playerId, string action, DateTime now)
    {
        if (action == "start") { db.ForgetNewPlayer(playerId, Claims); db.StartNewPlayer(playerId, now); return null; }
        if (Running(playerId, now) is not { } run) return "not_running";
        if (action == "nextDay") db.StartNewPlayer(playerId, run.start.AddDays(-1));
        else if (action == "end") db.StartNewPlayer(playerId, now.AddDays(-run.c.days!.Count));
        else if (action == "finishDay")
            for (int i = 0; i <= run.day; i++) foreach (var t in run.c.days![i].tasks) db.TryEventClaim(Claims, playerId, TaskClaim(i, t));
        else return "unknown_action";
        return null;
    }
}

sealed record NewPlayerClaimBody(string? task, int chest);
sealed record NewPlayerDebugBody(string? action);
