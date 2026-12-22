using System.Text.Json;

/// <summary>The schedule entry's config; a part it leaves out is the built-in one. free / divine: one reward per level, in order;
/// points: Activity kind -> pass points; choice: the three heroes of the "heroChoice" reward.</summary>
sealed record PassConfig(string? season, int pointsPerLevel, Dictionary<string, int>? points, int eventChestPoints, List<EventReward>? free, List<EventReward>? divine, EventReward? extra, List<string>? choice, string? price);

/// <summary>
/// Divine Path (event 25): a season of levels filled by quests and event chests, with a free row and a bought row. A level is a chest
/// of <see cref="EventBoards"/> at level x points, on one board per row, so what is left unopened comes by Mail when the season ends.
/// </summary>
sealed class DivinePath(GameDatabase db, EventBoards boards, HeroCombatData heroes)
{
    public const string Type = "divinePath";
    const int ExtraChests = 60;   // after the last level: a chest every level's worth of points, this many at most

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);
    static readonly List<string> Choice = ["Durga", "Shiva", "Athena"];

    static List<EventReward> BuiltIn(bool divine)
    {
        EventReward[] free = [R("coins", 2000), R("food", 5000), R("tokens", 40), R("wood", 5000), R("heroShards", 3), R("stone", 5000), R("coins", 3000), R("tokens", 40), R("skillShards", 3), R("chest", 1, "rare")];
        EventReward[] paid = [R("gems", 30), R("heroShards", 5), R("skillShards", 5), R("gems", 40), R("chest", 1, "epic"), R("tokens", 80), R("gems", 30), R("heroShards", 5), R("coins", 20000), R("chest", 1, "divine")];
        var list = Enumerable.Range(0, 40).Select(i => (divine ? paid : free)[i % 10]).ToList();
        if (divine) (list[29], list[39]) = (R("heroChoice", 1), R("frame", 1, "golden"));
        return list;
    }

    static readonly PassConfig Default = new("Path of the Lotus", 100, new() { [Activity.QuestDaily] = 20, [Activity.QuestWeekly] = 100 }, 25, BuiltIn(false), BuiltIn(true), R("chest", 1, "common"), Choice, "\u20b9399");

    static PassConfig Config(EventRun run)
    {
        var c = EventFights.Config<PassConfig>(run);
        var choice = c?.choice is { Count: 3 } ? c.choice : Default.choice!;
        EventReward Fill(EventReward r) => r.kind == "heroChoice" ? r with { id = string.Join(",", choice) } : r;
        return new PassConfig(string.IsNullOrEmpty(c?.season) ? Default.season : c.season, c?.pointsPerLevel > 0 ? c.pointsPerLevel : Default.pointsPerLevel, c?.points is { Count: > 0 } ? c.points : Default.points,
            c?.eventChestPoints > 0 ? c.eventChestPoints : Default.eventChestPoints, EventFights.Or(c?.free, Default.free!).Select(Fill).ToList(), EventFights.Or(c?.divine, Default.divine!).Select(Fill).ToList(),
            c?.extra ?? Default.extra, choice, string.IsNullOrEmpty(c?.price) ? Default.price : c.price);
    }

    static string FreeKey(EventRun run) => run.Key + "#free";
    static string PaidKey(EventRun run) => run.Key + "#divine";
    static int Levels(PassConfig c) => Math.Max(c.free!.Count, c.divine!.Count);
    static EventPays Pays(EventRun run, PassConfig c, bool divine)
    {
        var tiers = (divine ? c.divine! : c.free!).Select((r, i) => new EventTier((i + 1) * c.pointsPerLevel, [r])).ToList();
        if (!divine && c.extra != null) tiers.AddRange(Enumerable.Range(Levels(c) + 1, ExtraChests).Select(l => new EventTier(l * c.pointsPerLevel, [c.extra])));
        return new EventPays(run.Name + (divine ? ", Divine row" : ""), tiers, [], "pass points");
    }

    bool Owned(EventRun run, string playerId) => db.EventClaims(run.Key, playerId).Contains("divine");

    static void Add(GameDatabase db, EventRun run, PassConfig c, string playerId, long points, DateTime now)
    {
        if (points <= 0) return;
        db.PutEventBoard(FreeKey(run), run.End, EventBoards.ToJson(Pays(run, c, false)));
        db.AddEventScore(FreeKey(run), playerId, points, now);
        if (db.EventClaims(run.Key, playerId).Contains("divine")) db.AddEventScore(PaidKey(run), playerId, points, now);
    }

    public static void Count(GameDatabase db, string playerId, string kind, int amount, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return;
        var c = Config(run);
        Add(db, run, c, playerId, (long)amount * c.points!.GetValueOrDefault(kind), now);
    }

    /// <summary>An event's chest was opened.</summary>
    public static void CountChest(GameDatabase db, string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is { } run) Add(db, run, Config(run), playerId, Config(run).eventChestPoints, now);
    }

    string Name(string hero) => heroes.Catalog.TryGet(hero, out var e) && e.DisplayName.Length > 0 ? e.DisplayName : hero;

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run);
        long points = db.EventStanding(FreeKey(run), playerId).score;
        int levels = Levels(c), level = (int)Math.Min(levels, points / c.pointsPerLevel);
        bool owned = Owned(run, playerId);
        var free = db.EventClaims(FreeKey(run), playerId);
        var paid = db.EventClaims(PaidKey(run), playerId);
        var extras = Pays(run, c, false).tiers.Skip(c.free!.Count).Where(t => t.points <= points && !EventBoards.Claimed(free, t)).ToList();
        object Row(List<EventReward> rewards, HashSet<string> claims) => rewards.Select((r, i) => new { level = i + 1, reward = r, claimed = EventBoards.Claimed(claims, new EventTier((i + 1) * c.pointsPerLevel, [])) });
        return new
        {
            name = run.Name, c.season, endsUtc = run.End.ToString("O"), level, levels, points = level >= levels ? points - (long)levels * c.pointsPerLevel : points % c.pointsPerLevel, c.pointsPerLevel,
            owned, c.price, free = Row(c.free, free), divine = Row(c.divine!, paid), extraReady = extras.Count, c.extra, choice = c.choice!.Select(h => new { id = h, name = Name(h), owned = db.OwnsHero(playerId, h) }),
            questDaily = c.points!.GetValueOrDefault(Activity.QuestDaily), questWeekly = c.points!.GetValueOrDefault(Activity.QuestWeekly), c.eventChestPoints,
        };
    }

    List<EventTier> Ready(EventRun run, PassConfig c, string playerId, bool divine)
    {
        if (divine && !Owned(run, playerId)) return [];
        string key = divine ? PaidKey(run) : FreeKey(run);
        long points = db.EventStanding(key, playerId).score;
        var claims = db.EventClaims(key, playerId);
        return Pays(run, c, divine).tiers.Where(t => t.points <= points && !EventBoards.Claimed(claims, t)).ToList();
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var c = Config(run);
        long points = db.EventStanding(FreeKey(run), playerId).score;
        int level = (int)Math.Min(Levels(c), points / c.pointsPerLevel);
        return ($"Level {level} of {Levels(c)}", points % c.pointsPerLevel, c.pointsPerLevel, Ready(run, c, playerId, false).Count + Ready(run, c, playerId, true).Count);
    }

    /// <summary>One level's reward (level 0: everything that is ready, but a hero choice only with its hero).</summary>
    public (List<EventReward>? given, string? error) Claim(string playerId, int level, bool divine, string? hero, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return (null, "The season is over");
        var c = Config(run);
        if (divine && !Owned(run, playerId)) return (null, "Unlock the Divine row first");
        var given = new List<EventReward>();
        foreach (bool row in level > 0 ? new[] { divine } : new[] { false, true })
            foreach (var t in Ready(run, c, playerId, row).Where(t => level == 0 || t.points == level * c.pointsPerLevel))
            {
                var reward = t.rewards[0];
                if (reward.kind == "heroChoice")
                {
                    if (level == 0) continue;
                    if (hero == null || !c.choice!.Contains(hero)) return (null, "Choose one of the three heroes");
                    reward = new EventReward("hero", HeroShardsIfOwned, hero);
                }
                if (db.TryEventClaim(row ? PaidKey(run) : FreeKey(run), playerId, EventBoards.TierClaim(t.points))) given.AddRange(boards.Give(playerId, [reward]));
            }
        return given.Count > 0 ? (EventBoards.Merge(given).ToList(), null) : (null, "Nothing to claim yet");
    }
    public const int HeroShardsIfOwned = 30;

    /// <summary>The Divine row for this season: it takes over the points made so far. The caller has made sure it was paid.</summary>
    public string? Buy(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "The season is over";
        if (!db.TryEventClaim(run.Key, playerId, "divine")) return "You already have the Divine row";
        db.PutEventBoard(PaidKey(run), run.End, EventBoards.ToJson(Pays(run, Config(run), true)));
        db.RaiseEventScore(PaidKey(run), playerId, db.EventStanding(FreeKey(run), playerId).score, now);
        return null;
    }

    public string? Debug(string playerId, int points, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "not_running";
        Add(db, run, Config(run), playerId, points, now);
        return null;
    }
}

sealed record PassClaimBody(int level, bool divine, string? hero);
