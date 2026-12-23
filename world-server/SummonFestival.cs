/// <summary>The schedule entry's config; a part it leaves out (0) is the built-in one. Rates in percent; what is left are skill shards.
/// ownShards: how many of the hero shards are the festival hero's, in percent. guarantee: the hero comes with this summon at the latest.</summary>
sealed record FestivalConfig(string? hero, float heroRate, float otherRate, float skillRate, float heroShardRate, float ownShards, int guarantee, List<EventTier>? tiers);

/// <summary>
/// The summon festival (event 26): a second banner at the Summon Shrine for the Shrine's price, where one hero comes far more often, at the latest
/// with a fixed summon. The count to it is kept for the next festival. Summons made in a festival open rewards.
/// </summary>
sealed class SummonFestival(GameDatabase db, EventBoards boards, GachaService gacha, HeroCombatData heroes)
{
    public const string Type = "summonFestival";
    static readonly object Gate = new();   // two taps at once must not both be the guaranteed one

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);

    static FestivalConfig Config(EventRun run)
    {
        var c = EventFights.Config<FestivalConfig>(run);
        static float Num(float? mine, float built) => mine > 0f ? mine.Value : built;
        string hero = string.IsNullOrWhiteSpace(c?.hero) ? "Shiva" : c.hero.Trim();
        var tiers = EventFights.Or(c?.tiers,
        [
            new(10, [R("tokens", 20)]), new(30, [R("gems", 50), R("heroShards", 3, hero)]), new(60, [R("chest", 1, "rare"), R("heroShards", 5, hero)]),
            new(100, [R("gems", 100), R("tokens", 100)]), new(200, [R("chest", 1, "epic"), R("heroShards", 15, hero)]),
        ]);
        return new FestivalConfig(hero, Num(c?.heroRate, 1f), Num(c?.otherRate, 0.5f), Num(c?.skillRate, 4f), Num(c?.heroShardRate, 45f), Num(c?.ownShards, 50f), (int)Num(c?.guarantee, 150),
            tiers.OrderBy(t => t.points).ToList());
    }

    /// <summary>Whose festival it is, for its card.</summary>
    public static string Hero(EventRun run) => Config(run).hero!;
    static EventPays Pays(EventRun run, FestivalConfig c) => new(run.Name, c.tiers!, [], "summons");
    string Name(string hero) => heroes.Catalog.TryGet(hero, out var e) && e.DisplayName.Length > 0 ? e.DisplayName : hero;

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run);
        long count = db.EventStanding(run.Key, playerId).score;
        return new
        {
            name = run.Name, endsUtc = run.End.ToString("O"), c.hero, heroName = Name(c.hero!), owned = db.OwnsHero(playerId, c.hero!), c.guarantee, left = c.guarantee - db.FestivalCount(playerId), count,
            price = SummonCost.PerPull(Town.BuildingLevel(db, playerId, "SummonShrine")), chances = gacha.Chances(c),
            tiers = EventFights.Tiers(db, run.Key, playerId, c.tiers!, p => p.ToString("N0")),
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var c = Config(run);
        int left = c.guarantee - db.FestivalCount(playerId);
        return ($"{Name(c.hero!)} for sure in {left} summon{(left == 1 ? "" : "s")}", 0, 0, EventFights.Claimable(db, run.Key, playerId, c.tiers!));
    }

    public (GachaService.GachaSummonResponse? result, string? error) Summon(string playerId, int pulls, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return (null, "The festival is over");
        var c = Config(run);
        if (!heroes.Catalog.TryGet(c.hero!, out _)) return (null, "This festival isn't ready");
        lock (Gate)
        {
            int count = db.FestivalCount(playerId);
            var (result, error) = gacha.Festival(playerId, pulls, c, ref count);
            if (result == null) return (null, error);
            db.SetFestivalCount(playerId, count);
            db.PutEventBoard(run.Key, run.End, EventBoards.ToJson(Pays(run, c)));
            db.AddEventScore(run.Key, playerId, pulls, now);
            return (result, null);
        }
    }

    public (List<EventReward>? given, string? error) Claim(string playerId, int summons, DateTime now) =>
        EventSchedule.Active(Type, now) is not { } run ? (null, "The festival is over") : boards.Claim(run.Key, playerId, Pays(run, Config(run)), summons);

    /// <summary>Development: next = the hero comes with the next summon; summons = 100 more towards the rewards.</summary>
    public string? Debug(string playerId, string action, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "not_running";
        var c = Config(run);
        if (action == "next") { db.SetFestivalCount(playerId, c.guarantee - 1); return null; }
        if (action != "summons") return "unknown_action";
        db.PutEventBoard(run.Key, run.End, EventBoards.ToJson(Pays(run, c)));
        db.AddEventScore(run.Key, playerId, 100, now);
        return null;
    }
}

sealed record FestivalBody(int pulls, int points);
