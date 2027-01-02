using System.Globalization;
using System.Text.Json;
using BattleSim;

/// <summary>
/// Unranked and Ranked PvP on the server (Docs/ServerRewards.md step 3b; the rules of Unity Pvp.cs): a monthly season per
/// kingdom with its roster (10 heroes and 30 skills a 10-day window, or the blueprint's), 49 bots and every player who
/// set a lineup; quick matches against the nearest (by ELO for ranked, by power for unranked), 8-person tournaments,
/// ELO moves by how the fight went; real players' lineups defend while they're away (a notice with the replay); bots
/// fight 8 times a day; the month's ladder chest by rank, once. Fights here, the device plays the record.
/// </summary>
sealed class PvpService(GameDatabase db, HeroCombatData heroes)
{
    public const int BotCount = 49, BotFightsPerDay = 8, RosterHeroes = 10, RosterSkills = 30, TournamentMinutes = 15;
    static readonly (int x, int y)[] Cells = { (0, 1), (0, 2), (1, 0), (1, 3), (2, 1) };
    static readonly string[] Names =
    {
        "Garuda-Raj", "Kalika", "LotusQueen", "AgniFang", "VeenaVani", "Bajrang99", "Murli", "Ekadanta", "Nataraja", "Suryaputra",
        "Rudra_X", "Ambika", "Pavan", "Indra77", "Chandni", "Nandi", "Shakti", "Bhima", "Arjun_V", "Devika",
        "Mayura", "Tara", "Yaksha", "Ravi", "Uma", "Vritra", "Shesha", "Bodhi", "Rohini", "Aruna",
        "Dhruva", "Gauri", "Hari", "Jaya", "Kumbha", "Lila", "Meghnad", "Soma", "Agastya", "Bhairav",
        "Chitra", "Daksha", "Hamsa", "Ashoka", "Nalini", "Kesari", "Revati", "Tarak", "Iravan",
    };
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    static readonly object Lock = new();

    public sealed class Unit { public string hero { get; set; } = ""; public int x { get; set; } public int y { get; set; } public int level { get; set; } = 1; public int rarity { get; set; } public int skillLevel { get; set; } = 1; public string[] skills { get; set; } = []; }
    public sealed class Bot { public string id { get; set; } = ""; public string name { get; set; } = ""; public string hero { get; set; } = ""; public int elo { get; set; } public int wins { get; set; } public int power { get; set; } public List<Unit> team { get; set; } = []; }
    public sealed class Season { public string month { get; set; } = ""; public string rosterKey { get; set; } = ""; public List<string> heroes { get; set; } = []; public List<string> skills { get; set; } = []; public string simDay { get; set; } = ""; public List<Bot> bots { get; set; } = []; public List<string> players { get; set; } = []; }
    public sealed class Tourney { public bool ranked { get; set; } public int round { get; set; } public long deadline { get; set; } public List<string> ids { get; set; } = []; public List<string> winners { get; set; } = []; public bool open { get; set; } }
    public sealed class Chest { public string month { get; set; } = ""; public int rank { get; set; } }
    public sealed class Player
    {
        public string month { get; set; } = "";
        public int elo { get; set; }
        public int wins { get; set; }
        public string unranked { get; set; } = "";
        public string ranked { get; set; } = "";
        public List<string> unrankedLog { get; set; } = [];
        public List<string> rankedLog { get; set; } = [];
        public Tourney? tourney { get; set; }
        public List<Chest> chests { get; set; } = [];
    }
    /// <summary>One fighter on the ladder: a bot, or a player (their lineup of a mode).</summary>
    sealed class Fighter { public string id = ""; public string name = ""; public string hero = ""; public int elo, wins, power; public Bot? bot; public Player? p; }

    // ---- the blueprint's events.ranked / events.unranked / events.pvpSeason (Unity BlueprintEvents)
    static string ModeKey(bool ranked) => ranked ? "ranked" : "unranked";
    static float E(bool ranked, string field, float fallback) => Blueprint.Number(fallback, "events", ModeKey(ranked), field);
    static bool On(bool ranked, string field) => Blueprint.On(true, "events", ModeKey(ranked), field);
    static int WinMin => (int)(Blueprint.Raw("events", "ranked", "eloWinMin") ?? 5);
    static int WinMax => (int)(Blueprint.Raw("events", "ranked", "eloWinMax") ?? 10);
    static int LossMin => (int)(Blueprint.Raw("events", "ranked", "eloLossMin") ?? -7);
    static int LossMax => (int)(Blueprint.Raw("events", "ranked", "eloLossMax") ?? -1);

