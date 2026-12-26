using System.Text.Json;
using BattleSim;

/// <summary>Planned: the time is chosen. Camp: the barbarians stand on the map, the first wave comes soon.</summary>
enum SiegeState { Planned, Camp, On, Over }

/// <summary>wave: how many have hit so far. topPower: how strong the last one is.</summary>
sealed record Siege(string RunKey, string AllianceId, DateTime Start, DateTime RunEnd, string Name, string ConfigJson, SiegeState State, int Wave, int TopPower, int X, int Y);
/// <summary>held: the last wave this member's castle held; hp: what was left of the team then, in thousandths.</summary>
sealed record SiegeMember(string PlayerId, int Held, int Hp, bool Fallen);

/// <summary>The schedule entry's config; what it leaves out (0) is the built-in number. The first wave has firstPower, the last lastShare times the
/// kingdom's strongest squad (at least minLast), each one between them the same share stronger than the one before. A tier's points are its wave.</summary>
sealed record SiegeConfig(int waves, int seconds, int warnMinutes, int firstPower, float lastShare, int minLast, int coinsPerWave, List<EventTier>? tiers, List<EventRankBand>? ranks);

/// <summary>
/// Barbarian Siege (event 38): on an event day the leader or an officer picks the start. Then a wave of barbarians a minute hits the castle of
/// every member at once; the Castle Defence fights by itself, a loss puts the member out. Nothing runs by itself on the server: whoever asks next
/// has the waves fought that are due (<see cref="Upkeep(DateTime)"/>), and a new defence is only saved after them.
/// </summary>
sealed class BarbarianSiege(GameDatabase db, EventBoards boards, HeroCombatData heroes, WorldMapService map, WorldChatService chat, ILogger<BarbarianSiege> log)
{
    public const string Type = "barbarianSiege";
    const int BoardRows = 50, NearTiles = 14, AheadMinutes = 60, SoonHours = 12, Rounds = 30, FullTeam = 5;
    static readonly object Gate = new();
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);
    static readonly SiegeConfig Default = new(60, 60, 10, 800, 1.5f, 4000, 1,
        [new(5, [R("tokens", 10)]), new(10, [R("tokens", 20), R("coins", 5000)]), new(20, [R("chest", 1, "rare")]), new(30, [R("chest", 1, "rare"), R("gems", 30)]),
            new(40, [R("chest", 1, "epic")]), new(50, [R("chest", 1, "epic"), R("gems", 60)]), new(60, [R("chest", 1, "divine"), R("tokens", 100)])],
        [new(1, [R("chest", 2, "divine"), R("gems", 200), R("tokens", 150)]), new(3, [R("chest", 1, "divine"), R("gems", 120), R("tokens", 100)]), new(10, [R("chest", 1, "epic"), R("gems", 50), R("tokens", 50)])]);

    static SiegeConfig Fill(SiegeConfig? c)
    {
        static T Or<T>(T? mine, T built) where T : struct, IComparable<T> => mine is { } m && m.CompareTo(default) > 0 ? m : built;
        var d = Default;
        return new SiegeConfig(Or(c?.waves, d.waves), Or(c?.seconds, d.seconds), Or(c?.warnMinutes, d.warnMinutes), Or(c?.firstPower, d.firstPower), Or(c?.lastShare, d.lastShare), Or(c?.minLast, d.minLast),
            Or(c?.coinsPerWave, d.coinsPerWave), EventFights.Or(c?.tiers, d.tiers!).OrderBy(t => t.points).ToList(), EventFights.Or(c?.ranks, d.ranks!));
    }
    static SiegeConfig Config(EventRun run) => Fill(EventFights.Config<SiegeConfig>(run));
    /// <summary>As it was when the time was chosen: a siege keeps its rules.</summary>
    static SiegeConfig Config(Siege s) => Fill(JsonSerializer.Deserialize<SiegeConfig>(s.ConfigJson, Json));

    // one number for the boards: the wave first, then the health left in thousandths
    static long Score(int wave, int hp) => wave * 1001L + hp;
    static int Need(int wave) => (int)Score(wave, 0);
    public static int WaveOf(long score) => (int)(score / 1001);
    static List<EventTier> Tiers(SiegeConfig c) => c.tiers!.Select(t => t with { points = Need(t.points) }).ToList();
    static EventPays Pays(string name, SiegeConfig c) => new(name, Tiers(c), c.ranks!, "waves");

    /// <summary>The event days that run or come within a week, the soonest first.</summary>
    static List<EventRun> Days(DateTime now) => EventSchedule.Runs(now).Where(r => r.Type == Type).ToList();
    static DateTime End(Siege s, SiegeConfig c) => s.Start.AddSeconds(c.waves * c.seconds);
    /// <summary>When a wave hits (1 = the first).</summary>
    static DateTime WaveAt(Siege s, SiegeConfig c, int wave) => s.Start.AddSeconds((wave - 1) * c.seconds);

    // ---------------------------------------------------------------- choosing the time

    /// <summary>Null when the time is set, else why not.</summary>
    public string? Choose(string playerId, string runKey, DateTime start, DateTime now)
    {
        if (db.GetAllianceMember(playerId) is not { } me || db.GetAlliance(me.AllianceId) is not { } a) return "Join an alliance first";
        if (me.Rank < WorldAllianceService.Officer) return "Only the leader and officers can choose";
        if (Days(now).FirstOrDefault(r => r.Key == runKey) is not { } day) return "That day is over";
        var c = Config(day);
        if (start.Minute % 15 != 0 || start.Second != 0) return "Choose a full hour";
        if (start < now.AddMinutes(AheadMinutes)) return "It has to be at least one hour ahead";
        if (start < day.Start || start.AddSeconds(c.waves * c.seconds) > day.End) return "That is not on the event day";
        if (!db.ChooseSiege(day, a.Id, start, JsonSerializer.Serialize(c))) return "The time is already chosen";
        string who = db.PlayerName(playerId);
        Tell(a.Id, "Barbarian Siege: the time is set", $"{who} chose when the barbarians come to [{a.Tag}] {a.Name}. See Events for the time. Your Castle Defence fights by itself: make it as strong as you can!");
        chat.Send(playerId, new ShardChatSendRequest { channel = "alliance", senderName = who, text = "I set the time of our Barbarian Siege. Look at it in Events and prepare your Castle Defence!" });
        return null;
    }

    void Tell(string allianceId, string title, string body)
    {
        foreach (var m in Homes(allianceId)) db.AddNotice(m.PlayerId, title, body);
    }

    /// <summary>The members with a castle on the map whose Town Hall has opened the event. Bots of a Development alliance have none.</summary>
    List<GameDatabase.PlayerCastle> Homes(string allianceId) =>
        db.ListAllianceMembers(allianceId).Select(m => db.GetPlayerCastle(m.PlayerId)).Where(p => p is { X: >= 0, Y: >= 0 } && EventLevels.Open(db, p.PlayerId, Type)).Select(p => p!).ToList();

    // ---------------------------------------------------------------- running it

    /// <summary>Has every wave fought that is due, of all alliances: before boards are read or paid.</summary>
    public void Upkeep(DateTime now)
    {
        foreach (var s in db.OpenSieges()) if (s.Start.AddMinutes(-Config(s).warnMinutes) <= now) Upkeep(s.AllianceId, now);
    }

    /// <summary>The same for the player's alliance: before their defence changes.</summary>
    public void UpkeepFor(string playerId, DateTime now)
    {
        if (db.GetAllianceMember(playerId)?.AllianceId is { } a) Upkeep(a, now);
    }

    /// <summary>Moves an alliance's siege on. The one that stands on the map, or null.</summary>
    Siege? Upkeep(string allianceId, DateTime now)
    {
        bool Due(Siege s) => s.State != SiegeState.Over && s.Start.AddMinutes(-Config(s).warnMinutes) <= now;
        if (!db.Sieges(allianceId).Any(Due)) return null;
        lock (Gate)
        {
            Siege? standing = null;
            foreach (var found in db.Sieges(allianceId).Where(Due))
            {
                var s = found;
                var c = Config(s);
                if (s.State == SiegeState.Planned)
                {
                    var (x, y) = Spot(allianceId);
                    s = s with { State = SiegeState.Camp, X = x, Y = y };
                    db.SaveSiege(s);
                    Tell(allianceId, "The barbarians are here!", $"Their camp stands near your alliance's castles. The first of {c.waves} waves hits every member soon: check your Castle Defence.");
                }
                if (s.State == SiegeState.Camp && now >= s.Start) s = Begin(s, c, now);
                if (s.State == SiegeState.On) s = Waves(s, c, now);
                if (s.State != SiegeState.Over) standing ??= s;   // the latest first
            }
            return standing;
        }
    }

    Siege Begin(Siege s, SiegeConfig c, DateTime now)
    {
        // the first alliance of the day sets how strong the last wave is, for a fair board
        int top = db.SiegeTopPower(s.RunKey);
        if (top == 0) top = Math.Max(c.minLast, (int)(c.lastShare * db.ListPlayerCastles().Select(p => WorldCastleRules.BestFivePower(db, heroes.Catalog, p.PlayerId)).DefaultIfEmpty(0).Max()));
        if (db.GetAlliance(s.AllianceId) is { } a)
            foreach (var m in Homes(s.AllianceId))
                if (db.TieAlliance(m.PlayerId, s.RunKey, a, s.RunEnd, now)) db.AddSiegeMember(s.RunKey, s.AllianceId, m.PlayerId);
        db.PutEventBoard(s.RunKey, s.RunEnd, EventBoards.ToJson(Pays(s.Name, c)));
        s = s with { State = SiegeState.On, TopPower = top };
        db.SaveSiege(s);
        return s;
    }

    /// <summary>Fights the waves that are due. Every fight has its own fixed seed, so a restart in the middle changes nothing.</summary>
    Siege Waves(Siege s, SiegeConfig c, DateTime now)
    {
        int due = Math.Clamp((int)Math.Floor((now - s.Start).TotalSeconds / c.seconds) + 1, 0, c.waves);
        var members = db.SiegeMembers(s.RunKey, s.AllianceId);
        if (due > s.Wave)
        {
            // nobody's fights depend on another member's: side by side, each to their last wave, and one save for each
            int from = s.Wave + 1;
            var had = members.ToDictionary(m => m.PlayerId, m => m.Held);
            var siege = s;
            // every wave is a fight with Hero XP (user): added up here and given once a hero, not from the parallel fights
            var fought = members.AsParallel().AsOrdered().Select(m =>
            {
                var xp = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int wave = from; wave <= due && !m.Fallen; wave++)
                {
                    var (held, hp, heroes) = Fight(siege, c, m.PlayerId, wave);
                    foreach (var h in heroes) xp[h] = xp.GetValueOrDefault(h) + (held ? EventFights.HeroXpWin : EventFights.HeroXpLoss);
                    m = held ? m with { Held = wave, Hp = hp } : m with { Fallen = true };
                }
                return (m, xp);
            }).ToList();
            members = fought.Select(f => f.m).ToList();
            foreach (var (m, xp) in fought)
                foreach (var (h, amount) in xp)
                    if (db.OwnsHero(m.PlayerId, h)) db.AddXp(m.PlayerId, h, amount);
            foreach (var m in members)
            {
                db.SaveSiegeMember(s.RunKey, m);
                if (m.Held >= from) db.RaiseEventScore(s.RunKey, m.PlayerId, Score(m.Held, m.Hp), now);
                KingdomWar.Count(db, m.PlayerId, Type, m.Held - had[m.PlayerId], s.Start);   // the day it was on, whenever its waves are fought
            }
            s = s with { Wave = members.All(m => m.Fallen) ? Math.Max(s.Wave, members.Select(m => m.Held + 1).DefaultIfEmpty(0).Max()) : due };
            db.SaveSiege(s);
        }
        if (s.Wave < c.waves && members.Any(m => !m.Fallen)) return s;

        int total = members.Sum(m => m.Held), coins = total * c.coinsPerWave;
        foreach (var m in members)
            if (db.TryEventClaim(s.RunKey, m.PlayerId, "over"))
            {
                boards.MailHeld(m.PlayerId, m.Held > 0 ? $"{s.Name}: you held {m.Held} wave{(m.Held == 1 ? "" : "s")}" : $"{s.Name} is over",
                    (m.Fallen ? $"Your castle fell at wave {m.Held + 1}. " : "Your castle never fell! ") + $"Your alliance held {total:N0} waves together. Open your chests in Events.",
                    coins > 0 ? [R("allianceCoins", coins)] : []);
            }
        s = s with { State = SiegeState.Over };
        db.SaveSiege(s);
        log.LogInformation("Siege {Run} of {Alliance}: over at wave {Wave}, {Total} waves held", s.RunKey, s.AllianceId, s.Wave, total);
        return s;
    }

    /// <summary>heroes: who fought, for their Hero XP.</summary>
    (bool held, int hp, List<string> heroes) Fight(Siege s, SiegeConfig c, string playerId, int wave)
    {
        var mine = Defence(playerId);
        if (mine.Count == 0) return (false, 0, []);
        var res = QuickBattleSim.RunMelee(mine, Army(s, c, wave), new MeleeSimRequest { Seed = Seed($"{s.RunKey}|{playerId}|{wave}"), MaxRounds = Rounds });
        long max = Math.Max(1, mine.Sum(u => (long)u.MaxHp));
        return (res.Outcome == SimBattleRunner.Outcome.LeftWon, (int)Math.Clamp(res.Record!.leftHp.Sum(h => (long)h) * 1000 / max, 0, 1000),
            mine.Select(u => u.HeroId!).Where(h => !string.IsNullOrEmpty(h)).Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToList());
    }

    static int Seed(string s) { int h = 17; foreach (char ch in s) h = unchecked(h * 31 + ch); return h; }

    /// <summary>The Castle Defence at home and healthy, also heroes that are down or marching. Nobody set: the player's five highest heroes.</summary>
    List<FightUnit> Defence(string playerId)
    {
        var lineup = Lineup(playerId);
        return WorldMarchFightTeams.BuildAttackers(db, heroes.Catalog, playerId, lineup.Select(l => l.Hero).ToList(), lineup);
    }

    List<SquadHeroLoadout> Lineup(string playerId)
    {
        var set = db.GetPlayerCastle(playerId) is { DefenceJson.Length: > 0 } p ? JsonSerializer.Deserialize<List<SquadHeroLoadout>>(p.DefenceJson, Json) ?? [] : [];
        set = set.Where(l => db.OwnsHero(playerId, l.Hero)).Take(WorldCastleRules.MaxSimHeroes).ToList();
        return set.Count > 0 ? set : (db.GetHeroes(playerId)?.Progress ?? []).Where(h => db.OwnsHero(playerId, h.Hero)).OrderByDescending(h => h.Level).ThenByDescending(h => h.Rarity)
            .Take(WorldCastleRules.MaxSimHeroes).Select(h => new SquadHeroLoadout { Hero = h.Hero }).ToList();
    }

    static int PowerOf(IEnumerable<FightUnit> team) => team.Sum(u => WorldCastleRules.UnitPower(u.Stats, u.MaxHp));
    static int WavePower(Siege s, SiegeConfig c, int wave) => (int)(c.firstPower * Math.Pow(Math.Max(1.0, (double)s.TopPower / c.firstPower), c.waves == 1 ? 1 : (wave - 1.0) / (c.waves - 1)));

    /// <summary>A wave's barbarians: the same for everybody. Two at first, five from wave 10 on.</summary>
    List<FightUnit> Army(Siege s, SiegeConfig c, int wave)
    {
        int power = WavePower(s, c, wave);
        var team = BotTeamGenerator.TeamOfPower(heroes.Catalog, "", power, villains: true, cast: BeastTypes.Villains($"{s.RunKey}:{wave}", Math.Min(FullTeam, 2 + (wave - 1) / 3)));
        // stronger than the highest level allows: more health and damage in the same share
        float more = power / (float)Math.Max(1, PowerOf(team));
        if (more > 1.02f) { float pct = (more - 1f) * 100f; BattleModifier.Apply(team, [new("all", "hp", pct), new("all", "damage", pct)]); }
        return team;
    }

    /// <summary>Free ground near a member's castle.</summary>
    (int x, int y) Spot(string allianceId)
    {
        var homes = Homes(allianceId);
        var taken = map.Footprints(GameDatabase.DefaultShardId);
        for (int t = 0; t < 400 && homes.Count > 0; t++)
        {
            var h = homes[Random.Shared.Next(homes.Count)];
            int r = NearTiles + t / 40, x = h.X + Random.Shared.Next(-r, r + 1), y = h.Y + Random.Shared.Next(-r, r + 1);   // further out when it is crowded
            if (x < 3 || y < 3 || x >= WorldMapService.MapSize - 3 || y >= WorldMapService.MapSize - 3) continue;
            if (!taken.Any(o => Math.Abs(o.x - x) <= o.r + 1 && Math.Abs(o.y - y) <= o.r + 1)) return (x, y);
        }
        log.LogWarning("Siege of {Alliance}: no room for the camp", allianceId);
        return (-1, -1);
    }

    // ---------------------------------------------------------------- what the game shows

    object Live(Siege s, SiegeConfig c, string playerId)
    {
        // before the first wave nobody is written down yet: everybody with a castle will take part
        var members = s.State == SiegeState.On ? db.SiegeMembers(s.RunKey, s.AllianceId) : Homes(s.AllianceId).Select(p => new SiegeMember(p.PlayerId, 0, 1000, false)).ToList();
        int next = Math.Min(c.waves, s.Wave + 1);
        var shown = s with { TopPower = s.TopPower > 0 ? s.TopPower : c.minLast };
        var army = Army(shown, c, next);
        var lineup = Defence(playerId);
        var me = members.FirstOrDefault(m => m.PlayerId == playerId);
        return new
        {
            startsUtc = s.Start.ToString("O"), nextUtc = WaveAt(s, c, next).ToString("O"), s.Wave, c.waves, x = s.X, y = s.Y, on = s.State == SiegeState.On,
            standing = members.Count(m => !m.Fallen), total = members.Sum(m => m.Held), coins = members.Sum(m => m.Held) * c.coinsPerWave,
            inIt = me != null, held = me?.Held ?? 0, fallen = me?.Fallen ?? false, hp = (me?.Hp ?? 0) / 10,
            nextPower = s.TopPower > 0 ? WavePower(shown, c, next) : 0, nextHeroes = army.Select(u => u.HeroId), nextLevel = army.Count > 0 ? army[0].Level : 1,
            defence = lineup.Select(u => u.HeroId), defencePower = PowerOf(lineup),
            members = members.Select(m => new { p = db.GetPlayerCastle(m.PlayerId), m }).Select(z => new
            {
                name = z.p?.Name ?? "Player", hero = z.p?.Avatar ?? "", x = z.p?.X ?? -1, y = z.p?.Y ?? -1, held = z.m.Held, fallen = z.m.Fallen, me = z.m.PlayerId == playerId,
            }),
        };
    }

    /// <summary>The player's alliance's siege on the map now (only startsUtc while it is still to come today), or null.</summary>
    public object? OnMap(string playerId, DateTime now)
    {
        if (db.GetAllianceMember(playerId)?.AllianceId is not { } alliance) return null;
        if (Upkeep(alliance, now) is { } s) return Live(s, Config(s), playerId);
        return db.Sieges(alliance).LastOrDefault(x => x.State == SiegeState.Planned) is { } next && next.Start < now.AddHours(SoonHours) ? new { startsUtc = next.Start.ToString("O") } : null;
    }

    public object? State(string playerId, DateTime now)
    {
        var days = Days(now);
        if (days.Count == 0) return null;
        Upkeep(now);
        var me = db.GetAllianceMember(playerId);
        var a = me == null ? null : db.GetAlliance(me.AllianceId);
        var sieges = a == null ? [] : db.Sieges(a.Id);
        var live = sieges.FirstOrDefault(s => s.State is SiegeState.Camp or SiegeState.On);
        var chosen = sieges.ToDictionary(s => s.RunKey);
        var day = days[0];
        var c = Config(day);
        var tie = db.AllianceTie(playerId, day.Key, now);
        return new
        {
            name = day.Name, canChoose = me?.Rank >= WorldAllianceService.Officer, inAlliance = a != null, c.waves, c.seconds, aheadMinutes = AheadMinutes, minutes = (int)Math.Ceiling(c.waves * c.seconds / 60.0), c.coinsPerWave,
            days = days.Take(2).Select(d => new { key = d.Key, startUtc = d.Start.ToString("O"), endUtc = d.End.ToString("O"), chosenUtc = chosen.TryGetValue(d.Key, out var s) ? s.Start.ToString("O") : "", over = chosen.TryGetValue(d.Key, out var o) && o.State == SiegeState.Over }),
            note = a == null ? "Join an alliance: its leader chooses when the barbarians come." : tie is { } t && t.id != a.Id ? $"You took part with {t.name} today." : "",
            held = WaveOf(db.EventStanding(day.Key, playerId).score), last = db.LastSiegeWave(playerId),
            tiers = db.EventClaims(day.Key, playerId) is var claims ? c.tiers!.Select(x => new { x.points, x.rewards, claimed = claims.Contains(EventBoards.TierClaim(Need(x.points))) }) : null,
            board = boards.Board(day.Key, playerId, BoardRows, x => WaveOf(x).ToString()), c.ranks,
            live = live == null ? null : Live(live, Config(live), playerId),
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var c = Config(run);
        int held = WaveOf(db.EventStanding(run.Key, playerId).score), ready = EventFights.Claimable(db, run.Key, playerId, Tiers(c));
        if (db.GetAllianceMember(playerId)?.AllianceId is not { } alliance) return ("Join an alliance to take part", 0, 0, ready);
        var s = db.Sieges(alliance).FirstOrDefault(x => x.RunKey == run.Key);
        return s?.State switch
        {
            null => ("Your leader chooses the time", 0, 0, ready), SiegeState.Planned => ("The time is set: prepare your defence", 0, 0, ready),
            SiegeState.Over => ($"Your siege is over: you held {held}", held, c.waves, ready), _ => ("The barbarians are here!", held, c.waves, ready),
        };
    }

    public (List<EventReward>? given, string? error) Claim(string playerId, int wave, DateTime now) =>
        Days(now).FirstOrDefault(r => r.ActiveAt(now)) is not { } day ? (null, "The event day is over") : boards.Claim(day.Key, playerId, Pays(day.Name, Config(day)), Need(wave));

    // ---------------------------------------------------------------- development

    public IEnumerable<(string key, long mine, Func<long, long> near)> Boards(string playerId, DateTime now)
    {
        if (Days(now).FirstOrDefault(r => r.ActiveAt(now)) is not { } day) yield break;
        db.PutEventBoard(day.Key, day.End, EventBoards.ToJson(Pays(day.Name, Config(day))));
        yield return (day.Key, 0, _ => Score(Random.Shared.Next(5, 50), Random.Shared.Next(50, 1000)));
    }

    /// <summary>The run is stopped (EventCheats): what still goes on ends where it is.</summary>
    public void Stop(string runKey, DateTime now)
    {
        foreach (var s in db.OpenSieges().Where(s => s.RunKey == runKey)) db.SaveSiege(s with { State = SiegeState.Over });
    }

    /// <summary>camp: the barbarians stand there, the first wave in a minute. start: the first wave now. waves: ten waves on. end: all of them now.
    /// forget: the day's siege never was. held: the player held wave 30.</summary>
    public string? Debug(string playerId, string action, DateTime now)
    {
        if (db.AllianceOf(playerId) is not { } a) return "no_alliance";
        if (Days(now).FirstOrDefault(r => r.ActiveAt(now)) is not { } day) return "not_running";
        var c = Config(day);
        if (action == "held")
        {
            db.PutEventBoard(day.Key, day.End, EventBoards.ToJson(Pays(day.Name, c)));
            db.RaiseEventScore(day.Key, playerId, Score(30, 500), now);
            return null;
        }
        if (action is "forget" or "camp" or "start") db.ForgetSiege(day.Key, a.Id);
        if (action is "camp" or "start") foreach (var old in db.OpenSieges().Where(o => o.AllianceId == a.Id)) db.SaveSiege(old with { State = SiegeState.Over });   // left by an earlier "start all"
        if (action is "camp" or "start") db.ChooseSiege(day, a.Id, action == "camp" ? now.AddMinutes(1) : now, JsonSerializer.Serialize(c));
        if (action is "waves" or "end")
        {
            if (Upkeep(a.Id, now) is not { } s || s.RunKey != day.Key) return "no_siege";
            db.SaveSiege(s with { Start = s.Start.AddSeconds(-c.seconds * (action == "end" ? c.waves : 10)) });
        }
        if (action is not ("forget" or "camp" or "start" or "waves" or "end")) return "unknown_action";
        Upkeep(a.Id, now);
        return null;
    }
}
