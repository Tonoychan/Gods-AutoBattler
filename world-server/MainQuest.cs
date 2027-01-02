using System.Text.Json;

/// <summary>One main-quest goal: kind as in the new player's tasks (an account state or a counted activity).</summary>
sealed record MainGoal(string kind, int goal, string text, List<EventReward> rewards);

/// <summary>
/// The main quest line (Docs/RetentionPlan.md 5b): goals for the first hours, one at a time, in order. The game shows the
/// current one as "Next goal"; a claim pays it and opens the next. Goals read the account like the new player's tasks
/// (<see cref="NewPlayer.StateOf"/>); counted kinds count for the whole account life, from when this shipped.
/// Blueprint: mainQuest.goals (a list left out = the built-in one).
/// </summary>
sealed class MainQuest(GameDatabase db, EventBoards boards)
{
    const string Claims = "mainquest";
    static string CounterKey(string kind) => "main#" + kind;
    // shortcut: claims are by position, so reordering goals in the admin tool shifts players' progress; use goal ids if that's ever needed
    static string GoalClaim(int i) => "goal:" + i;
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    static EventReward R(string kind, int amount) => new(kind, amount);
    static MainGoal G(string kind, int goal, string text, params EventReward[] rewards) => new(kind, goal, text, [.. rewards]);

    // about one every 10 minutes at first, slower later; stages follow the unlocks (Alliances 1-5, Arena 1-10, World Map 2-1)
    static readonly List<MainGoal> Default =
    [
        G("campaign", 2, "Clear campaign 1-2", R("coins", 500)),
        G("summon", 3, "Summon 3 times", R("coins", 500)),
        G("build", 2, "Start 2 building upgrades", R("food", 1000), R("wood", 1000)),
        G("campaign", 4, "Clear campaign 1-4", R("gems", 10)),
        G("heroLevel", 5, "Gain 5 hero levels", R("coins", 1000)),
        G("collect", 3, "Collect from producers 3 times", R("coins", 800)),
        G("townHall", 2, "Reach Town Hall II", R("gems", 20)),
        G("campaign", 6, "Clear campaign 1-6", R("heroShards", 5)),
        G("inAlliance", 1, "Join an alliance", R("gems", 30)),
        G("help", 3, "Help alliance members 3 times", R("coins", 2000)),
        G("skillUpgrade", 1, "Upgrade a skill", R("skillShards", 5)),
        G("rebuilt", 1, "Rebuild the Workshop or Storehouse", R("coins", 1500)),
        G("campaign", 8, "Clear campaign 1-8", R("gems", 15)),
        G("heroTop", 5, "Get a hero to level 5", R("coins", 1500)),
        G("campaign", 10, "Clear campaign 1-10", new EventReward("hero", 10), R("gems", 30)),   // milestone, hour 1: a hero they don't have
        G("arenaFight", 2, "Fight 2 Arena battles", R("coins", 2000)),
        G("summon", 10, "Summon 10 times", R("skillShards", 10)),
        G("campaign", 12, "Clear campaign 2-2", R("food", 2000), R("wood", 2000)),
        G("townHall", 3, "Reach Town Hall III", R("gems", 30)),
        G("research", 1, "Start a research", R("coins", 2000)),
        G("campaign", 15, "Clear campaign 2-5", R("gems", 20)),
        G("heroTop", 10, "Get a hero to level 10", new EventReward("heroShards", 25, "best")),   // milestone, hour 2: its first star-up (25 shards)
        G("beastKill", 2, "Beat 2 beasts on the World Map", R("coins", 2500)),
        G("campaign", 18, "Clear campaign 2-8", R("summon", 10)),   // milestone, hour 3: a free 10-summon
        G("heroStar", 1, "Star up a hero", R("heroShards", 10)),
        G("trainHours", 1, "Train heroes at the Gurukul", R("coins", 2500)),
        G("townHall", 4, "Reach Town Hall IV", R("gems", 40)),
        G("mapWin", 5, "Win 5 World Map fights", R("coins", 3000), R("food", 3000)),
        G("campaign", 21, "Clear campaign 3-1", R("gems", 30)),
        G("heroTop", 20, "Get a hero to level 20", R("heroShards", 20)),
    ];

    static (int version, List<MainGoal> goals, HashSet<string> kinds) cache = (-1, Default, []);

    static List<MainGoal> Goals => Cached().goals;

