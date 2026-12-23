using System.Text.Json;
using BattleSim;

/// <summary>What a Hamsa finds out about a dig site. Guarded: villains fight for it first.</summary>
enum DigHint { Poor, Rich, Guarded }

/// <summary>digEnds: real time, like marches; null = nobody has dug here yet. RunEnds: the events' time.</summary>
sealed record DigSite(string Id, string RunKey, DateTime RunEnds, int X, int Y, DigHint Hint, string Digger, string DigDay, string MarchId, DateTime? DigEnds, bool Paid);
/// <summary>Seen: when the Hamsa is there (real time).</summary>
sealed record DigScout(DateTime Seen, int Power, int Level);

/// <summary>One thing a site can hold, min to max of it; its chance is weight / all weights of the table.</summary>
sealed record DigFind(string kind, int min, int max, int weight);
/// <summary>The schedule entry's config; a number it leaves out (0) is the built-in one. guardPower: share of the digger's best squad.</summary>
sealed record HuntConfig(int sites, int sitesPerDay, int digMinutes, int digsPerDay, int poorOdds, int richOdds, int guardedOdds, float guardPower,
    List<DigFind>? poor, List<DigFind>? rich, List<DigFind>? guarded)
{
    public List<DigFind> Finds(DigHint hint) => (hint == DigHint.Poor ? poor : hint == DigHint.Rich ? rich : guarded)!;
}

/// <summary>
/// Kubera's Treasure Hunt (event 16): dig sites on the whole server's map, more each day. A Hamsa tells its player whether a site is
/// rich, poor or guarded; a squad digs there, once a site, and the server rolls what it finds when the digging ends.
/// Nothing runs by itself: whoever asks next brings the day's new sites, and a digger's own tick pays them.
/// </summary>
sealed class TreasureHunt(GameDatabase db, EventBoards boards, HeroCombatData heroes, WorldMapService map, ILogger<TreasureHunt> log)
{
    public const string Type = "treasureHunt";
    const int GuardCount = 5;
    static readonly object Gate = new();
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    static readonly HuntConfig Default = new(30, 10, 30, 5, 45, 30, 25, 1f,
        [new("coins", 2000, 5000, 40), new("food", 1000, 2000, 17), new("wood", 1000, 2000, 17), new("stone", 800, 1600, 17), new("gems", 5, 10, 9)],
        [new("coins", 8000, 15000, 33), new("food", 3000, 6000, 14), new("wood", 3000, 6000, 14), new("stone", 2400, 4800, 14), new("gems", 20, 60, 15), new("heroShards", 5, 5, 10)],
        [new("coins", 12000, 20000, 30), new("food", 5000, 9000, 12), new("wood", 5000, 9000, 12), new("stone", 4000, 7200, 12), new("gems", 40, 90, 19), new("heroShards", 8, 8, 15)]);

    static HuntConfig Config(JsonElement config)
    {
        HuntConfig? c = null;
        if (config.ValueKind == JsonValueKind.Object)
            try { c = config.Deserialize<HuntConfig>(Json); }
            catch (JsonException e) { Console.Error.WriteLine($"{Type}: config not read, the built-in numbers are used: {e.Message}"); }
        if (c == null) return Default;
        static T Or<T>(T mine, T built) where T : struct, IComparable<T> => mine.CompareTo(default) > 0 ? mine : built;
        static List<DigFind> Table(List<DigFind>? mine, List<DigFind>? built) =>
            mine?.Where(f => f.weight > 0 && f.min > 0 && f.max >= f.min).ToList() is { Count: > 0 } ok ? ok : built!;
        var d = Default;
        bool odds = c.poorOdds >= 0 && c.richOdds >= 0 && c.guardedOdds >= 0 && c.poorOdds + c.richOdds + c.guardedOdds > 0;   // here a 0 means never
        return new HuntConfig(Or(c.sites, d.sites), Or(c.sitesPerDay, d.sitesPerDay), Or(c.digMinutes, d.digMinutes), Or(c.digsPerDay, d.digsPerDay),
            odds ? c.poorOdds : d.poorOdds, odds ? c.richOdds : d.richOdds, odds ? c.guardedOdds : d.guardedOdds, Or(c.guardPower, d.guardPower),
            Table(c.poor, d.poor), Table(c.rich, d.rich), Table(c.guarded, d.guarded));
    }

