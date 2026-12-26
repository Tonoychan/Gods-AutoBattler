using System.Text.Json;
using BattleSim;

/// <summary>One enemy of an event fight. level / rarity left out: the event's own.</summary>
sealed record EventFoe(string hero, int level = 0, int rarity = -1);

/// <summary>What the fights of events share (Docs/Events.md phase 2): the server builds both teams, fights, and hands back the
/// match record, which the game plays as it is.</summary>
static class EventFights
{
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    /// <summary>An event's config from its schedule entry, or null (nothing there, or it can't be read).</summary>
    public static T? Config<T>(EventRun run) where T : class
    {
        if (run.Config.ValueKind != JsonValueKind.Object) return null;
        try { return run.Config.Deserialize<T>(Json); }
        catch (JsonException e) { Console.Error.WriteLine($"{run.Id}: config not read, the built-in numbers are used: {e.Message}"); return null; }
    }

    public static List<T> Or<T>(List<T>? mine, List<T> built) => mine is { Count: > 0 } ? mine : built;

    /// <summary>The player's team from the lineup the game sent (as for a march): only owned heroes and skills, each once,
    /// with the server's own levels.</summary>
    public static (List<FightUnit>? team, string? error) Mine(GameDatabase db, HeroCombatCatalog catalog, string playerId, string? loadoutJson)
    {
        var loadout = MarchLoadoutJson.Parse(loadoutJson)?.Where(l => !string.IsNullOrWhiteSpace(l.Hero)).ToList();
        if (loadout is not { Count: > 0 }) return (null, "Set up your lineup first");
        if (loadout.Count > WorldCastleRules.MaxSimHeroes) return (null, $"At most {WorldCastleRules.MaxSimHeroes} heroes");
        var heroes = loadout.Select(l => l.Hero.Trim()).ToList();
        var skills = loadout.SelectMany(l => l.Equipped ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!).ToList();
        if (heroes.Distinct(StringComparer.OrdinalIgnoreCase).Count() < heroes.Count || skills.Distinct(StringComparer.OrdinalIgnoreCase).Count() < skills.Count)
            return (null, "Each hero and skill can be used once");
        if (heroes.Any(h => !db.OwnsHero(playerId, h))) return (null, "You don't own one of these heroes");
        if (skills.Any(s => !db.OwnsSkill(playerId, s))) return (null, "You don't own one of these skills");
        var team = WorldMarchFightTeams.BuildAttackers(db, catalog, playerId, heroes, loadout);
        return team.Count > 0 ? (team, null) : (null, "Set up your lineup first");
    }

    /// <summary>Villains (or any hero) at a level, at the usual places.</summary>
    public static List<FightUnit> Foes(HeroCombatCatalog catalog, IEnumerable<EventFoe> foes, int level, int rarity)
    {
        var team = new List<FightUnit>();
        foreach (var f in foes)
            if (HeroCombatFactory.TryBuildFightUnit(catalog, new MeleeUnitDesc { HeroId = f.hero, Level = f.level > 0 ? f.level : level, Rarity = f.rarity >= 0 ? f.rarity : rarity }, false, out var unit, out _))
                team.Add(unit);
        return Formation.Place(team);
    }

    /// <summary>Hero XP for every fight (user, 2026-12-26): each of the player's own heroes in it, standing or fallen (as PvpService).</summary>
    public const int HeroXpWin = 25, HeroXpLoss = 10;

    /// <summary>heroXp: false where the caller pays it itself (PvP).</summary>
    public static SimBattleResult Fight(GameDatabase db, string playerId, List<FightUnit> mine, List<FightUnit> foes, string title, string foeName, int maxRounds, bool heroXp = true)
    {
        var res = QuickBattleSim.RunMelee(mine, foes, new MeleeSimRequest { Seed = Random.Shared.Next(), MaxRounds = maxRounds });
        (res.Record!.title, res.Record.leftName, res.Record.rightName) = (title, db.PlayerName(playerId), foeName);
        bool won = res.Outcome == SimBattleRunner.Outcome.LeftWon;
        QuestRewards.Fought(db, playerId, won);
        if (heroXp) HeroXp(db, playerId, mine.Select(u => u.HeroId), won);
        return res;
    }

