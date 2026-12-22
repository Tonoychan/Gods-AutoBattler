using System.Text.Json;
using BattleSim;

sealed record BrawlRow(string TeamJson, string OfferJson, int Held, int Lost);
/// <summary>One of the opponents to choose from. An id starting with "bot:" is made up, where there are too few players.</summary>
sealed record BrawlFoe(string id, long rating);

/// <summary>The schedule entry's config; a part it leaves out is the built-in one. heroes: five, skillPool: ten (two for each hero).
/// milestones: chests by wins of the run.</summary>
sealed record BrawlConfig(List<string>? heroes, List<string>? skillPool, int level, int star, int fightsPerDay, int points, List<EventTier>? milestones, List<EventRankBand>? rankRewards);

/// <summary>
/// Mirror Brawl (event 10): everybody has the same five heroes and ten skills at the same level, owned or not; only the places and who has
/// which skill differ. Fights are against the teams other players left (which also defend for them): the winner's rating rises by as much
/// as the loser's falls. The rating starts anew with each run.
/// </summary>
sealed class MirrorBrawl(GameDatabase db, EventBoards boards, HeroCombatData heroes)
{
    public const string Type = "mirrorBrawl";
    const string BotFoe = "bot:";
    const int StartRating = 1000, Offers = 3, Near = 12, BoardRows = 50, Rounds = 30, SkillsEach = 2, TeamSize = 5;
    static readonly object Gate = new();
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    static readonly string[] BotNames = ["Ravi", "Meera", "Arjun", "Kabir", "Isha", "Dev", "Anya", "Rohan", "Tara", "Vikram", "Leela", "Nikhil", "Priya", "Aarav", "Diya", "Kiran"];

