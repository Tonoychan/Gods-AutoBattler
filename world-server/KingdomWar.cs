using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

/// <summary>The schedule entry's config; a part it leaves out is the built-in one. days: the type of event that scores on each day; the battle is on the day after them. slots: hours for it, "HH:mm" UTC.
/// top: so many players of a kingdom count on a day. minAgeDays: how old a kingdom must be.</summary>
sealed record KingdomWarConfig(List<string>? days, int? minAgeDays, int top, int dayPoints, int battlePoints, int electionDays, int seats, int substitutes, int townHall, List<string>? slots, FieldRules? field,
    List<EventReward>? win, List<EventReward>? lose, List<EventReward>? best, int bestPlaces);

/// <summary>
/// Kingdom War (event 36), once a month between two kingdoms: six days, each scored by an event everybody plays anyway, then an all-out Samudra Manthan battle. A day is worth 100 war points and the
/// battle 300; the two kingdoms share them by their scores, and all seven together make the winner. The alliance leaders elect a King, who picks the fighters. Nothing runs by itself: whoever asks next
/// has done what is due (<see cref="Upkeep"/>).
/// </summary>
sealed class KingdomWar(GameDatabase db, EventBoards boards, SamudraManthan field, BarbarianSiege siege, HeroCombatData heroes, ILogger<KingdomWar> log)
{
    public const string Type = "kingdomWar", KingFrame = "king";
    const string MadeUp = "k99";   // the cheats' rival: no real kingdom has this id
    const int ClaimHours = 6, PayDays = 28, Candidates = 5, ActiveDays = 7, BoardRows = 10, BestOfDay = 10000, BlessingDays = 40;
    /// <summary>The winners' blessing until the next war: marches and production, in percent.</summary>
    public const int BlessingPercent = 5;
    static readonly object Gate = new();
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    static readonly ConcurrentDictionary<string, string> Foes = new();   // "run|kingdom" -> its rival, "" = none: fixed once paired

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);
    static readonly KingdomWarConfig Default = new([PowerSurge.Type, BossRush.Type, BattleHonors.Type, BarbarianSiege.Type, AsuraInvasion.Type, DragonFeast.Type], 30, 50, 100, 300, 3, 40, 10, 5, ["07:00", "13:00", "17:00"],
        new FieldRules { map = 140 }, [R("chest", 1, "divine"), R("gems", 100)], [R("chest", 1, "rare")], [R("chest", 1, "divine"), R("gems", 300)], 10);
    static readonly Dictionary<string, (string name, int[] chests)> Days = new()
    {
        [PowerSurge.Type] = ("Power Surge", [500, 1500, 3000, 6000]), [BossRush.Type] = ("Boss Rush", [1000, 3000, 6000, 12000]), [BattleHonors.Type] = ("Battle Honors", [50, 150, 400, 900]),
        [BarbarianSiege.Type] = ("Barbarian Siege", [10, 20, 35, 50]), [AsuraInvasion.Type] = ("Asura Invasion", [50, 150, 300, 500]), [DragonFeast.Type] = ("Dragon Feast", [500, 1000, 2500, 5000]),
    };
    static readonly List<EventReward>[] DayChests = [[R("chest", 1, "rare")], [R("chest", 1, "rare")], [R("chest", 1, "epic")], [R("chest", 1, "divine")]];

    static KingdomWarConfig Config(EventRun run)
    {
        var c = EventFights.Config<KingdomWarConfig>(run);
        static int Num(int? mine, int built) => mine > 0 ? mine.Value : built;
        var d = Default;
        var slots = c?.slots?.Where(s => TimeSpan.TryParseExact(s, "hh\\:mm", CultureInfo.InvariantCulture, out _)).ToList();
        return new KingdomWarConfig(EventFights.Or(c?.days?.Where(Days.ContainsKey).ToList(), d.days!), c?.minAgeDays ?? d.minAgeDays, Num(c?.top, d.top), Num(c?.dayPoints, d.dayPoints), Num(c?.battlePoints, d.battlePoints),
            Num(c?.electionDays, d.electionDays), Num(c?.seats, d.seats), Num(c?.substitutes, d.substitutes), Num(c?.townHall, d.townHall), EventFights.Or(slots, d.slots!), c?.field ?? d.field,
            EventFights.Or(c?.win, d.win!), EventFights.Or(c?.lose, d.lose!), EventFights.Or(c?.best, d.best!), Num(c?.bestPlaces, d.bestPlaces));
    }

    static int Day(EventRun run, DateTime now) => (int)Math.Floor((now - run.Start).TotalDays);   // 0 = the first
    static DateTime DayStart(EventRun run, int day) => run.Start.AddDays(day);
    static string DayKey(EventRun run, int day, string kingdom) => $"{run.SharedKey}#war{day}{Kingdom.KeyPartOf(kingdom)}";
    static EventRun? Run(DateTime now) => EventSchedule.Scheduled(now).FirstOrDefault(r => r.Type == Type && r.ActiveAt(now));

    // ---------------------------------------------------------------- pairing, and the week's schedule

    /// <summary>The kingdom's rival in a run that has begun, or "" (it sits this one out).</summary>
    string Foe(EventRun run, string kingdom)
    {
        if (Foes.TryGetValue($"{run.SharedKey}|{kingdom}", out var known)) return known;
        lock (Gate)
        {
            if (db.WarSides(run.SharedKey).Count == 0) Pair(run);
            return Foes[$"{run.SharedKey}|{kingdom}"] = db.WarSides(run.SharedKey).FirstOrDefault(s => s.Id == kingdom)?.Foe ?? "";
        }
    }

    /// <summary>Two by two by the power of their best players. An odd one sits this month out.</summary>
    void Pair(EventRun run)
    {
        var c = Config(run);
        var strong = db.Kingdoms().Where(k => k.opened <= run.Start.AddDays(-c.minAgeDays!.Value)).Select(k => (k.id, power: Kingdom.In(k.id, () =>
            db.ListPlayerCastles().OrderByDescending(p => p.Power).Take(c.top).Sum(p => (long)WorldCastleRules.BestFivePower(db, heroes.Catalog, p.PlayerId))))).OrderByDescending(k => k.power).ThenBy(k => k.id, StringComparer.Ordinal).ToList();
        for (int i = 0; i + 1 < strong.Count; i += 2)
        {
            db.AddWarSide(run.SharedKey, strong[i].id, strong[i + 1].id);
            db.AddWarSide(run.SharedKey, strong[i + 1].id, strong[i].id);
        }
        if (strong.Count % 2 == 1) db.AddWarSide(run.SharedKey, strong[^1].id, "");
        if (strong.Count == 0) db.AddWarSide(run.SharedKey, "", "");   // decided: nobody
        log.LogInformation("Kingdom War {Run}: {Count} kingdoms paired", run.SharedKey, strong.Count / 2 * 2);
    }

    /// <summary>What the war changes for the request's kingdom: each day's event runs on its day, the alliances' Samudra Manthan pauses, and without a rival there is no war to see.</summary>
    public List<EventRun> Change(List<EventRun> runs, DateTime now)
    {
        if (runs.All(r => r.Type != Type)) return runs;
        var list = runs.ToList();
        foreach (var war in runs.Where(r => r.Type == Type))
        {
            if (!war.ActiveAt(now) || Foe(war, Kingdom.Id) == "") { list.Remove(war); continue; }   // not paired yet, or left over
            list.RemoveAll(r => r.Type == SamudraManthan.Type && r.Start >= war.Start && r.Start < war.End);
            var c = Config(war);
            for (int d = 0; d < c.days!.Count; d++)
            {
                string type = c.days[d];
                var (start, end) = (DayStart(war, d), DayStart(war, d + 1));
                if (type == DragonFeast.Type) (start, end) = (start.AddHours(14.5), start.AddHours(15.5));   // the run is the hour it is there
                if (end <= now || runs.Any(r => r.Type == type && r.Start <= start && r.End >= end)) continue;
                list.Add(new EventRun($"{war.Id}_{type}", type, Days[type].name, start, end, default));
            }
        }
        return list.OrderBy(r => r.Start).ThenBy(r => r.Id, StringComparer.Ordinal).ToList();
    }

    // ---------------------------------------------------------------- the days

    /// <summary>Points somebody made in an event: they count for the kingdom when the event has its day of the war. at: when they were made.</summary>
    public static void Count(GameDatabase db, string playerId, string type, long points, DateTime at)
    {
        if (points <= 0 || Run(at) is not { } run) return;
        var c = Config(run);
        int day = Day(run, at);
        if (day >= c.days!.Count || c.days[day] != type || !EventSchedule.Runs(at).Any(r => r.Type == Type)) return;   // the last: has this kingdom a rival?
        string key = DayKey(run, day, Kingdom.Id);
        db.PutEventBoard(key, DayStart(run, day + 1), EventBoards.ToJson(DayPays(type)));
        db.AddEventScore(key, playerId, points, at);
    }

    static EventPays DayPays(string type) => new($"Kingdom War, {Days[type].name}", Days[type].chests.Select((n, i) => new EventTier(n, DayChests[i])).ToList(), []);

    long DayScore(EventRun run, KingdomWarConfig c, int day, string kingdom) => db.EventScores(DayKey(run, day, kingdom), c.top).Sum(s => s.score);

    /// <summary>Shares war points by two scores; equal when nobody has any.</summary>
    static (int mine, int foe) Share(long mine, long foe, int worth)
    {
        int part = mine + foe == 0 ? worth / 2 : (int)Math.Round((double)worth * mine / (mine + foe), MidpointRounding.AwayFromZero);
        return (part, worth - part);
    }

    // ---------------------------------------------------------------- the King

    sealed record Lead(GameDatabase.AllianceRow Alliance, string Leader, long Power, int Active);

    /// <summary>The kingdom's alliances of real players, the strongest first.</summary>
    List<Lead> Leaders(DateTime now) => db.ListAlliances(Kingdom.Id).Select(a =>
    {
        var members = db.ListAllianceMembers(a.Id).Where(m => db.GetPlayerCastle(m.PlayerId) != null).ToList();
        string since = now.AddDays(-ActiveDays).ToString("O");
        return new Lead(a, members.FirstOrDefault(m => m.Rank == WorldAllianceService.Leader)?.PlayerId ?? "", members.Sum(m => (long)(db.GetPlayerCastle(m.PlayerId)?.Power ?? 0)), members.Count(m => string.CompareOrdinal(m.LastSeenUtc, since) >= 0));
    }).Where(l => l.Leader != "").OrderByDescending(l => l.Power).ThenBy(l => l.Alliance.Id, StringComparer.Ordinal).ToList();

    static List<(Lead lead, int votes)> Tally(List<Lead> all, Dictionary<string, string> votes) =>
        all.Take(Candidates).Select(l => (l, all.Where(v => votes.GetValueOrDefault(v.Alliance.Id) == l.Alliance.Id).Sum(v => v.Active))).ToList();

    public string? Vote(string playerId, string? candidate, DateTime now)
    {
        if (At(now) is not { } w) return "There is no war now";
        if (now >= DayStart(w.run, w.c.electionDays)) return "The King is elected";
        var all = Leaders(now);
        if (all.FirstOrDefault(l => l.Leader == playerId) is not { } me) return "Only alliance leaders vote";
        if (all.Take(Candidates).All(l => l.Alliance.Id != candidate)) return "That is not a candidate";
        db.VoteKing(w.run.SharedKey, Kingdom.Id, me.Alliance.Id, candidate!);
        return null;
    }

    /// <summary>The King now: of this war once elected, before that of the last one.</summary>
    string King(string kingdom) => db.WarsOf(kingdom).FirstOrDefault(s => s.King != "")?.King ?? "";
    public bool IsKing(string playerId) => King(Kingdom.Id) == playerId;

    // ---------------------------------------------------------------- the fighters

    (EventRun run, KingdomWarConfig c, string foe)? At(DateTime now) => Run(now) is { } run && Foe(run, Kingdom.Id) is { Length: > 0 } foe ? (run, Config(run), foe) : null;
    static DateTime BattleDay(EventRun run, KingdomWarConfig c) => DayStart(run, c.days!.Count);
    static DateTime SlotTime(EventRun run, KingdomWarConfig c, int slot)
    {
        var day = BattleDay(run, c);
        var at = day.Date + TimeSpan.ParseExact(c.slots![slot], "hh\\:mm", CultureInfo.InvariantCulture);
        return at < day ? at.AddDays(1) : at;
    }

    public string? SignUp(string playerId, bool join, DateTime now)
    {
        if (At(now) is not { } w) return "There is no war now";
        if (now >= BattleDay(w.run, w.c)) return "Sign-up is closed";
        if (!join) { db.LeaveWar(w.run.SharedKey, 0, playerId); return null; }
        if (Town.BuildingLevel(db, playerId, Town.TownHall) < w.c.townHall) return $"Fighters need Town Hall {w.c.townHall}";
        int power = WorldCastleRules.BestFivePower(db, heroes.Catalog, playerId);
        if (power <= 0) return "You need heroes to fight";
        db.JoinWar(w.run.SharedKey, 0, playerId, Kingdom.Id, power);
        return null;
    }

    List<(string player, int power)> Signed(EventRun run, string kingdom) => db.WarSignups(run.SharedKey, 0).Where(s => s.alliance == kingdom).Select(s => (s.player, s.power)).ToList();

    /// <summary>The war points of the event days until (not with) a day, for the request's kingdom and its rival.</summary>
    (int mine, int foe) Until(EventRun run, KingdomWarConfig c, string foe, int days)
    {
        var shares = Enumerable.Range(0, Math.Clamp(days, 0, c.days!.Count)).Select(d => Share(DayScore(run, c, d, Kingdom.Id), DayScore(run, c, d, foe), c.dayPoints)).ToList();
        return (shares.Sum(s => s.mine), shares.Sum(s => s.foe));
    }

    /// <summary>The King of the kingdom that leads before the last event day sets the hour; a draw: the one named first.</summary>
    bool SetsHour(EventRun run, KingdomWarConfig c, string foe)
    {
        var (mine, theirs) = Until(run, c, foe, c.days!.Count - 1);
        return mine != theirs ? mine > theirs : string.CompareOrdinal(Kingdom.Id, foe) < 0;
    }

    /// <summary>The King's choice: fighters and substitutes by player id, and the hour (-1 = leave it).</summary>
    public string? Pick(string playerId, List<string>? fighters, List<string>? subs, int slot, DateTime now)
    {
        if (At(now) is not { } w) return "There is no war now";
        if (now < DayStart(w.run, w.c.electionDays)) return "The King isn't elected yet";
        Upkeep(now);
        if (!IsKing(playerId)) return "Only the King picks";
        if (now >= BattleDay(w.run, w.c)) return "It is too late to change the fighters";
        var signed = Signed(w.run, Kingdom.Id).Select(s => s.player).ToHashSet();
        var first = (fighters ?? []).Where(signed.Contains).Distinct().ToList();
        var second = (subs ?? []).Where(signed.Contains).Except(first).ToList();
        if (first.Count > w.c.seats) return $"At most {w.c.seats} fighters";
        if (second.Count > w.c.substitutes) return $"At most {w.c.substitutes} substitutes";
        if (slot >= 0)
        {
            if (slot >= w.c.slots!.Count) return "No such hour";
            if (now < DayStart(w.run, w.c.days!.Count - 1)) return "The hour is set on the last day before the battle";
            if (!SetsHour(w.run, w.c, w.foe)) return $"The King of {Kingdom.Name(w.foe)} sets the hour";
            db.SetWarTime(w.run.SharedKey, 0, "hour", slot, db.PlayerName(playerId));
        }
        var before = db.WarPicks(w.run.SharedKey, Kingdom.Id);
        db.SetWarPicks(w.run.SharedKey, Kingdom.Id, first.Select(p => (p, false)).Concat(second.Select(p => (p, true))));
        foreach (string p in first.Concat(second).Where(p => !before.ContainsKey(p)))
            db.AddNotice(p, "Kingdom War: the King picked you!", second.Contains(p) ? "You are a substitute: you get in when a fighter isn't there 5 minutes after the start. See Events for the hour." : "You fight for the kingdom in the last battle. See Events for the hour, and be there 5 minutes before.");
        return null;
    }

    /// <summary>Who fights: the King's choice, empty places filled with the strongest who signed up.</summary>
    List<(string player, int power, bool sub)> Team(EventRun run, KingdomWarConfig c, string kingdom)
    {
        var picks = db.WarPicks(run.SharedKey, kingdom);
        var signed = Signed(run, kingdom);
        var first = signed.Where(s => picks.TryGetValue(s.player, out bool sub) && !sub).Take(c.seats).ToList();
        var subs = signed.Where(s => picks.TryGetValue(s.player, out bool sub) && sub).Take(c.substitutes).ToList();
        foreach (var s in signed.Where(s => !picks.ContainsKey(s.player)))
            if (first.Count < c.seats) first.Add(s); else if (subs.Count < c.substitutes) subs.Add(s);
        return first.Select(s => (s.player, s.power, false)).Concat(subs.Select(s => (s.player, s.power, true))).ToList();
    }

    int Slot(EventRun run, KingdomWarConfig c) => db.WarTime(run.SharedKey, 0, "hour") is { } set && set.slot < c.slots!.Count ? set.slot : c.slots!.Count / 2;

    // ---------------------------------------------------------------- running it

    /// <summary>A war whose week is over while nobody looked: its end is still to come.</summary>
    (EventRun run, KingdomWarConfig c, string foe)? Unfinished() =>
        db.WarsOf(Kingdom.Id).FirstOrDefault() is { Done: null } war && RunOf(war) is { } run ? (run, Config(run), war.Foe) : null;

    /// <summary>One battle for a pair, whoever of the two asks.</summary>
    static string BattleId(EventRun run, string a, string b) => $"{run.SharedKey}#battle#{(string.CompareOrdinal(a, b) < 0 ? a : b)}";

    /// <summary>Elects the King, makes the battle and ends the war, each when it is due.</summary>
    public void Upkeep(DateTime now)
    {
        if ((At(now) ?? Unfinished()) is not { } w) return;
        var (run, c, foe) = w;
        if (now >= DayStart(run, c.electionDays) && db.WarSides(run.SharedKey).Any(s => s.Id == Kingdom.Id && s.King == ""))
            lock (Gate)
                if (Tally(Leaders(now), db.KingVotes(run.SharedKey, Kingdom.Id)).OrderByDescending(x => x.votes).FirstOrDefault().lead is { } king && db.WarSides(run.SharedKey).Any(s => s.Id == Kingdom.Id && s.King == ""))   // equal votes: the stronger one comes first
                {
                    db.CrownKing(run.SharedKey, Kingdom.Id, king.Leader, king.Alliance.Id);
                    db.AddNotice(king.Leader, "You are the King!", $"The alliance leaders elected you King of {Kingdom.Name(Kingdom.Id)}. Pick the fighters for the last battle in Events, Kingdom War.");
                }
        if (now < BattleDay(run, c)) return;
        string id = BattleId(run, Kingdom.Id, foe);
        if (db.GetWarBattle(id) == null)
            lock (Gate) if (db.GetWarBattle(id) == null) MakeBattle(run, c, foe, SlotTime(run, c, Slot(run, c)), 0);
        End(run, c, foe, now);
    }

    void MakeBattle(EventRun run, KingdomWarConfig c, string foe, DateTime starts, int bots)
    {
        var (a, b) = string.CompareOrdinal(Kingdom.Id, foe) < 0 ? (Kingdom.Id, foe) : (foe, Kingdom.Id);
        ManthanSide Side(string k) => new(k, Kingdom.Name(k), "", Kingdom.Number(k) % 8, Kingdom.Number(k) % 8);
        // the week's rewards come from the war; the battle itself pays its fighters event tokens
        var pays = new ManthanPays([R("tokens", 200)], [R("tokens", 100)], [R("tokens", 30)], [], 1000, 0, 0);
        field.MakeWar(BattleId(run, a, b), run.SharedKey, starts, new ManthanInfo(run.Name, Side(a), Side(b), c.field!, pays, c.seats), [Team(run, c, a), Team(run, c, b)], bots);
    }

    /// <summary>The battle's war points for the request's kingdom and its rival, and whether it is over. A kingdom that sent nobody has no points in it.</summary>
    (int mine, int foe, bool over, long score, long foeScore, bool won, List<(string player, int side, int points)> players, int side) Battle(EventRun run, KingdomWarConfig c, string foe, DateTime now)
    {
        if (field.Standing(BattleId(run, Kingdom.Id, foe), now) is not { } s) return (0, 0, false, 0, 0, false, [], 0);
        int side = string.CompareOrdinal(Kingdom.Id, foe) < 0 ? 0 : 1;
        var (mine, theirs) = side == 0 ? (s.a, s.b) : (s.b, s.a);
        var (p, q) = Share(mine, theirs, c.battlePoints);
        return (p, q, s.over, mine, theirs, s.winner == side, s.players, side);
    }

    void End(EventRun run, KingdomWarConfig c, string foe, DateTime now)
    {
        if (db.WarSides(run.SharedKey).FirstOrDefault(s => s.Id == Kingdom.Id) is not { Done: null } || Battle(run, c, foe, now) is not { over: true } last) return;
        foreach (string k in new[] { Kingdom.Id, foe }) Kingdom.In(k, () => { siege.Upkeep(now); return 0; });   // waves nobody has looked at yet
        lock (Gate)
        {
            var (mine, theirs) = Until(run, c, foe, c.days!.Count);
            (mine, theirs) = (mine + last.mine, theirs + last.foe);
            bool won = mine != theirs ? mine > theirs : last.won;   // equal: who won the battle
            if (!db.EndWarSide(run.SharedKey, Kingdom.Id, mine, won, now)) return;
            db.EndWarSide(run.SharedKey, foe, theirs, !won, now);
            log.LogInformation("Kingdom War {Run}: {A} {Mine} to {Theirs} {B}", run.SharedKey, Kingdom.Id, mine, theirs, foe);
        }
    }

    /// <summary>The players of a kingdom by their whole week: the best of a day has 10,000 points (the battle: three times that), everybody else their part of it.</summary>
    List<(string player, long points)> Week(EventRun run, KingdomWarConfig c, string kingdom, string foe, DateTime now)
    {
        var sum = new Dictionary<string, long>();
        void Add(IEnumerable<(string player, long score)> mine, long best, long worth) { foreach (var (p, n) in mine) if (n > 0) sum[p] = sum.GetValueOrDefault(p) + worth * n / Math.Max(1, best); }
        for (int d = 0; d < c.days!.Count; d++)
        {
            var mine = db.EventScores(DayKey(run, d, kingdom));
            Add(mine, Math.Max(mine.Select(s => s.score).DefaultIfEmpty(0).Max(), db.EventScores(DayKey(run, d, foe), 1).Select(s => s.score).DefaultIfEmpty(0).Max()), BestOfDay);
        }
        if (now >= BattleDay(run, c) && field.Standing(BattleId(run, kingdom, foe), now) is { } b)
        {
            int side = string.CompareOrdinal(kingdom, foe) < 0 ? 0 : 1;
            Add(b.players.Where(p => p.side == side).Select(p => (p.player, (long)p.points)), b.players.Select(p => p.points).DefaultIfEmpty(0).Max(), (long)BestOfDay * c.battlePoints / c.dayPoints);
        }
        return sum.Where(x => !x.Key.StartsWith(SamudraManthan.Bot)).Select(x => (x.Key, x.Value)).OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
    }

    // ---------------------------------------------------------------- rewards

    /// <summary>A finished war's run, as far as it is still known: the schedule only has the present, so it is made again from the key.</summary>
    static EventRun? RunOf(WarSide s)
    {
        int at = s.RunKey.LastIndexOf('@');
        if (at < 0 || !DateTime.TryParseExact(s.RunKey[(at + 1)..], "yyyyMMddHHmm", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var start)) return null;
        string id = s.RunKey[..at];
        return EventSchedule.Scheduled(start).FirstOrDefault(r => r.Id == id && r.SharedKey == s.RunKey) ?? new EventRun(id, Type, "Kingdom War", start, start.AddDays(7), default);
    }

    /// <summary>What the war owes the player, taken once (null: nothing, or taken already).</summary>
    List<EventReward>? Owed(string playerId, WarSide war, DateTime now)
    {
        if (RunOf(war) is not { } run || !db.TryEventClaim(war.RunKey, playerId, "war")) return null;
        var c = Config(run);
        var owed = (war.Won == 1 ? c.win : c.lose)!.ToList();
        int place = 1 + Week(run, c, war.Id, war.Foe, now).FindIndex(x => x.player == playerId);
        if (place > 0 && place <= c.bestPlaces) owed.AddRange(c.best!);
        return owed;
    }

    List<EventReward>? Pay(string playerId, WarSide war, DateTime now) =>
        Owed(playerId, war, now) is { } owed ? EventBoards.Merge(boards.Give(playerId, owed)).ToList() : null;

    public (List<EventReward>? given, string? error) Reward(string playerId, DateTime now)
    {
        Upkeep(now);
        if (db.WarsOf(Kingdom.Id).FirstOrDefault() is not { Done: not null } war) return (null, "The war isn't over yet");
        return Pay(playerId, war, now) is { } given ? (given, null) : (null, "Already taken");
    }

    /// <summary>Rewards nobody took come by Mail.</summary>
    public void PayDue(string playerId, DateTime now)
    {
        Upkeep(now);
        foreach (var war in db.WarsOf(Kingdom.Id).Where(s => s.Done is { } d && d.AddHours(ClaimHours) <= now && d.AddDays(PayDays) > now))
        {
            int foe = db.WarSides(war.RunKey).FirstOrDefault(s => s.Id == war.Foe)?.Points ?? 0;
            if (Owed(playerId, war, now) is { } owed)
                boards.MailHeld(playerId, war.Won == 1 ? "Kingdom War: we won!" : "Kingdom War: the war is over", $"{war.Points} to {foe} war points against {Kingdom.Name(war.Foe)}."
                    + (war.Won == 1 ? $" The blessing of the winners is on the whole kingdom until the next war: {BlessingPercent}% more production and {BlessingPercent}% faster marches." : " Next month is another war."), owed);
        }
    }

    /// <summary>The kingdom won its last war.</summary>
    public static bool Blessed(GameDatabase db, DateTime now) => db.WarsOf(Kingdom.Id).FirstOrDefault(s => s.Done != null) is { Won: 1, Done: { } d } && d.AddDays(BlessingDays) > now;

    // ---------------------------------------------------------------- what the game shows

    public object? State(string playerId, DateTime now)
    {
        Upkeep(now);
        if (At(now) is not { } w) return null;
        var (run, c, foe) = w;
        int day = Day(run, now), last = c.days!.Count;
        var side = db.WarSides(run.SharedKey).First(s => s.Id == Kingdom.Id);
        var battle = day >= last ? Battle(run, c, foe, now) : default;
        var id = BattleId(run, Kingdom.Id, foe);
        var stored = day >= last ? db.GetWarBattle(id) : null;
        var days = Enumerable.Range(0, last).Select(d => (d, mine: DayScore(run, c, d, Kingdom.Id), foe: DayScore(run, c, d, foe))).ToList();
        var shares = days.Select(x => Share(x.mine, x.foe, c.dayPoints)).ToList();
        int shown = Math.Min(day + 1, last);
        bool electing = now < DayStart(run, c.electionDays), choosing = !electing && day < last;
        string king = King(Kingdom.Id);
        var all = Leaders(now);
        var votes = db.KingVotes(run.SharedKey, Kingdom.Id);
        var me = all.FirstOrDefault(l => l.Leader == playerId);
        var picks = db.WarPicks(run.SharedKey, Kingdom.Id);
        var signed = Signed(run, Kingdom.Id);
        var week = Week(run, c, Kingdom.Id, foe, now);
        string today = day < last ? c.days[day] : "";
        string todayKey = day < last ? DayKey(run, day, Kingdom.Id) : "";
        var claims = todayKey == "" ? [] : db.EventClaims(todayKey, playerId);
        object Who(string p) => new { name = boards.NameOf(p), avatar = db.GetPlayerCastle(p)?.Avatar ?? "" };
        return new
        {
            name = run.Name, day = day + 1, dayEndsUtc = DayStart(run, day + 1).ToString("O"), endsUtc = run.End.ToString("O"), kingdom = Kingdom.Name(Kingdom.Id), foe = Kingdom.Name(foe),
            king = king == "" ? null : Who(king), foeKing = King(foe) is { Length: > 0 } other ? Who(other) : null, isKing = king != "" && king == playerId,
            points = shares.Take(shown).Sum(s => s.mine) + battle.mine, foePoints = shares.Take(shown).Sum(s => s.foe) + battle.foe, c.dayPoints, c.battlePoints, c.top, over = side.Done != null, won = side.Won == 1,
            paid = db.EventClaims(run.SharedKey, playerId).Contains("war"),
            days = days.Select(x => new { type = c.days[x.d], name = Days[c.days[x.d]].name, x.mine, x.foe, points = x.d < shown ? shares[x.d].mine : -1, foePoints = x.d < shown ? shares[x.d].foe : -1 }),
            today, best = todayKey == "" ? null : boards.Board(todayKey, playerId, BoardRows), tiers = today == "" ? null : DayPays(today).tiers.Select(t => new { t.points, t.rewards, claimed = EventBoards.Claimed(claims, t) }),
            electionUtc = DayStart(run, c.electionDays).ToString("O"), electing, canVote = electing && me != null, voteCounts = me?.Active ?? 0, myVote = me == null ? "" : votes.GetValueOrDefault(me.Alliance.Id) ?? "",
            candidates = Tally(all, votes).Select(x => new { id = x.lead.Alliance.Id, alliance = x.lead.Alliance.Name, x.lead.Alliance.Tag, x.lead.Power, x.votes, who = Who(x.lead.Leader) }),
            signed = signed.Any(s => s.player == playerId), signCount = signed.Count, c.townHall, canSign = Town.BuildingLevel(db, playerId, Town.TownHall) >= c.townHall, c.seats, c.substitutes, picked = !picks.TryGetValue(playerId, out bool sub) ? 0 : sub ? 2 : 1,
            choosing, setsHour = day == last - 1 && SetsHour(run, c, foe), hourOpen = day == last - 1, slots = Enumerable.Range(0, c.slots!.Count).Select(i => new { startsUtc = SlotTime(run, c, i).ToString("O"), set = db.WarTime(run.SharedKey, 0, "hour")?.slot == i }),
            signups = choosing && king == playerId ? signed.Select(s => new { id = s.player, name = db.PlayerName(s.player), avatar = db.GetPlayerCastle(s.player)?.Avatar ?? "", tag = db.GetPlayerCastle(s.player)?.Tag ?? "", s.power, pick = !picks.TryGetValue(s.player, out bool two) ? 0 : two ? 2 : 1 }) : null,
            battle = stored == null ? null : new { id, startsUtc = stored.Starts.ToString("O"), opensUtc = stored.Starts.AddSeconds(-c.field!.early).ToString("O"), battle.over, battle.score, battle.foeScore, points = battle.mine, foePoints = battle.foe,
                mine = JsonSerializer.Deserialize<FieldState>(stored.StateJson, Json)!.players.Any(p => p.id == playerId) },
            week = week.Take(BoardRows).Select((x, i) => new { rank = i + 1, name = boards.NameOf(x.player), score = x.points, me = x.player == playerId }), myWeek = week.FirstOrDefault(x => x.player == playerId).points, myPlace = 1 + week.FindIndex(x => x.player == playerId),
            win = c.win, lose = c.lose, bestRewards = c.best, c.bestPlaces, blessing = BlessingPercent,
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        if (At(now) is not { } w) return ("", 0, 0, 0);
        int day = Day(run, now), last = w.c.days!.Count;
        var side = db.WarSides(run.SharedKey).First(s => s.Id == Kingdom.Id);
        if (side.Done != null) return (side.Won == 1 ? "We won the war!" : "The war is over", 0, 0, db.EventClaims(run.SharedKey, playerId).Contains("war") ? 0 : 1);
        if (day >= last) return ("Day 7: the last battle", 0, 0, 0);
        var tiers = DayPays(w.c.days[day]).tiers;
        var (mine, foe) = Until(run, w.c, w.foe, day + 1);
        return ($"Day {day + 1}: {Days[w.c.days[day]].name}. {mine} to {foe}", mine, mine + foe, EventFights.Claimable(db, DayKey(run, day, Kingdom.Id), playerId, tiers));
    }

    /// <summary>A chest of today's event day.</summary>
    public (List<EventReward>? given, string? error) Claim(string playerId, int points, DateTime now)
    {
        if (At(now) is not { } w || Day(w.run, now) is var day && day >= w.c.days!.Count) return (null, "The day is over");
        return boards.Claim(DayKey(w.run, day, Kingdom.Id), playerId, DayPays(w.c.days![day]), points);
    }

    // ---------------------------------------------------------------- development

    /// <summary>start: a war against a made-up kingdom, from now. points: this day's points for you and both kingdoms. king: you are the King. battle: the last battle now, bots on both sides. lobby: in five minutes. forget: this war never was.</summary>
    public string? Debug(string playerId, string action, DateTime now)
    {
        if (action == "start")
        {
            if (EventSchedule.Scheduled(now).FirstOrDefault(r => r.Type == Type) is { } coming) { db.ForgetKingdomWar(coming.SharedKey); Foes.Clear(); }
            if (EventSchedule.Entries(Type) is not [var entry, ..]) return "not_in_the_schedule";
            EventSchedule.Force(entry, "start", 7, now);
            var run = Run(now)!;
            db.ForgetKingdomWar(run.SharedKey);
            Foes.Clear();
            db.AddWarSide(run.SharedKey, Kingdom.Id, MadeUp);
            db.AddWarSide(run.SharedKey, MadeUp, Kingdom.Id);
            return null;
        }
        if (At(now) is not { } w) return "not_running";
        switch (action)
        {
            case "forget": db.ForgetKingdomWar(w.run.SharedKey); Foes.Clear(); return null;
            case "king": db.CrownKing(w.run.SharedKey, Kingdom.Id, playerId, db.AllianceOf(playerId)?.Id ?? ""); return null;
            case "points":
                int day = Day(w.run, now);
                for (int d = 0; d <= Math.Min(day, w.c.days!.Count - 1); d++)
                {
                    int top = Days[w.c.days[d]].chests[^1];
                    Count(db, playerId, w.c.days[d], top / 2, DayStart(w.run, d).AddMinutes(1));
                    foreach (string k in new[] { Kingdom.Id, w.foe })
                        foreach (string who in EventCheats.Rivals) db.AddEventScore(DayKey(w.run, d, k), EventBoards.Rival + who, Random.Shared.Next(top / 10, top), now);
                }
                return null;
            case "battle" or "lobby":
                string id = BattleId(w.run, Kingdom.Id, w.foe);
                if (now < BattleDay(w.run, w.c)) return "not_on_day_7";
                db.DropWarBattle(id);
                SignUp(playerId, true, DayStart(w.run, 0));
                MakeBattle(w.run, w.c, w.foe, action == "battle" ? now : now.AddSeconds(w.c.field!.early), 12);
                return null;
            case "finish":
                if (db.GetWarBattle(BattleId(w.run, Kingdom.Id, w.foe)) is not { } b) return "no_battle";
                db.MoveWarBattle(b.Id, now.AddHours(-1));
                Upkeep(now);
                return null;
            default: return "unknown_action";
        }
    }
}

sealed record KingdomWarBody(string? candidate, List<string>? fighters, List<string>? subs, int slot = -1, bool join = true, int points = 0);
