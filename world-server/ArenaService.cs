using System.Globalization;
using System.Text.Json;
using BattleSim;

/// <summary>
/// The Arena on the server (Docs/ServerRewards.md step 3a; the rules of Unity Arena.cs): one ladder per kingdom each week,
/// every player who opened the Arena on it with their lineup (attack and defence in one), bots only to fill it up to 50.
/// Attacks are real fights here (the device plays the record); a lost defence loses the points while its owner is away
/// (a notice with the replay); bots fight each other and the players once a day by power odds; the week's chest goes by
/// the final rank, once.
/// </summary>
sealed class ArenaService(GameDatabase db, HeroCombatData heroes)
{
    public const int PoolSize = 50;
    static readonly DateTime Epoch = new(2026, 1, 5);   // a Monday, as Unity Arena.Epoch
    static readonly (int x, int y)[] BotCells = { (0, 1), (0, 2), (1, 0), (1, 3), (2, 1) };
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

    public sealed class Unit { public string hero { get; set; } = ""; public int x { get; set; } public int y { get; set; } public int level { get; set; } = 1; public int rarity { get; set; } public int skillLevel { get; set; } = 1; }
    public sealed class Bot { public string id { get; set; } = ""; public string name { get; set; } = ""; public string hero { get; set; } = ""; public int points { get; set; } public int wins { get; set; } public int power { get; set; } public List<Unit> team { get; set; } = []; }
    public sealed class Season { public string season { get; set; } = ""; public string simulatedDay { get; set; } = ""; public string featured { get; set; } = ""; public List<Bot> bots { get; set; } = []; public List<string> players { get; set; } = []; }
    public sealed class Chest { public string season { get; set; } = ""; public int rank { get; set; } public string featured { get; set; } = ""; }
    public sealed class Player
    {
        public string season { get; set; } = "";
        public string day { get; set; } = "";
        public int points { get; set; }
        public int wins { get; set; }
        public int attacksUsed { get; set; }
        public int extraBought { get; set; }
        public List<string> fought { get; set; } = [];
        public List<string> rerolled { get; set; } = [];
        public List<string> log { get; set; } = [];
        public string lineup { get; set; } = "";   // the device's SquadLoadoutWrap JSON
        public List<Chest> chests { get; set; } = [];
    }
    sealed class Fighter { public string id = ""; public string name = ""; public string hero = ""; public int points, wins, power; public bool player; public Bot? bot; public Player? p; }

    // ---- the blueprint's events.arena (Unity BlueprintEvents.Arena*)
    static float A(string field, float fallback) => Blueprint.Number(fallback, "events", "arena", field);
    static int AttacksPerDay => (int)A("attacksPerDay", 5);
    static int PointsPerFight => (int)A("pointsPerFight", 5);
    static int RankWindow => (int)A("rankWindow", 8);
    static int RivalCount => (int)A("rivalCount", 3);
    static int SeasonDays => Math.Max(1, (int)A("seasonDays", 7));
    static bool Live => Blueprint.On(true, "events", "arena", "live");
    static bool ExtraAllowed => Blueprint.On(false, "events", "arena", "allowExtraAttack");

