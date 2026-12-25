using System.Text.Json;
using BattleSim;

sealed record DraftRow(string RunKey, string RunName, DateTime Ends, int Version, string StateJson);

/// <summary>A hero of a drafted team. x, y: its place (x 0 = the front); skills: up to two.</summary>
sealed class DraftHero
{
    public string hero { get; set; } = "";
    public int x { get; set; }
    public int y { get; set; }
    public int star { get; set; }
    public List<string> skills { get; set; } = [];
}

/// <summary>An upgrade after a win. kind: hero (id takes a place), skill (id), star.</summary>
sealed record DraftUpgrade(string kind, string id = "");

/// <summary>A run as it is stored. Everything offered is here before the player sees it, and every pick is checked against it.</summary>
sealed class DraftState
{
    /// <summary>pick, run, shop or over.</summary>
    public string stage { get; set; } = "pick";
    public int wins { get; set; }
    public int losses { get; set; }
    public List<string> offer { get; set; } = [];
    public List<DraftUpgrade> shop { get; set; } = [];
    public List<DraftHero> team { get; set; } = [];
    public string foeName { get; set; } = "";
    public string foeAvatar { get; set; } = "";
    public List<DraftHero> foe { get; set; } = [];
}

/// <summary>What a run pays from this many wins on.</summary>
sealed record DraftPrize(int wins, List<EventReward> rewards);

/// <summary>The schedule entry's config; a part it leaves out is the built-in one. With all prizes, one of the drafted heroes at the most
/// wins (heroShards when it is owned already).</summary>
sealed record DraftConfig(int level, int star, int tokenPrice, int runsPerDay, int heroShards, List<DraftPrize>? prizes);

