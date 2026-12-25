using System.Text.Json;

/// <summary>What a run owes, kept with it: a changed blueprint never changes a goal that is under way. A tier's points are percent.</summary>
sealed record GoalPays(string name, List<EventTier> tiers, int helperPoints, List<EventReward> helper);
/// <summary>The schedule entry's config; a part it leaves out is the built-in one. weights: Activity kind -> points.</summary>
/// <summary>The target is goalPlayers x pointsPerActivePlayer: what that many players earn with their usual tasks in a run.</summary>
sealed record GovardhanConfig(Dictionary<string, int>? weights, int pointsPerActivePlayer, List<EventTier>? tiers, int helperPoints, List<EventReward>? helper, int goalPlayers = 0);

/// <summary>
/// Lift Govardhan (event 21): everybody's actions fill one meter. At 25, 50, 75 and 100% every player gets a letter with
/// gifts, and one more for adding enough points. The target is set once, when the run starts, from the players of the last 7 days.
/// </summary>
// shortcut: one meter for the whole server; one per kingdom when there are several (Docs/Events.md 5.3)
sealed class LiftGovardhan(GameDatabase db, EventBoards boards)
{
    public const string Type = "liftGovardhan";
    const int PayDays = 7;   // a player who comes back this long after the end still gets the gifts
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    static EventReward R(string kind, int amount) => new(kind, amount);
    static readonly GovardhanConfig Default = new(
        new() { [Activity.CampaignWin] = 10, [Activity.BeastKill] = 20, [Activity.PointWin] = 20, [Activity.BuildingWin] = 40, [Activity.CastleWin] = 40,
            [Activity.DefenceWin] = 30, [Activity.RallyJoin] = 40, [Activity.Summon] = 10, [Activity.Build] = 10 },
        250,   // about 3 days of usual play: ~10 campaign wins, 5 summons, 3 upgrades, 4 beasts
        [new(25, [R("coins", 3000), R("tokens", 30)]), new(50, [R("food", 8000), R("wood", 8000), R("tokens", 40)]),
            new(75, [R("heroShards", 5), R("gems", 50), R("tokens", 60)]), new(100, [R("skillShards", 10), R("gems", 100), R("tokens", 100)])],
        500, [R("tokens", 50)], 50);

    static GovardhanConfig Config(EventRun run)
    {
        GovardhanConfig? c = null;
        if (run.Config.ValueKind == JsonValueKind.Object)
            try { c = run.Config.Deserialize<GovardhanConfig>(Json); }
            catch (JsonException e) { Console.Error.WriteLine($"{run.Id}: config not read, the built-in numbers are used: {e.Message}"); }
        return new GovardhanConfig(c?.weights is { Count: > 0 } ? c.weights : Default.weights, c?.pointsPerActivePlayer > 0 ? c.pointsPerActivePlayer : Default.pointsPerActivePlayer,
            (c?.tiers is { Count: > 0 } ? c.tiers : Default.tiers)!.OrderBy(t => t.points).ToList(),
            c?.helperPoints > 0 ? c.helperPoints : Default.helperPoints, c?.helper is { Count: > 0 } ? c.helper : Default.helper,
            c?.goalPlayers > 0 ? c.goalPlayers : Default.goalPlayers);
    }

    /// <summary>The run's target and gifts, set the first time anybody touches it.</summary>
    static (long goal, GoalPays pays) Goal(GameDatabase db, EventRun run, GovardhanConfig c, DateTime now)
    {
        if (db.KingdomGoal(run.Key) is not { } g)
        {
            // a fixed, reachable target (user): goalPlayers players doing their usual tasks, not the count of recent players
            long goal = (long)Math.Max(1, c.goalPlayers) * c.pointsPerActivePlayer;
            db.PutKingdomGoal(run.Key, run.End, goal, JsonSerializer.Serialize(new GoalPays(run.Name, c.tiers!, c.helperPoints, c.helper!), Json));
            g = db.KingdomGoal(run.Key)!.Value;   // another request may have set it first
        }
        return (g.goal, JsonSerializer.Deserialize<GoalPays>(g.paysJson, Json)!);
    }

    static int Percent(long total, long goal) => (int)Math.Min(100, total * 100 / Math.Max(1, goal));

    public static void Count(GameDatabase db, string playerId, string kind, int amount, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return;
        var c = Config(run);
        long points = (long)amount * c.weights!.GetValueOrDefault(kind);
        if (points <= 0) return;
        Goal(db, run, c, now);
        db.AddEventScore(run.Key, playerId, points, now);
    }

    /// <summary>Gives the player every gift the meter has reached, each once, with a letter. Asked with /events/active, so
    /// nobody has to be written to who never comes back.</summary>
    public void PayDue(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is { } run) Goal(db, run, Config(run), now);
        if (!EventLevels.Open(db, playerId, Type)) return;   // the gifts wait: they are paid up to PayDays after the end
        foreach (var (key, goal, json) in db.KingdomGoals(now.AddDays(-PayDays)))
        {
            var pays = JsonSerializer.Deserialize<GoalPays>(json, Json)!;
            int percent = Percent(db.EventTotal(key), goal);
            foreach (var t in pays.tiers.Where(t => t.points <= percent))
                if (db.TryEventClaim(key, playerId, "p" + t.points))
                    Send($"{pays.name}: {t.points}%", t.points >= 100 ? "The hill is up! The whole kingdom lifted it together. A gift for everyone." : $"The kingdom has lifted the hill {t.points}% of the way. A gift for everyone.", t.rewards);
            if (db.EventStanding(key, playerId).score >= pays.helperPoints && db.TryEventClaim(key, playerId, "helper"))
                Send($"{pays.name}: helper's bonus", $"You added {pays.helperPoints:N0} points to the kingdom's meter. Thank you!", pays.helper);
        }

        void Send(string title, string body, List<EventReward> rewards) =>
            boards.MailHeld(playerId, title, body, rewards);
    }

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var (goal, pays) = Goal(db, run, Config(run), now);
        long total = db.EventTotal(run.Key);
        return new { name = run.Name, endsUtc = run.End.ToString("O"), total, goal, percent = Percent(total, goal), pays.tiers, mine = db.EventStanding(run.Key, playerId).score, pays.helperPoints, pays.helper };
    }

    public (string note, long score, long goal, int claimable) Card(EventRun run, DateTime now)
    {
        var (goal, _) = Goal(db, run, Config(run), now);
        long total = db.EventTotal(run.Key);
        return ($"The hill is {Percent(total, goal)}% up", Math.Min(total, goal), goal, 0);
    }

    /// <summary>Points to the top.</summary>
    public long Left(DateTime now) => EventSchedule.Active(Type, now) is { } run ? Math.Max(0, Goal(db, run, Config(run), now).goal - db.EventTotal(run.Key)) : 0;

    /// <summary>Development: points for the meter without doing anything.</summary>
    public string? Debug(string playerId, int points, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "not_running";
        if (points <= 0) return "nothing_to_add";
        Goal(db, run, Config(run), now);
        db.AddEventScore(run.Key, playerId, points, now);
        return null;
    }
}
