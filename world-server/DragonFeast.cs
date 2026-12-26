using System.Text.Json;
using BattleSim;

/// <summary>The schedule entry's config; what it leaves out (0) is the built-in number. dragons: one for each run, in turn (a week each). speed: how many
/// times as fast marches to it and back are.</summary>
sealed record DragonConfig(List<string>? dragons, int level, int rarity, int rounds, int attacks, int warnMinutes, float speed, List<EventTier>? tiers, List<EventRankBand>? ranks);

/// <summary>
/// Dragon Feast (event 39): for a day (Sat 00:00 UTC, user 2026-12-26; was an hour) a dragon stands in the middle of the map for the whole kingdom. Marches to it are very fast, it can't be
/// beaten, and nobody's heroes have to rest after it. Each player has a few attacks; the best one counts. Chests and ranks come by Mail at the end.
/// </summary>
sealed class DragonFeast(GameDatabase db, EventBoards boards, HeroCombatData heroes, WorldMapService map, ILogger<DragonFeast> log)
{
    public const string Type = "dragonFeast", Target = "wdragon";
    const int DragonHp = 50_000_000;   // no team gets near it; it can't be healed either, so what is gone is what was dealt
    const string Kingdom = "*dragon";   // whose claims hold what is the same for everybody: its place, that the warning went out
    static readonly object Gate = new();

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);
    static readonly DragonConfig Default = new(["VritraFoe", "JormungandrFoe", "OrochiFoe"], 40, 3, 20, 5, 10, 20f,
        [new(1, [R("tokens", 20)]), new(1000, [R("chest", 1, "rare")]), new(2500, [R("chest", 1, "rare"), R("gems", 30)]), new(5000, [R("chest", 1, "epic"), R("tokens", 40)]), new(10000, [R("chest", 1, "divine"), R("gems", 60)])],
        [new(1, [R("chest", 2, "divine"), R("gems", 200), R("tokens", 150)]), new(3, [R("chest", 1, "divine"), R("gems", 120), R("tokens", 100)]), new(10, [R("chest", 1, "epic"), R("gems", 50), R("tokens", 50)])]);

    static DragonConfig Config(EventRun run)
    {
        var c = EventFights.Config<DragonConfig>(run);
        static T Or<T>(T? mine, T built) where T : struct, IComparable<T> => mine is { } m && m.CompareTo(default) > 0 ? m : built;
        var d = Default;
        return new DragonConfig(EventFights.Or(c?.dragons?.Where(x => !string.IsNullOrWhiteSpace(x)).ToList(), d.dragons!), Or(c?.level, d.level), Or(c?.rarity, d.rarity), Or(c?.rounds, d.rounds), Or(c?.attacks, d.attacks),
            Or(c?.warnMinutes, d.warnMinutes), Or(c?.speed, d.speed), EventFights.Or(c?.tiers, d.tiers!).OrderBy(t => t.points).ToList(), EventFights.Or(c?.ranks, d.ranks!));
    }

    static string Dragon(EventRun run, DragonConfig c) => c.dragons![(int)((run.Start - DateTime.UnixEpoch).TotalDays / 7) % c.dragons.Count];
    string Name(string hero) => heroes.Catalog.TryGet(hero, out var e) && e.DisplayName.Length > 0 ? e.DisplayName : hero;
    static EventPays Pays(EventRun run, DragonConfig c) => new(run.Name, c.tiers!, c.ranks!, "damage in your best attack");

    /// <summary>The run whose dragon stands on the map now, or comes within its warning.</summary>
    static EventRun? Near(DateTime now) => EventSchedule.Runs(now).FirstOrDefault(r => r.Type == Type && r.Start.AddMinutes(-Config(r).warnMinutes) <= now);

    // ---------------------------------------------------------------- the dragon on the map

    /// <summary>Where it stands: the free ground nearest the middle, chosen once a run. The first who asks also has everybody warned.</summary>
    (int x, int y) Place(EventRun run, DragonConfig c)
    {
        static (int, int)? Read(IEnumerable<string> claims) => claims.FirstOrDefault(x => x.StartsWith("at:"))?.Split(':') is { } p ? (int.Parse(p[1]), int.Parse(p[2])) : null;
        if (Read(db.EventClaims(run.Key, Kingdom)) is { } known) return known;
        lock (Gate)
        {
            if (Read(db.EventClaims(run.Key, Kingdom)) is { } had) return had;
            // shortcut: a castle can still teleport onto it while it is there; add it to the footprints if that looks odd
            var taken = map.Footprints(GameDatabase.DefaultShardId);
            const int mid = WorldMapService.MapSize / 2;
            var at = (from r in Enumerable.Range(4, 40) from x in Enumerable.Range(mid - r, 2 * r + 1) from y in new[] { mid - r, mid + r }
                      where !taken.Any(o => Math.Abs(o.x - x) <= o.r + 2 && Math.Abs(o.y - y) <= o.r + 2) select (x, y)).DefaultIfEmpty((mid, mid - 8)).First();
            db.TryEventClaim(run.Key, Kingdom, $"at:{at.Item1}:{at.Item2}");
            string name = Name(Dragon(run, c));
            foreach (var p in db.ListPlayerCastles().Where(p => EventLevels.Open(db, p.PlayerId, Type)))
                db.AddNotice(p.PlayerId, $"{name} is coming!", $"A dragon flies to the middle of the World Map (X {at.Item1}, Y {at.Item2}). You have {c.attacks} attacks and only the best one counts. Marches to it take seconds, and your heroes never need rest after it.");
            log.LogInformation("Dragon Feast {Run}: {Dragon} at {X},{Y}", run.Key, name, at.Item1, at.Item2);
            return at;
        }
    }

    public (int x, int y)? Position(DateTime now) => EventSchedule.Active(Type, now) is { } run ? Place(run, Config(run)) : null;

    /// <summary>The attacks a player has made: hero in front, damage (-1 = still on its way).</summary>
    List<(string hero, long damage)> Attacks(string runKey, string playerId)
    {
        var claims = db.EventClaims(runKey, playerId);
        return Enumerable.Range(1, 99).TakeWhile(n => claims.Contains($"go{n}")).Select(n => claims.FirstOrDefault(x => x.StartsWith($"hit{n}:"))?.Split(':') is { } h ? (h[1], long.Parse(h[2])) : ("", -1L)).ToList();
    }

    /// <summary>Uses up one attack for a march that sets off now. Why not, or null and how much faster it goes.</summary>
    public (string? error, double speed) SetOff(string playerId, bool rally, double tripSeconds, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return ("dragon_gone", 1);
        var c = Config(run);
        if (rally) return ("invalid_target", 1);
        if (now.AddSeconds(tripSeconds / c.speed) >= run.End) return ("dragon_gone", 1);
        for (int n = 1; n <= c.attacks; n++) if (db.TryEventClaim(run.Key, playerId, $"go{n}")) return (null, c.speed);
        return ("dragon_no_attacks", 1);
    }

    /// <summary>A squad is there: the fight, and what it means for the board.</summary>
    public WorldPveFightDto Arrive(string playerId, WorldMarchRow march, MarchMeta? meta)
    {
        var now = EventClock.Now;
        var rep = new WorldPveFightDto { marchId = march.Id, targetId = march.TargetId, resolvedOnServer = true, siteKind = "dragon" };
        var squad = JsonSerializer.Deserialize<List<string>>(march.HeroesJson) ?? [];
        var mine = WorldMarchFightTeams.BuildAttackers(db, heroes.Catalog, playerId, squad, meta?.SquadLoadout);
        // who asks late (the game was closed on the way) finds it over: the letters are written by then
        if (EventSchedule.Active(Type, now) is not { } run || mine.Count == 0)
        {
            rep.noFight = true;
            rep.title = "The dragon is gone";
            rep.lines.Add("It flew away before the fight was counted. Your squad is coming back.");
            return rep;
        }
        var c = Config(run);
        string dragon = Dragon(run, c);
        var foe = EventFights.Foes(heroes.Catalog, [new EventFoe(dragon)], c.level, c.rarity);
        if (foe.Count == 0) { rep.noFight = true; rep.title = "This dragon isn't ready"; return rep; }
        foe[0].MaxHp = foe[0].Hp = DragonHp;
        foe[0].Scale = 1.8f;
        BattleModifier.Apply(foe, [new BattleModifier("all", "healing", -1000)]);
        var res = EventFights.Fight(db, playerId, mine, foe, run.Name, Name(dragon), c.rounds);
        long damage = Math.Max(0, DragonHp - res.RightHp);
        rep.replayId = db.SaveReplay(playerId, res.Record!, Name(dragon), db.PlayerName(playerId), Name(dragon));
        rep.title = $"{damage:N0} damage to {Name(dragon)}";

        var before = db.EventStanding(run.Key, playerId);
        db.PutEventBoard(run.Key, run.End, EventBoards.ToJson(Pays(run, c)));
        long more = db.RaiseEventScore(run.Key, playerId, damage, now);
        bool best = more > 0;
        KingdomWar.Count(db, playerId, Type, more, now);
        int number = Enumerable.Range(1, c.attacks).First(n => n == c.attacks || !db.EventClaims(run.Key, playerId).Any(x => x.StartsWith($"hit{n}:")));
        db.TryEventClaim(run.Key, playerId, $"hit{number}:{mine[0].HeroId}:{damage}");
        var after = db.EventStanding(run.Key, playerId);
        var above = after.rank > 1 ? db.EventScores(run.Key, after.rank - 1).Last() : default;
        rep.dragon = new
        {
            hero = dragon, name = Name(dragon), damage, best, before = before.score, after.rank, rankBefore = before.rank, left = c.attacks - Attacks(run.Key, playerId).Count, rounds = res.Rounds,
            aboveName = above.owner is { } o ? boards.NameOf(o) : "", aboveBy = above.owner != null ? above.score - after.score + 1 : 0,
            nextTier = c.tiers!.FirstOrDefault(t => t.points > after.score),
        };
        return rep;
    }

    // ---------------------------------------------------------------- what the game shows

    /// <summary>For everybody from the warning until it flies away, else null.</summary>
    public object? OnMap(string playerId, DateTime now)
    {
        if (Near(now) is not { } run) return null;
        var c = Config(run);
        var (x, y) = Place(run, c);
        string dragon = Dragon(run, c);
        return new
        {
            startsUtc = run.Start.ToString("O"), endsUtc = run.End.ToString("O"), on = run.ActiveAt(now), x, y, hero = dragon, name = Name(dragon), c.level, c.rounds, attacks = c.attacks,
            left = c.attacks - Attacks(run.Key, playerId).Count, best = db.EventStanding(run.Key, playerId).score, speed = c.speed,
        };
    }

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Runs(now).FirstOrDefault(r => r.Type == Type) is not { } run) return null;
        var c = Config(run);
        string dragon = Dragon(run, c);
        var mine = Attacks(run.Key, playerId);
        long best = db.EventStanding(run.Key, playerId).score;
        return new
        {
            name = run.Name, startsUtc = run.Start.ToString("O"), endsUtc = run.End.ToString("O"), on = run.ActiveAt(now), hero = dragon, dragonName = Name(dragon), c.level, c.rounds, attacks = c.attacks, left = c.attacks - mine.Count, best,
            made = mine.Select(a => new { a.hero, a.damage, best = a.damage == best && best > 0 }),
            tiers = c.tiers!.Select(t => new { t.points, t.rewards, claimed = best >= t.points }), board = boards.Board(run.Key, playerId, 50), ranks = c.ranks, map = OnMap(playerId, now),
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var c = Config(run);
        int left = c.attacks - Attacks(run.Key, playerId).Count;
        return ($"{Name(Dragon(run, c))} is on the World Map! {(left == 0 ? "No attacks left" : left == 1 ? "1 attack left" : $"{left} attacks left")}", 0, 0, 0);
    }

    // ---------------------------------------------------------------- development

    public IEnumerable<(string key, long mine, Func<long, long> near)> Boards(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) yield break;
        db.PutEventBoard(run.Key, run.End, EventBoards.ToJson(Pays(run, Config(run))));
        yield return (run.Key, db.EventStanding(run.Key, playerId).score, m => (long)(Math.Max(m, 4000) * (0.3 + 1.2 * Random.Shared.NextDouble())));
    }

    /// <summary>again: all attacks are back (the best one stays). hit: a good attack was made.</summary>
    public string? Debug(string playerId, string action, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "not_running";
        if (action == "again") { db.ForgetEventClaims(run.Key, playerId, "go"); db.ForgetEventClaims(run.Key, playerId, "hit"); return null; }
        if (action != "hit") return "unknown_action";
        db.PutEventBoard(run.Key, run.End, EventBoards.ToJson(Pays(run, Config(run))));
        db.RaiseEventScore(run.Key, playerId, 13000, now);
        return null;
    }
}
