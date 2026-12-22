using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using BattleSim;

/// <summary>What a battle pays. winBots / loseBots: against a made-up alliance. best: gems on top for the best players of each side. took: for
/// who came but has fewer than minPoints.</summary>
sealed record ManthanPays(List<EventReward>? win, List<EventReward>? lose, List<EventReward>? winBots, List<EventReward>? loseBots, List<EventReward>? took, List<int>? best, int minPoints, int xpWin, int xpLose);

/// <summary>The schedule entry's config; a part it leaves out (0) is the built-in one. slots: the times to choose from, "HH:mm" UTC. The battles
/// are on the days after sign-up closes. seats: players a side at least, bots take the empty ones.</summary>
sealed record ManthanConfig(int signupHours, int battles, List<string>? slots, int minPlayers, int maxPlayers, int substitutes, int seats, FieldRules? field, ManthanPays? pays);

sealed record ManthanSide(string id, string name, string tag, int emblem, int color);
/// <summary>What was fixed when a battle was made: a changed blueprint never changes it.</summary>
sealed record ManthanInfo(string name, ManthanSide a, ManthanSide b, FieldRules rules, ManthanPays pays)
{
    public bool Bots => b.id.StartsWith(SamudraManthan.Bot);
}

/// <summary>
/// Samudra Manthan (event 19): two alliances fight for an hour on a map of their own (Battleground.cs), once on Saturday and once on Sunday.
/// Members join a battle and vote on its time until sign-up closes; the leader sets it, else most votes do. Then the first to ask pairs the
/// alliances of the same time by strength, one left over meets bots, and bots fill the empty seats of both.
/// </summary>
sealed class SamudraManthan(GameDatabase db, EventBoards boards, WorldAllianceService alliances, HeroCombatData heroes, ILogger<SamudraManthan> log)
{
    public const string Type = "samudraManthan", Bot = "bot:";
    const int HereMinutes = 10;   // opening the event so long before the start counts as having come
    const int Rounds = 30, ClaimHours = 6;   // so long after a battle the reward waits on the screen, then it comes by Mail
    static readonly object Pairing = new();
    // shortcut: one server fights a battle; with several, lock it in the database
    static readonly ConcurrentDictionary<string, object> Gates = new();
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    static readonly string[] Rivals = ["River Kings", "Lotus Guard", "Storm Riders", "Golden Garuda", "Iron Temple", "Sun Archers", "Night Nagas", "Thunder Peak"];
    static readonly string[] BotNames = ["Ravi", "Meera", "Arjun", "Kabir", "Isha", "Dev", "Anya", "Rohan", "Tara", "Vikram", "Leela", "Nikhil", "Priya", "Aarav", "Diya", "Kiran", "Uma", "Sahil", "Zoya", "Om"];

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);
    static readonly ManthanPays Pays = new(
        [R("chest", 1, "epic"), R("tokens", 300), R("allianceCoins", 300)], [R("chest", 1, "rare"), R("tokens", 120), R("allianceCoins", 100)],
        [R("chest", 1, "rare"), R("tokens", 200), R("allianceCoins", 200)], [R("chest", 1, "common"), R("tokens", 80), R("allianceCoins", 60)],
        [R("tokens", 30)], [100, 60, 40], 100, 500, 200);
    static readonly ManthanConfig Default = new(48, 2, ["07:00", "13:00", "17:00"], 3, 30, 5, 10, new FieldRules(), Pays);

    static ManthanConfig Config(EventRun run)
    {
        var c = EventFights.Config<ManthanConfig>(run);
        static int Num(int? mine, int built) => mine > 0 ? mine.Value : built;
        var (d, p) = (Default, c?.pays);
        var slots = c?.slots?.Where(s => TimeSpan.TryParseExact(s, "hh\\:mm", CultureInfo.InvariantCulture, out _)).ToList();
        return new ManthanConfig(Num(c?.signupHours, d.signupHours), Num(c?.battles, d.battles), EventFights.Or(slots, d.slots!), Num(c?.minPlayers, d.minPlayers), Num(c?.maxPlayers, d.maxPlayers),
            Num(c?.substitutes, d.substitutes), Num(c?.seats, d.seats), c?.field ?? d.field, new ManthanPays(EventFights.Or(p?.win, Pays.win!), EventFights.Or(p?.lose, Pays.lose!),
                EventFights.Or(p?.winBots, Pays.winBots!), EventFights.Or(p?.loseBots, Pays.loseBots!), EventFights.Or(p?.took, Pays.took!), EventFights.Or(p?.best, Pays.best!),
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
                        Make(run, c, battle, SlotTime(run, c, battle, time.Key), strong[i].a, strong[i].team, i + 1 < strong.Count ? strong[i + 1].a : null, i + 1 < strong.Count ? strong[i + 1].team : []);
                }
                db.SetWarPaired(run.Key, battle);
                log.LogInformation("Samudra Manthan {Run} battle {Battle}: {Count} made", run.Key, battle, made);
            }
        }
    }

    /// <summary>Makes a battle; without a second alliance against a made-up one. Bots of about the side's own strength take the empty seats.</summary>
    void Make(EventRun run, ManthanConfig c, int battle, DateTime starts, GameDatabase.AllianceRow a, List<(string player, int power)> teamA, GameDatabase.AllianceRow? b, List<(string player, int power)> teamB)
    {
        string id = $"{run.Key}#{battle}#{a.Id}#{starts:ddHHmmss}";
        string rival = Rivals[Random.Shared.Next(Rivals.Length)];
        static ManthanSide Side(GameDatabase.AllianceRow x) => new(x.Id, x.Name, x.Tag, x.Emblem, x.Color);
        var foe = b != null ? Side(b) : new ManthanSide(Bot + a.Id, rival, string.Concat(rival.Split(' ').Select(w => w[0])), Random.Shared.Next(8), Random.Shared.Next(8));
        int seats = Math.Max(c.seats, Math.Max(Math.Min(teamA.Count, c.maxPlayers), Math.Min(teamB.Count, c.maxPlayers)));
        var names = BotNames.OrderBy(_ => Random.Shared.Next()).ToList();
        var faces = heroes.Catalog.ListHeroIds().Where(h => heroes.Catalog.TryGet(h, out var e) && e.Playable).ToList();
        var players = new List<FieldPlayer>();
        foreach (var (team, side) in new[] { (teamA, 0), (teamB, 1) })
        {
            players.AddRange(team.Take(c.maxPlayers + c.substitutes).Select((p, i) => new FieldPlayer
            {
                id = p.player, name = db.PlayerName(p.player), avatar = db.GetPlayerCastle(p.player)?.Avatar ?? "", side = side, playing = i < c.maxPlayers, power = p.power,
                slots = WorldMarchRules.MarchSlots(Town.BuildingLevel(db, p.player, Town.TownHall)),
            }));
            var real = players.Where(p => !p.bot && (p.side == side || team.Count == 0)).ToList();
            for (int i = Math.Min(team.Count, c.maxPlayers); i < seats; i++)
            {
                int n = players.Count(p => p.bot);
                players.Add(new FieldPlayer
                {
                    id = $"{Bot}{n}", name = names[n % names.Count] + (n < names.Count ? "" : $" {n / names.Count + 1}"), avatar = faces[Random.Shared.Next(faces.Count)], side = side, bot = true, came = true,
                    slots = (int)Math.Round(real.Average(p => p.slots)), power = (int)(real.Average(p => p.power) * (0.75 + 0.25 * Random.Shared.NextDouble())),
                });
            }
        }
        db.AddWarBattle(new WarBattle(id, run.Key, battle, starts, a.Id, foe.id, JsonSerializer.Serialize(new ManthanInfo(run.Name, Side(a), foe, c.field!, c.pays!), Json),
            JsonSerializer.Serialize(Battleground.New(c.field!, players), Json), false), players.Where(p => !p.bot).Select(p => p.id));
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
            var field = new Battleground(info.rules, state, Random.Shared, (a, b) => Fight(state, a, b), (site, q) => FightGuardians(id, info.rules, state, site, q));
            field.Advance((int)Math.Clamp((now - w.Starts).TotalSeconds, 0, info.rules.length));
            string? error = act(w, info, field);
            string json = JsonSerializer.Serialize(state, Json);
            if (json != w.StateJson) db.SaveWarBattle(id, json);
            if (state.over && !w.Done && db.EndWarBattle(id))
            {
                int won = field.Winner();
                alliances.GiveXp(info.a.id, won == 0 ? info.pays.xpWin : info.pays.xpLose);
                if (!info.Bots) alliances.GiveXp(info.b.id, won == 1 ? info.pays.xpWin : info.pays.xpLose);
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
        return res.Outcome == SimBattleRunner.Outcome.LeftWon;
    }

    bool FightGuardians(string battle, FieldRules rules, FieldState s, string site, FieldSquad q)
    {
        var team = Units(s, q);
        if (team.Count == 0) return false;
        var guards = BotTeamGenerator.TeamOfPower(heroes.Catalog, battle + site, (int)(s.players.Average(p => p.power) * rules.guardians), villains: true);
        var res = QuickBattleSim.RunMelee(team, guards, new MeleeSimRequest { Seed = Random.Shared.Next(), MaxRounds = Rounds });
        RelicLabyrinth.Keep(team, res.Record!.leftHp, q.heroes);
        return res.Outcome == SimBattleRunner.Outcome.LeftWon;
    }

    /// <summary>Opens the battlefield, and does something there first: send a squad (with a lineup when it leaves the base) or call it back.</summary>
    public (object? field, string? error) Field(string playerId, string id, string what, int squad, string? target, string? loadout, DateTime now)
    {
        object? view = null;
        string? error = Play(id, now, (w, info, f) =>
        {
            var s = f.State;
            if (s.players.FirstOrDefault(p => p.id == playerId) is not { } me) return "This isn't your battle";
            bool on = now >= w.Starts && !s.over;
            if (on) me.came = true;
            if (what != "")
            {
                if (!on) return s.over ? "The battle is over" : "The battle hasn't started yet";
                if (s.squads.FirstOrDefault(q => q.player == playerId && q.n == squad) is not { } q) return "No such squad";
                if ((what == "recall" ? f.Recall(q) : Send(f, q, target ?? "", loadout)) is { } why) return why;
            }
            view = View(w, info, f, me, now);
            return null;
        });
        return (view, error);
    }

    string? Send(Battleground f, FieldSquad q, string target, string? loadout)
    {
        if (q.stage != "base") return f.Send(q, target);
        var (team, error) = EventFights.Mine(db, heroes.Catalog, q.player, loadout);
        if (team == null) return error;
        if (team.Any(u => f.State.squads.Any(o => o != q && o.player == q.player && o.heroes.Any(h => h.hero.Equals(u.HeroId, StringComparison.OrdinalIgnoreCase))))) return "One of these heroes is with another squad";
        (q.heroes, q.loadout, q.power) = (team.Select(u => new LabyrinthUnit { hero = u.HeroId! }).ToList(), loadout!, team.Sum(u => WorldCastleRules.UnitPower(u.Stats, u.MaxHp)));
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
            id = w.Id, name = info.name, startsUtc = w.Starts.ToString("O"), t = (int)Math.Min((now - w.Starts).TotalSeconds, r.length), r.length, r.gather, r.truce, r.templeAt, r.speed, r.garrison,
            s.over, side = me.side, me.playing, sides = new[] { info.a, info.b }, s.score,
            worth = new { r.building, r.buildingMinute, r.temple, r.templeMinute, r.depot, r.pot, r.squad, r.defence, r.guardian },
            sites = r.sites.Select(x => (x, p: s.places.First(p => p.id == x.id))).Select(x => new { x.x.id, x.x.name, x.x.kind, x.x.x, x.x.y, x.p.owner, x.p.guarded, x.p.ready }),
            pot = new { stage = s.potStage, x = s.potX, y = s.potY, next = s.potNext },
            squads = s.squads.Select(q => (q, p: f.Player(q))).Where(x => x.p.playing && (x.p == me || x.q.stage is "march" or "in" or "gather")).Select(x => new
            {
                id = x.q.Id, x.q.n, me = x.p == me, x.p.name, x.p.avatar, x.q.side, x.q.stage, x.q.at, x.q.x, x.q.y, x.q.toX, x.q.toY, x.q.depart, x.q.arrive, x.q.until, x.q.pot, x.q.power,
                hero = x.q.heroes.FirstOrDefault(h => h.hp > 0f)?.hero ?? "", hp = x.q.heroes.Count == 0 ? 1f : x.q.heroes.Average(h => h.hp), loadout = x.p == me ? x.q.loadout : "",
            }),
            s.news, points = me.points, me.buildings, me.beaten, me.depots, me.pots,
            players = s.players.Where(p => p.playing || p.points > 0).OrderByDescending(p => p.points).Select(p => new { p.name, p.avatar, p.side, p.points, me = p == me }),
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
        var list = (info.Bots ? won ? pays.winBots : pays.loseBots : won ? pays.win : pays.lose)!.ToList();
        int place = 1 + f.State.players.Where(p => p.side == me.side && !p.bot).OrderByDescending(p => p.points).ToList().IndexOf(me);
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
                db.AddEventMail(playerId, $"{info.name}: {(f.Winner() == side ? "victory!" : "the battle is over")}",
                    $"{f.State.score[side]:N0} to {f.State.score[1 - side]:N0} points against {(side == 0 ? info.b : info.a).name}. Here is the reward you hadn't taken.",
                    JsonSerializer.Serialize(EventBoards.Merge(boards.Give(playerId, owed)), Json));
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
            min = c.minPlayers, max = c.maxPlayers, subs = c.substitutes, pays = c.pays, minutes = c.field!.length / 60,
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
            if (!s.over && now >= w.Starts.AddMinutes(-HereMinutes)) me.came = true;
            object[] Best(int side) => s.players.Where(p => p.side == side && p.playing).OrderByDescending(p => p.power).Take(5).Select(p => (object)new { p.name, p.avatar, me = p == me }).ToArray();
            var (rewards, place) = s.over ? Owed(info, f, playerId) : ([], 0);
            var (us, them) = me.side == 0 ? (info.a, info.b) : (info.b, info.a);
            view = new
            {
                id = w.Id, startsUtc = w.Starts.ToString("O"), endsUtc = w.Starts.AddSeconds(info.rules.length).ToString("O"), started = now >= w.Starts, s.over, bots = info.Bots, me.playing,
                mine = us, foe = them, best = Best(me.side), foeBest = Best(1 - me.side), here = s.players.Count(p => p.side == me.side && p.playing && p.came), players = s.players.Count(p => p.side == me.side && p.playing), foes = s.players.Count(p => p.side != me.side && p.playing),
                power = s.players.Where(p => p.side == me.side && p.playing).Sum(p => p.power), foePower = s.players.Where(p => p.side != me.side && p.playing).Sum(p => p.power),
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

    /// <summary>start: a battle against bots now. skip: 5 minutes of it. points: 500 for the player. finish: to its end.</summary>
    public string? Debug(string playerId, string action, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "not_running";
        if (action == "start")
        {
            if (db.AllianceOf(playerId) is not { } a) return "no_alliance";
            Make(run, Config(run), 0, now, a, [(playerId, Math.Max(1000, WorldCastleRules.BestFivePower(db, heroes.Catalog, playerId)))], null, []);
            return null;
        }
        if (db.WarBattlesOf(playerId, run.Key).Where(w => w.Starts <= now && !w.Done).MaxBy(w => w.Starts) is not { } on) return "no_battle";
        switch (action)
        {
            case "skip": db.MoveWarBattle(on.Id, on.Starts.AddMinutes(-5)); return null;
            case "finish": db.MoveWarBattle(on.Id, now.AddHours(-1)); return null;
            case "points":
                return Play(on.Id, now, (_, _, f) =>
                {
                    var me = f.State.players.First(p => p.id == playerId);
                    (me.came, me.points, f.State.score[me.side]) = (true, me.points + 500, f.State.score[me.side] + 500);
                    return null;
                });
            default: return "unknown_action";
        }
    }
}

sealed record ManthanBody(string? id, int battle, int slot, int squad, string? target, string? heroesLoadout);