    static DateTime Now => EventClock.Now;
    static string MonthKey(DateTime d) => d.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    static int Window(DateTime d) => d.Day <= 10 ? 0 : d.Day <= 20 ? 1 : 2;
    static string DayKey(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    T Get<T>(string key) where T : new()
    {
        var json = db.ArenaGet(key);
        if (json == null) return new T();
        try { return JsonSerializer.Deserialize<T>(json, Json) ?? new T(); } catch (JsonException) { return new T(); }
    }
    void Put(string key, object value) => db.ArenaPut(key, JsonSerializer.Serialize(value));
    static string SeasonId(string kingdom) => "pvp:season:" + kingdom;
    static string PlayerKey(string id) => "pvp:player:" + id;

    public bool Open(string playerId, bool ranked) => On(ranked, "live") && Town.BuildingLevel(db, playerId, "TownHall") >= (int)E(ranked, "townHallUnlock", 4);

    // ---------------------------------------------------------------- the season and its roster

    static List<string> Pick(List<string> names, int count, int seed)
    {
        var list = new List<string>(names);
        var rng = new Random(seed);
        for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (list[i], list[j]) = (list[j], list[i]); }
        return list.Take(Math.Min(count, list.Count)).ToList();
    }

    /// <summary>The blueprint's current roster block (heroIds, start / end dates) when it runs, else the calendar's pick.</summary>
    static (List<string> heroes, List<string> skills) Roster(DateTime now)
    {
        int seed = now.Year * 1000 + now.Month * 10 + Window(now);
        var live = ServerRewards.LiveHeroes();
        var skills = ServerRewards.Skills();
        if (Blueprint.Root is { } r && r.TryGetProperty("events", out var e) && e.TryGetProperty("pvpSeason", out var ps) && ps.TryGetProperty("current", out var cur)
            && cur.TryGetProperty("heroIds", out var hi) && hi.ValueKind == JsonValueKind.Array && hi.GetArrayLength() > 0 && BlockRuns(cur, now))
        {
            var hs = hi.EnumerateArray().Select(x => x.GetString() ?? "").Where(live.Contains).ToList();
            var ss = cur.TryGetProperty("skillIds", out var si) && si.ValueKind == JsonValueKind.Array && si.GetArrayLength() > 0
                ? si.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList() : Pick(skills, RosterSkills, now.Year * 1000);
            if (hs.Count > 0) return (hs, ss);
        }
        return (Pick(live, RosterHeroes, seed), Pick(skills, RosterSkills, seed + 17));
    }

    static bool BlockRuns(JsonElement b, DateTime now)
    {
        static DateTime? D(JsonElement b, string f) => b.TryGetProperty(f, out var v) && DateTime.TryParse(v.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d) ? d : null;
        var start = D(b, "startDate");
        if (start == null) return true;
        var end = D(b, "endDate");
        return now.Date >= start.Value.Date && (end == null || now.Date <= end.Value.Date);
    }