/// <summary>
/// Kurukshetra Draft (event 9): five times the player takes one of three heroes, all at the same level and star; then that team fights other
/// drafted teams with as many wins and losses, until seven wins or three losses. A win gives an upgrade for the run. Where no other player
/// has the record, a bot stands in that drafted by the same rules. A run stays where it was when the game is closed.
/// </summary>
sealed class KurukshetraDraft(GameDatabase db, EventBoards boards, HeroCombatData heroes, GachaPool pool, TokenShop tokens)
{
    public const string Type = "kurukshetraDraft";
    const int TeamSize = 5, Choices = 3, MaxWins = 7, MaxLosses = 3, SkillsEach = 2, MaxStar = 5, Rounds = 30;
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    static readonly string[] BotNames = ["Ravi", "Meera", "Arjun", "Kabir", "Isha", "Dev", "Anya", "Rohan", "Tara", "Vikram", "Leela", "Nikhil", "Priya", "Aarav", "Diya", "Kiran"];

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);
    // runs a day: a run costs less than it usually pays, so without an end to them tokens would be free
    static readonly DraftConfig Default = new(30, 3, 100, 3, 10,
        [new(0, [R("tokens", 50)]), new(2, [R("tokens", 150), R("coins", 5000)]), new(4, [R("tokens", 300), R("heroShards", 10)]), new(6, [R("tokens", 500), R("chest", 1, "epic")]), new(7, [R("tokens", 800)])]);

    static DraftConfig Config(EventRun? run)
    {
        var c = run == null ? null : EventFights.Config<DraftConfig>(run);
        static int Num(int? mine, int built) => mine > 0 ? mine.Value : built;
        var d = Default;
        var prizes = EventFights.Or(c?.prizes, d.prizes!).OrderBy(p => p.wins).ToList();
        if (prizes[0].wins > 0) prizes.Insert(0, new DraftPrize(0, []));
        return new DraftConfig(Num(c?.level, d.level), Math.Min(MaxStar, Num(c?.star, d.star)), Num(c?.tokenPrice, d.tokenPrice), Num(c?.runsPerDay, d.runsPerDay), Num(c?.heroShards, d.heroShards), prizes);
    }

    // ---------------------------------------------------------------- drafting

    string Role(string hero) => heroes.Catalog.TryGet(hero, out var e) ? e.Role : "";
    static bool Heals(string role) => role is "Healer" or "Support";
    static T Any<T>(IReadOnlyList<T> list) => list[Random.Shared.Next(list.Count)];

    /// <summary>Three heroes the team doesn't have. From the second pick on there is a tank among them while the team has none, from the
    /// third a healer or supporter, so nobody has to go without.</summary>
    List<string> Offer(List<DraftHero> team)
    {
        var free = heroes.Catalog.ListHeroIds().Where(h => heroes.Catalog.TryGet(h, out var e) && e.Playable && team.All(t => t.hero != h)).OrderBy(_ => Random.Shared.Next()).ToList();
        var offer = new List<string>();
        void Need(Func<string, bool> role) { if (free.FirstOrDefault(h => role(Role(h))) is { } h) offer.Add(h); }
        if (team.Count >= 1 && !team.Any(t => Role(t.hero) == "Tank")) Need(r => r == "Tank");
        if (team.Count >= 2 && !team.Any(t => Heals(Role(t.hero)))) Need(Heals);
        offer.AddRange(free.Where(h => !offer.Contains(h)).Take(Choices - offer.Count).ToList());
        return [.. offer.OrderBy(_ => Random.Shared.Next())];
    }

    /// <summary>Tanks in front, healers at the back.</summary>
    void Arrange(List<DraftHero> team)
    {
        var taken = new HashSet<(int, int)>();
        foreach (var t in team.OrderBy(t => Role(t.hero) switch { "Tank" => 0, "Attacker" => 1, "Support" => 2, _ => 3 }).ToList()) (t.x, t.y) = Formation.Cell(-1, -1, taken);
    }

    List<DraftUpgrade> Shop(List<DraftHero> team)
    {
        var skills = pool.Skills.Where(s => heroes.Skills.TryGetSkill(s, out _) && !team.Any(t => t.skills.Contains(s))).ToList();
        var shop = new List<DraftUpgrade> { new("hero", Any(heroes.Catalog.ListHeroIds().Where(h => heroes.Catalog.TryGet(h, out var e) && e.Playable && team.All(t => t.hero != h)).ToList())) };
        if (skills.Count > 0) shop.Add(new("skill", Any(skills)));
        shop.Add(new("star"));
        return shop;
    }

    /// <summary>Why an upgrade can't go to this hero, or null when it is done.</summary>
    static string? Upgrade(DraftConfig c, DraftUpgrade u, DraftHero t)
    {
        if (u.kind == "hero") { (t.hero, t.star, t.skills) = (u.id, c.star, []); return null; }
        if (u.kind == "star")
        {
            if (t.star >= MaxStar) return "They already have every star";
            t.star++;
            return null;
        }
        if (t.skills.Count >= SkillsEach) return "They already have two skills";
        t.skills.Add(u.id);
        return null;
    }

    /// <summary>A bot's team after this many wins, drafted and upgraded by the same rules, with a sensible head: it fills the roles.</summary>
    List<DraftHero> BotTeam(DraftConfig c, int wins)
    {
        var team = new List<DraftHero>();
        while (team.Count < TeamSize)
        {
            var offer = Offer(team);
            bool tank = team.Any(t => Role(t.hero) == "Tank"), heal = team.Any(t => Heals(Role(t.hero)));
            string pick = offer.FirstOrDefault(h => !tank && Role(h) == "Tank" || !heal && Heals(Role(h))) ?? offer.FirstOrDefault(h => Role(h) == "Attacker") ?? offer[0];
            team.Add(new DraftHero { hero = pick, star = c.star });
        }
        for (int i = 0; i < wins; i++)
        {
            var options = Shop(team).Where(u => u.kind != "hero").ToList();   // it keeps the team it drafted
            Upgrade(c, Any(options), Any(team));   // one that doesn't fit is lost, as a poor choice would be
        }
        Arrange(team);
        return team;
    }

    void NextFoe(EventRun run, DraftConfig c, string playerId, DraftState s)
    {
        foreach (var (player, json) in db.DraftTeams(run.Key, playerId, s.wins, s.losses, 3))
            if (JsonSerializer.Deserialize<List<DraftHero>>(json, Json) is { Count: TeamSize } team && db.GetPlayerCastle(player) is { } p)
            {
                (s.foe, s.foeName, s.foeAvatar) = (team, p.Name + (string.IsNullOrEmpty(p.Tag) ? "" : $" [{p.Tag}]"), p.Avatar);
                return;
            }
        s.foe = BotTeam(c, s.wins);
        (s.foeName, s.foeAvatar) = (Any(BotNames), s.foe[0].hero);
    }

    List<FightUnit> Units(DraftConfig c, List<DraftHero> team, bool left)
    {
        var units = new List<FightUnit>();
        foreach (var t in team)
            if (HeroCombatFactory.TryBuildFightUnit(heroes.Catalog, new MeleeUnitDesc { HeroId = t.hero, Level = c.level, Rarity = t.star, EquippedSkillIds = [.. t.skills] }, left, out var u, out _))
            {
                (u.Column, u.Row, u.UniqueSkillLevel) = (t.x, t.y, Progression.SignatureLevel(c.level));
                units.Add(u);
            }
        return units;
    }

    // ---------------------------------------------------------------- the run

    /// <summary>Changes the player's run and saves it. change: why not, or null when it did.</summary>
    string? Act(string playerId, string stage, DateTime now, Func<EventRun, DraftConfig, DraftState, string?> change)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "Kurukshetra Draft is over";
        if (db.Draft(playerId) is not { } row || row.RunKey != run.Key) return "Start a run first";
        var s = JsonSerializer.Deserialize<DraftState>(row.StateJson, Json)!;
        if (s.stage != stage) return "The run has moved on. Look again.";
        if (change(run, Config(run), s) is { } why) return why;
        return db.SaveDraft(playerId, row.Version, JsonSerializer.Serialize(s)) ? null : "One thing at a time";
    }

    public string? Start(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "Kurukshetra Draft is over";
        if (db.Draft(playerId) != null) return "You already have a run";
        var c = Config(run);
        int had = db.ReportedActivity(playerId, Type, now);
        if (had >= c.runsPerDay) return "No more runs today";
        if (had > 0) tokens.Tokens(playerId, now);   // last week's become coins first
        if (had > 0 && !db.SpendEventTokens(playerId, c.tokenPrice)) return "Not enough tokens";
        if (!db.StartDraft(playerId, run, JsonSerializer.Serialize(new DraftState { offer = Offer([]) })))
        {
            if (had > 0) tokens.Add(playerId, c.tokenPrice, now);   // a second tap: the first one started it
            return "You already have a run";
        }
        db.AddReportedActivity(playerId, Type, 1, c.runsPerDay, now);
        return null;
    }

    public string? Pick(string playerId, int index, DateTime now) => Act(playerId, "pick", now, (run, c, s) =>
    {
        if (index < 0 || index >= s.offer.Count) return "Choose one of the three";
        s.team.Add(new DraftHero { hero = s.offer[index], star = c.star });
        s.offer = s.team.Count < TeamSize ? Offer(s.team) : [];
        if (s.team.Count < TeamSize) return null;
        Arrange(s.team);
        s.stage = "run";
        NextFoe(run, c, playerId, s);
        return null;
    });

    /// <summary>Moves the team: the same five, each on a place of its own.</summary>
    public string? Place(string playerId, string? teamJson, DateTime now) => Act(playerId, "run", now, (_, _, s) =>
    {
        var places = MarchLoadoutJson.Parse(teamJson);
        if (places is not { Count: TeamSize } || !places.Select(p => p.Hero).ToHashSet().SetEquals(s.team.Select(t => t.hero))) return "That is another team";
        if (places.Any(p => p.X is < 0 or >= Formation.Size || p.Y is < 0 or >= Formation.Size) || places.Select(p => (p.X, p.Y)).Distinct().Count() < TeamSize) return "Each hero needs a place of its own";
        foreach (var t in s.team) (t.x, t.y) = places.Where(p => p.Hero == t.hero).Select(p => (p.X, p.Y)).First();
        return null;
    });

    public (object? fight, string? error) Fight(string playerId, DateTime now)
    {
        object? fight = null;
        string? error = Act(playerId, "run", now, (run, c, s) =>
        {
            db.KeepDraftTeam(run.Key, playerId, s.wins, s.losses, JsonSerializer.Serialize(s.team));
            string foe = s.foeName;
            var res = EventFights.Fight(db, playerId, Units(c, s.team, true), Units(c, s.foe, false), run.Name, foe, Rounds);
            bool won = res.Outcome == SimBattleRunner.Outcome.LeftWon;
            End(run, c, playerId, s, won, now);
            fight = new { record = res.Record, head = won ? "VICTORY" : "DEFEAT", text = $"{(won ? "Won" : "Lost")} against {foe}. {s.wins} win{(s.wins == 1 ? "" : "s")}, {s.losses} loss{(s.losses == 1 ? "" : "es")}", best = false, won };
            return null;
        });
        return error != null ? (null, error) : (fight, null);
    }

    void End(EventRun run, DraftConfig c, string playerId, DraftState s, bool won, DateTime now)
    {
        if (won) s.wins++; else s.losses++;
        if (won) db.RaiseEventScore(run.Key, playerId, s.wins, now);   // the best run of the event
        (s.foe, s.foeName, s.foeAvatar) = ([], "", "");
        if (s.wins >= MaxWins || s.losses >= MaxLosses) s.stage = "over";
        else if (won) (s.stage, s.shop) = ("shop", Shop(s.team));
        else NextFoe(run, c, playerId, s);
    }

    /// <summary>Takes one of the three upgrades for a hero of the team (a new hero: whose place it takes).</summary>
    public string? Take(string playerId, int index, string? hero, DateTime now) => Act(playerId, "shop", now, (run, c, s) =>
    {
        if (index < 0 || index >= s.shop.Count) return "Choose one of the three";
        if (s.team.FirstOrDefault(t => t.hero == hero) is not { } t) return "Choose a hero of your team";
        if (Upgrade(c, s.shop[index], t) is { } why) return why;
        (s.stage, s.shop) = ("run", []);
        NextFoe(run, c, playerId, s);
        return null;
    });

    /// <summary>Ends the run early, at the reward it has reached.</summary>
    public string? Stop(string playerId, DateTime now) => Act(playerId, "run", now, (_, _, s) => { s.stage = "over"; return null; });

    static List<EventReward> Prize(DraftConfig c, int wins) => c.prizes!.Last(p => p.wins <= wins).rewards;
    /// <summary>Every win a run can have: one of its heroes on top.</summary>
    static bool HeroPrize(int wins) => wins >= MaxWins;

    /// <summary>Pays a finished run and clears the way for the next. hero: which of the team, after seven wins.</summary>
    public (List<EventReward>? given, string? error) Reward(string playerId, string? hero, DateTime now)
    {
        if (db.Draft(playerId) is not { } row) return (null, "No run to pay");
        var s = JsonSerializer.Deserialize<DraftState>(row.StateJson, Json)!;
        if (s.stage != "over") return (null, "The run isn't over");
        if (HeroPrize(s.wins) && s.team.All(t => t.hero != hero)) return (null, "Choose one of your five heroes");
        var c = Config(EventSchedule.Active(Type, now));
        return db.EndDraft(playerId, row.Version) ? (Pay(playerId, c, s, hero), null) : (null, "Already paid");
    }

    List<EventReward> Rewards(DraftConfig c, DraftState s, string? hero)
    {
        var rewards = Prize(c, s.wins).ToList();
        if (HeroPrize(s.wins)) rewards.Add(R("hero", c.heroShards, hero!));
        return rewards;
    }

    List<EventReward> Pay(string playerId, DraftConfig c, DraftState s, string? hero) => EventBoards.Merge(boards.Give(playerId, Rewards(c, s, hero))).ToList();

    /// <summary>A run the event ended before the player did: paid with a letter.</summary>
    public void PayDue(string playerId, DateTime now)
    {
        if (db.Draft(playerId) is not { } row || row.Ends > now || !db.EndDraft(playerId, row.Version)) return;
        var s = JsonSerializer.Deserialize<DraftState>(row.StateJson, Json)!;
        string hero = s.team.Select(t => t.hero).FirstOrDefault(h => !db.OwnsHero(playerId, h)) ?? s.team.FirstOrDefault()?.hero ?? "";
        boards.MailHeld(playerId, $"{row.RunName}: your last run", $"{row.RunName} is over. Your run had {s.wins} win{(s.wins == 1 ? "" : "s")}: here is its reward.",
            Rewards(Config(EventSchedule.Active(Type, now)), s, hero));
    }

    // ---------------------------------------------------------------- what the game shows

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run);
        var s = db.Draft(playerId) is { } row && row.RunKey == run.Key ? JsonSerializer.Deserialize<DraftState>(row.StateJson, Json)! : null;
        int had = db.ReportedActivity(playerId, Type, now);
        var day = now.Date.AddDays(1);
        object Hero(DraftHero t) => new { t.hero, t.x, t.y, t.star, skills = t.skills };
        return new
        {
            name = run.Name, endsUtc = run.End.ToString("O"), resetUtc = (day < run.End ? day : run.End).ToString("O"), stage = s?.stage ?? "none", c.level, c.star, best = db.EventStanding(run.Key, playerId).score,
            free = had == 0, runsLeft = Math.Max(0, c.runsPerDay - had), c.tokenPrice, wins = s?.wins ?? 0, losses = s?.losses ?? 0, maxWins = MaxWins, maxLosses = MaxLosses,
            offer = s?.offer ?? [], shop = (s?.shop ?? []).Select(u => new { u.kind, u.id }), team = (s?.team ?? []).Select(Hero),
            foeName = s?.foeName ?? "", foeAvatar = s?.foeAvatar ?? "",   // who, not how they stand: that shows in the fight
            prizes = c.prizes!.Select(p => new { p.wins, rewards = HeroPrize(p.wins) ? p.rewards.Append(R("heroChoice", 1)) : p.rewards }), heroPrize = s?.stage == "over" && HeroPrize(s.wins),
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var s = db.Draft(playerId) is { } row && row.RunKey == run.Key ? JsonSerializer.Deserialize<DraftState>(row.StateJson, Json) : null;
        if (s == null) return (db.ReportedActivity(playerId, Type, now) == 0 ? "Your free run is ready" : "Draft another team", 0, 0, 0);
        return (s.stage switch { "pick" => $"Pick {s.team.Count + 1} of {TeamSize}", "over" => "Your run is over: take the reward", _ => $"{s.wins} win{(s.wins == 1 ? "" : "s")}, {s.losses} loss{(s.losses == 1 ? "" : "es")}" },
            s.wins, MaxWins, s.stage == "over" ? 1 : 0);
    }

    // ---------------------------------------------------------------- development

    /// <summary>win or lose: the next fight, without it. again: today's runs are free again.
    /// finish: a run with every win, waiting for its reward (first picks, a new one when there is none).</summary>
    public string? Debug(string playerId, string action, DateTime now)
    {
        if (action == "again") { db.ForgetActivity(playerId, Type, now); return null; }
        if (action == "finish")
        {
            if (db.Draft(playerId) == null)
            {
                db.ForgetActivity(playerId, Type, now);   // the free one
                if (Start(playerId, now) is { } why) return why;
            }
            for (int i = 0; i < 50 && JsonSerializer.Deserialize<DraftState>(db.Draft(playerId)!.StateJson, Json)! is { stage: not "over" } s; i++)
                if ((s.stage switch { "pick" => Pick(playerId, 0, now), "shop" => Take(playerId, 0, s.team[0].hero, now), _ => Debug(playerId, "win", now) }) is { } stuck) return stuck;
            return null;
        }
        return action is not ("win" or "lose") ? "unknown_action" : Act(playerId, "run", now, (run, c, s) => { End(run, c, playerId, s, action == "win", now); return null; });
    }
}

sealed record DraftBody(int index, string? hero, string? heroesLoadout);