    /// <summary>The config of a site's run, also when that is just over (a dig may still end then).</summary>
    // shortcut: a run that is over uses the built-in numbers unless another one is near; keep the config with the run if hunts ever differ
    static HuntConfig ConfigOf(string runKey, DateTime now)
    {
        var runs = EventSchedule.Runs(now).Where(r => r.Type == Type).ToList();
        return Config((runs.FirstOrDefault(r => r.Key == runKey) ?? runs.FirstOrDefault())?.Config ?? default);
    }

    static string Day(DateTime eventTime) => eventTime.ToString("yyyyMMdd");

    // ---------------------------------------------------------------- the sites

    public static bool IsSite(string? targetId) => targetId is { Length: > 1 } && targetId[0] == 'd';

    /// <summary>The run's sites so far; puts up the ones that are due.</summary>
    List<DigSite> Upkeep(EventRun run, HuntConfig c, DateTime now)
    {
        int due = c.sites + c.sitesPerDay * (int)(now - run.Start).TotalDays;
        var sites = db.DigSites(run.Key);
        if (sites.Count >= due) return sites;
        lock (Gate)
        {
            int have = db.DigSites(run.Key).Count;
            if (have == 0) db.DropOldDigs(run.Key);
            var rng = Random.Shared;
            var taken = have < due ? map.Footprints(GameDatabase.DefaultShardId) : [];
            for (int n = have; n < due; n++)
            {
                (int x, int y) at = (-1, -1);
                for (int t = 0; t < 4000 && at.x < 0; t++)
                {
                    int x = rng.Next(3, WorldMapService.MapSize - 3), y = rng.Next(3, WorldMapService.MapSize - 3);
                    if (!taken.Any(o => Math.Abs(o.x - x) <= o.r && Math.Abs(o.y - y) <= o.r)) at = (x, y);
                }
                if (at.x < 0) { log.LogWarning("Treasure hunt {Run}: no room for a site", run.Key); break; }
                taken.Add((at.x, at.y, 2));
                int roll = rng.Next(c.poorOdds + c.richOdds + c.guardedOdds);
                db.AddDigSite("d" + Guid.NewGuid().ToString("N")[..12], run, at.x, at.y, roll < c.poorOdds ? DigHint.Poor : roll < c.poorOdds + c.richOdds ? DigHint.Rich : DigHint.Guarded);
            }
        }
        return db.DigSites(run.Key);
    }

    /// <summary>Where a squad would go, or null when the site is gone.</summary>
    public (int x, int y)? Position(string siteId) => db.DigSite(siteId) is { Digger.Length: 0 } s && (Kingdom.KeyPart == "" ? !s.RunKey.Contains('~') : s.RunKey.Contains(Kingdom.KeyPart)) && s.RunEnds > EventClock.Now ? (s.X, s.Y) : null;

    // ---------------------------------------------------------------- scouting

    /// <summary>The player's Hamsa flies to a site; what it is shows once it is there. Null, or why not.</summary>
    public string? Scout(string playerId, string siteId)
    {
        if (!IsSite(siteId) || Position(siteId) is not { } at) return "invalid_target";
        if (db.GetWorldCastle(playerId) is not { X: >= 0 } home) return "no_castle";
        var now = DateTime.UtcNow;
        if (db.DigScouts(playerId).Values.Any(s => s.Seen > now)) return "hamsa_out";
        Know(playerId, siteId, now.AddSeconds(WorldMarchRules.TripSeconds(home.X, home.Y, at.x, at.y) / WorldMarchRules.ScoutSpeed));
        return null;
    }

    /// <summary>Remembers that the player knows the site from then on, with guards of a strength for them.</summary>
    DigScout Know(string playerId, string siteId, DateTime seen)
    {
        if (db.DigScouts(playerId).GetValueOrDefault(siteId) is { } known) return known;
        int power = 0, level = 0;
        if (db.DigSite(siteId) is { Hint: DigHint.Guarded } site)
        {
            int best = WorldCastleRules.BestFivePower(db, heroes.Catalog, playerId);
            power = Math.Max(100, (int)((best > 0 ? best : 1500) * ConfigOf(site.RunKey, EventClock.Now).guardPower));
            level = Guards(siteId, power).FirstOrDefault()?.Level ?? 1;
        }
        db.AddDigScout(siteId, playerId, seen, power, level);
        return new DigScout(seen, power, level);
    }

    static string[] Cast(string siteId) => BeastTypes.Villains(siteId, GuardCount);
    List<FightUnit> Guards(string siteId, int power) => BotTeamGenerator.TeamOfPower(heroes.Catalog, siteId, power, villains: true, cast: Cast(siteId));

