using System.Text.Json;

sealed class WorldMarchService
{
    readonly GameDatabase db;
    readonly WorldCastleFightService castleFightSvc;
    readonly WorldPveFightService pveFightSvc;
    readonly WorldBuildingFightService buildingFightSvc;
    readonly WorldRallyFightService rallyFightSvc;
    readonly WorldChatService chat;
    readonly AsuraInvasion invasion;
    readonly BarbarianSiege siege;
    readonly DragonFeast dragon;
    readonly InvasionFightService campFightSvc;
    readonly TreasureHunt hunt;
    readonly Caravans caravans;
    readonly ILogger<WorldMarchService> log;

    public WorldMarchService(GameDatabase db, WorldCastleFightService castleFightSvc, WorldPveFightService pveFightSvc,
        WorldBuildingFightService buildingFightSvc, WorldRallyFightService rallyFightSvc, WorldChatService chat, AsuraInvasion invasion, BarbarianSiege siege, DragonFeast dragon, InvasionFightService campFightSvc, TreasureHunt hunt, Caravans caravans, ILogger<WorldMarchService> log)
    {
        this.db = db;
        this.castleFightSvc = castleFightSvc;
        this.pveFightSvc = pveFightSvc;
        this.buildingFightSvc = buildingFightSvc;
        this.rallyFightSvc = rallyFightSvc;
        this.chat = chat;
        this.invasion = invasion;
        this.siege = siege;
        this.dragon = dragon;
        this.campFightSvc = campFightSvc;
        this.hunt = hunt;
        this.caravans = caravans;
        this.log = log;
    }

    public (bool ok, WorldMarchDto? march, string? error) Start(string playerId, MarchStartRequest req)
    {
        if (string.IsNullOrEmpty(req.rallyOf)) return StartMarch(playerId, req, null);
        lock (WorldRallyFightService.Gate)   // two players can't take the last place, nor join a rally that is being fought or called off
        {
            var squads = db.ListRally(req.rallyOf);
            var leader = squads.FirstOrDefault(m => m.Id == req.rallyOf && m.Rally);
            string? alliance = db.GetAllianceMember(playerId)?.AllianceId;
            if (leader == null || leader.StartUtc <= DateTime.UtcNow) return (false, null, "rally_gone");
            if (alliance == null || db.GetAllianceMember(leader.PlayerId)?.AllianceId != alliance) return (false, null, "not_same_alliance");
            if (db.ListMarches(playerId).Any(m => m.Rally && !m.Fought)) return (false, null, "already_rallying");
            if (squads.Count >= WorldRallyRules.MaxSquads) return (false, null, "rally_full");
            req.rally = true;
            req.targetId = leader.TargetId;
            return StartMarch(playerId, req, leader);
        }
    }