    /// <summary>A bot's team from the roster (Unity Pvp.FillBot): level 1-21, rarity up to 4, 3-5 heroes, some skills.</summary>
    void FillBot(Bot b, int index, Season s, DateTime now)
    {
        if (s.heroes.Count == 0) return;
        int seed = now.Year * 1000 + now.Month * 10 + Window(now);
        var rng = new Random(seed * 100 + index + 3);
        float t = index / (float)(BotCount - 1);
        int level = 1 + (int)MathF.Round(t * 20f), rarity = Math.Min(4, (int)MathF.Floor(t * 5f)), skillLevel = 1 + (int)MathF.Round(t * 6f);
        int count = Math.Min(Cells.Length, 3 + index % 3);
        var used = new HashSet<int>();
        b.team = [];
        for (int k = 0; k < count; k++)
        {
            int h = rng.Next(s.heroes.Count);
            for (int g = 0; !used.Add(h) && g < s.heroes.Count; g++) h = (h + 1) % s.heroes.Count;
            var skills = new List<string>();
            if (s.skills.Count > 0 && k < 3)
            {
                int n = rng.Next(0, 3);
                var taken = new HashSet<int>();
                for (int j = 0; j < n && j < 2; j++) { int si = rng.Next(s.skills.Count); if (taken.Add(si)) skills.Add(s.skills[si]); }
            }
            b.team.Add(new Unit { hero = s.heroes[h], x = Cells[k].x, y = Cells[k].y, level = level, rarity = rarity, skillLevel = skillLevel, skills = skills.ToArray() });
        }
        b.hero = s.heroes[index % s.heroes.Count];
        b.power = Math.Max(1, BotUnits(b).Sum(u => WorldCastleRules.UnitPower(u.Stats, u.MaxHp)) + b.team.Sum(u => u.skills.Length * SkillPower(u.skillLevel)));
    }

    static int SkillPower(int level) => 100 + 30 * (Math.Clamp(level, 1, 11) - 1);   // Unity PlayerPower.SkillPower

    List<FightUnit> BotUnits(Bot b)
    {
        var team = new List<FightUnit>();
        foreach (var u in b.team)
        {
            var eq = new string?[] { u.skills.ElementAtOrDefault(0), u.skills.ElementAtOrDefault(1) };
            if (!HeroCombatFactory.TryBuildFightUnit(heroes.Catalog, new MeleeUnitDesc { HeroId = u.hero, Level = u.level, Rarity = u.rarity, Column = u.x, EquippedSkillIds = eq }, false, out var f, out _)) continue;
            f.Row = u.y;
            f.UniqueSkillLevel = Progression.SignatureLevel(u.level);
            f.EquippedSkillLevels = [u.skillLevel, u.skillLevel];
            team.Add(f);
        }
        return team;
    }

    /// <summary>The kingdom's month: a new one sets the old ladder's chests aside (for those who played ranked), a new roster window rebuilds the bots.</summary>
    /// <summary>The testers' server (NoBots): only real players on the ladders.</summary>
    public static bool NoBots;

    Season SeasonOf(string kingdom)
    {
        var s = Get<Season>(SeasonId(kingdom));
        var now = Now;
        if (NoBots && s.bots.Count > 0) { s.bots.Clear(); Put(SeasonId(kingdom), s); }   // a month begun with bots
        string month = MonthKey(now), key = month + ":" + Window(now);
        if (s.month != month)
        {
            if (s.month.Length > 0)
            {
                var board = Board(s, true);
                for (int i = 0; i < board.Count; i++)
                    if (board[i].p is { } p && (p.elo > 0 || p.wins > 0))
                    {
                        p.chests.Add(new Chest { month = s.month, rank = i + 1 });
                        Log(p, true, $"Last month you finished #{i + 1}. Your chest is waiting.");
                        Put(PlayerKey(board[i].id), p);
                    }
            }
            s = new Season { month = month, simDay = DayKey(now.AddDays(-1)), bots = Enumerable.Range(0, NoBots ? 0 : BotCount).Select(i => new Bot { id = "pvp-" + i, name = i < Names.Length ? Names[i] : "Fighter " + (i + 1) }).ToList() };
        }
        if (s.rosterKey != key)
        {
            (s.heroes, s.skills) = Roster(now);
            s.rosterKey = key;
            for (int i = 0; i < s.bots.Count; i++) FillBot(s.bots[i], i, s, now);
        }
        Put(SeasonId(kingdom), s);
        return s;
    }

    (List<FightUnit>? team, string? error) Lineup(string id, Player p, bool ranked, Season s)
    {
        string json = ranked ? p.ranked : p.unranked;
        if (string.IsNullOrWhiteSpace(json)) return (null, "Set a lineup from the season heroes you own");
        var entries = MarchLoadoutJson.Parse(json)?.Where(e => !string.IsNullOrWhiteSpace(e.Hero)).ToList() ?? [];
        if (entries.Any(e => !s.heroes.Contains(e.Hero.Trim()))) return (null, "Only this season's heroes can fight");
        if (entries.SelectMany(e => e.Equipped ?? []).Any(k => !string.IsNullOrWhiteSpace(k) && !s.skills.Contains(k!.Trim()))) return (null, "Only this season's skills can be used");
        return EventFights.Mine(db, heroes.Catalog, id, json);
    }