    // ---------------------------------------------------------------- digging

    /// <summary>Why the player can't send a squad there, or null.</summary>
    public string? CanMarch(string playerId, string siteId, bool rally)
    {
        if (rally || db.DigSite(siteId) is not { } site) return "invalid_target";
        int coming = db.ListMarches(playerId).Count(m => IsSite(m.TargetId) && !m.Fought);
        return db.DigsOn(playerId, Day(EventClock.Now)) + coming >= ConfigOf(site.RunKey, EventClock.Now).digsPerDay ? "dig_limit" : null;
    }

    /// <summary>A squad gets to a site: guards are fought first, then it digs. The report, or null when there is nothing to tell (it just digs).</summary>
    public WorldPveFightDto? Arrive(string playerId, WorldMarchRow march, MarchMeta? meta)
    {
        var rep = new WorldPveFightDto { marchId = march.Id, targetId = march.TargetId, resolvedOnServer = true, siteKind = "dig" };
        WorldPveFightDto Nothing(string why)
        {
            rep.noFight = true;
            rep.title = "No treasure here";
            rep.lines.Add(why + " Your squad is coming back.");
            return rep;
        }
        // the player may only ask now about a squad that got there hours ago
        var arrived = EventClock.Now - (DateTime.UtcNow - march.ArriveUtc);
        var site = db.DigSite(march.TargetId);
        if (site == null || site.RunEnds <= arrived) return Nothing("The treasure hunt is over.");
        if (site.Digger.Length > 0) return Nothing("Someone dug here first.");
        var c = ConfigOf(site.RunKey, EventClock.Now);
        if (db.DigsOn(playerId, Day(arrived)) >= c.digsPerDay) return Nothing($"You have dug {c.digsPerDay} times that day.");

        bool guarded = site.Hint == DigHint.Guarded;
        if (guarded)
        {
            var squad = JsonSerializer.Deserialize<List<string>>(march.HeroesJson) ?? [];
            var attackers = WorldMarchFightTeams.BuildAttackers(db, heroes.Catalog, playerId, squad, meta?.SquadLoadout);
            if (attackers.Count == 0) return Nothing("Your squad is empty.");
            var known = Know(playerId, site.Id, march.ArriveUtc);
            string label = $"Lv {known.Level} Treasure guards";
            long ticks = march.ArriveUtc.ToUniversalTime().Ticks;
            var sim = QuickBattleSim.RunMelee(attackers, Guards(site.Id, known.Power), new MeleeSimRequest { Seed = unchecked((int)(ticks ^ (ticks >> 32)) ^ site.Id.GetHashCode()), MaxRounds = 30 });
            (rep.foes, rep.foeLevel) = ([.. Cast(site.Id)], known.Level);
            rep.won = sim.Outcome == SimBattleRunner.Outcome.LeftWon;
            rep.title = (rep.won ? "Victory · " : "Defeat · ") + label;
            rep.replayId = db.SaveReplay(playerId, sim.Record!, label, db.PlayerName(playerId), label);
            rep.xpPerHero = (int)MathF.Round(known.Level * WorldPveRules.BeastXpPerLevel * (rep.won ? 1f : WorldPveRules.LossXp));
            foreach (var h in squad) db.AddXp(playerId, h, rep.xpPerHero);
            rep.lines.Add($"+{rep.xpPerHero} XP to each hero");
            if (!rep.won)
            {
                rep.downHeroes = squad;
                rep.lines.Add($"Your {squad.Count} hero{(squad.Count == 1 ? " is" : "es are")} down for {WorldPveRules.DownMinutes} min.");
                return rep;
            }
        }
        var ends = march.ArriveUtc.AddMinutes(c.digMinutes);
        if (!db.StartDig(site.Id, playerId, Day(arrived), march.Id, ends))
        {
            if (!guarded) return Nothing("Someone dug here first.");
            rep.lines.Add("Someone else dug here meanwhile. Your squad is coming back.");
            return rep;
        }
        db.SetMarchBack(march.Id, ends + (march.BackUtc - march.ArriveUtc));
        if (!guarded) return null;
        rep.lines.Add($"Your squad digs now, for {c.digMinutes} minutes");
        return rep;
    }