    /// <summary>Gives the fight's Hero XP to the heroes the player owns (an event's lent or drafted heroes get nothing), each once, five at most.</summary>
    public static void HeroXp(GameDatabase db, string playerId, IEnumerable<string?>? heroes, bool won)
    {
        foreach (var h in (heroes ?? []).Where(h => !string.IsNullOrEmpty(h)).Distinct(StringComparer.OrdinalIgnoreCase).Take(5))
            if (db.OwnsHero(playerId, h!)) db.AddXp(playerId, h!, won ? HeroXpWin : HeroXpLoss);
    }

    /// <summary>"Takes 30% more magical damage".</summary>
    public static string Say(BattleModifier m)
    {
        string more = $"{Math.Abs(m.value):0.#}% {(m.value >= 0 ? "more" : "less")}";
        return m.stat.ToLowerInvariant() switch
        {
            "damagetaken" => $"Takes {more} damage", "physicaltaken" => $"Takes {more} physical damage", "magicaltaken" => $"Takes {more} magical damage",
            "damage" => $"Deals {more} damage", "physicaldamage" => $"Deals {more} physical damage", "magicaldamage" => $"Deals {more} magical damage",
            "healing" => m.value <= -100 ? "Can't be healed" : $"Heals {more}", "hp" => $"Has {more} HP", var s => $"Has {more} {s}",
        };
    }

    public static object Tiers(GameDatabase db, string key, string playerId, List<EventTier> tiers, Func<int, string> label)
    {
        var claims = db.EventClaims(key, playerId);
        return tiers.Select(t => new { t.points, label = label(t.points), t.rewards, claimed = EventBoards.Claimed(claims, t) });
    }

    public static int Claimable(GameDatabase db, string key, string playerId, List<EventTier> tiers)
    {
        long score = db.EventStanding(key, playerId).score;
        var claims = db.EventClaims(key, playerId);
        return tiers.Count(t => t.points <= score && !EventBoards.Claimed(claims, t));
    }
}

sealed record BossRushBoss(string hero, List<BattleModifier> weakness);
sealed record BossRushConfig(List<BossRushBoss>? rotation, int triesPerDay, int level, int rarity, int rounds, List<EventTier>? dailyTiers, List<EventRankBand>? weeklyRanks);

/// <summary>Asura Boss Rush (event 3): every day another villain whose HP can't run out. The best of a few tries counts for the
/// day's chests; the days added up are the board of the run.</summary>
sealed class BossRush(GameDatabase db, EventBoards boards, HeroCombatData heroes)
{
    public const string Type = "bossRush";
    const int BossHp = 50_000_000;   // no team gets near it; it can't be healed either, so what is gone is what was dealt

    static EventReward R(string kind, int amount) => new(kind, amount);
    static BossRushBoss Boss(string hero, string stat) => new(hero, [new BattleModifier("all", stat, 30)]);
    static readonly BossRushConfig Default = new(
        [Boss("Mahishasura", "magicalTaken"), Boss("Kumbhakarna", "magicalTaken"), Boss("Surtr", "physicalTaken"), Boss("Sekhmet", "magicalTaken"), Boss("Narakasura", "physicalTaken"),
            Boss("Hiranyakashipu", "physicalTaken"), Boss("Ravana", "physicalTaken")],
        3, 40, 3, 20,
        [new(500, [R("tokens", 10), R("coins", 1500)]), new(1500, [R("tokens", 15), R("coins", 2500)]), new(3000, [R("tokens", 20), R("heroShards", 2), R("gems", 10)]),
            new(6000, [R("tokens", 30), R("skillShards", 3), R("gems", 20)]), new(10000, [R("tokens", 40), R("heroShards", 5), R("gems", 40)])],
        [new(1, [R("tokens", 250), R("gems", 250), R("heroShards", 15)]), new(3, [R("tokens", 180), R("gems", 150), R("heroShards", 10)]), new(10, [R("tokens", 100), R("gems", 80), R("heroShards", 5)]),
            new(50, [R("tokens", 50), R("gems", 30)])]);

    static BossRushConfig Config(EventRun run)
    {
        var c = EventFights.Config<BossRushConfig>(run);
        static int Or(int? mine, int built) => mine > 0 ? mine.Value : built;
        return new BossRushConfig(EventFights.Or(c?.rotation?.Where(b => !string.IsNullOrEmpty(b?.hero)).ToList(), Default.rotation!), Or(c?.triesPerDay, Default.triesPerDay), Or(c?.level, Default.level),
            Or(c?.rarity, Default.rarity), Or(c?.rounds, Default.rounds), EventFights.Or(c?.dailyTiers, Default.dailyTiers!).OrderBy(t => t.points).ToList(), EventFights.Or(c?.weeklyRanks, Default.weeklyRanks!));
    }