    /// <summary>leader: the rally this squad joins; it then goes with it from the leader's castle, and home on its own.</summary>
    /// <param name="origin">Where it sets off when it isn't the castle (a squad sent on from its camp); it still walks home to the castle.</param>
    /// <param name="keepLoadout">Its heroes' skills as they left the castle (a squad sent on from its camp).</param>
    (bool ok, WorldMarchDto? march, string? error) StartMarch(string playerId, MarchStartRequest req, WorldMarchRow? leader,
        (int x, int y)? origin = null, List<SquadHeroLoadout>? keepLoadout = null)
    {
        int slots = WorldMarchRules.MarchSlots(ServerTownHallLevel(playerId) ?? req.townHallLevel);
        if (req.squad < 0 || req.squad >= slots) return (false, null, "march_slot_locked");
        if (string.IsNullOrWhiteSpace(req.targetId)) return (false, null, "invalid_target");
        if (req.heroes == null || req.heroes.Count == 0) return (false, null, "empty_squad");
        req.heroes = req.heroes.Where(h => !string.IsNullOrWhiteSpace(h)).Select(h => h.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (req.heroes.Count == 0) return (false, null, "empty_squad");
        if (req.heroes.Count > WorldMarchRules.SquadSize) return (false, null, "squad_too_big");

        var active = db.ListMarches(playerId);
        if (active.Any(m => m.Squad == req.squad)) return (false, null, "squad_busy");
        if (active.Count >= slots) return (false, null, "no_march_slots");

        // The server's save decides what the player owns, so an edited device save can't march with it.
        if (db.PlayerHeroesSeededPublic(playerId) && req.heroes.Any(h => !db.OwnsHero(playerId, h)))
            return (false, null, "hero_not_owned");
        var marching = active.SelectMany(m => JsonSerializer.Deserialize<List<string>>(m.HeroesJson) ?? [])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (req.heroes.Any(marching.Contains)) return (false, null, "hero_busy");
        var down = db.HeroesDown(playerId, DateTime.UtcNow);
        if (req.heroes.Any(down.ContainsKey)) return (false, null, "hero_down");
        var loadout = keepLoadout ?? MarchLoadoutJson.Parse(req.heroesLoadout);
        if (loadout != null && db.GetSkills(playerId) != null && loadout
                .SelectMany(l => l.Equipped ?? [])
                .Any(s => !string.IsNullOrWhiteSpace(s) && !db.OwnsSkill(playerId, s!)))
            return (false, null, "skill_not_owned");

        var now = DateTime.UtcNow;
        bool rally = req.rally;
        var setOff = rally ? now.AddSeconds(WorldRallyRules.GatherSeconds) : now;
        // positions come from the server's map, never from the client
        var home = db.GetWorldCastle(playerId);
        double blessed = KingdomWar.Blessed(db, EventClock.Now) ? 1 + KingdomWar.BlessingPercent / 100.0 : 1;
        blessed *= 1 + Civilizations.PerksOf(db, playerId).march / 100.0;   // Asgard marches faster
        bool caravan = Caravans.IsCaravan(req.targetId.Trim());
        if (caravan && caravans.CanMarch(playerId, req.targetId.Trim(), rally) is { } noCaravan) return (false, null, noCaravan);
        if (caravan && home is not { X: >= 0 }) return (false, null, "no_castle");
        var target = caravan ? caravans.Meet(req.targetId.Trim(), origin?.x ?? home!.Value.X, origin?.y ?? home!.Value.Y, blessed, now) : TargetPosition(req.targetId.Trim());
        if (target == null) return (false, null, caravan ? "caravan_gone" : "invalid_target");
        if (caravans.CanRaidPoint(playerId, req.targetId.Trim()) is { } noRaid) return (false, null, noRaid);
        if (EventLevels.OfTarget(req.targetId.Trim()) is { } ofEvent && !EventLevels.Open(db, playerId, ofEvent)) return (false, null, EventLevels.Why(ofEvent));
        if (AsuraInvasion.IsCamp(req.targetId.Trim()) && invasion.CanMarch(playerId, req.targetId.Trim(), rally) is { } why) return (false, null, why);
        if (TreasureHunt.IsSite(req.targetId.Trim()) && hunt.CanMarch(playerId, req.targetId.Trim(), rally) is { } noDig) return (false, null, noDig);
        if (home == null || home.Value.X < 0) return (false, null, "no_castle");
        (req.fromX, req.fromY) = origin ?? (home.Value.X, home.Value.Y);
        (req.toX, req.toY) = target.Value;
        double tripSec = WorldMarchRules.TripSeconds(req.fromX, req.fromY, req.toX, req.toY);
        tripSec /= blessed;
        // from a camp the way home (target to castle) is not the way out
        double homeSec = origin == null ? tripSec : WorldMarchRules.TripSeconds(req.toX, req.toY, home.Value.X, home.Value.Y) / blessed;
        if (req.targetId.Trim() == DragonFeast.Target)   // the last check: it uses up an attack
        {
            var (no, speed) = dragon.SetOff(playerId, rally, tripSec, EventClock.Now);
            if (no != null) return (false, null, no);
            tripSec /= speed;
            homeSec /= speed;   // home as fast: else it stood at the dragon (camping) until the slow way home was due (user)
        }
        var arrive = setOff.AddSeconds(tripSec);
        var back = arrive.AddSeconds(homeSec);
        if (WorldMarchRules.Tile(req.targetId.Trim()) != null) back = back.AddDays(WorldMarchRules.CampDays);

        if (leader != null)
        {
            // shortcut: a far ally's squad is there in time however far it walks; make the walk count when marches can be intercepted
            var there = now.AddSeconds(WorldMarchRules.TripSeconds(req.fromX, req.fromY, leader.FromX, leader.FromY));
            req.joinedAt = there < leader.StartUtc ? there : leader.StartUtc;
            (setOff, arrive) = (leader.StartUtc, leader.ArriveUtc);
            back = arrive.AddSeconds(tripSec);
            (req.fromX, req.fromY) = (leader.FromX, leader.FromY);
        }

        var row = new WorldMarchRow
        {
            RallyOf = leader?.Id ?? "",
            Id = Guid.NewGuid().ToString("N"),
            PlayerId = playerId,
            Squad = req.squad,
            TargetId = req.targetId.Trim(),
            FromX = req.fromX,
            FromY = req.fromY,
            ToX = req.toX,
            ToY = req.toY,
            StartUtc = setOff,
            ArriveUtc = arrive,
            BackUtc = back,
            Fought = false,
            Rally = rally,
            HeroesJson = JsonSerializer.Serialize(req.heroes.Where(h => !string.IsNullOrWhiteSpace(h)).Select(h => h.Trim()).Distinct()),
            JoinedJson = string.IsNullOrWhiteSpace(req.joinedJson) ? "[]" : req.joinedJson.Trim(),
            MetaJson = JsonSerializer.Serialize(new MarchMeta
            {
                SquadPower = Math.Max(0, req.squadPower),
                AccountPower = Math.Max(0, req.accountPower),
                AllianceTag = db.AllianceTagOf(playerId),   // the server alliance, not the client's claim
                SquadLoadout = loadout,
                JoinedAt = req.joinedAt,
                ReturnSeconds = origin == null ? null : homeSec,
            }),
        };
        caravans.Left(row, loadout);
        db.InsertMarch(row);
        if (row.TargetId.StartsWith('c') || row.TargetId.StartsWith(WorldCastleFightService.PlayerCastlePrefix)) db.SetCastleShield(playerId, null); // attacking breaks your own shield
        if (rally && leader == null)
            chat.Send(playerId, new ShardChatSendRequest { channel = "alliance", senderName = db.PlayerName(playerId), text = $"I started a rally on {rallyFightSvc.NameOf(row.TargetId)} · X {row.ToX} · Y {row.ToY}. Join me on the World Map!" });
        log.LogInformation("March {MarchId} started for {Player} squad {Squad} -> {Target}", row.Id, playerId, req.squad, row.TargetId);
        return (true, ToDto(row), null);
    }

    /// <summary>Calls off the player's rally while it still gathers, or leaves the one they joined: the squad stays home. Returns why not, or null.</summary>
    public string? CancelRally(string playerId, string marchId)
    {
        lock (WorldRallyFightService.Gate) return CancelRallyLocked(playerId, marchId);
    }

    string? CancelRallyLocked(string playerId, string marchId)
    {
        var m = db.ListMarches(playerId).FirstOrDefault(x => x.Id == marchId);
        if (m == null || !m.Rally) return "no_rally";
        if (m.Fought || m.StartUtc <= DateTime.UtcNow) return "rally_set_off";
        foreach (var j in m.RallyOf.Length > 0 ? [] : db.ListRally(m.Id).Where(x => x.Id != m.Id))
        {
            db.DeleteMarch(j.Id);
            db.AddNotice(j.PlayerId, "Rally called off", $"{db.PlayerName(playerId)} called off the rally you joined. Your squad stayed home.");
        }
        db.DeleteMarch(m.Id);
        log.LogInformation("Rally {MarchId} called off by {Player}", m.Id, playerId);
        return null;
    }

    void PutDown(string playerId, List<string>? heroes)
    {
        if (heroes is { Count: > 0 }) db.SetHeroesDown(playerId, heroes, DateTime.UtcNow.AddMinutes(WorldCastleRules.DownMinutes));
    }

    (int x, int y)? TargetPosition(string id)
    {
        if (WorldMarchRules.Tile(id) is { } tile) return tile;
        if (AsuraInvasion.IsCamp(id)) return invasion.Position(id);
        if (TreasureHunt.IsSite(id)) return hunt.Position(id);
        if (id == DragonFeast.Target) return dragon.Position(EventClock.Now);
        string sh = GameDatabase.DefaultShardId;
        if (db.GetMapCastle(sh, id) is { } c) return (c.X, c.Y);
        if (db.GetMapSite(sh, id) is { } s) return (s.X, s.Y);
        if (db.GetMapBuilding(sh, id) is { } b) return (b.X, b.Y);
        if (db.GetMapBoss(sh, id) is { } r) return (r.X, r.Y);
        if (id.StartsWith(WorldCastleFightService.PlayerCastlePrefix, StringComparison.Ordinal)
            && db.CastleHere(id[WorldCastleFightService.PlayerCastlePrefix.Length..]) is { X: >= 0, Y: >= 0 } p) return (p.X, p.Y);   // not yet on the map: no target
        return null;
    }

    /// <summary>Town Hall level from the server's progress copy (Unity PlayerBuildings JSON); null = not synced yet.</summary>
    int? ServerTownHallLevel(string playerId)
    {
        var p = db.GetProgress(playerId);
        if (p == null) return null;
        try
        {
            using var doc = JsonDocument.Parse(p.Value.BuildingsJson);
            if (!doc.RootElement.TryGetProperty("entries", out var entries)) return null;
            foreach (var e in entries.EnumerateArray())
                if (e.TryGetProperty("id", out var id) && id.GetString() == "TownHall")
                    return e.TryGetProperty("level", out var lv) ? lv.GetInt32() : 1;
        }
        catch (JsonException) { }
        return null;
    }

    public WorldTickResult Tick(string playerId)
    {
        var now = DateTime.UtcNow;
        var events = new List<WorldMarchEventDto>();
        var castleFights = new List<WorldCastleFightDto>();
        var pveFights = new List<WorldPveFightDto>();
        var buildingFights = new List<WorldBuildingFightDto>();
        var rallyFights = new List<WorldRallyFightDto>();
        buildingFightSvc.Tick(now);
        foreach (var m in db.ListMarches(playerId))
        {
            var cancelled = rallyFightSvc.CancelIfAlone(m, now);
            if (cancelled != null)
            {
                db.DeleteMarch(m.Id);
                rallyFights.Add(cancelled);
                events.Add(new WorldMarchEventDto { kind = "rally_fight", marchId = m.Id, targetId = m.TargetId, squad = m.Squad, rallyFight = cancelled });
                continue;
            }
            if (!m.Fought && m.ArriveUtc <= now)
            {
                db.SetMarchFought(m.Id, fought: true);
                var meta = JsonSerializer.Deserialize<MarchMeta>(m.MetaJson) ?? new MarchMeta();
                var castleFight = castleFightSvc.TryResolveOnArrive(playerId, m, meta);
                if (castleFight != null)
                {
                    PutDown(playerId, castleFight.downHeroes);
                    castleFights.Add(castleFight);
                    events.Add(new WorldMarchEventDto
                    {
                        kind = "castle_fight",
                        marchId = m.Id,
                        targetId = m.TargetId,
                        squad = m.Squad,
                        castleFight = castleFight,
                    });
                    continue;
                }

                var pveFight = pveFightSvc.TryResolveOnArrive(playerId, m, meta) ?? campFightSvc.TryResolveOnArrive(playerId, m, meta)
                    ?? (TreasureHunt.IsSite(m.TargetId) ? hunt.Arrive(playerId, m, meta) : m.TargetId == DragonFeast.Target ? dragon.Arrive(playerId, m, meta) : Caravans.IsCaravan(m.TargetId) ? caravans.Arrive(playerId, m, meta) : null);
                if (pveFight != null)
                {
                    PutDown(playerId, pveFight.downHeroes);
                    pveFights.Add(pveFight);
                    events.Add(new WorldMarchEventDto
                    {
                        kind = "pve_fight",
                        marchId = m.Id,
                        targetId = m.TargetId,
                        squad = m.Squad,
                        pveFight = pveFight,
                    });
                    continue;
                }

                var buildingFight = buildingFightSvc.TryResolveOnArrive(playerId, m, meta);
                if (buildingFight != null)
                {
                    PutDown(playerId, buildingFight.downHeroes);
                    buildingFights.Add(buildingFight);
                    events.Add(new WorldMarchEventDto
                    {
                        kind = "building_fight",
                        marchId = m.Id,
                        targetId = m.TargetId,
                        squad = m.Squad,
                        buildingFight = buildingFight,
                    });
                    continue;
                }

                var rallyFight = rallyFightSvc.TryResolveOnArrive(playerId, m, meta);
                if (rallyFight != null)
                {
                    rallyFights.Add(rallyFight);
                    events.Add(new WorldMarchEventDto
                    {
                        kind = "rally_fight",
                        marchId = m.Id,
                        targetId = m.TargetId,
                        squad = m.Squad,
                        rallyFight = rallyFight,
                    });
                    continue;
                }

                events.Add(new WorldMarchEventDto { kind = "arrived", marchId = m.Id, targetId = m.TargetId, squad = m.Squad });
            }
        }

        pveFights.AddRange(caravans.Finished(playerId, now));
        pveFights.AddRange(hunt.Finished(playerId, now));   // before a squad that is home again is forgotten
        foreach (var m in db.ListMarches(playerId).Where(m => m.Fought && m.BackUtc <= now).ToList())
        {
            db.DeleteMarch(m.Id);
            events.Add(new WorldMarchEventDto { kind = "returned", marchId = m.Id, targetId = m.TargetId, squad = m.Squad });
        }

        db.SetLastWorldSimUtc(playerId, now);
        return new WorldTickResult
        {
            serverTime = now.ToString("O"),
            marches = db.ListMarches(playerId).Select(ToDto).ToList(),
            events = events,
            castleFights = castleFights,
            pveFights = pveFights,
            buildingFights = buildingFights,
            rallyFights = rallyFights,
            others = OtherMarches(playerId, now),
            caravans = caravans.OnMap(playerId, now),
            invasion = EventLevels.Open(db, playerId, AsuraInvasion.Type) ? invasion.OnMap(playerId, EventClock.Now) : null,
            siege = EventLevels.Open(db, playerId, BarbarianSiege.Type) ? siege.OnMap(playerId, EventClock.Now) : null,
            dragon = EventLevels.Open(db, playerId, DragonFeast.Type) ? dragon.OnMap(playerId, EventClock.Now) : null,
            notices = db.TakeNotices(playerId).Select(n => new WorldNoticeDto { title = n.title, body = n.body, createdUtc = n.createdUtc, replayId = n.replayId }).ToList(),
        };
    }

    /// <summary>Other players' marches, so everyone sees squads moving on the map; hostile = heading for this player's castle.</summary>
    List<WorldOtherMarchDto> OtherMarches(string playerId, DateTime now)
    {
        var owners = db.ListPlayerCastles().ToDictionary(p => p.PlayerId);
        string myCastle = WorldCastleFightService.PlayerCastlePrefix + playerId;
        // a squad that joined a rally walks with it, as part of the leader's march, until the fight
        return db.ListOtherActiveMarches(playerId, now).Where(r => r.RallyOf.Length == 0 || r.ResultJson.Length > 0).Select(r =>
        {
            owners.TryGetValue(r.PlayerId, out var o);
            return new WorldOtherMarchDto
            {
                march = ToDto(r), owner = o?.Name ?? "Player", ownerTag = o?.Tag ?? "", hostile = r.TargetId == myCastle,
            };
        }).ToList();
    }

    WorldMarchDto ToDto(WorldMarchRow r) => new()
    {
        rallyOf = r.RallyOf,
        id = r.Id,
        squad = r.Squad,
        targetId = r.TargetId,
        fromX = r.FromX,
        fromY = r.FromY,
        toX = r.ToX,
        toY = r.ToY,
        start = r.StartUtc.ToString("O"),
        arrive = r.ArriveUtc.ToString("O"),
        back = r.BackUtc.ToString("O"),
        fought = r.Fought,
        rally = r.Rally,
        heroes = JsonSerializer.Deserialize<List<string>>(r.HeroesJson) ?? [],
        joinedJson = r.Rally ? rallyFightSvc.OthersJson(r) : "",
        returnSeconds = ReturnSeconds(r),
    };

    /// <summary>How long a march's walk home takes: its way out, unless it was sent on from a camp.</summary>
    public static double ReturnSeconds(WorldMarchRow r)
    {
        try { if (JsonSerializer.Deserialize<MarchMeta>(r.MetaJson)?.ReturnSeconds is double s) return s; } catch (JsonException) { }
        return (r.ArriveUtc - r.StartUtc).TotalSeconds;
    }

    /// <summary>
    /// A new order for a squad camping on a tile (user, 2026-12-24): targetId "" = come home now; else it marches from its
    /// camp to that target (attack, guard, another tile) as a march of its own, then walks home to the castle.
    /// Returns the new march, or why not.
    /// </summary>
    public (WorldMarchDto? march, string? error) Order(string playerId, string marchId, string targetId)
    {
        var m = db.ListMarches(playerId).FirstOrDefault(x => x.Id == marchId);
        if (m == null) return (null, "no_march");
        var now = DateTime.UtcNow;
        double homeSec = ReturnSeconds(m);
        if (WorldMarchRules.Tile(m.TargetId) == null || m.Rally || m.RallyOf.Length > 0 || now < m.ArriveUtc || now >= m.BackUtc.AddSeconds(-homeSec))
            return (null, "not_camping");
        var home = db.GetWorldCastle(playerId);
        if (home is not { X: >= 0 }) return (null, "no_castle");
        if (string.IsNullOrWhiteSpace(targetId))
        {
            // the walk home starts now, from the camp
            db.SetMarchBack(m.Id, now.AddSeconds(homeSec));
            m.BackUtc = now.AddSeconds(homeSec);
            return (ToDto(m), null);
        }
        var meta = JsonSerializer.Deserialize<MarchMeta>(m.MetaJson) ?? new MarchMeta();
        var req = new MarchStartRequest
        {
            squad = m.Squad, targetId = targetId.Trim(), heroes = JsonSerializer.Deserialize<List<string>>(m.HeroesJson) ?? [],
            squadPower = meta.SquadPower, accountPower = meta.AccountPower, townHallLevel = ServerTownHallLevel(playerId) ?? 1,
        };
        db.DeleteMarch(m.Id);   // the squad leaves its camp: the camp march is over, the new one takes its slot
        var (ok, dto, error) = StartMarch(playerId, req, null, (m.ToX, m.ToY), meta.SquadLoadout);
        if (!ok) db.InsertMarch(m);   // refused: it stays camping
        return (ok ? dto : null, error);
    }
}

sealed class WorldMarchRow
{
    public string Id { get; set; } = "";
    public string PlayerId { get; set; } = "";
    public int Squad { get; set; }
    public string TargetId { get; set; } = "";
    public int FromX { get; set; }
    public int FromY { get; set; }
    public int ToX { get; set; }
    public int ToY { get; set; }
    public DateTime StartUtc { get; set; }
    public DateTime ArriveUtc { get; set; }
    public DateTime BackUtc { get; set; }
    public bool Fought { get; set; }
    public bool Rally { get; set; }
    public string HeroesJson { get; set; } = "[]";
    public string JoinedJson { get; set; } = "[]";
    public string MetaJson { get; set; } = "{}";
    /// <summary>The leader's march, when this squad joined an ally's rally; "" = its own march.</summary>
    public string RallyOf { get; set; } = "";
    /// <summary>A rally that was fought: this player's report, until they ask for it.</summary>
    public string ResultJson { get; set; } = "";
}

sealed class MarchStartRequest
{
    public int squad { get; set; }
    public string targetId { get; set; } = "";
    public int fromX { get; set; }
    public int fromY { get; set; }
    public int toX { get; set; }
    public int toY { get; set; }
    public int townHallLevel { get; set; } = 1;
    public int squadPower { get; set; }
    public int accountPower { get; set; }
    public string allianceTag { get; set; } = "";
    public string joinedJson { get; set; } = "";
    public bool rally { get; set; }
    public List<string> heroes { get; set; } = [];
    public string? heroesLoadout { get; set; }
    /// <summary>The leader's march, when the squad joins an ally's rally.</summary>
    public string? rallyOf { get; set; }
    /// <summary>When it reaches the leader's castle (the server's).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public DateTime joinedAt { get; set; }
}

static class MarchLoadoutJson
{
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public static List<SquadHeroLoadout>? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "[]") return null;
        try
        {
            var trimmed = json.TrimStart();
            if (trimmed.StartsWith('{'))
            {
                var wrap = JsonSerializer.Deserialize<SquadLoadoutWire>(json, JsonOpts);
                return wrap?.entries;
            }
            return JsonSerializer.Deserialize<List<SquadHeroLoadout>>(json, JsonOpts);
        }
        catch { return null; }
    }
}

