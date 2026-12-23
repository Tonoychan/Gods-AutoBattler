using System.Text.Json;
using BattleSim;

/// <summary>Planned: the time is chosen. On: the camps stand. Late: the last half hour, with the Demon Lord when he was earned.</summary>
enum InvasionState { Planned, On, Late, Over }
enum CampKind { Small, Big, Lord }

sealed record Invasion(string RunKey, string AllianceId, DateTime Start, InvasionState State);
/// <summary>heroes: its villains, the leader first. Small camps have no HP of their own: one squad fights the team and beats it or not.
/// Big ones and the Demon Lord are for rallies: the leader's HP stays down between them.</summary>
sealed record InvasionCamp(string Id, string RunKey, string AllianceId, CampKind Kind, int X, int Y, int Level, int Power, long Hp, long MaxHp, string[] Heroes, string ClearedUtc)
{
    public string Name => Kind == CampKind.Small ? "Demon camp" : Kind == CampKind.Big ? "Big demon camp" : "Demon Lord " + Heroes[0];
}

/// <summary>The schedule entry's config; a number it leaves out (0) is the built-in one. Strengths are shares of the members' average best squad.</summary>
sealed record InvasionConfig(int smallCamps, int bigCamps, int needed, int hours, int lordMinutes, int smallPoints, int bigPoints, int lordPoints,
    float smallPower, float bigPower, float bigHp, float lordPower, float lordHp, List<EventTier>? tiers, List<EventRankBand>? allianceRankRewards);

/// <summary>
/// Asura Invasion (event 15): on an event day the leader or an officer picks when it starts. Then demon camps stand around the members'
/// castles for two hours, seen and fought by that alliance only; enough of them cleared in the first part brings a Demon Lord for the rest.
/// Nothing runs by itself: whoever of the alliance asks next moves it on (<see cref="Upkeep"/>).
/// A player's points of a week belong to the first alliance they cleared a camp with (GameDatabase.TieAlliance).
/// </summary>
sealed class AsuraInvasion(GameDatabase db, EventBoards boards, HeroCombatData heroes, WorldMapService map, WorldChatService chat, ILogger<AsuraInvasion> log)
{
    public const string Type = "asuraInvasion";
    const int BoardRows = 50, TopRows = 3, NearTiles = 14, AheadMinutes = 60, SoonHours = 12;
    static readonly object Gate = new();
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    static readonly string[] Lords = ["Ravana", "Hiranyakashipu"];

    static EventReward R(string kind, int amount) => new(kind, amount);
    static readonly InvasionConfig Default = new(20, 5, 15, 2, 30, 20, 60, 100, 0.65f, 0.6f, 2f, 0.8f, 8f,
        [new(50, [R("tokens", 20), R("coins", 4000)]), new(150, [R("tokens", 40), R("heroShards", 4), R("gems", 30)]), new(300, [R("tokens", 60), R("heroShards", 8), R("skillShards", 5), R("gems", 60)])],
        [new(1, [R("tokens", 120), R("gems", 120), R("coins", 10000)]), new(3, [R("tokens", 80), R("gems", 70), R("coins", 6000)]), new(10, [R("tokens", 40), R("gems", 30), R("coins", 3000)])]);

    static InvasionConfig Config(JsonElement config)
    {
        InvasionConfig? c = null;
        if (config.ValueKind == JsonValueKind.Object)
            try { c = config.Deserialize<InvasionConfig>(Json); }
            catch (JsonException e) { Console.Error.WriteLine($"{Type}: config not read, the built-in numbers are used: {e.Message}"); }
        if (c == null) return Default;
        static T Or<T>(T mine, T built) where T : struct, IComparable<T> => mine.CompareTo(default) > 0 ? mine : built;
        var d = Default;
        return new InvasionConfig(Or(c.smallCamps, d.smallCamps), Or(c.bigCamps, d.bigCamps), Or(c.needed, d.needed), Or(c.hours, d.hours), Or(c.lordMinutes, d.lordMinutes),
            Or(c.smallPoints, d.smallPoints), Or(c.bigPoints, d.bigPoints), Or(c.lordPoints, d.lordPoints), Or(c.smallPower, d.smallPower), Or(c.bigPower, d.bigPower), Or(c.bigHp, d.bigHp),
            Or(c.lordPower, d.lordPower), Or(c.lordHp, d.lordHp), (c.tiers is { Count: > 0 } ? c.tiers : d.tiers)!.OrderBy(t => t.points).ToList(), c.allianceRankRewards is { Count: > 0 } ? c.allianceRankRewards : d.allianceRankRewards);
    }

