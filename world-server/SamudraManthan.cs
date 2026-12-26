using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using BattleSim;

/// <summary>What a battle pays. best: gems on top for the best players of each side. took: for who came but has fewer than minPoints.</summary>
sealed record ManthanPays(List<EventReward>? win, List<EventReward>? lose, List<EventReward>? took, List<int>? best, int minPoints, int xpWin, int xpLose);

/// <summary>The schedule entry's config; a part it leaves out (0) is the built-in one. slots: the times to choose from, "HH:mm" UTC. The battles
/// are on the days after sign-up closes. maxPlayers: seats of a side, first come first served. bots: seats a side that bots fill (development).</summary>
sealed record ManthanConfig(int signupHours, int battles, List<string>? slots, int minPlayers, int maxPlayers, int bots, FieldRules? field, ManthanPays? pays);

sealed record ManthanSide(string id, string name, string tag, int emblem, int color);
/// <summary>What was fixed when a battle was made: a changed blueprint never changes it.</summary>
sealed record ManthanInfo(string name, ManthanSide a, ManthanSide b, FieldRules rules, ManthanPays pays, int seats);

/// <summary>
/// Samudra Manthan (event 19): two alliances fight for half an hour on a World Map of their own (Battleground.cs), once on Saturday and once on
/// Sunday. Members join a battle and vote on its time until sign-up closes; the leader sets it, else most votes do. Then the first to ask pairs
/// the alliances of the same time by strength. One left over gets the losers' reward. Bots only on a Development server.
/// </summary>
sealed class SamudraManthan(GameDatabase db, EventBoards boards, WorldAllianceService alliances, HeroCombatData heroes, ILogger<SamudraManthan> log)
{
    public const string Type = "samudraManthan", Bot = "bot:";
    const int Rounds = 30, ClaimHours = 6, SubsAt = 300;   // so long after a battle the reward waits on the screen, then it comes by Mail
    /// <summary>Set at startup: bots fill empty seats and stand in for a missing alliance, to test alone. Never in production.</summary>
    public static bool Bots;
    static readonly object Pairing = new();
    // shortcut: one server fights a battle; with several, lock it in the database
    static readonly ConcurrentDictionary<string, object> Gates = new();
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    static readonly string[] Rivals = ["River Kings", "Lotus Guard", "Storm Riders", "Golden Garuda", "Iron Temple", "Sun Archers", "Night Nagas", "Thunder Peak"];
    static readonly string[] BotNames = ["Ravi", "Meera", "Arjun", "Kabir", "Isha", "Dev", "Anya", "Rohan", "Tara", "Vikram", "Leela", "Nikhil", "Priya", "Aarav", "Diya", "Kiran", "Uma", "Sahil", "Zoya", "Om"];

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);
    static readonly ManthanPays Pays = new(
        [R("chest", 1, "epic"), R("tokens", 300), R("allianceCoins", 300)], [R("chest", 1, "rare"), R("tokens", 120), R("allianceCoins", 100)],
        [R("tokens", 30)], [100, 60, 40], 1000, 500, 200);
    static readonly ManthanConfig Default = new(48, 2, ["07:00", "13:00", "17:00"], 3, 30, 10, new FieldRules(), Pays);

    static ManthanConfig Config(EventRun run)
    {
        var c = EventFights.Config<ManthanConfig>(run);
        static int Num(int? mine, int built) => mine > 0 ? mine.Value : built;
        var (d, p) = (Default, c?.pays);
        var slots = c?.slots?.Where(s => TimeSpan.TryParseExact(s, "hh\\:mm", CultureInfo.InvariantCulture, out _)).ToList();
        return new ManthanConfig(Num(c?.signupHours, d.signupHours), Num(c?.battles, d.battles), EventFights.Or(slots, d.slots!), Num(c?.minPlayers, d.minPlayers), Num(c?.maxPlayers, d.maxPlayers),
            Num(c?.bots, d.bots), c?.field ?? d.field, new ManthanPays(EventFights.Or(p?.win, Pays.win!), EventFights.Or(p?.lose, Pays.lose!),
                EventFights.Or(p?.took, Pays.took!), EventFights.Or(p?.best, Pays.best!),
                Num(p?.minPoints, Pays.minPoints), Num(p?.xpWin, Pays.xpWin), Num(p?.xpLose, Pays.xpLose)));
    }

    static DateTime Closes(EventRun run, ManthanConfig c) => run.Start.AddHours(c.signupHours);
    static DateTime SlotTime(EventRun run, ManthanConfig c, int battle, int slot)
    {
        var day = Closes(run, c) is var at && at.TimeOfDay == TimeSpan.Zero ? at : at.Date.AddDays(1);
        return day.AddDays(battle) + TimeSpan.ParseExact(c.slots![slot], "hh\\:mm", CultureInfo.InvariantCulture);
    }

    // ---------------------------------------------------------------- sign-up

    /// <summary>Joins a battle (or leaves it again), votes on its time or, the leader, sets it. Why not, or null.</summary>
    public string? SignUp(string playerId, string what, int battle, int slot, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "Samudra Manthan is over";
        var c = Config(run);
        if (now >= Closes(run, c)) return "Sign-up is closed";
        if (battle < 0 || battle >= c.battles || slot < 0 || slot >= c.slots!.Count) return "No such battle";
        if (db.AllianceOf(playerId) is not { } a) return "Join an alliance first";
        if (what == "leave") { db.LeaveWar(run.Key, battle, playerId); return null; }
        if (what == "time")
        {
            if (db.GetAllianceMember(playerId)?.Rank != WorldAllianceService.Leader) return "Only the leader sets the time";
            db.SetWarTime(run.Key, battle, a.Id, slot, db.PlayerName(playerId));
            return null;
        }
        if (!db.TieAlliance(playerId, run.Key, a, run.End, now)) return "You already took part with another alliance this week";
        if (what == "vote") { db.VoteWar(run.Key, battle, playerId, a.Id, slot); return null; }
        int power = WorldCastleRules.BestFivePower(db, heroes.Catalog, playerId);
        if (power <= 0) return "You need heroes to join";
        db.JoinWar(run.Key, battle, playerId, a.Id, power);
        return null;
    }

    /// <summary>Who joined and is still in the alliance, the strongest first.</summary>
    List<(string player, int power)> Joined(EventRun run, int battle, string allianceId)
    {
        var members = db.ListAllianceMembers(allianceId).Select(m => m.PlayerId).ToHashSet();
        return db.WarSignups(run.Key, battle).Where(s => s.alliance == allianceId && members.Contains(s.player)).Select(s => (s.player, s.power)).ToList();
    }

    int[] Votes(EventRun run, ManthanConfig c, int battle, string allianceId)
    {
        var members = db.ListAllianceMembers(allianceId).Select(m => m.PlayerId).ToHashSet();
        var votes = db.WarVotes(run.Key, battle).Where(v => v.alliance == allianceId && members.Contains(v.player)).ToList();
        return Enumerable.Range(0, c.slots!.Count).Select(i => votes.Count(v => v.slot == i)).ToArray();
    }

    /// <summary>The time the leader set, else the one with the most votes, else the one in the middle.</summary>
    int Slot(EventRun run, ManthanConfig c, int battle, string allianceId)
    {
        if (db.WarTime(run.Key, battle, allianceId) is { } set && set.slot < c.slots!.Count) return set.slot;
        var votes = Votes(run, c, battle, allianceId);
        return votes.Max() > 0 ? Array.IndexOf(votes, votes.Max()) : c.slots!.Count / 2;
    }

    // ---------------------------------------------------------------- pairing

    void Pair(EventRun run, ManthanConfig c, DateTime now)
    {
        if (now < Closes(run, c)) return;
        for (int battle = 0; battle < c.battles; battle++)
        {
            if (db.WarPaired(run.Key, battle)) continue;
            lock (Pairing)
            {
                if (db.WarPaired(run.Key, battle)) continue;
                int made = 0;
                foreach (var time in db.WarSignups(run.Key, battle).Select(s => s.alliance).Distinct().Select(db.GetAlliance).OfType<GameDatabase.AllianceRow>()
                             .Select(a => (a, team: Joined(run, battle, a.Id))).Where(x => x.team.Count >= c.minPlayers).GroupBy(x => Slot(run, c, battle, x.a.Id)))
                {
                    var strong = time.OrderByDescending(x => x.team.Take(c.maxPlayers).Sum(p => (long)p.power)).ThenBy(x => x.a.Id, StringComparer.Ordinal).ToList();
                    for (int i = 0; i < strong.Count; i += 2, made++)
                    {
                        if (i + 1 == strong.Count && !Bots) { Alone(run, c, battle, strong[i].team); break; }
                        Make(run, c, battle, SlotTime(run, c, battle, time.Key), strong[i].a, strong[i].team, i + 1 < strong.Count ? strong[i + 1].a : null, i + 1 < strong.Count ? strong[i + 1].team : []);
                    }
                }
                db.SetWarPaired(run.Key, battle);
                log.LogInformation("Samudra Manthan {Run} battle {Battle}: {Count} made", run.Key, battle, made);
            }
        }
    }

    /// <summary>No alliance is left to fight: who joined gets what the losers get.</summary>
    void Alone(EventRun run, ManthanConfig c, int battle, List<(string player, int power)> team)
    {
        foreach (var (player, _) in team)
            if (db.TryEventClaim($"{run.Key}#{battle}", player, "alone"))
                boards.MailHeld(player, $"{run.Name}: no opponent", "No other alliance chose your time, so there is no battle. Here is a reward because you were ready to fight.", c.pays!.lose!);
    }

    /// <summary>Makes a battle. Everybody who joined may enter it. With bots: they take the empty seats, or stand for a missing alliance.</summary>
    void Make(EventRun run, ManthanConfig c, int battle, DateTime starts, GameDatabase.AllianceRow a, List<(string player, int power)> teamA, GameDatabase.AllianceRow? b, List<(string player, int power)> teamB)
    {
        string id = $"{run.Key}#{battle}#{a.Id}#{starts:ddHHmmss}";
        static ManthanSide Side(GameDatabase.AllianceRow x) => new(x.Id, x.Name, x.Tag, x.Emblem, x.Color);
        string rival = Rivals[Random.Shared.Next(Rivals.Length)];
        var foe = b != null ? Side(b) : new ManthanSide(Bot + a.Id, rival, string.Concat(rival.Split(' ').Select(w => w[0])), Random.Shared.Next(8), Random.Shared.Next(8));
        var players = teamA.Select(p => (p, side: 0)).Concat(teamB.Select(p => (p, side: 1))).Select(x => new FieldPlayer
        {
            id = x.p.player, name = db.PlayerName(x.p.player), avatar = db.GetPlayerCastle(x.p.player)?.Avatar ?? "", side = x.side, power = x.p.power,
            slots = WorldMarchRules.MarchSlots(Town.BuildingLevel(db, x.p.player, Town.TownHall)),
        }).ToList();
        if (Bots) AddBots(players, c.bots);
        var state = Battleground.New(c.field!, players);
        var field = new Battleground(c.field!, state, Random.Shared, (_, _) => true);
        foreach (var bot in players.Where(p => p.bot)) field.Enter(bot, int.MaxValue);
        db.AddWarBattle(new WarBattle(id, run.Key, battle, starts, a.Id, foe.id, JsonSerializer.Serialize(new ManthanInfo(run.Name, Side(a), foe, c.field!, c.pays!, c.maxPlayers), Json),
            JsonSerializer.Serialize(state, Json), false), players.Where(p => !p.bot).Select(p => p.id));
    }

    /// <summary>The kingdom war's battle (KingdomWar.cs): the same field, two kingdoms. subs: who may only come in for somebody who isn't there. bots: seats a side they fill (tests).</summary>
    public void MakeWar(string id, string runKey, DateTime starts, ManthanInfo info, List<(string player, int power, bool sub)>[] teams, int bots)
    {
        var players = teams.SelectMany((team, side) => team.Select(p => new FieldPlayer
        {
            id = p.player, name = db.PlayerName(p.player), avatar = db.GetPlayerCastle(p.player)?.Avatar ?? "", side = side, power = p.power, sub = p.sub,
            slots = WorldMarchRules.MarchSlots(Town.BuildingLevel(db, p.player, Town.TownHall)),
        })).ToList();
        if (bots > 0 && players.Count > 0) AddBots(players, bots);
        var state = Battleground.New(info.rules, players);
        var field = new Battleground(info.rules, state, Random.Shared, (_, _) => true);
        foreach (var bot in players.Where(p => p.bot)) field.Enter(bot, int.MaxValue);
        db.AddWarBattle(new WarBattle(id, runKey, 0, starts, info.a.id, info.b.id, JsonSerializer.Serialize(info, Json), JsonSerializer.Serialize(state, Json), false), players.Where(p => !p.bot).Select(p => p.id));
    }

    /// <summary>How a battle stands now, played out up to it; null = there is none.</summary>
    public (long a, long b, bool over, int winner, List<(string player, int side, int points)> players)? Standing(string id, DateTime now)
    {
        (long, long, bool, int, List<(string, int, int)>)? got = null;
        Play(id, now, (_, _, f) =>
        {
            got = (f.State.score[0], f.State.score[1], f.State.over, f.Winner(), f.State.players.Where(p => p.came).Select(p => (p.id, p.side, p.points)).ToList());
            return null;
        });
        return got;
    }

    /// <summary>Bots of about the players' own strength.</summary>
    void AddBots(List<FieldPlayer> players, int seats)
    {
        var real = players.ToList();
        var names = BotNames.OrderBy(_ => Random.Shared.Next()).ToList();
        var faces = heroes.Catalog.ListHeroIds().Where(h => heroes.Catalog.TryGet(h, out var e) && e.Playable).ToList();
        foreach (int side in new[] { 0, 1 })
            while (players.Count(p => p.side == side) < seats)
            {
                int n = players.Count - real.Count;
                players.Add(new FieldPlayer
                {
                    id = $"{Bot}{n}", name = names[n % names.Count] + (n < names.Count ? "" : $" {n / names.Count + 1}"), avatar = faces[Random.Shared.Next(faces.Count)], side = side, bot = true,
                    slots = (int)Math.Round(real.Average(p => p.slots)), power = (int)(real.Average(p => p.power) * (0.75 + 0.25 * Random.Shared.NextDouble())),
                });
            }
    }

    // ---------------------------------------------------------------- a battle

    /// <summary>Plays a battle out up to now, lets <paramref name="act"/> change it and keeps it. The error of act, or null.</summary>
    string? Play(string id, DateTime now, Func<WarBattle, ManthanInfo, Battleground, string?> act)
    {
        lock (Gates.GetOrAdd(id, _ => new object()))
        {
            if (db.GetWarBattle(id) is not { } w) return "No such battle";
            var info = JsonSerializer.Deserialize<ManthanInfo>(w.InfoJson, Json)!;
            var state = JsonSerializer.Deserialize<FieldState>(w.StateJson, Json)!;
            var field = new Battleground(info.rules, state, Random.Shared, (a, b) => Fight(state, a, b));
            field.Advance((int)Math.Floor(Math.Clamp((now - w.Starts).TotalSeconds, -info.rules.early, info.rules.length)));
            string? error = act(w, info, field);
            string json = JsonSerializer.Serialize(state, Json);
            if (json != w.StateJson) db.SaveWarBattle(id, json);
            if (state.over && !w.Done && db.EndWarBattle(id))
            {
                int won = field.Winner();
                foreach (var (side, who) in new[] { (0, info.a), (1, info.b) })
                    if (!who.id.StartsWith(Bot) && state.players.Any(p => p.side == side && p.came && !p.bot)) alliances.GiveXp(who.id, won == side ? info.pays.xpWin : info.pays.xpLose);
            }
            return error;
        }
    }

    /// <summary>A squad as it stands: the fallen stay out, the others keep their wounds.</summary>
    List<FightUnit> Units(FieldState s, FieldSquad q)
    {
        List<FightUnit> team;
        if (s.players.First(p => p.id == q.player).bot)
        {
            var known = q.heroes.Where(h => h.hero.Length > 0).Select(h => h.hero).ToList();
            team = BotTeamGenerator.TeamOfPower(heroes.Catalog, q.Id, q.power, known.Count > 0 ? known : null);
            if (known.Count == 0) q.heroes = team.Select(u => new LabyrinthUnit { hero = u.HeroId! }).ToList();
        }
        else team = EventFights.Mine(db, heroes.Catalog, q.player, q.loadout).team ?? [];
        var up = team.Where(u => q.heroes.Any(h => h.hp > 0f && h.hero.Equals(u.HeroId, StringComparison.OrdinalIgnoreCase))).ToList();
        foreach (var u in up) RelicLabyrinth.Wound(u, q.heroes.First(h => h.hero.Equals(u.HeroId, StringComparison.OrdinalIgnoreCase)).hp);
        return up;
    }

    bool Fight(FieldState s, FieldSquad attacker, FieldSquad defender)
    {
        var (left, right) = (Units(s, attacker), Units(s, defender));
        if (left.Count == 0 || right.Count == 0) return left.Count > 0;
        var res = QuickBattleSim.RunMelee(left, right, new MeleeSimRequest { Seed = Random.Shared.Next(), MaxRounds = Rounds });
        RelicLabyrinth.Keep(left, res.Record!.leftHp, attacker.heroes);
        RelicLabyrinth.Keep(right, res.Record.rightHp, defender.heroes);
        bool won = res.Outcome == SimBattleRunner.Outcome.LeftWon;
        if (!string.IsNullOrEmpty(attacker.player)) EventFights.HeroXp(db, attacker.player, left.Select(u => u.HeroId), won);   // bots own no heroes
        if (!string.IsNullOrEmpty(defender.player)) EventFights.HeroXp(db, defender.player, right.Select(u => u.HeroId), !won);
        return won;
    }

    /// <summary>Opens the battlefield, and does something there first: enter (takes a seat), send a squad, call it back, squads (their lineups for the
    /// defence), teleport, chat.</summary>
    public (object? field, string? error) Field(string playerId, string what, ManthanBody b, DateTime now)
    {
        object? view = null;
        string? error = Play(b.id ?? "", now, (w, info, f) =>
        {
            var s = f.State;
            if (s.players.FirstOrDefault(p => p.id == playerId) is not { } me) return "You didn't join this battle";
            if (!s.over && now < w.Starts.AddSeconds(-info.rules.early)) return $"The battlefield opens {info.rules.early / 60} minutes before the start";
            if (what == "enter" && me.sub && !me.came && !s.over && s.t < SubsAt) return $"Substitutes get in {SubsAt / 60} minutes after the start, when a place is free";
            if (what == "enter" && f.Enter(me, info.seats) is { } full) return full;
            if (!me.came && !s.over) return "Enter the battlefield first";
            if (what is "enter" or "squads") SetSquads(s, me, b.loadouts);
            if ((what is "" or "enter" or "squads" ? null : s.over ? "The battle is over" : what switch
                {
                    "teleport" => f.Teleport(me, b.x, b.y),
                    "chat" => f.Say(me, b.text ?? "", b.x, b.y),
                    _ => s.squads.FirstOrDefault(q => q.player == playerId && q.n == b.squad) is not { } q ? "No such squad" : what == "recall" ? f.Recall(q) : Send(f, q, b.target ?? "", b.heroesLoadout),
                }) is { } why) return why;
            // a bot squad on the field knows its heroes only at its first fight (Units): give it its team now, the same one, so the field shows it
            foreach (var q in s.squads.Where(q => q.stage is "march" or "camp" or "in" && q.heroes.All(h => h.hero.Length == 0) && s.players.First(p => p.id == q.player).bot)) Units(s, q);
            view = View(w, info, f, me, now);
            return null;
        });
        return (view, error);
    }

    /// <summary>The lineups that defend the castle while their squads are at home. One that isn't allowed stays empty.</summary>
    void SetSquads(FieldState s, FieldPlayer me, List<string>? loadouts)
    {
        foreach (var q in s.squads.Where(q => q.player == me.id && q.stage is "home" or "down"))
        {
            if (loadouts == null || q.n >= loadouts.Count || q.player != me.id) continue;
            var (team, _) = EventFights.Mine(db, heroes.Catalog, me.id, loadouts[q.n]);
            (q.loadout, q.power) = team == null ? ("", 0) : (loadouts[q.n], Power(team));
        }
    }

    static int Power(List<FightUnit> team) => team.Sum(u => WorldCastleRules.UnitPower(u.Stats, u.MaxHp));

    string? Send(Battleground f, FieldSquad q, string target, string? loadout)
    {
        if (q.stage != "home") return f.Send(q, target);
        var (team, error) = EventFights.Mine(db, heroes.Catalog, q.player, loadout);
        if (team == null) return error;
        if (team.Any(u => f.State.squads.Any(o => o != q && o.player == q.player && o.heroes.Any(h => h.hero.Equals(u.HeroId, StringComparison.OrdinalIgnoreCase))))) return "One of these heroes is with another squad";
        (q.heroes, q.loadout, q.power) = (team.Select(u => new LabyrinthUnit { hero = u.HeroId! }).ToList(), loadout!, Power(team));
        if (f.Send(q, target) is not { } why) return null;
        q.heroes = [];
        return why;
    }

    static object View(WarBattle w, ManthanInfo info, Battleground f, FieldPlayer me, DateTime now)
    {
        var s = f.State;
        var r = info.rules;
        return new
        {
            id = w.Id, name = info.name, startsUtc = w.Starts.ToString("O"), t = (int)Math.Floor(Math.Min((now - w.Starts).TotalSeconds, r.length)), r.length, r.doubleAt, r.map, r.secondsPerTile, r.maxTrip, r.slots, r.hits, r.share,
            r.winsPerTemple, s.over, side = me.side, sides = new[] { info.a, info.b }, s.score, me = me.id,
            moveAt = me.movedAt + r.teleportWait, points = me.points, me.fromPots, me.held, me.beaten, took = me.pots, me.castles,
            temples = r.sites.Select(x => new { x.id, x.name, x.size, x = x.X(r.map), y = x.Y(r.map), r.temples[x.size].opens, r.temples[x.size].minute, wins = me.wins.GetValueOrDefault(x.id) }),
            pots = s.pots.Select(p => new { p.id, p.size, p.x, p.y, p.value }),
            players = s.players.Where(p => p.came).OrderByDescending(p => p.points).Select(p => new
            {
                p.id, p.name, p.avatar, p.side, p.x, p.y, p.points, p.fromPots, p.hits, burns = p.burns > s.t, me = p == me,
                home = s.squads.Count(q => q.player == p.id && q.stage == "home" && (p.bot || q.loadout.Length > 0)), squads = p.slots,
            }),
            squads = s.squads.Where(q => q.player == me.id || q.stage is "march" or "in" or "camp").Select(q => (q, p: f.Player(q))).Where(x => x.p.came).Select(x => new
            {
                id = x.q.Id, x.q.n, me = x.p == me, x.p.name, x.p.avatar, x.q.side, x.q.stage, x.q.at, x.q.x, x.q.y, x.q.toX, x.q.toY, x.q.depart, x.q.arrive, x.q.until, x.q.since, x.q.power,
                hero = x.q.heroes.FirstOrDefault(h => h.hp > 0f)?.hero ?? "", heroes = x.q.heroes.Where(h => h.hp > 0f).Select(h => h.hero), hp = x.q.heroes.Count == 0 ? 1f : x.q.heroes.Average(h => h.hp),
            }),
            s.news, chat = s.chat.Where(c => c.side == me.side).Select(c => new { c.n, c.t, c.name, c.avatar, c.text, c.x, c.y, me = c.player == me.id }),
        };
    }

    // ---------------------------------------------------------------- rewards

    /// <summary>What a battle that is over owes a player, and their place among the best (real) players of their side, 0 = none.</summary>
    static (List<EventReward> rewards, int place) Owed(ManthanInfo info, Battleground f, string playerId)
    {
        var me = f.State.players.First(p => p.id == playerId);
        var pays = info.pays;
        if (!me.came) return ([], 0);
        if (me.points < pays.minPoints) return (pays.took!, 0);
        bool won = f.Winner() == me.side;
        var list = (won ? pays.win : pays.lose)!.ToList();
        int place = 1 + f.State.players.Where(p => p.side == me.side && !p.bot && p.came).OrderByDescending(p => p.points).ToList().IndexOf(me);
        if (place > pays.best!.Count) return (list, 0);
        list.Add(R("gems", pays.best[place - 1]));
        return (list, place);
    }

    public (List<EventReward>? given, string? error) Reward(string playerId, string id, DateTime now)
    {
        List<EventReward>? given = null;
        string? error = Play(id, now, (_, info, f) =>
        {
            if (f.State.players.All(p => p.id != playerId)) return "This isn't your battle";
            if (!f.State.over) return "The battle isn't over yet";
            if (!db.PayWarSeat(id, playerId)) return "Already taken";
            given = EventBoards.Merge(boards.Give(playerId, Owed(info, f, playerId).rewards)).ToList();
            return null;
        });
        return (given, error);
    }

    /// <summary>Rewards nobody took come by Mail.</summary>
    public void PayDue(string playerId, DateTime now)
    {
        foreach (var w in db.WarBattlesOf(playerId, null))
        {
            var info = JsonSerializer.Deserialize<ManthanInfo>(w.InfoJson, Json)!;
            if (now < w.Starts.AddSeconds(info.rules.length).AddHours(ClaimHours)) continue;
            Play(w.Id, now, (_, _, f) =>
            {
                if (!db.PayWarSeat(w.Id, playerId)) return null;
                var owed = Owed(info, f, playerId).rewards;
                if (owed.Count == 0) return null;
                int side = f.State.players.First(p => p.id == playerId).side;
                boards.MailHeld(playerId, $"{info.name}: {(f.Winner() == side ? "victory!" : "the battle is over")}",
                    $"{f.State.score[side]:N0} to {f.State.score[1 - side]:N0} points against {(side == 0 ? info.b : info.a).name}. Here is the reward you hadn't taken.", owed);
                return null;
            });
        }
    }

    // ---------------------------------------------------------------- what the game shows

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run);
        Pair(run, c, now);
        var a = db.AllianceOf(playerId);
        var fights = db.WarBattlesOf(playerId, run.Key);
        var tie = db.AllianceTie(playerId, run.Key, now);
        string leader = a == null ? "" : db.ListAllianceMembers(a.Id).FirstOrDefault(m => m.Rank == WorldAllianceService.Leader)?.PlayerId ?? "";
        bool open = now < Closes(run, c);
        return new
        {
            name = run.Name, closesUtc = Closes(run, c).ToString("O"), endsUtc = run.End.ToString("O"), open, inAlliance = a != null, leader = leader == playerId,
            note = a == null ? "Join an alliance to take part." : tie is { } t && t.id != a.Id ? $"You took part with {t.name} this week." : "",
            min = c.minPlayers, max = c.maxPlayers, pays = c.pays, minutes = c.field!.length / 60, early = c.field.early,
            battles = Enumerable.Range(0, c.battles).Select(i =>
            {
                var team = a == null ? [] : Joined(run, i, a.Id);
                var votes = a == null ? new int[c.slots!.Count] : Votes(run, c, i, a.Id);
                var set = a == null ? null : db.WarTime(run.Key, i, a.Id);
                int mine = db.WarVotes(run.Key, i).Where(v => v.player == playerId && v.alliance == a?.Id).Select(v => v.slot).DefaultIfEmpty(-1).First();
                var w = fights.Where(f => f.Battle == i).MaxBy(f => f.Starts);
                return new
                {
                    slots = votes.Select((v, s) => new { startsUtc = SlotTime(run, c, i, s).ToString("O"), votes = v, mine = s == mine, set = set?.slot == s }),
                    setBy = set?.by ?? "", joined = team.Any(p => p.player == playerId), power = team.Take(c.maxPlayers).Sum(p => p.power),
                    team = team.Select(p => new { name = db.PlayerName(p.player), avatar = db.GetPlayerCastle(p.player)?.Avatar ?? "", p.power, me = p.player == playerId, leader = p.player == leader }),
                    missed = !open && w == null, fight = w == null ? null : Fight(w, playerId, now),
                };
            }),
        };
    }

    /// <summary>A battle for the sign-up page and the result.</summary>
    object? Fight(WarBattle w, string playerId, DateTime now)
    {
        object? view = null;
        Play(w.Id, now, (_, info, f) =>
        {
            var s = f.State;
            var me = s.players.First(p => p.id == playerId);
            object[] Best(int side) => s.players.Where(p => p.side == side).OrderByDescending(p => p.power).Take(5).Select(p => (object)new { p.name, p.avatar, me = p == me }).ToArray();
            var (rewards, place) = s.over ? Owed(info, f, playerId) : ([], 0);
            var (us, them) = me.side == 0 ? (info.a, info.b) : (info.b, info.a);
            view = new
            {
                id = w.Id, startsUtc = w.Starts.ToString("O"), endsUtc = w.Starts.AddSeconds(info.rules.length).ToString("O"), started = now >= w.Starts, s.over, opensUtc = w.Starts.AddSeconds(-info.rules.early).ToString("O"), me.came, info.seats,
                mine = us, foe = them, best = Best(me.side), foeBest = Best(1 - me.side), here = s.players.Count(p => p.side == me.side && p.came), foesHere = s.players.Count(p => p.side != me.side && p.came),
                players = s.players.Count(p => p.side == me.side), foes = s.players.Count(p => p.side != me.side),
                power = s.players.Where(p => p.side == me.side).Sum(p => p.power), foePower = s.players.Where(p => p.side != me.side).Sum(p => p.power),
                score = s.score[me.side], foeScore = s.score[1 - me.side], won = s.over && f.Winner() == me.side, rewards, place, paid = db.WarPaid(w.Id, playerId),
                xp = !s.over ? 0 : f.Winner() == me.side ? info.pays.xpWin : info.pays.xpLose,
            };
            return null;
        });
        return view;
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var c = Config(run);
        Pair(run, c, now);
        var due = 0;
        var next = "";
        foreach (var w in db.WarBattlesOf(playerId, run.Key).OrderBy(w => w.Starts))
            Play(w.Id, now, (_, info, f) =>
            {
                string foe = (f.State.players.First(p => p.id == playerId).side == 0 ? info.b : info.a).name;
                if (f.State.over) { if (!db.WarPaid(w.Id, playerId) && Owed(info, f, playerId).rewards.Count > 0) due++; }
                else if (next == "") next = now >= w.Starts ? $"The battle against {foe} is on!" : $"Your next battle: against {foe}";
                return null;
            });
        if (next != "") return (next, 0, 0, due);
        if (due > 0) return ("Take your reward", 0, 0, due);
        return (db.AllianceOf(playerId) == null ? "Join an alliance to take part" : now >= Closes(run, c) ? "Sign-up is closed" : "Sign up and vote for the time", 0, 0, 0);
    }

    // ---------------------------------------------------------------- development

    /// <summary>start: a battle against bots now; lobby: one that starts in five minutes. skip: 5 minutes of it. points: 1,000 for the player. finish: to its end.</summary>
    public string? Debug(string playerId, string action, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "not_running";
        var c = Config(run);
        if (action is "start" or "lobby")
        {
            if (db.AllianceOf(playerId) is not { } a) return "no_alliance";
            Make(run, c, 0, action == "start" ? now : now.AddSeconds(c.field!.early), a, [(playerId, Math.Max(1000, WorldCastleRules.BestFivePower(db, heroes.Catalog, playerId)))], null, []);
            return null;
        }
        if (db.WarBattlesOf(playerId, run.Key).Where(w => !w.Done && w.Starts <= now.AddSeconds(c.field!.early)).MaxBy(w => w.Starts) is not { } on) return "no_battle";
        switch (action)
        {
            case "skip": db.MoveWarBattle(on.Id, on.Starts.AddMinutes(-5)); return null;
            case "finish": db.MoveWarBattle(on.Id, now.AddHours(-1)); return null;
            case "points":
                return Play(on.Id, now, (_, _, f) =>
                {
                    var me = f.State.players.First(p => p.id == playerId);
                    f.Enter(me, int.MaxValue);
                    (me.points, f.State.score[me.side]) = (me.points + 1000, f.State.score[me.side] + 1000);   // not from pots: nobody can take them
                    return null;
                });
            default: return "unknown_action";
        }
    }
}

sealed record ManthanBody(string? id, int battle, int slot, int squad, string? target, string? heroesLoadout, List<string>? loadouts, string? text, int x = -1, int y = -1);