sealed class SquadLoadoutWire
{
    public List<SquadHeroLoadout>? entries { get; set; }
}

sealed class WorldTickResult
{
    public string serverTime { get; set; } = "";
    public List<WorldMarchDto> marches { get; set; } = [];
    public List<WorldMarchEventDto> events { get; set; } = [];
    public List<WorldCastleFightDto> castleFights { get; set; } = [];
    public List<WorldPveFightDto> pveFights { get; set; } = [];
    public List<WorldBuildingFightDto> buildingFights { get; set; } = [];
    public List<WorldRallyFightDto> rallyFights { get; set; } = [];
    public List<WorldOtherMarchDto> others { get; set; } = [];
    public List<WorldNoticeDto> notices { get; set; } = [];
    /// <summary>Caravans on their way, and how many of the day's raids on points are used.</summary>
    public object? caravans { get; set; }
    /// <summary>The Asura Invasion of the player's alliance, while it runs.</summary>
    public object? invasion { get; set; }
    /// <summary>The Barbarian Siege of the player's alliance, from its camp to its last wave.</summary>
    public object? siege { get; set; }
    /// <summary>The Dragon Feast's dragon, from its warning until it flies away.</summary>
    public object? dragon { get; set; }
}

sealed class WorldNoticeDto
{
    public string title { get; set; } = "";
    public string body { get; set; } = "";
    public string createdUtc { get; set; } = "";
    /// <summary>The fight it is about (GET /world/replay/{id}); "" = none.</summary>
    public string replayId { get; set; } = "";
}