    int PowerOf(string id, Player p, bool ranked, Season s) =>
        Lineup(id, p, ranked, s).team is { } t ? t.Sum(u => WorldCastleRules.UnitPower(u.Stats, u.MaxHp)) : 0;

    /// <summary>The ladder: bots and every player with a ranked lineup this month, by ELO, wins, power (unranked fills by power).</summary>
    List<Fighter> Board(Season s, bool ranked)
    {
        var board = s.bots.Select(b => new Fighter { id = b.id, name = b.name, hero = b.hero, elo = b.elo, wins = b.wins, power = b.power, bot = b }).ToList();
        foreach (var id in s.players)
        {
            var p = Get<Player>(PlayerKey(id));
            if (p.month != s.month) continue;
            var json = ranked ? p.ranked : p.unranked;
            var face = MarchLoadoutJson.Parse(json)?.FirstOrDefault(e => !string.IsNullOrWhiteSpace(e.Hero))?.Hero ?? "";
            board.Add(new Fighter { id = id, name = db.PlayerName(id), hero = face, elo = p.elo, wins = p.wins, power = PowerOf(id, p, ranked, s), p = p });
        }
        board.Sort((a, b) => b.elo != a.elo ? b.elo.CompareTo(a.elo) : b.wins != a.wins ? b.wins.CompareTo(a.wins) : b.power.CompareTo(a.power));
        return board;
    }

    static void Log(Player p, bool ranked, string line)
    {
        var log = ranked ? p.rankedLog : p.unrankedLog;
        log.Add(line);
        while (log.Count > 20) log.RemoveAt(0);
    }

    // ---- ELO (Unity Pvp.WinAmount / LossAmount, the blueprint's limits)
    static int WinAmount(int alive, int team, int round, int maxRounds, int myPower, int theirPower)
    {
        int score = 5;
        if (team > 0 && alive >= team) score += 2; else if (team > 0 && alive * 2 >= team) score += 1;
        if (round <= Math.Max(1, maxRounds / 3)) score += 2; else if (round <= Math.Max(1, maxRounds / 2)) score += 1;
        if (myPower <= 0) { if (theirPower > 0) score += 1; }
        else if (theirPower >= myPower * 5 / 4) score += 2; else if (theirPower >= myPower) score += 1;
        return Math.Clamp(Math.Clamp(score, 5, 10), WinMin, WinMax);
    }
    static int LossAmount(int alive, int team, int round, int maxRounds, int myPower, int theirPower)
    {
        int score = 1;
        if (team <= 0 || alive <= 0) score += 2; else if (alive * 2 < team) score += 1;
        if (round <= Math.Max(1, maxRounds / 3)) score += 2; else if (round <= Math.Max(1, maxRounds / 2)) score += 1;
        if (myPower > theirPower) score += 2;
        return Math.Clamp(-Math.Clamp(score, 1, 7), LossMin, LossMax);
    }
    static void Give(Fighter f, int delta)
    {
        int next = Math.Max(0, f.elo + delta);
        if (delta > 0 && next > f.elo) f.wins++;
        f.elo = next;
        if (f.bot != null) (f.bot.elo, f.bot.wins) = (f.elo, f.wins);
        if (f.p != null) (f.p.elo, f.p.wins) = (f.elo, f.wins);
    }
    static bool Odds(int a, int b) => Random.Shared.NextDouble() < Math.Max(1, a) / (double)(Math.Max(1, a) + Math.Max(1, b));
    /// <summary>A fight nobody watches (bots, the rest of a tournament): by power, ELO as a 20-round fight (Unity Pvp.Sim).</summary>
    static Fighter Sim(Fighter a, Fighter b, bool ranked)
    {
        bool aWins = Odds(a.power, b.power);
        var (w, l) = aWins ? (a, b) : (b, a);
        if (ranked) { Give(w, WinAmount(5, 5, 20, 30, w.power, l.power)); Give(l, LossAmount(0, 5, 20, 30, l.power, w.power)); }
        return w;
    }