    /// <summary>What the player's squads dug up since they last asked, already in the account.</summary>
    public List<WorldPveFightDto> Finished(string playerId, DateTime utcNow)
    {
        var done = new List<WorldPveFightDto>();
        foreach (var site in db.OpenDigs(playerId).Where(s => s.DigEnds <= utcNow))
        {
            if (!db.PayDig(site.Id)) continue;
            var given = boards.Give(playerId, [Roll(ConfigOf(site.RunKey, EventClock.Now).Finds(site.Hint), Random.Shared)]);
            done.Add(new WorldPveFightDto
            {
                marchId = site.MarchId, targetId = site.Id, siteKind = "dig", resolvedOnServer = true, noFight = true, won = given.Count > 0, title = "Treasure found!",
                lines = [$"Your squad dug it up at X {site.X} · Y {site.Y} and is coming home."],
                rewards = given.Select(r => new RewardLineDto { kind = r.kind == "heroShards" ? "hero_shards" : r.kind, amount = r.amount, heroId = r.id }).ToList(),
            });
        }
        return done;
    }

    static EventReward Roll(List<DigFind> finds, Random rng)
    {
        int roll = rng.Next(finds.Sum(f => f.weight));
        foreach (var f in finds)
        {
            roll -= f.weight;
            if (roll >= 0) continue;
            int amount = rng.Next(f.min, f.max + 1);
            return new EventReward(f.kind, amount >= 1000 ? amount / 100 * 100 : amount);
        }
        throw new InvalidOperationException("unreachable: the roll is below the weights' sum");
    }

    // ---------------------------------------------------------------- what the game shows

    /// <summary>The hunt on the map for this player, or null when none runs.</summary>
    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run.Config);
        var utc = DateTime.UtcNow;
        var open = Upkeep(run, c, now).Where(s => s.Digger.Length == 0 || s.DigEnds > utc).ToList();
        var known = db.DigScouts(playerId);
        var next = run.Start.AddDays((int)(now - run.Start).TotalDays + 1);
        object[] Table(DigHint hint) { var t = c.Finds(hint); int all = t.Sum(f => f.weight); return [.. t.Select(f => new { f.kind, f.min, f.max, percent = (int)Math.Round(100.0 * f.weight / all) })]; }
        return new
        {
            name = run.Name, endsUtc = run.End.ToString("O"), used = db.DigsOn(playerId, Day(now)), perDay = c.digsPerDay, c.digMinutes,
            left = open.Count(s => s.Digger.Length == 0), nextUtc = next < run.End ? next.ToString("O") : "", nextSites = c.sitesPerDay,
            poor = Table(DigHint.Poor), rich = Table(DigHint.Rich), guarded = Table(DigHint.Guarded),
            sites = open.Select(s =>
            {
                var k = known.GetValueOrDefault(s.Id) is { } d && d.Seen <= utc ? d : null;
                bool guards = k != null && s.Hint == DigHint.Guarded;
                return new
                {
                    id = s.Id, x = s.X, y = s.Y, hint = k == null ? -1 : (int)s.Hint, digEndsUtc = s.DigEnds?.ToString("O") ?? "", mine = s.Digger == playerId,
                    level = guards ? k!.Level : 0, power = guards ? k!.Power : 0, heroes = guards ? Cast(s.Id) : [],
                };
            }),
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var c = Config(run.Config);
        int used = db.DigsOn(playerId, Day(now)), left = Math.Max(0, c.digsPerDay - used);
        return (left > 0 ? $"{left} dig{(left == 1 ? "" : "s")} left today" : "No digs left today", used, c.digsPerDay, 0);
    }

    // ---------------------------------------------------------------- development

    /// <summary>finish: the player's squads are done digging now. again: today's digs are free again. reveal: every site is scouted.</summary>
    public string? Debug(string playerId, string action, DateTime now)
    {
        var utc = DateTime.UtcNow;
        switch (action)
        {
            case "finish":
                var marches = db.ListMarches(playerId);
                foreach (var s in db.OpenDigs(playerId))
                {
                    if (marches.FirstOrDefault(m => m.Id == s.MarchId) is { } m && s.DigEnds > utc) db.SetMarchBack(m.Id, m.BackUtc - (s.DigEnds.Value - utc));
                    db.EndDig(s.Id, utc);
                }
                return null;
            case "again": db.ForgetDigs(playerId); return null;
            case "reveal":
                if (EventSchedule.Active(Type, now) is not { } run) return "not_running";
                foreach (var s in Upkeep(run, Config(run.Config), now).Where(s => s.Digger.Length == 0)) Know(playerId, s.Id, utc);
                return null;
            default: return "unknown_action";
        }
    }
}