sealed class WorldOtherMarchDto
{
    public WorldMarchDto march { get; set; } = new();
    public string owner { get; set; } = "";
    public string ownerTag { get; set; } = "";
    public bool hostile { get; set; }
}

sealed class WorldMarchDto
{
    /// <summary>Seconds of the walk home; 0 = as long as the way out (a march sent on from a camp differs).</summary>
    public double returnSeconds { get; set; }
    public string id { get; set; } = "";
    public int squad { get; set; }
    public string targetId { get; set; } = "";
    public int fromX { get; set; }
    public int fromY { get; set; }
    public int toX { get; set; }
    public int toY { get; set; }
    public string start { get; set; } = "";
    public string arrive { get; set; } = "";
    public string back { get; set; } = "";
    public bool fought { get; set; }
    public bool rally { get; set; }
    public List<string> heroes { get; set; } = [];
    /// <summary>The leader's march, when this squad joined an ally's rally.</summary>
    public string rallyOf { get; set; } = "";
    /// <summary>A rally's other squads: { members: [name, power, joinAtUtc, castle x/y, heroes] }.</summary>
    public string joinedJson { get; set; } = "";
}

sealed class WorldMarchEventDto
{
    public string kind { get; set; } = "";
    public string marchId { get; set; } = "";
    public string targetId { get; set; } = "";
    public int squad { get; set; }
    public WorldCastleFightDto? castleFight { get; set; }
    public WorldPveFightDto? pveFight { get; set; }
    public WorldBuildingFightDto? buildingFight { get; set; }
    public WorldRallyFightDto? rallyFight { get; set; }
}