    /// <summary>Bots fight 8 times a day against those nearest their ELO, the players' ranked lineups among them (Unity Pvp.SimDay).</summary>
    void CatchUp(Season s)
    {
        if (!DateTime.TryParseExact(s.simDay, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from)) from = Now.Date.AddDays(-1);
        for (var d = from.AddDays(1); d <= Now.Date && d <= from.AddDays(7); d = d.AddDays(1))
        {
            var board = Board(s, true);
            var tally = new Dictionary<string, (int held, int lost)>();
            foreach (var atk in board.Where(f => f.bot != null).ToList())
                for (int n = 0; n < BotFightsPerDay; n++)
                {
                    int best = board.Where(f => f != atk).Select(f => Math.Abs(f.elo - atk.elo)).DefaultIfEmpty(0).Min() + 1;
                    var bag = board.Where(f => f != atk && Math.Abs(f.elo - atk.elo) <= best).ToList();
                    if (bag.Count == 0) continue;
                    var def = bag[Random.Shared.Next(bag.Count)];
                    bool empty = def.p != null && string.IsNullOrWhiteSpace(def.p.ranked);
                    bool atkWins = empty || Odds(atk.power, def.power);
                    var (w, l) = atkWins ? (atk, def) : (def, atk);
                    Give(w, WinAmount(5, 5, 20, 30, w.power, l.power));
                    Give(l, LossAmount(0, 5, 20, 30, l.power, w.power));
                    if (def.p != null) { var t = tally.GetValueOrDefault(def.id); tally[def.id] = atkWins ? (t.held, t.lost + 1) : (t.held + 1, t.lost); }
                }
            foreach (var f in board.Where(f => f.p != null))
            {
                if (tally.TryGetValue(f.id, out var t)) Log(f.p!, true, $"Defence: {t.held} held, {t.lost} lost");
                Put(PlayerKey(f.id), f.p!);
            }
        }
        s.simDay = DayKey(Now.Date);
    }

    (Season s, Player p) Load(string playerId)
    {
        string kingdom = db.KingdomOf(playerId);
        var s = SeasonOf(kingdom);
        if (s.simDay != DayKey(Now.Date)) CatchUp(s);   // settled before a newcomer joins: no fights from before they played
        var p = Get<Player>(PlayerKey(playerId));
        if (p.month != s.month)
        {
            (p.month, p.elo, p.wins, p.tourney) = (s.month, 0, 0, null);
            Log(p, false, "A new month started.");
            Log(p, true, "A new month started. ELO is 0.");
        }
        if (!s.players.Contains(playerId)) s.players.Add(playerId);
        Put(PlayerKey(playerId), p);
        Put(SeasonId(kingdom), s);
        p = Get<Player>(PlayerKey(playerId));
        if (p.tourney is { open: true } t && t.deadline > 0 && DateTime.UtcNow.Ticks >= t.deadline) ForfeitTourney(playerId, p, s, "Time ran out: you forfeited the tournament.");
        return (s, p);
    }

    /// <summary>The nearest fighters: by ELO for ranked, by power for unranked; players need a lineup of that mode.</summary>
    List<Fighter> Closest(Season s, string me, Player p, bool ranked, int count)
    {
        int myPower = PowerOf(me, p, ranked, s);
        var pool = Board(s, ranked).Where(f => f.id != me && (f.bot != null || !string.IsNullOrWhiteSpace(ranked ? f.p!.ranked : f.p!.unranked))).ToList();
        return pool.OrderBy(f => ranked ? Math.Abs(f.elo - p.elo) : Math.Abs(f.power - myPower)).ThenBy(f => Math.Abs(f.power - myPower)).Take(count).ToList();
    }

    List<FightUnit>? Units(Fighter f, bool ranked, Season s) => f.bot != null ? BotUnits(f.bot) : Lineup(f.id, f.p!, ranked, s).team;

    public sealed record DuelResult(MatchRecord? record, bool won, bool draw, int delta, int coins);