    static BossRushBoss Today(BossRushConfig c, DateTime now) => c.rotation![(int)((now.Date - DateTime.UnixEpoch).TotalDays % c.rotation.Count)];
    static string DayKey(EventRun run, DateTime now) => $"{run.Key}#{now:yyyyMMdd}";
    static string TotalKey(EventRun run) => $"{run.Key}#all";
    static DateTime DayEnd(EventRun run, DateTime now) { var e = now.Date.AddDays(1); return e < run.End ? e : run.End; }
    EventPays DayPays(EventRun run, BossRushConfig c, DateTime now) => new($"{run.Name}, {Name(Today(c, now).hero)}", c.dailyTiers!, [], "damage");
    string Name(string hero) => heroes.Catalog.TryGet(hero, out var e) && e.DisplayName.Length > 0 ? e.DisplayName : hero;

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run);
        var boss = Today(c, now);
        var next = Today(c, now.AddDays(1));
        long best = db.EventStanding(DayKey(run, now), playerId).score;
        return new
        {
            name = run.Name, title = Name(boss.hero), rule = string.Join("\n", (boss.weakness ?? []).Select(EventFights.Say)),
            about = $"It can't be beaten. Deal all the damage you can in {c.rounds} rounds.", next = now.Date.AddDays(1) < run.End ? $"Tomorrow: {Name(next.hero)}" : "",
            endsUtc = run.End.ToString("O"), resetUtc = DayEnd(run, now).ToString("O"),
            enemies = new[] { new { boss.hero, c.level, c.rarity } }, tries = Math.Max(0, c.triesPerDay - db.ReportedActivity(playerId, Type, now)), triesPerDay = c.triesPerDay,
            best, bestText = best > 0 ? $"Best today: {best:N0} damage" : "No try yet today",
            toNext = c.dailyTiers!.FirstOrDefault(t => t.points > best) is { } up ? $"Damage chests: {up.points - best:N0} more for the next one" : "Every damage chest is reached!",
            trials = db.EventClaims(DayKey(run, now), playerId).Where(x => x.StartsWith("try")).Select(x => x.Split(':')).OrderBy(x => x[0], StringComparer.Ordinal).Select(x => long.Parse(x[1])),
            coming = Enumerable.Range(1, 5).Select(d => now.Date.AddDays(d)).Where(d => d < run.End).Select(d => new { Today(c, d).hero, day = d.ToString("ddd", System.Globalization.CultureInfo.InvariantCulture) }),
            tiers = EventFights.Tiers(db, DayKey(run, now), playerId, c.dailyTiers!, p => p.ToString("N0")),
            board = boards.Board(TotalKey(run), playerId, 50), ranks = c.weeklyRanks,
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var c = Config(run);
        int left = Math.Max(0, c.triesPerDay - db.ReportedActivity(playerId, Type, now));
        return ($"Today: {Name(Today(c, now).hero)}. {(left == 0 ? "No tries left" : left == 1 ? "1 try left" : $"{left} tries left")}", 0, 0, EventFights.Claimable(db, DayKey(run, now), playerId, c.dailyTiers!));
    }

    /// <summary>Keeps a try when it is the day's best; returns by how much.</summary>
    long Keep(EventRun run, BossRushConfig c, string playerId, long damage, DateTime now)
    {
        db.PutEventBoard(DayKey(run, now), DayEnd(run, now), EventBoards.ToJson(DayPays(run, c, now)));
        db.PutEventBoard(TotalKey(run), run.End, EventBoards.ToJson(new EventPays($"{run.Name}, whole week", [], c.weeklyRanks!, "damage")));
        long more = db.RaiseEventScore(DayKey(run, now), playerId, damage, now);
        if (more > 0) db.AddEventScore(TotalKey(run), playerId, more, now);
        KingdomWar.Count(db, playerId, Type, more, now);
        return more;
    }

    // ---- development (EventCheats)
    public void Debug(string playerId, long damage, DateTime now) { if (EventSchedule.Active(Type, now) is { } run) Keep(run, Config(run), playerId, damage, now); }
    public void ForgetTries(string playerId, DateTime now) { if (EventSchedule.Active(Type, now) is { } run) db.ForgetEventClaims(DayKey(run, now), playerId, "try"); }
    public IEnumerable<(string key, long mine, Func<long, long> near)> Boards(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) yield break;
        string key = TotalKey(run);
        yield return (key, db.EventStanding(key, playerId).score, m => (long)(Math.Max(m, 3000) * (0.3 + 1.2 * Random.Shared.NextDouble())));
    }

    public (object? fight, string? error) Fight(string playerId, string? loadout, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return (null, "The Boss Rush is over");
        var c = Config(run);
        var (mine, error) = EventFights.Mine(db, heroes.Catalog, playerId, loadout);
        if (mine == null) return (null, error);
        var boss = Today(c, now);
        var foe = EventFights.Foes(heroes.Catalog, [new EventFoe(boss.hero)], c.level, c.rarity);
        if (foe.Count == 0) return (null, "This boss isn't ready");
        foe[0].MaxHp = foe[0].Hp = BossHp;
        foe[0].Scale = 1.5f;
        BattleModifier.Apply(foe, (boss.weakness ?? []).Append(new BattleModifier("all", "healing", -1000)));
        if (db.AddReportedActivity(playerId, Type, 1, c.triesPerDay, now) == 0) return (null, "No tries left today");
        var res = EventFights.Fight(db, playerId, mine, foe, Name(boss.hero), Name(boss.hero), c.rounds);
        long damage = Math.Max(0, BossHp - res.RightHp);
        long more = Keep(run, c, playerId, damage, now);
        db.TryEventClaim(DayKey(run, now), playerId, $"try{db.ReportedActivity(playerId, Type, now)}:{damage}");
        return (new { record = res.Record, head = $"{damage:N0} DAMAGE", text = $"{damage:N0} damage" + (more > 0 ? ". Your best today!" : ""), best = more > 0 }, null);
    }

    public (List<EventReward>? given, string? error) Claim(string playerId, int points, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return (null, "The Boss Rush is over");
        return boards.Claim(DayKey(run, now), playerId, DayPays(run, Config(run), now), points);
    }
}