    static (int version, List<MainGoal> goals, HashSet<string> kinds) Cached()
    {
        var have = cache;
        if (have.version == Blueprint.Version) return have;
        List<MainGoal>? mine = null;
        if (Blueprint.Root is { } root && root.TryGetProperty("mainQuest", out var mq) && mq.ValueKind == JsonValueKind.Object && mq.TryGetProperty("goals", out var g))
            try { mine = g.Deserialize<List<MainGoal>>(Json); }
            catch (JsonException e) { Console.Error.WriteLine($"mainQuest.goals not read, the built-in goals are used: {e.Message}"); }
        var goals = mine is { Count: > 0 } ? mine : Default;
        var kinds = goals.Select(x => x.kind).ToHashSet();
        if (kinds.Contains("mapWin")) kinds.UnionWith([Activity.BeastKill, Activity.PointWin, Activity.BuildingWin, Activity.CastleWin]);
        return cache = (Blueprint.Version, goals, kinds);
    }

    /// <summary>Counts an activity for the goals that use it (from <see cref="Activity.Report"/>).</summary>
    public static void Count(GameDatabase db, string playerId, string kind, int amount, DateTime now)
    {
        if (!Cached().kinds.Contains(kind)) return;
        if (kind is Activity.Build or Activity.Research or Activity.TrainHours) amount = 1;   // these come with a size: one is one
        db.AddEventScore(CounterKey(kind), playerId, amount, now);
        if (kind is Activity.BeastKill or Activity.PointWin or Activity.BuildingWin or Activity.CastleWin) db.AddEventScore(CounterKey("mapWin"), playerId, amount, now);
    }

    long Progress(string playerId, MainGoal g) => NewPlayer.StateOf(db, playerId, g.kind) ?? db.EventStanding(CounterKey(g.kind), playerId).score;

    /// <summary>Goals are claimed in order: the number claimed is the current one.</summary>
    int Current(string playerId, List<MainGoal> goals)
    {
        var claims = db.EventClaims(Claims, playerId);
        int i = 0;
        while (i < goals.Count && claims.Contains(GoalClaim(i))) i++;
        return i;
    }

    public object State(string playerId)
    {
        var goals = Goals;
        int i = Current(playerId, goals);
        if (i >= goals.Count) return new { index = i, total = goals.Count, finished = true };
        var g = goals[i];
        long progress = Math.Min(g.goal, Progress(playerId, g));
        return new { index = i, total = goals.Count, finished = false, g.kind, g.text, g.goal, progress, ready = progress >= g.goal, g.rewards, skipGems = SkipGems(g, progress) };
    }

    /// <summary>Gems to finish a goal now: the admin's price for a whole goal, by the share still left (at least 5).</summary>
    static int SkipGems(MainGoal g, long progress) =>
        progress >= g.goal ? 0 : Math.Max(5, (int)Math.Ceiling(GameRules.MainGoalSkipGems * (g.goal - progress) / (double)g.goal));

    /// <summary>Finishes the current goal now for gems and pays it. index: the one the game showed.</summary>
    public (List<EventReward>? given, string? error) Skip(string playerId, int index)
    {
        var goals = Goals;
        int i = Current(playerId, goals);
        if (i >= goals.Count) return (null, "All goals done");
        if (index != i) return (null, "That goal has changed");
        long progress = Progress(playerId, goals[i]);
        if (progress >= goals[i].goal) return Claim(playerId, index);   // reached meanwhile: free
        int gems = SkipGems(goals[i], progress);
        if (!db.Spend(playerId, "gems", gems).ok) return (null, "Not enough gems");
        if (!db.TryEventClaim(Claims, playerId, GoalClaim(i))) { db.Grant(playerId, "gems", gems); return (null, "Already claimed"); }
        db.Track(playerId, Analytics.Achievements, "achievement", $"main_goal_skip:{i}:{goals[i].kind}:{gems}");
        return (boards.Give(playerId, goals[i].rewards), null);
    }

    /// <summary>Pays the current goal once it's reached. index: the one the game showed (a stale screen is refused).</summary>
    public (List<EventReward>? given, string? error) Claim(string playerId, int index)
    {
        var goals = Goals;
        int i = Current(playerId, goals);
        if (i >= goals.Count) return (null, "All goals done");
        if (index != i) return (null, "That goal has changed");
        if (Progress(playerId, goals[i]) < goals[i].goal) return (null, "Not finished yet");
        if (!db.TryEventClaim(Claims, playerId, GoalClaim(i))) return (null, "Already claimed");
        db.Track(playerId, Analytics.Achievements, "achievement", $"main_goal:{i}:{goals[i].kind}:{goals[i].goal}");
        return (boards.Give(playerId, goals[i].rewards), null);
    }
}

sealed record MainQuestClaimBody(int index);