    /// <summary>One fight against a fighter: ELO for ranked, coins for a ranked win, hero XP; the defender's side if a player.</summary>
    DuelResult Duel(string playerId, Player p, Season s, Fighter foe, bool ranked, List<FightUnit> mine, string mode)
    {
        var me = new Fighter { id = playerId, name = db.PlayerName(playerId), elo = p.elo, wins = p.wins, power = mine.Sum(u => WorldCastleRules.UnitPower(u.Stats, u.MaxHp)), p = p };
        var theirs = Units(foe, ranked, s) ?? [];
        MatchRecord? record = null;
        bool won, draw = false;
        int delta = 0;
        if (theirs.Count == 0) won = true;
        else
        {
            var res = EventFights.Fight(db, playerId, mine, theirs, mode, foe.name, 30, heroXp: false);
            record = res.Record;
            record!.backdrop = ranked ? 59 : 29;
            won = res.Outcome == SimBattleRunner.Outcome.LeftWon;
            draw = res.Outcome == SimBattleRunner.Outcome.Draw;
            if (ranked && !draw)
            {
                int alive = record.leftHp.Count(h => h > 0), foeAlive = record.rightHp.Count(h => h > 0);
                int before = me.elo;
                Give(me, won ? WinAmount(alive, mine.Count, res.Rounds, 30, me.power, foe.power) : LossAmount(alive, mine.Count, res.Rounds, 30, me.power, foe.power));
                Give(foe, won ? LossAmount(foeAlive, theirs.Count, res.Rounds, 30, foe.power, me.power) : WinAmount(foeAlive, theirs.Count, res.Rounds, 30, foe.power, me.power));
                delta = me.elo - before;
            }
        }
        if (!draw)
        {
            int xp = (int)E(false, won ? "heroXpPerWin" : "heroXpPerLoss", won ? 25 : 10);   // both modes, as Unity Pvp.Grant
            foreach (var u in mine) if (u.HeroId != null) db.AddXp(playerId, u.HeroId, xp);
            if (ranked && won) db.Grant(playerId, "coins", (int)E(true, "coinsPerWin", 200));
        }
        string gain = ranked && delta != 0 ? (delta > 0 ? $" +{delta} ELO" : $" {delta} ELO") : "";
        Log(p, ranked, draw ? $"Draw against {foe.name}." : won ? $"You beat {foe.name}.{gain}" : $"{foe.name} won.{gain}");
        if (foe.p != null)
        {
            string replay = record != null ? db.SaveReplay(foe.id, record, mode, me.name, foe.name) : "";
            db.AddNotice(foe.id, draw ? $"Draw against {me.name}" : won ? $"{me.name} beat your {mode} lineup" : $"{me.name} attacked you: your lineup held",
                ranked && !draw ? $"{(won ? "-" : "+")}ELO in {mode}." : mode, replay);
            Log(foe.p, ranked, won ? $"{me.name} beat your lineup." : $"{me.name} attacked you: your lineup held.");
            Put(PlayerKey(foe.id), foe.p);
        }
        return new DuelResult(record, won, draw, delta, ranked && won && !draw ? (int)E(true, "coinsPerWin", 200) : 0);
    }

    // ---------------------------------------------------------------- the tournament (8 people; Unity Pvp.OpenTournament)

    static string OpponentId(Tourney t) => t.round <= 0 ? t.ids[1] : t.round == 1 ? t.winners[1] : t.winners[5];
    static int MatchOf(Tourney t) => t.round <= 0 ? 0 : t.round == 1 ? 4 : 6;

    void ForfeitTourney(string playerId, Player p, Season s, string line)
    {
        var t = p.tourney;
        if (t == null || !t.open) return;
        if (t.ranked)
        {
            var foe = Board(s, true).FirstOrDefault(f => f.id == OpponentId(t));
            if (foe != null)
            {
                var me = new Fighter { id = playerId, elo = p.elo, wins = p.wins, power = PowerOf(playerId, p, true, s), p = p };
                Give(me, LossAmount(0, 1, 1, 30, me.power, foe.power));
                Give(foe, WinAmount(1, 1, 20, 30, foe.power, me.power));
                if (foe.p != null) Put(PlayerKey(foe.id), foe.p);
            }
        }
        t.winners[MatchOf(t)] = OpponentId(t);
        t.open = false;
        Log(p, t.ranked, line);
        Put(PlayerKey(playerId), p);
        Put(SeasonId(db.KingdomOf(playerId)), s);
    }

    // ---------------------------------------------------------------- what the device asks