sealed record TandavaConfig(List<EventFoe>? enemies, int level, int rarity, List<EventTier>? bands, List<EventRankBand>? ranks);

/// <summary>Shiva's Tandava (event 6): one fixed team, as many tries as you like, won in as few rounds as possible; equal
/// rounds: more HP left. A band's points are its rounds in the config (30 = any win).</summary>
sealed class Tandava(GameDatabase db, EventBoards boards, HeroCombatData heroes)
{
    public const string Type = "tandava";
    const int Rounds = 30;

    static EventReward R(string kind, int amount) => new(kind, amount);
    static readonly TandavaConfig Default = new(null, 15, 1,
        [new(30, [R("tokens", 20), R("coins", 3000)]), new(10, [R("tokens", 30), R("coins", 5000)]), new(7, [R("tokens", 40), R("heroShards", 3), R("gems", 20)]),
            new(5, [R("tokens", 60), R("skillShards", 5), R("gems", 40)]), new(3, [R("tokens", 80), R("heroShards", 8), R("gems", 80)])],
        [new(1, [R("tokens", 200), R("gems", 200), R("heroShards", 12)]), new(3, [R("tokens", 140), R("gems", 120), R("heroShards", 8)]), new(10, [R("tokens", 80), R("gems", 60), R("heroShards", 4)]),
            new(50, [R("tokens", 40), R("gems", 20)])]);

    // one number for the boards: fewer rounds first, then HP left in thousandths
    static long Score(int rounds, int hp) => (100 - rounds) * 1001L + hp;
    static int Need(int rounds) => (int)Score(rounds, 0);
    static int RoundsOf(long score) => (int)(100 - score / 1001);
    public static string Text(long score) => score <= 0 ? "" : $"{RoundsOf(score)} round{(RoundsOf(score) == 1 ? "" : "s")}, {score % 1001 / 10.0:0.#}% HP";

    static TandavaConfig Config(EventRun run)
    {
        var c = EventFights.Config<TandavaConfig>(run);
        // the same five for a whole run, others the next time
        var foes = c?.enemies is { Count: > 0 } mine ? mine : BeastTypes.Villains(run.Key, 5).Select(v => new EventFoe(v)).ToList();
        return new TandavaConfig(foes, c?.level > 0 ? c.level : Default.level, c?.rarity > 0 ? c.rarity : Default.rarity,
            EventFights.Or(c?.bands, Default.bands!).OrderByDescending(b => b.points).Select(b => b with { points = Need(b.points) }).ToList(), EventFights.Or(c?.ranks, Default.ranks!));
    }