    /// <summary>The event days that run or come within a week, the soonest first.</summary>
    static List<EventRun> Days(DateTime now) => EventSchedule.Runs(now).Where(r => r.Type == Type).ToList();
    /// <summary>A day's config, also when it is just over (a camp may still be fought then).</summary>
    static InvasionConfig ConfigOf(string runKey, DateTime now) => Config(Days(now).FirstOrDefault(r => r.Key == runKey)?.Config ?? default);

    static string PlayersKey(string runKey) => runKey + "#players";
    /// <summary>Points of an alliance's own members in one invasion.</summary>
    static string MembersKey(Invasion i) => $"{i.RunKey}#{i.AllianceId}";
    /// <summary>The week's board of alliances; without its ending: what the players are tied by.</summary>
    static string WeekKey(DateTime now) => $"asura_week@{Monday(now):yyyyMMdd}{Kingdom.KeyPart}";
    static DateTime Monday(DateTime now) => now.Date.AddDays(-(((int)now.DayOfWeek + 6) % 7));
    static EventPays Pays(InvasionConfig c) => new("Asura Invasion", c.tiers!, []);

    static DateTime LordAt(Invasion i, InvasionConfig c) => End(i, c).AddMinutes(-c.lordMinutes);
    static DateTime End(Invasion i, InvasionConfig c) => i.Start.AddHours(c.hours);

    // ---------------------------------------------------------------- choosing the time

    /// <summary>Null when the time is set, else why not.</summary>
    public string? Choose(string playerId, string runKey, DateTime start, DateTime now)
    {
        if (db.GetAllianceMember(playerId) is not { } me || db.GetAlliance(me.AllianceId) is not { } a) return "Join an alliance first";
        if (me.Rank < WorldAllianceService.Officer) return "Only the leader and officers can choose";
        if (Days(now).FirstOrDefault(r => r.Key == runKey) is not { } day) return "That day is over";
        var c = Config(day.Config);
        if (start.Minute % 15 != 0 || start.Second != 0) return "Choose a full hour";
        if (start < now.AddMinutes(AheadMinutes)) return "It has to be at least one hour ahead";
        if (start < day.Start || start.AddHours(c.hours) > day.End) return "That is not on the event day";
        if (!db.ChooseInvasion(runKey, a.Id, start)) return "The time is already chosen";
        string who = db.PlayerName(playerId);
        Tell(a.Id, "Asura Invasion: the time is set", $"{who} chose when the demons come to [{a.Tag}] {a.Name}. See Events for the time, and be on the World Map then!");
        chat.Send(playerId, new ShardChatSendRequest { channel = "alliance", senderName = who, text = "I set the time of our Asura Invasion. Look at it in Events and be there!" });
        return null;
    }

    void Tell(string allianceId, string title, string body)
    {
        foreach (var m in db.ListAllianceMembers(allianceId).Where(m => db.GetPlayerCastle(m.PlayerId) != null)) db.AddNotice(m.PlayerId, title, body);
    }

    // ---------------------------------------------------------------- running it