    object Reply(string playerId, Season s, Player p)
    {
        var now = Now;
        var monthEnd = new DateTime(now.Year, now.Month, 1).AddMonths(1);
        var rosterEnd = now.Day <= 10 ? new DateTime(now.Year, now.Month, 11) : now.Day <= 20 ? new DateTime(now.Year, now.Month, 21) : monthEnd;
        var board = Board(s, true);
        var t = p.tourney;
        var everyone = board.ToDictionary(f => f.id);
        object? Person(string id) => everyone.TryGetValue(id, out var f) ? new { f.id, f.name, f.hero, f.elo, f.power } : id == playerId ? new { id, name = db.PlayerName(id), hero = "", elo = p.elo, power = 0 } : null;
        return new
        {
            month = s.month, monthEndsUtc = monthEnd, rosterEndsUtc = rosterEnd, heroes = s.heroes, skills = s.skills, elo = p.elo, wins = p.wins,
            rank = board.FindIndex(f => f.id == playerId) + 1,
            board = board.Select(f => new { f.id, f.name, f.hero, f.elo, f.wins, f.power, player = f.id == playerId, real = f.p != null }),
            unranked = p.unranked, ranked = p.ranked, unrankedLog = p.unrankedLog, rankedLog = p.rankedLog,
            tourney = t == null ? null : new { t.open, t.ranked, t.round, deadlineUtc = new DateTime(Math.Max(t.deadline, DateTime.UnixEpoch.Ticks), DateTimeKind.Utc), t.ids, t.winners, people = t.ids.Select(Person) },
            chests = p.chests.Select(c => new { c.month, c.rank }),
            unrankedOpen = Open(playerId, false), rankedOpen = Open(playerId, true),
        };
    }

    public (object? reply, string? error) State(string playerId)
    {
        if (!Open(playerId, false) && !Open(playerId, true)) return (null, "pvp_closed");
        lock (Lock) { var (s, p) = Load(playerId); return (Reply(playerId, s, p), null); }
    }

    public (object? reply, string? error) SetLineup(string playerId, bool ranked, string? loadout)
    {
        if (!Open(playerId, ranked)) return (null, "pvp_closed");
        lock (Lock)
        {
            var (s, p) = Load(playerId);
            if (ranked) p.ranked = loadout ?? ""; else p.unranked = loadout ?? "";
            if (!string.IsNullOrWhiteSpace(loadout) && Lineup(playerId, p, ranked, s).error is { } bad) return (null, bad);
            Put(PlayerKey(playerId), p);
            return (Reply(playerId, s, p), null);
        }
    }

    public (object? reply, string? error) Quick(string playerId, bool ranked)
    {
        if (!Open(playerId, ranked)) return (null, "pvp_closed");
        if (!On(ranked, "quickMatchEnabled")) return (null, "Quick match is turned off");
        lock (Lock)
        {
            var (s, p) = Load(playerId);
            if (p.tourney is { open: true }) return (null, "Finish or forfeit the tournament first");
            var (mine, error) = Lineup(playerId, p, ranked, s);
            if (mine == null) return (null, error);
            var near = Closest(s, playerId, p, ranked, 5);
            if (near.Count == 0) return (null, "No opponent is ready");
            var fight = Duel(playerId, p, s, near[Random.Shared.Next(near.Count)], ranked, mine, ranked ? "Ranked" : "Unranked");
            Put(PlayerKey(playerId), p);
            Put(SeasonId(db.KingdomOf(playerId)), s);
            return (new { fight, state = Reply(playerId, s, p) }, null);
        }
    }