    static EventPays Pays(EventRun run, TandavaConfig c) => new(run.Name, c.bands!, c.ranks!, "rounds");
    static string Band(int points) => RoundsOf(points) >= Rounds ? "Win" : $"{RoundsOf(points)} rounds";

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run);
        long best = db.EventStanding(run.Key, playerId).score, tried = db.EventStanding(run.Key + "#tries", playerId).score;
        return new
        {
            name = run.Name, title = "This week's five", rule = $"Level {c.level}, the same for everyone", about = "Win in as few rounds as you can. Same rounds? More HP left ranks higher.", next = "",
            rounds = best > 0 ? RoundsOf(best) : 0, sub = tried == 0 ? "No try yet" : (best > 0 ? $"{best % 1001 / 10.0:0}% HP left, " : "Not won yet, ") + $"tried {tried} time{(tried == 1 ? "" : "s")}",
            toNext = c.bands!.FirstOrDefault(b => b.points > best) is not { } up ? "Every chest is reached!" : best <= 0 ? "Win once for the first chest" : $"{RoundsOf(best) - RoundsOf(up.points)} round{(RoundsOf(best) - RoundsOf(up.points) == 1 ? "" : "s")} faster for the next chest",
            endsUtc = run.End.ToString("O"), resetUtc = run.End.ToString("O"),
            enemies = c.enemies!.Select(e => new { e.hero, level = e.level > 0 ? e.level : c.level, rarity = e.rarity >= 0 ? e.rarity : c.rarity }), tries = -1, triesPerDay = 0,
            best, bestText = best > 0 ? "Your best win" : "Not won yet",
            tiers = EventFights.Tiers(db, run.Key, playerId, c.bands!, Band), board = boards.Board(run.Key, playerId, 50, s => $"{RoundsOf(s)} r, {s % 1001 / 10.0:0}%"), ranks = c.ranks,
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        long best = db.EventStanding(run.Key, playerId).score;
        return (best > 0 ? "Your best: " + Text(best) : "Win one fight as fast as you can.", 0, 0, EventFights.Claimable(db, run.Key, playerId, Config(run).bands!));
    }

    // ---- development (EventCheats)
    public void Debug(string playerId, int rounds, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return;
        db.PutEventBoard(run.Key, run.End, EventBoards.ToJson(Pays(run, Config(run))));
        db.RaiseEventScore(run.Key, playerId, Score(rounds, 900), now);
    }
    public IEnumerable<(string key, long mine, Func<long, long> near)> Boards(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is { } run) yield return (run.Key, 0, _ => Score(Random.Shared.Next(3, 25), Random.Shared.Next(100, 1000)));
    }

    public (object? fight, string? error) Fight(string playerId, string? loadout, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return (null, "The Tandava is over");
        var c = Config(run);
        var (mine, error) = EventFights.Mine(db, heroes.Catalog, playerId, loadout);
        if (mine == null) return (null, error);
        var foes = EventFights.Foes(heroes.Catalog, c.enemies!, c.level, c.rarity);
        if (foes.Count == 0) return (null, "This fight isn't ready");
        var res = EventFights.Fight(db, playerId, mine, foes, run.Name, "Shiva's trial", Rounds);
        db.AddEventScore(run.Key + "#tries", playerId, 1, now);
        // at the last round the side with more HP wins: that is not a win here
        if (res.Outcome != SimBattleRunner.Outcome.LeftWon || res.RightAlive > 0) return (new { record = res.Record, head = "NOT WON", text = "Not won this time", best = false }, null);
        long hp = res.Record!.leftHp.Sum(h => (long)h), max = Math.Max(1, mine.Sum(u => (long)u.MaxHp));
        long score = Score(res.Rounds, (int)Math.Clamp(hp * 1000 / max, 0, 1000));
        db.PutEventBoard(run.Key, run.End, EventBoards.ToJson(Pays(run, c)));
        bool best = db.RaiseEventScore(run.Key, playerId, score, now) > 0;
        return (new { record = res.Record, head = $"WON IN {res.Rounds} ROUND{(res.Rounds == 1 ? "" : "S")}", text = "Won in " + Text(score) + (best ? ". Your best!" : ""), best }, null);
    }

    public (List<EventReward>? given, string? error) Claim(string playerId, int points, DateTime now) =>
        EventSchedule.Active(Type, now) is not { } run ? (null, "The Tandava is over") : boards.Claim(run.Key, playerId, Pays(run, Config(run)), points);
}

sealed record EventFightBody(string? heroesLoadout);