    // the built-in weeks: two tanks, a healer or supporter, two attackers; the skills change on another beat, so weeks rarely repeat.
    // Only heroes with their own art for now: add others as theirs is made
    static readonly string[][] HeroWeeks =
    [
        ["Hanuman", "Ganesha", "Lakshmi", "Shiva", "Rama"], ["Hanuman", "Ganesha", "Vishnu", "Durga", "Kali"], ["Hanuman", "Ganesha", "Krishna", "Rama", "Durga"], ["Hanuman", "Ganesha", "Brahma", "Shiva", "Kali"],
    ];
    static readonly string[][] SkillWeeks =
    [
        ["01_TwinStrike", "04_ArmourBreaker", "05_StunningBash", "07_VenomEdge", "20_WarCry", "21_HealingLight", "33_TauntingRoar", "34_IronSkin", "38_Thorns", "42_CriticalEye"],
        ["02_Cleave", "08_EmberStrike", "13_Momentum", "16_Thunderclap", "22_Rejuvenate", "26_GuardianWard", "35_SpiritWard", "36_Evasion", "43_BrutalCrits", "45_CounterStance"],
        ["03_RendingBlow", "09_ExecutionersEdge", "15_FireArrowVolley", "24_Dispel", "28_WeakeningCurse", "32_Rally", "37_VampiricAura", "44_Regeneration", "46_Fortify", "49_Precision"],
    ];

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);
    static readonly BrawlConfig Default = new(null, null, 30, 3, 5, 20,
        [new(3, [R("tokens", 30), R("coins", 4000)]), new(10, [R("tokens", 60), R("heroShards", 5), R("gems", 40)]), new(25, [R("tokens", 120), R("chest", 1, "epic"), R("gems", 80)])],
        [new(1, [R("tokens", 200), R("gems", 200), R("heroShards", 12)]), new(3, [R("tokens", 140), R("gems", 120), R("heroShards", 8)]), new(10, [R("tokens", 80), R("gems", 60), R("heroShards", 4)]),
            new(50, [R("tokens", 40), R("gems", 20)])]);

    BrawlConfig Config(EventRun run)
    {
        var c = EventFights.Config<BrawlConfig>(run);
        static int Num(int? mine, int built) => mine > 0 ? mine.Value : built;
        int week = (int)((run.Start - new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays / 7);   // that day was a Monday
        bool five = c?.heroes?.Distinct().Count() == TeamSize && c.heroes.All(h => heroes.Catalog.TryGet(h, out _));
        bool ten = c?.skillPool?.Distinct().Count() == TeamSize * SkillsEach && c.skillPool.All(s => heroes.Skills.TryGetSkill(s, out _));
        var d = Default;
        return new BrawlConfig(five ? c!.heroes : [.. HeroWeeks[week % HeroWeeks.Length]], ten ? c!.skillPool : [.. SkillWeeks[week % SkillWeeks.Length]], Num(c?.level, d.level), Num(c?.star, d.star),
            Num(c?.fightsPerDay, d.fightsPerDay), Num(c?.points, d.points), EventFights.Or(c?.milestones, d.milestones!).OrderBy(t => t.points).ToList(), EventFights.Or(c?.rankRewards, d.rankRewards!));
    }

    static string WinsKey(EventRun run) => run.Key + "#wins";
    static EventPays WinPays(EventRun run, BrawlConfig c) => new(run.Name, c.milestones!, [], "wins");

    // ---------------------------------------------------------------- teams

    /// <summary>A team nobody touched: the usual places, the skills in order.</summary>
    static List<SquadHeroLoadout> Untouched(BrawlConfig c)
    {
        var taken = new HashSet<(int, int)>();
        return c.heroes!.Select((h, i) =>
        {
            var (x, y) = Formation.Cell(-1, -1, taken);
            return new SquadHeroLoadout { Hero = h, X = x, Y = y, Equipped = [.. c.skillPool!.Skip(i * SkillsEach).Take(SkillsEach)] };
        }).ToList();
    }

    /// <summary>A made-up player's team: always the same for its id.</summary>
    static List<SquadHeroLoadout> BotTeam(BrawlConfig c, string id)
    {
        var rng = new Random((int)(id.Aggregate(2166136261u, (h, ch) => (h ^ ch) * 16777619u) & int.MaxValue));   // string.GetHashCode changes with every start
        var skills = c.skillPool!.OrderBy(_ => rng.Next()).ToList();
        var team = Untouched(c);
        for (int i = 0; i < team.Count; i++) team[i].Equipped = [.. skills.Skip(i * SkillsEach).Take(SkillsEach)];
        return team;
    }

    /// <summary>Why a team can't be used, or null.</summary>
    static string? Check(BrawlConfig c, List<SquadHeroLoadout>? team)
    {
        if (team is not { Count: TeamSize } || !team.Select(t => t.Hero).ToHashSet().SetEquals(c.heroes!)) return "Use this week's five heroes";
        if (team.Any(t => t.X is < 0 or >= Formation.Size || t.Y is < 0 or >= Formation.Size) || team.Select(t => (t.X, t.Y)).Distinct().Count() < TeamSize) return "Each hero needs a place of its own";
        var skills = team.SelectMany(t => t.Equipped ?? []).Where(s => !string.IsNullOrEmpty(s)).ToList();
        if (team.Any(t => (t.Equipped?.Length ?? 0) > SkillsEach) || skills.Any(s => !c.skillPool!.Contains(s!))) return "Use this week's skills, two for each hero";
        return skills.Distinct().Count() < skills.Count ? "Each skill can be on one hero only" : null;
    }

    static string Pack(List<SquadHeroLoadout> team) => JsonSerializer.Serialize(team);
    /// <summary>A saved team, or the untouched one when the week's heroes were changed since.</summary>
    static List<SquadHeroLoadout> Unpack(BrawlConfig c, string json) => MarchLoadoutJson.Parse(json) is { } t && Check(c, t) == null ? t : Untouched(c);

    List<FightUnit> Units(BrawlConfig c, List<SquadHeroLoadout> team, bool left)
    {
        var units = new List<FightUnit>();
        foreach (var t in team)
            if (HeroCombatFactory.TryBuildFightUnit(heroes.Catalog, new MeleeUnitDesc { HeroId = t.Hero, Level = c.level, Rarity = c.star, EquippedSkillIds = t.Equipped }, left, out var u, out _))
            {
                (u.Column, u.Row, u.UniqueSkillLevel) = (t.X, t.Y, Progression.SignatureLevel(c.level));
                units.Add(u);
            }
        return units;
    }

    // ---------------------------------------------------------------- the ladder

    /// <summary>The player's row; the first look puts them on the ladder, with a team that can already be fought.</summary>
    BrawlRow Row(EventRun run, BrawlConfig c, string playerId, DateTime now)
    {
        if (db.Brawl(run.Key, playerId) is { } had) return had;
        if (db.JoinBrawl(run.Key, playerId, Pack(Untouched(c))))
        {
            db.PutEventBoard(run.Key, run.End, EventBoards.ToJson(new EventPays(run.Name, [], c.rankRewards!, "rating")));
            db.AddEventScore(run.Key, playerId, StartRating, now);
        }
        return db.Brawl(run.Key, playerId)!;
    }

    static List<BrawlFoe> Offer(BrawlRow row) => JsonSerializer.Deserialize<List<BrawlFoe>>(row.OfferJson, Json) ?? [];

    /// <summary>Three others of about the player's rating; not the ones just offered while there are enough.</summary>
    List<BrawlFoe> NewOffer(EventRun run, string playerId, List<BrawlFoe> old)
    {
        long mine = db.EventStanding(run.Key, playerId).score;
        var near = db.BrawlersNear(run.Key, playerId, mine, Near);
        var pick = near.OrderBy(p => old.Any(o => o.id == p.id)).ThenBy(_ => Random.Shared.Next()).Take(Offers).Select(p => new BrawlFoe(p.id, p.rating)).ToList();
        while (pick.Count < Offers) pick.Add(new BrawlFoe(BotFoe + Guid.NewGuid().ToString("N")[..10], Math.Max(0, mine + Random.Shared.Next(-6, 7) * 10)));
        pick = [.. pick.OrderByDescending(p => p.rating)];
        db.SetBrawlOffer(run.Key, playerId, JsonSerializer.Serialize(pick));
        return pick;
    }

    static string BotName(string id) => BotNames[id.Sum(ch => ch) % BotNames.Length];

    (string name, string avatar) Who(BrawlConfig c, string id) => id.StartsWith(BotFoe) ? (BotName(id), c.heroes![id.Sum(ch => ch) % c.heroes.Count])
        : db.GetPlayerCastle(id) is { } p ? (p.Name + (string.IsNullOrEmpty(p.Tag) ? "" : $" [{p.Tag}]"), p.Avatar) : ("Player", "");

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run);
        var row = Row(run, c, playerId, now);
        var offer = Offer(row);
        if (offer.Count == 0) offer = NewOffer(run, playerId, offer);
        var claims = db.EventClaims(WinsKey(run), playerId);
        var (rating, rank) = db.EventStanding(run.Key, playerId);
        var day = now.Date.AddDays(1);
        return new
        {
            name = run.Name, endsUtc = run.End.ToString("O"), resetUtc = (day < run.End ? day : run.End).ToString("O"), c.heroes, skills = c.skillPool, c.level, c.star, c.points,
            team = Unpack(c, row.TeamJson).Select(t => new { hero = t.Hero, x = t.X, y = t.Y, skills = Enumerable.Range(0, SkillsEach).Select(i => i < t.Equipped.Length ? t.Equipped[i] ?? "" : "") }),
            rating, rank, fights = Math.Max(0, c.fightsPerDay - db.ReportedActivity(playerId, Type, now)), fightsPerDay = c.fightsPerDay, held = row.Held, lost = row.Lost,
            // a player's rating now, not when they were offered
            foes = offer.Select(f => (f, who: Who(c, f.id))).Select(x => new { x.f.id, x.who.name, x.who.avatar, rating = x.f.id.StartsWith(BotFoe) ? x.f.rating : db.EventStanding(run.Key, x.f.id).score }),
            wins = db.EventStanding(WinsKey(run), playerId).score, tiers = c.milestones!.Select(t => new { t.points, t.rewards, claimed = EventBoards.Claimed(claims, t) }),
            board = boards.Board(run.Key, playerId, BoardRows), ranks = c.rankRewards,
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var c = Config(run);
        int left = Math.Max(0, c.fightsPerDay - db.ReportedActivity(playerId, Type, now));
        long wins = db.EventStanding(WinsKey(run), playerId).score;
        return (left > 0 ? $"{left} fight{(left == 1 ? "" : "s")} left today" : "No fights left today", wins, (c.milestones!.FirstOrDefault(t => t.points > wins) ?? c.milestones!.Last()).points,
            EventFights.Claimable(db, WinsKey(run), playerId, c.milestones!));
    }

    public string? Save(string playerId, string? teamJson, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "Mirror Brawl is over";
        var c = Config(run);
        var team = MarchLoadoutJson.Parse(teamJson);
        if (Check(c, team) is { } why) return why;
        Row(run, c, playerId, now);
        db.SetBrawlTeam(run.Key, playerId, Pack(team!));
        return null;
    }

    public string? Reroll(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "Mirror Brawl is over";
        var c = Config(run);
        NewOffer(run, playerId, Offer(Row(run, c, playerId, now)));
        return null;
    }

    public (object? fight, string? error) Fight(string playerId, string? foeId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return (null, "Mirror Brawl is over");
        var c = Config(run);
        lock (Gate)   // one after the other: an offer is fought once, and nobody's rating is counted from an old one
        {
            var row = Row(run, c, playerId, now);
            var offer = Offer(row);
            if (offer.FirstOrDefault(f => f.id == foeId) is not { } foe) return (null, "Choose one of the three opponents");
            bool bot = foe.id.StartsWith(BotFoe);
            var theirs = bot ? BotTeam(c, foe.id) : db.Brawl(run.Key, foe.id) is { } them ? Unpack(c, them.TeamJson) : null;
            if (theirs == null) { NewOffer(run, playerId, offer); return (null, "They left the ladder. Here are new opponents"); }
            if (db.AddReportedActivity(playerId, Type, 1, c.fightsPerDay, now) == 0) return (null, "No fights left today");
            string name = Who(c, foe.id).name;
            var res = EventFights.Fight(db, playerId, Units(c, Unpack(c, row.TeamJson), true), Units(c, theirs, false), run.Name, name, Rounds);
            bool won = res.Outcome == SimBattleRunner.Outcome.LeftWon;
            int mine = Move(run, playerId, won ? c.points : -c.points, now);
            if (!bot)
            {
                Move(run, foe.id, won ? -c.points : c.points, now);
                db.AddBrawlDefence(run.Key, foe.id, !won);
            }
            if (won)
            {
                db.PutEventBoard(WinsKey(run), run.End, EventBoards.ToJson(WinPays(run, c)));
                db.AddEventScore(WinsKey(run), playerId, 1, now);
            }
            NewOffer(run, playerId, offer);
            string change = $"{(mine >= 0 ? "+" : "")}{mine} rating";
            return (new { record = res.Record, head = won ? "BRAWL WON" : "BRAWL LOST", text = $"{(won ? "Won" : "Lost")} against {name}. {change}", best = false, won }, null);
        }
    }

    /// <summary>Changes a rating, never below 0; returns by how much.</summary>
    int Move(EventRun run, string playerId, int by, DateTime now)
    {
        by = (int)Math.Max(by, -db.EventStanding(run.Key, playerId).score);
        if (by != 0) db.AddEventScore(run.Key, playerId, by, now);
        return by;
    }

    public (List<EventReward>? given, string? error) Claim(string playerId, int wins, DateTime now) =>
        EventSchedule.Active(Type, now) is not { } run ? (null, "Mirror Brawl is over") : boards.Claim(WinsKey(run), playerId, WinPays(run, Config(run)), wins);

    // ---------------------------------------------------------------- development

    public void Debug(string playerId, int wins, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return;
        var c = Config(run);
        Row(run, c, playerId, now);
        db.PutEventBoard(WinsKey(run), run.End, EventBoards.ToJson(WinPays(run, c)));
        db.AddEventScore(WinsKey(run), playerId, wins, now);
    }
    public IEnumerable<(string key, long mine, Func<long, long> near)> Boards(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is { } run) yield return (run.Key, 0, _ => StartRating + Random.Shared.Next(-10, 16) * 20);
    }
}

sealed record BrawlTeamBody(string? heroesLoadout);
sealed record BrawlFightBody(string? foe);