    public (object? reply, string? error) OpenTourney(string playerId, bool ranked)
    {
        if (!Open(playerId, ranked)) return (null, "pvp_closed");
        if (!On(ranked, "tournamentEnabled")) return (null, "Tournaments are turned off");
        lock (Lock)
        {
            var (s, p) = Load(playerId);
            if (p.tourney is { open: true } open) return open.ranked == ranked ? (Reply(playerId, s, p), null) : (null, "Finish or forfeit the tournament first");
            if (Lineup(playerId, p, ranked, s).team == null) return (null, "Set a lineup from the season heroes you own");
            var seven = Closest(s, playerId, p, ranked, 7);
            if (seven.Count < 7) return (null, "Not enough fighters for a tournament");
            var left = Sim(seven[3], seven[4], ranked);
            var right = Sim(seven[5], seven[6], ranked);
            p.tourney = new Tourney
            {
                open = true, ranked = ranked, round = 0, deadline = DateTime.UtcNow.AddMinutes(TournamentMinutes).Ticks,
                ids = [playerId, .. seven.Select(f => f.id)],
                winners = ["", Sim(seven[1], seven[2], ranked).id, left.id, right.id, "", Sim(left, right, ranked).id, ""],
            };
            foreach (var f in seven.Where(f => f.p != null)) Put(PlayerKey(f.id), f.p!);
            Put(PlayerKey(playerId), p);
            Put(SeasonId(db.KingdomOf(playerId)), s);
            return (Reply(playerId, s, p), null);
        }
    }

    /// <summary>The player's next match of the open tournament; a won final pays the mode's gems.</summary>
    public (object? reply, string? error) TourneyFight(string playerId)
    {
        lock (Lock)
        {
            var (s, p) = Load(playerId);
            var t = p.tourney;
            if (t is not { open: true }) return (null, "No tournament is open");
            var (mine, error) = Lineup(playerId, p, t.ranked, s);
            if (mine == null) return (null, error);
            var foe = Board(s, t.ranked).FirstOrDefault(f => f.id == OpponentId(t));
            if (foe == null) { p.tourney = null; Put(PlayerKey(playerId), p); return (null, "That opponent is gone"); }
            var fight = Duel(playerId, p, s, foe, t.ranked, mine, t.ranked ? "Ranked tournament" : "Unranked tournament");
            var (won, draw) = (fight.won, fight.draw);
            int gems = 0;
            if (!draw)
            {
                t.winners[MatchOf(t)] = won ? playerId : foe.id;
                if (won && t.round < 2) t.round++;
                else
                {
                    if (won) { gems = (int)E(t.ranked, "tournamentGemPrize", t.ranked ? 40 : 15); db.Grant(playerId, "gems", gems); Log(p, t.ranked, $"You won the tournament. +{gems} gems"); }
                    t.open = false;
                }
            }
            Put(PlayerKey(playerId), p);
            Put(SeasonId(db.KingdomOf(playerId)), s);
            return (new { fight, gems, state = Reply(playerId, s, p) }, null);
        }
    }

    public (object? reply, string? error) Forfeit(string playerId)
    {
        lock (Lock)
        {
            var (s, p) = Load(playerId);
            if (p.tourney is not { open: true }) return (null, "No tournament is open");
            ForfeitTourney(playerId, p, s, "You forfeited the tournament.");
            return (Reply(playerId, s, Get<Player>(PlayerKey(playerId))), null);
        }
    }

    /// <summary>A finished month's ladder chest (the oldest waiting), once: the blueprint's ranked rewardTiers by rank.</summary>
    public (List<GachaService.GachaResultWire>? rewards, string? error) ClaimChest(string playerId)
    {
        lock (Lock)
        {
            var p = Get<Player>(PlayerKey(playerId));
            if (p.chests.Count == 0) return (null, "no_chest");
            var c = p.chests[0];
            p.chests.RemoveAt(0);
            Put(PlayerKey(playerId), p);
            if (!db.TryClaim(playerId, "ranked_chest", c.month)) return (null, "already_claimed");
            var paid = new List<GachaService.GachaResultWire>();
            foreach (var id in Tier(c.rank)) if (ServerRewards.Pay(db, playerId, id, Now) is { } r) paid.Add(r);
            return (paid, null);
        }
    }

    static List<string> Tier(int rank)
    {
        if (Blueprint.Root is not { } root || !root.TryGetProperty("events", out var e) || !e.TryGetProperty("ranked", out var a) || !a.TryGetProperty("rewardTiers", out var tiers)) return [];
        foreach (var t in tiers.EnumerateArray().OrderBy(t => t.TryGetProperty("rankUpTo", out var u) ? u.GetInt32() : int.MaxValue))
            if (t.TryGetProperty("rankUpTo", out var up) && rank <= up.GetInt32() && t.TryGetProperty("rewardIds", out var ids))
                return ids.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList();
        return [];
    }
}