    /// <summary>Moves an alliance's invasions on: camps when it starts, the Demon Lord when he was earned, an empty map at the end.</summary>
    Invasion? Upkeep(string allianceId, DateTime now)
    {
        var open = db.Invasions(allianceId, true);
        if (open.All(i => i.Start > now)) return null;
        lock (Gate)
        {
            Invasion? running = null;
            foreach (var i in db.Invasions(allianceId, true).Where(i => i.Start <= now))
            {
                var c = ConfigOf(i.RunKey, now);
                var state = i.State;
                if (now >= End(i, c))
                {
                    db.DropCamps(i.RunKey, i.AllianceId);
                    db.MoveInvasion(i.RunKey, i.AllianceId, i.Start, InvasionState.Over);
                    continue;
                }
                if (state == InvasionState.Planned)
                {
                    Spawn(i, c);
                    state = InvasionState.On;
                    Tell(allianceId, "Asura Invasion: the demons are here!", $"{c.smallCamps + c.bigCamps} camps stand around your alliance's castles. Clear {c.needed} in {c.hours * 60 - c.lordMinutes} minutes and the Demon Lord comes.");
                }
                if (state == InvasionState.On && now >= LordAt(i, c))
                {
                    state = InvasionState.Late;
                    if (db.Camps(i.RunKey, allianceId).Count(x => x.ClearedUtc.Length > 0 && DateTime.Parse(x.ClearedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime() <= LordAt(i, c)) >= c.needed)
                    {
                        Place(i, CampKind.Lord, Strength(allianceId), c, new Random(), Taken());
                        Tell(allianceId, "The Demon Lord is here!", $"You cleared enough camps. Rally him in the last {c.lordMinutes} minutes!");
                    }
                }
                if (state != i.State) db.MoveInvasion(i.RunKey, i.AllianceId, i.Start, state);
                running = i with { State = state };
            }
            return running;
        }
    }

    List<(int x, int y, int r)> Taken() => map.Footprints(GameDatabase.DefaultShardId);

    /// <summary>The members' best squads, on average. Bots of a Development alliance don't count.</summary>
    int Strength(string allianceId)
    {
        var powers = db.ListAllianceMembers(allianceId).Select(m => WorldCastleRules.BestFivePower(db, heroes.Catalog, m.PlayerId)).Where(p => p > 0).ToList();
        return powers.Count == 0 ? 1500 : (int)powers.Average();
    }

    void Spawn(Invasion i, InvasionConfig c)
    {
        int strength = Strength(i.AllianceId);
        var rng = new Random();
        var taken = Taken();
        for (int n = 0; n < c.smallCamps; n++) Place(i, CampKind.Small, strength, c, rng, taken);
        for (int n = 0; n < c.bigCamps; n++) Place(i, CampKind.Big, strength, c, rng, taken);
        log.LogInformation("Invasion {Run} of {Alliance}: camps for squads of {Power}", i.RunKey, i.AllianceId, strength);
    }

    /// <summary>One camp near a member's castle.</summary>
    void Place(Invasion i, CampKind kind, int strength, InvasionConfig c, Random rng, List<(int x, int y, int r)> taken)
    {
        var homes = db.ListAllianceMembers(i.AllianceId).Select(m => db.GetPlayerCastle(m.PlayerId)).Where(p => p is { X: >= 0, Y: >= 0 }).Select(p => (p!.X, p.Y)).ToList();
        if (homes.Count == 0) return;
        (int x, int y)? spot = null;
        for (int t = 0; t < 400 && spot == null; t++)
        {
            var (hx, hy) = homes[rng.Next(homes.Count)];
            int r = NearTiles + t / 40, x = hx + rng.Next(-r, r + 1), y = hy + rng.Next(-r, r + 1);   // further out when it is crowded
            if (x < 3 || y < 3 || x >= WorldMapService.MapSize - 3 || y >= WorldMapService.MapSize - 3) continue;
            if (!taken.Any(o => Math.Abs(o.x - x) <= o.r && Math.Abs(o.y - y) <= o.r)) spot = (x, y);
        }
        if (spot is not { } at) { log.LogWarning("Invasion of {Alliance}: no room for a camp", i.AllianceId); return; }
        taken.Add((at.x, at.y, 2));
        string id = "i" + Guid.NewGuid().ToString("N")[..12];
        // no two small camps are the same: from 3/4 to 5/4 of the usual strength
        int power = Math.Max(100, (int)(strength * (kind == CampKind.Small ? c.smallPower * (0.75 + 0.5 * rng.NextDouble()) : kind == CampKind.Big ? c.bigPower : c.lordPower)));
        var cast = BeastTypes.Villains(id, kind == CampKind.Small ? 5 : 3);
        if (kind == CampKind.Lord) cast = [.. Lords.OrderBy(_ => rng.Next()).Take(1), .. BeastTypes.Villains(id, 5).Except(Lords).Take(2)];
        long hp = kind == CampKind.Small ? 0 : (long)(strength * (kind == CampKind.Big ? c.bigHp : c.lordHp));
        var team = BotTeamGenerator.TeamOfPower(heroes.Catalog, id, power, villains: true, cast: cast);
        db.AddCamp(new InvasionCamp(id, i.RunKey, i.AllianceId, kind, at.x, at.y, team.Count > 0 ? team[0].Level : 1, power, hp, hp, cast, ""));
    }

    // ---------------------------------------------------------------- fighting

    public static bool IsCamp(string? targetId) => targetId is { Length: > 1 } && targetId[0] == 'i';

    /// <summary>Its villains as they stand now. In a rally only the leader's HP carries over, and he fights without his own skill: healing
    /// or coming back on that much HP would undo whole squads.</summary>
    public List<FightUnit> Team(InvasionCamp camp, long hp)
    {
        var team = BotTeamGenerator.TeamOfPower(heroes.Catalog, camp.Id, camp.Power, villains: true, cast: camp.Heroes);
        if (camp.Kind == CampKind.Small || team.Count == 0) return team;
        team[0].MaxHp = team[0].Hp = (int)Math.Clamp(hp, 1, int.MaxValue);
        team[0].UseUnique = false;
        team[0].Scale = camp.Kind == CampKind.Lord ? 1.45f : 1.25f;   // as the game shows it
        return team;
    }

    /// <summary>Where a squad would go, or null when the camp isn't there.</summary>
    public (int x, int y)? Position(string campId) => db.Camp(campId) is { ClearedUtc.Length: 0 } c ? (c.X, c.Y) : null;

    /// <summary>Why the player can't march on this camp, or null.</summary>
    public string? CanMarch(string playerId, string campId, bool rally)
    {
        if (db.Camp(campId) is not { ClearedUtc.Length: 0 } camp || db.GetAllianceMember(playerId)?.AllianceId != camp.AllianceId) return "invalid_target";
        if (camp.Kind == CampKind.Small == rally) return rally ? "camp_no_rally" : "camp_needs_rally";
        return db.AllianceTie(playerId, WeekKey(EventClock.Now), EventClock.Now) is { } t && t.id != camp.AllianceId ? "invasion_elsewhere" : null;
    }

    /// <summary>The players cleared the camp together: each gets its points, and the alliance all of them. The points one of them got.</summary>
    public int Cleared(InvasionCamp camp, IReadOnlyCollection<string> players)
    {
        var now = EventClock.Now;
        var c = ConfigOf(camp.RunKey, now);
        if (!db.ClearCamp(camp.Id, now)) return 0;
        int points = camp.Kind == CampKind.Small ? c.smallPoints : camp.Kind == CampKind.Big ? c.bigPoints : c.lordPoints;
        foreach (string p in players) Add(p, camp.RunKey, camp.AllianceId, points, c, now);
        return points;
    }

    void Add(string playerId, string runKey, string allianceId, int points, InvasionConfig c, DateTime now)
    {
        string week = WeekKey(now);
        var ends = Monday(now).AddDays(7);
        if (db.GetAlliance(allianceId) is not { } a || !db.TieAlliance(playerId, week, a, ends, now)) return;
        if (Days(now).FirstOrDefault(r => r.Key == runKey) is { } day) db.PutEventBoard(PlayersKey(runKey), day.End, EventBoards.ToJson(Pays(c)));
        db.PutEventBoard(week + EventBoards.AllianceBoard, ends, EventBoards.ToJson(new EventPays("Asura Invasion", [], c.allianceRankRewards!)));
        db.AddEventScore(PlayersKey(runKey), playerId, points, now);
        KingdomWar.Count(db, playerId, Type, points, now);
        db.AddEventScore($"{runKey}#{allianceId}", playerId, points, now);
        db.AddEventScore(week + EventBoards.AllianceBoard, allianceId, points, now);
    }

    // ---------------------------------------------------------------- what the game shows

    /// <summary>The player's alliance's invasion on the map now (only startsUtc while it is still to come today), or null.</summary>
    public object? OnMap(string playerId, DateTime now)
    {
        if (db.GetAllianceMember(playerId)?.AllianceId is not { } alliance) return null;
        if (Upkeep(alliance, now) is not { } i)
            return db.Invasions(alliance, true).LastOrDefault() is { } next && next.Start < now.AddHours(SoonHours) ? new { startsUtc = next.Start.ToString("O") } : null;
        var c = ConfigOf(i.RunKey, now);
        var camps = db.Camps(i.RunKey, alliance);
        return new
        {
            endsUtc = End(i, c).ToString("O"), lordUtc = LordAt(i, c).ToString("O"), late = i.State == InvasionState.Late,
            cleared = camps.Count(x => x.ClearedUtc.Length > 0 && x.Kind != CampKind.Lord), c.needed, lordBeaten = camps.Any(x => x.Kind == CampKind.Lord && x.ClearedUtc.Length > 0),
            camps = camps.Where(x => x.ClearedUtc.Length == 0).Select(x => new
            {
                id = x.Id, kind = (int)x.Kind, name = x.Name, x = x.X, y = x.Y, level = x.Level, power = x.Power, hp = x.Hp, maxHp = x.MaxHp, heroes = x.Heroes,
                points = x.Kind == CampKind.Small ? c.smallPoints : x.Kind == CampKind.Big ? c.bigPoints : c.lordPoints,
            }),
            top = db.EventScores(MembersKey(i), TopRows).Select(s => new { name = db.PlayerName(s.owner), hero = db.GetPlayerCastle(s.owner)?.Avatar ?? "", s.score, me = s.owner == playerId }),
        };
    }

    public object? State(string playerId, DateTime now)
    {
        var days = Days(now);
        if (days.Count == 0) return null;
        var me = db.GetAllianceMember(playerId);
        var a = me == null ? null : db.GetAlliance(me.AllianceId);
        var live = a == null ? null : Upkeep(a.Id, now);
        var chosen = a == null ? [] : db.Invasions(a.Id, false).ToDictionary(i => i.RunKey);
        var c = Config(days[0].Config);
        bool today = days[0].ActiveAt(now);
        string players = PlayersKey(days[0].Key);
        var claims = db.EventClaims(players, playerId);
        var tie = db.AllianceTie(playerId, WeekKey(now), now);
        var camps = live == null ? [] : db.Camps(live.RunKey, live.AllianceId);
        return new
        {
            name = days[0].Name, canChoose = me?.Rank >= WorldAllianceService.Officer, inAlliance = a != null, c.hours, aheadMinutes = AheadMinutes,
            days = days.Take(2).Select(d => new { key = d.Key, startUtc = d.Start.ToString("O"), endUtc = d.End.ToString("O"), chosenUtc = chosen.TryGetValue(d.Key, out var i) ? i.Start.ToString("O") : "", over = chosen.TryGetValue(d.Key, out var o) && o.State == InvasionState.Over }),
            smallCamps = c.smallCamps, bigCamps = c.bigCamps, c.needed, c.lordMinutes,
            liveEndsUtc = live == null ? "" : End(live, c).ToString("O"), cleared = camps.Count(x => x.ClearedUtc.Length > 0 && x.Kind != CampKind.Lord),
            note = a == null ? "Join an alliance: its leader chooses when the demons come." : tie is { } t && t.id != a.Id ? $"You took part with {t.name} this week. You can only go on with it there." : "",
            score = today ? db.EventStanding(players, playerId).score : 0,
            tiers = c.tiers!.Select(x => new { x.points, x.rewards, claimed = EventBoards.Claimed(claims, x) }),
            alliances = boards.Board(WeekKey(now) + EventBoards.AllianceBoard, a?.Id ?? "", BoardRows), ranks = c.allianceRankRewards,
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var c = Config(run.Config);
        string players = PlayersKey(run.Key);
        long score = db.EventStanding(players, playerId).score;
        var claims = db.EventClaims(players, playerId);
        int ready = c.tiers!.Count(t => t.points <= score && !EventBoards.Claimed(claims, t));
        if (db.GetAllianceMember(playerId)?.AllianceId is not { } alliance) return ("Join an alliance to take part", 0, 0, ready);
        if (Upkeep(alliance, now) is { } live && live.RunKey == run.Key)
            return ("The demons are here!", db.Camps(run.Key, alliance).Count(x => x.ClearedUtc.Length > 0 && x.Kind != CampKind.Lord), c.needed, ready);
        var mine = db.Invasions(alliance, false).FirstOrDefault(i => i.RunKey == run.Key);
        return (mine == null ? "Your leader chooses the time" : mine.State == InvasionState.Over ? "Your invasion is over" : "The time is set", score, (c.tiers!.FirstOrDefault(t => t.points > score) ?? c.tiers!.Last()).points, ready);
    }

    public (List<EventReward>? given, string? error) Claim(string playerId, int points, DateTime now) =>
        Days(now).FirstOrDefault(r => r.ActiveAt(now)) is not { } day ? (null, "The event day is over") : boards.Claim(PlayersKey(day.Key), playerId, Pays(Config(day.Config)), points);

    // ---------------------------------------------------------------- development

    public IEnumerable<(string key, long mine, Func<long, long> near)> Boards(string playerId, DateTime now)
    {
        if (Days(now).Count == 0 || db.AllianceOf(playerId) is not { } a) yield break;
        string key = WeekKey(now) + EventBoards.AllianceBoard;
        db.PutEventBoard(key, Monday(now).AddDays(7), EventBoards.ToJson(new EventPays("Asura Invasion", [], Default.allianceRankRewards!)));
        yield return (key, db.EventStanding(key, a.Id).score, m => (long)(Math.Max(m, 1500) * (0.3 + 1.2 * Random.Shared.NextDouble())));
    }

    /// <summary>start: the player's alliance is invaded now. lord: the Demon Lord comes now. end: it is over. forget: the day's invasion never was.
    /// points: 300 points for the player.</summary>
    public string? Debug(string playerId, string action, DateTime now)
    {
        if (db.AllianceOf(playerId) is not { } a) return "no_alliance";
        if (Days(now).FirstOrDefault(r => r.ActiveAt(now)) is not { } day) return "not_running";
        var c = Config(day.Config);
        if (action == "points") { Add(playerId, day.Key, a.Id, 300, c, now); return null; }
        if (action is "forget" or "start") db.ForgetInvasion(day.Key, a.Id);
        if (action == "start") { db.ChooseInvasion(day.Key, a.Id, now.AddSeconds(-1)); Upkeep(a.Id, now); }
        if (action is "lord" or "end")
        {
            if (Upkeep(a.Id, now) is not { } live) return "no_invasion";
            if (action == "end") db.MoveInvasion(live.RunKey, a.Id, now.AddHours(-c.hours), live.State);
            else
            {
                var camps = db.Camps(live.RunKey, a.Id);
                foreach (var camp in camps.Where(x => x.ClearedUtc.Length > 0).Concat(camps.Where(x => x.ClearedUtc.Length == 0)).Take(c.needed).ToList())
                {
                    db.DropCamp(camp.Id);
                    db.AddCamp(camp);
                    db.ClearCamp(camp.Id, now.AddHours(-c.hours));   // early enough to count
                }
                db.MoveInvasion(live.RunKey, a.Id, now.AddMinutes(c.lordMinutes - c.hours * 60 - 0.1), live.State);
            }
            Upkeep(a.Id, now);
        }
        return action is "forget" or "start" or "lord" or "end" ? null : "unknown_action";
    }
}

sealed record InvasionChooseBody(string? day, string? startUtc);