    static DateTime Today => EventClock.Now.Date;
    static string DayKey(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    static DateTime SeasonStart(DateTime d) => Epoch.AddDays(Math.Max(0, (int)(d.Date - Epoch).TotalDays) / SeasonDays * SeasonDays);
    static string SeasonKey(DateTime d) => DayKey(SeasonStart(d));

    T Get<T>(string key) where T : new()
    {
        var json = db.ArenaGet(key);
        if (json == null) return new T();
        try { return JsonSerializer.Deserialize<T>(json, Json) ?? new T(); } catch (JsonException) { return new T(); }
    }
    void Put(string key, object value) => db.ArenaPut(key, JsonSerializer.Serialize(value));
    static string SeasonId(string kingdom) => "season:" + kingdom;
    static string PlayerId(string id) => "player:" + id;

    public bool Open(string playerId) => Live && Town.FeatureOpenFor(db, playerId, "Arena");

    // ---------------------------------------------------------------- the ladder

    /// <summary>The kingdom's week: a new one starts with fresh bots and the last week's chests set aside by rank.</summary>
    /// <summary>The testers' server (NoBots): only real players on the ladder.</summary>
    public static bool NoBots;

    Season SeasonOf(string kingdom)
    {
        var s = Get<Season>(SeasonId(kingdom));
        string now = SeasonKey(Today);
        if (NoBots && s.bots.Count > 0) { s.bots.Clear(); Put(SeasonId(kingdom), s); }   // a week begun with bots
        if (s.season == now) return s;
        if (s.season.Length > 0)
        {
            var board = Board(s);
            for (int i = 0; i < board.Count; i++)
                if (board[i].p is { } p && board[i].id is var id)
                {
                    p.chests.Add(new Chest { season = s.season, rank = i + 1, featured = s.featured });
                    p.log.Add($"Last week you finished #{i + 1}. Your chest is waiting.");
                    Put(PlayerId(id), p);
                }
        }
        var live = ServerRewards.LiveHeroes();
        string forced = Blueprint.Root is { } r && r.TryGetProperty("events", out var e) && e.TryGetProperty("arena", out var a) && a.TryGetProperty("featuredHeroId", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() ?? "" : "";
        var ns = new Season { season = now, simulatedDay = DayKey(Today.AddDays(-1)), featured = forced.Length > 0 ? forced : live.Count > 0 ? live[new Random(now.GetHashCode()).Next(live.Count)] : "", bots = MakeBots(live) };
        Put(SeasonId(kingdom), ns);
        return ns;
    }

    /// <summary>49 bots from level 1 to 25 with rarity up to 4 (Unity Arena.MakePool).</summary>
    List<Bot> MakeBots(List<string> live)
    {
        var list = new List<Bot>();
        if (NoBots) return list;
        int count = PoolSize - 1;
        for (int i = 0; i < count && live.Count > 0; i++)
        {
            float t = i / (float)(count - 1);
            int level = 1 + (int)MathF.Round(t * 24f), rarity = Math.Min(4, (int)MathF.Floor(t * 5f)), n = Math.Min(BotCells.Length, 3 + i % 3);
            var bot = new Bot { id = "bot-" + i, name = i < Names.Length ? Names[i] : "Fighter " + (i + 1), hero = live[i % live.Count] };
            for (int k = 0; k < n; k++)
                bot.team.Add(new Unit { hero = live[(i * 3 + k) % live.Count], x = BotCells[k].x, y = BotCells[k].y, level = level, rarity = rarity, skillLevel = 1 + (int)MathF.Round(t * 6f) });
            bot.power = BotUnits(bot).Sum(u => WorldCastleRules.UnitPower(u.Stats, u.MaxHp));
            list.Add(bot);
        }
        return list;
    }

    List<FightUnit> BotUnits(Bot b)
    {
        var team = new List<FightUnit>();
        foreach (var u in b.team)
            if (HeroCombatFactory.TryBuildFightUnit(heroes.Catalog, new MeleeUnitDesc { HeroId = u.hero, Level = u.level, Rarity = u.rarity, Column = u.x }, false, out var f, out _))
            {
                f.Row = u.y;
                f.UniqueSkillLevel = Progression.SignatureLevel(u.level);
                team.Add(f);
            }
        return team;
    }

    (List<FightUnit>? team, string? error) PlayerUnits(string id, Player p) => EventFights.Mine(db, heroes.Catalog, id, string.IsNullOrEmpty(p.lineup) ? null : p.lineup);

    int PowerOf(string id, Player p) => PlayerUnits(id, p).team?.Sum(u => WorldCastleRules.UnitPower(u.Stats, u.MaxHp)) ?? 0;

    /// <summary>The week's ranking: the kingdom's players, and bots only while fewer than 50 play (Unity Arena.Compare).</summary>
    List<Fighter> Board(Season s)
    {
        var board = new List<Fighter>();
        foreach (var id in s.players)
        {
            var p = Get<Player>(PlayerId(id));
            if (p.season != s.season) continue;
            var first = MarchLoadoutJson.Parse(p.lineup)?.FirstOrDefault(e => !string.IsNullOrWhiteSpace(e.Hero))?.Hero ?? "";
            board.Add(new Fighter { id = id, name = db.PlayerName(id), hero = first, points = p.points, wins = p.wins, power = PowerOf(id, p), player = true, p = p });
        }
        foreach (var b in s.bots.Take(Math.Max(0, PoolSize - board.Count)))
            board.Add(new Fighter { id = b.id, name = b.name, hero = b.hero, points = b.points, wins = b.wins, power = b.power, bot = b });
        board.Sort((a, b) => b.points != a.points ? b.points.CompareTo(a.points) : b.wins != a.wins ? b.wins.CompareTo(a.wins) : b.power.CompareTo(a.power));
        return board;
    }

    static void Give(Fighter f, bool win)
    {
        int points = win ? f.points + PointsPerFight : Math.Max(0, f.points - PointsPerFight);
        int wins = win ? f.wins + 1 : f.wins;
        (f.points, f.wins) = (points, wins);
        if (f.bot != null) (f.bot.points, f.bot.wins) = (points, wins);
        if (f.p != null) (f.p.points, f.p.wins) = (points, wins);
    }

    static void Log(Player p, string line) { p.log.Add(line); while (p.log.Count > 20) p.log.RemoveAt(0); }

    /// <summary>Bots spend their fights on nearby ranks for each day that has ended (Unity Arena.SimulateDay): by power odds.</summary>
    void CatchUp(Season s)
    {
        if (!DateTime.TryParseExact(s.simulatedDay, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from)) from = Today.AddDays(-1);
        var through = Today.AddDays(-1);
        for (var d = from.AddDays(1); d <= through && d > from.AddDays(-8); d = d.AddDays(1))
        {
            var board = Board(s);
            var tally = new Dictionary<string, (int held, int lost)>();
            for (int i = 0; i < board.Count; i++)
            {
                var atk = board[i];
                if (atk.bot == null) continue;
                int n = 0;
                for (int dist = 1; dist <= RankWindow && n < AttacksPerDay; dist++)
                {
                    if (Hit(board, atk, i - dist, tally)) n++;
                    if (n < AttacksPerDay && Hit(board, atk, i + dist, tally)) n++;
                }
            }
            foreach (var f in board.Where(f => f.p != null))
            {
                if (tally.TryGetValue(f.id, out var t)) Log(f.p!, $"Your defence: {t.held} held, {t.lost} lost.");
                Put(PlayerId(f.id), f.p!);
            }
        }
        s.simulatedDay = DayKey(through);
    }

    bool Hit(List<Fighter> board, Fighter atk, int index, Dictionary<string, (int held, int lost)> tally)
    {
        if (index < 0 || index >= board.Count || board[index] == atk) return false;
        var def = board[index];
        bool atkWins = def.p != null && string.IsNullOrEmpty(def.p.lineup) || Random.Shared.NextDouble() < Math.Max(1, atk.power) / (double)(Math.Max(1, atk.power) + Math.Max(1, def.power));
        if (def.p != null) { var t = tally.GetValueOrDefault(def.id); tally[def.id] = atkWins ? (t.held, t.lost + 1) : (t.held + 1, t.lost); }
        Give(atk, atkWins);
        Give(def, !atkWins);
        return true;
    }

    /// <summary>The player's state this week (joining the ladder on the first visit), the season resolved up to yesterday.</summary>
    (Season s, Player p) Load(string playerId)
    {
        string kingdom = db.KingdomOf(playerId);
        var s = SeasonOf(kingdom);
        // the days that ended are settled before a newcomer joins the board: no bot fights on days they weren't in it
        if (s.simulatedDay != DayKey(Today.AddDays(-1))) CatchUp(s);
        var p = Get<Player>(PlayerId(playerId));
        if (p.season != s.season)
        {
            (p.season, p.points, p.wins, p.day, p.attacksUsed, p.extraBought) = (s.season, 0, 0, "", 0, 0);
            p.fought.Clear(); p.rerolled.Clear();
            Log(p, "A new Arena week started.");
        }
        if (!s.players.Contains(playerId)) s.players.Add(playerId);
        if (p.day != DayKey(Today)) { (p.day, p.attacksUsed, p.extraBought) = (DayKey(Today), 0, 0); p.fought.Clear(); p.rerolled.Clear(); }
        Put(PlayerId(playerId), p);
        Put(SeasonId(kingdom), s);
        return (s, Get<Player>(PlayerId(playerId)));
    }

    int Budget(Player p) => AttacksPerDay + p.extraBought;

    /// <summary>Up to RivalCount unfought fighters within RankWindow ranks: rerolled ones first, then the nearest.</summary>
    List<string> Rivals(List<Fighter> board, string me, Player p)
    {
        int at = board.FindIndex(f => f.id == me);
        var near = new List<string>();
        for (int dist = 1; at >= 0 && dist <= RankWindow; dist++)
            foreach (int i in new[] { at - dist, at + dist })
                if (i >= 0 && i < board.Count && !p.fought.Contains(board[i].id)) near.Add(board[i].id);
        var offer = p.rerolled.Where(near.Contains).Take(RivalCount).ToList();
        offer.AddRange(near.Where(id => !offer.Contains(id)).Take(RivalCount - offer.Count));
        return offer;
    }

    object Reply(string playerId, Season s, Player p, List<Fighter>? board = null)
    {
        board ??= Board(s);
        var end = SeasonStart(Today).AddDays(SeasonDays);
        return new
        {
            open = true, season = s.season, endsUtc = end, featured = s.featured, points = p.points, rank = board.FindIndex(f => f.id == playerId) + 1,
            attacksLeft = Math.Max(0, Budget(p) - p.attacksUsed), extraAllowed = ExtraAllowed, extraBought = p.extraBought,
            board = board.Select(f => new { f.id, f.name, f.hero, f.points, f.wins, f.power, player = f.id == playerId, real = f.p != null }),
            rivals = Rivals(board, playerId, p), fought = p.fought, log = p.log, lineup = p.lineup, chests = p.chests.Select(c => new { c.season, c.rank }),
        };
    }

    // ---------------------------------------------------------------- what the device asks

    public (object? reply, string? error) State(string playerId)
    {
        if (!Open(playerId)) return (null, "arena_closed");
        lock (Lock) { var (s, p) = Load(playerId); return (Reply(playerId, s, p), null); }
    }

    /// <summary>The Arena lineup (attack and defence): checked like any fight team, kept as the device sent it.</summary>
    public (object? reply, string? error) SetLineup(string playerId, string? loadout)
    {
        if (!Open(playerId)) return (null, "arena_closed");
        lock (Lock)
        {
            var (s, p) = Load(playerId);
            if (!string.IsNullOrWhiteSpace(loadout) && EventFights.Mine(db, heroes.Catalog, playerId, loadout).error is { } bad) return (null, bad);
            p.lineup = loadout ?? "";
            Put(PlayerId(playerId), p);
            return (Reply(playerId, s, p), null);
        }
    }

    public (object? reply, string? error) Reroll(string playerId)
    {
        if (!Open(playerId)) return (null, "arena_closed");
        lock (Lock)
        {
            var (s, p) = Load(playerId);
            var board = Board(s);
            int at = board.FindIndex(f => f.id == playerId);
            var near = Enumerable.Range(1, RankWindow).SelectMany(d => new[] { at - d, at + d }).Where(i => i >= 0 && i < board.Count && !p.fought.Contains(board[i].id)).Select(i => board[i].id).ToList();
            var now = Rivals(board, playerId, p);
            if (near.Count <= now.Count) return (null, "Nobody else is near your rank");
            p.rerolled = near.OrderBy(id => now.Contains(id)).ThenBy(_ => Random.Shared.Next()).Take(RivalCount).ToList();
            Put(PlayerId(playerId), p);
            return (Reply(playerId, s, p, board), null);
        }
    }

    public (object? reply, string? error) BuyAttack(string playerId)
    {
        if (!Open(playerId)) return (null, "arena_closed");
        if (!ExtraAllowed) return (null, "Extra fights are disabled");
        lock (Lock)
        {
            var (s, p) = Load(playerId);
            if (p.extraBought >= 1) return (null, "You already bought an extra fight today");
            if (p.attacksUsed < AttacksPerDay) return (null, "You still have free fights left");
            int cost = (int)A("extraAttackGemCost", 50);
            if (!db.Spend(playerId, "gems", Math.Max(1, cost)).ok) return (null, $"Need {cost} gems");
            p.extraBought++;
            Put(PlayerId(playerId), p);
            return (Reply(playerId, s, p), null);
        }
    }

    /// <summary>An attack: on an offered rival, today's fights left, the Arena lineup. Real fight here; the loser loses the points.</summary>
    public (object? reply, string? error) Fight(string playerId, string foeId)
    {
        if (!Open(playerId)) return (null, "arena_closed");
        lock (Lock)
        {
            var (s, p) = Load(playerId);
            var board = Board(s);
            var me = board.FirstOrDefault(f => f.id == playerId);
            var foe = board.FirstOrDefault(f => f.id == foeId);
            if (me == null || foe == null || foe == me) return (null, "Pick an opponent");
            if (p.attacksUsed >= Budget(p)) return (null, "No fights left today");
            if (p.fought.Contains(foeId)) return (null, "You already fought them today");
            if (!Rivals(board, playerId, p).Contains(foeId)) return (null, "They're too far from your rank");
            var (mine, error) = PlayerUnits(playerId, p);
            if (mine == null) return (null, error ?? "Set a lineup first");
            p.attacksUsed++;
            p.fought.Add(foeId);
            me.p = p;
            var theirs = foe.bot != null ? BotUnits(foe.bot) : PlayerUnits(foeId, foe.p!).team;
            MatchRecord? record = null;
            bool won, draw = false;
            if (theirs is not { Count: > 0 }) { won = true; Log(p, $"You beat {foe.name}'s empty defence. +{PointsPerFight}"); }
            else
            {
                var res = EventFights.Fight(db, playerId, mine, theirs, "Arena", foe.name, 30);
                record = res.Record;
                record!.backdrop = 49;
                won = res.Outcome == SimBattleRunner.Outcome.LeftWon;
                draw = res.Outcome == SimBattleRunner.Outcome.Draw;
                Log(p, draw ? $"Draw against {foe.name}. No points." : won ? $"You beat {foe.name}. +{PointsPerFight}" : $"{foe.name} won. -{PointsPerFight}");
            }
            if (!draw) { Give(me, won); Give(foe, !won); }
            Activity.Report(db, playerId, Activity.ArenaFight);
            if (foe.p != null)
            {
                // the defender wasn't there: a notice with the replay, as a castle raid
                string replay = record != null ? db.SaveReplay(foeId, record, "Arena", me.name, foe.name) : "";
                Log(foe.p, draw ? $"{me.name} attacked you: a draw." : won ? $"{me.name} beat your defence. -{PointsPerFight}" : $"{me.name} attacked you: defence held. +{PointsPerFight}");
                db.AddNotice(foeId, draw ? $"Draw against {me.name}" : won ? $"{me.name} beat your Arena defence" : $"{me.name} attacked you: defence held",
                    draw ? "No points." : won ? $"-{PointsPerFight} Arena points." : $"+{PointsPerFight} Arena points.", replay);
                Put(PlayerId(foeId), foe.p);
            }
            Put(PlayerId(playerId), p);
            Put(SeasonId(db.KingdomOf(playerId)), s);
            board = Board(s);
            return (new { record, won, draw, emptyDefence = record == null, delta = draw ? 0 : won ? PointsPerFight : -PointsPerFight, state = Reply(playerId, s, p, board) }, null);
        }
    }

    /// <summary>A finished week's chest (the oldest waiting), once: the blueprint's rewardTiers by rank, the week's hero for the top tiers.</summary>
    public (List<GachaService.GachaResultWire>? rewards, string? error) ClaimChest(string playerId)
    {
        lock (Lock)
        {
            var p = Get<Player>(PlayerId(playerId));
            if (p.chests.Count == 0) return (null, "no_chest");
            var c = p.chests[0];
            p.chests.RemoveAt(0);
            Put(PlayerId(playerId), p);
            if (!db.TryClaim(playerId, "arena_chest", c.season)) return (null, "already_claimed");
            var paid = new List<GachaService.GachaResultWire>();
            foreach (var id in TierRewards(c.rank))
                if (ServerRewards.Pay(db, playerId, id, EventClock.Now, c.featured) is { } r) paid.Add(r);
            return (paid, null);
        }
    }

    /// <summary>The rewardIds of the first tier whose rankUpTo covers this rank; none past the last tier.</summary>
    static List<string> TierRewards(int rank)
    {
        if (Blueprint.Root is not { } root || !root.TryGetProperty("events", out var e) || !e.TryGetProperty("arena", out var a) || !a.TryGetProperty("rewardTiers", out var tiers)) return [];
        foreach (var t in tiers.EnumerateArray().OrderBy(t => t.TryGetProperty("rankUpTo", out var u) ? u.GetInt32() : int.MaxValue))
            if (t.TryGetProperty("rankUpTo", out var up) && rank <= up.GetInt32() && t.TryGetProperty("rewardIds", out var ids))
                return ids.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList();
        return [];
    }
}
