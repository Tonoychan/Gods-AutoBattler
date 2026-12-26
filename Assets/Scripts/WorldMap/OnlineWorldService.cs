#nullable enable annotations   // its replies use T? for "no answer"
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Online World Map: local map state + server marches/fights when <see cref="WorldOnlinePolicy.UseAuthoritativeWorld"/>.
/// </summary>
public sealed class OnlineWorldService : IWorldService
{
    readonly LocalWorldService local = new LocalWorldService();
    readonly HashSet<string> resolvedServerFights = new HashSet<string>();
    bool requestServerPoll;

    public WorldShardInfo Shard { get; private set; }
    public DateTime? LastShardFetchUtc { get; private set; }

    bool UseServerMarches => WorldOnlinePolicy.UseAuthoritativeWorld;

    public WorldState State => local.State;
    public MapCastle Player => local.Player;
    public MapCastle Castle(string id) => local.Castle(id);
    public MapSite Site(string id) => local.Site(id);
    public int MarchSlots => local.MarchSlots;
    public Squad Squad(int index) => local.Squad(index);
    public void SaveSquad(int index, PlayerLineup lineup)
    {
        local.SaveSquad(index, lineup);
        if (index == WorldRules.CastleDefence && UseServerMarches) _ = PushCastleProfileAsync();
        // a placed building lineup is a copy on the server: send the edit there too
        if (index == WorldRules.BuildingDefence && UseServerMarches && local.DefendingAt != "") _ = DefendBuildingAsync(local.DefendingAt);
    }

    /// <summary>Sends the castle's name, face, alliance tag, power and defence lineup to the server (others see and attack it).</summary>
    public Task<string> PushCastleProfileAsync()
    {
        return WorldServer.PushCastleProfileAsync(new WorldServer.CastleProfileWire
        {
            name = string.IsNullOrWhiteSpace(PlayerProfile.Name) ? "Player" : PlayerProfile.Name,
            avatar = PlayerAvatar.Current()?.name ?? "",
            tag = Alliance.Service.Mine?.tag ?? "",
            power = PlayerPower.Total(),
            card = PlayerCardInfo.Mine(),
            defence = local.Squad(WorldRules.CastleDefence).team
                .Select(e => new WorldServer.CastleDefenceWire { hero = e.hero, equipped = e.equipped, x = e.cell.x, y = e.cell.y }).ToArray(),
        });
    }
    /// <summary>A fighter's power from what it fought with, on the game's scale (PlayerPower): HP, the weighted stats, its skills.</summary>
    public static int ReportPower(MatchUnit u)
    {
        int p = u.hp + PlayerPower.HeroStatWeight * (u.attack + u.defense + u.speed + u.armour + u.intelligence + u.luck);
        if (!string.IsNullOrEmpty(u.unique)) p += PlayerPower.SkillPerLevel * (Mathf.Max(1, u.uniqueLevel) - 1);
        for (int i = 0; i < u.skills.Length; i++)
            if (!string.IsNullOrEmpty(u.skills[i])) p += PlayerPower.SkillPower(i < u.skillLevels.Length ? u.skillLevels[i] : 1);
        return p;
    }

    /// <summary>A server message becomes a System mail; one about an attack on the player a battle report with its replay.</summary>
    static async Task Notice(WorldServer.WorldNoticeWire n)
    {
        var r = string.IsNullOrEmpty(n.replayId) ? null : await Replays.Load(n.replayId);
        if (r == null) { PlayerMail.Send(MailKind.System, n.title, n.body, "World Map"); return; }
        static ReportSide Side(string name, List<MatchUnit> team, List<int> hp) => new ReportSide
        {
            name = name, power = team.Sum(ReportPower),   // the report shows both sides' power (user)
            heroes = team.Select((u, i) => new ReportHero { hero = u.hero, level = u.level, fell = i < hp.Count && hp[i] <= 0 }).ToList(),
        };
        bool lost = r.outcome == "LeftWon";
        // the server writes "Lost: 3,000 coins, 5,000 food."
        var took = System.Text.RegularExpressions.Regex.Matches(n.body ?? "", @"(\d[\d,.]*) (coins|food|wood|stone)")
            .Cast<System.Text.RegularExpressions.Match>().Select(x => $"-{x.Groups[1].Value} {(x.Groups[2].Value == "coins" ? "coins" : char.ToUpper(x.Groups[2].Value[0]) + x.Groups[2].Value.Substring(1))}");
        PlayerMail.SendReport(n.title, new MailReport
        {
            delta = lost ? string.Join(", ", took) : n.title.EndsWith("defence held") ? $"+{WorldRules.DefencePointsPerHold} defence points" : "",   // else a building's lineup
            mode = "World Map", outcome = r.outcome == "LeftWon" ? MailReport.Outcome.DefenceLost : MailReport.Outcome.DefenceHeld,
            opponent = r.leftName, opponentHero = r.left.Count > 0 ? r.left[0].hero : null, round = r.rounds, maxRounds = r.maxRounds, simulated = true,
            info = n.body, replay = n.replayId, mineRight = true, mine = Side(PlayerProfile.Name, r.right, r.rightHp), theirs = Side(r.leftName, r.left, r.leftHp),
        });
    }

    public List<LineupEntry> Ready(int index) => local.Ready(index);
    public int SquadPower(int index) => local.SquadPower(index);
    public March MarchOf(int squad) => local.MarchOf(squad);

    /// <summary>Other players' marches from the last server tick (not saved).</summary>
    List<March> serverOthers = new List<March>();
    public IEnumerable<March> OtherMarches => local.OtherMarches.Concat(serverOthers);

    public ScoutTrip Scout => local.Scout;
    public void TickScout() => local.TickScout();

    /// <summary>The Hamsa flies on the device; for another player's castle the server sends their real lineup (and tells them).</summary>
    public string StartScout(string targetId)
    {
        var err = local.StartScout(targetId);
        if (err == null) WorldServer.ReportScout();
        if (err == null && UseServerMarches && TreasureHunt.IsSite(targetId)) _ = WorldServer.ScoutDigAsync(targetId);   // LocalWorldService.TickScout asks what it saw
        if (err == null && UseServerMarches && targetId.StartsWith("u:", StringComparison.Ordinal)) _ = FetchScout(targetId);
        return err;
    }

    async Task FetchScout(string targetId)
    {
        var reply = await WorldServer.ScoutAsync(targetId);
        if (reply != null) local.ApplyServerScout(targetId, reply);
    }
    public long DownUntil(string hero) => local.DownUntil(hero);
    public List<CustomBattle.Unit> Enemies(MapSite site) => local.Enemies(site);
    public int Honor => local.Honor;
    public int DefencePoints => local.DefencePoints;
    public List<LineupEntry> Defence() => local.Defence();
    public bool IsAlly(MapCastle c) => local.IsAlly(c);
    public List<CustomBattle.Unit> CastleTeam(MapCastle c) => local.CastleTeam(c);
    public List<BuildingDefender> Defenders(MapSite building) => local.Defenders(building);
    public string DefendBuilding(string siteId) => UseServerMarches ? "Please wait" : local.DefendBuilding(siteId);
    public async Task<string> DefendBuildingAsync(string siteId)
    {
        if (!UseServerMarches) return local.DefendBuilding(siteId);
        var team = local.Squad(WorldRules.BuildingDefence).team;
        if (team.Count == 0) return "EMPTY";
        var (res, err) = await WorldServer.BuildingDefendAsync(siteId,
            team.Select(e => new WorldServer.CastleDefenceWire { hero = e.hero, equipped = e.equipped, x = e.cell.x, y = e.cell.y }).ToArray(), Pvp.LineupPower(team));
        if (res == null) return BuildingError(err);
        var old = local.Site(local.DefendingAt);
        if (old != null && old.id != siteId) old.defenders.RemoveAll(d => d.isPlayer);
        local.ApplyServerDefenders(local.Site(siteId), res.defenders);
        local.Save();
        return null;
    }
    public bool CanRemove(MapSite building, int index) => local.CanRemove(building, index);
    public string RemoveDefender(string siteId, int index) => UseServerMarches ? "Please wait" : local.RemoveDefender(siteId, index);
    public async Task<string> RemoveDefenderAsync(string siteId, int index)
    {
        if (!UseServerMarches) return local.RemoveDefender(siteId, index);
        var b = local.Site(siteId);
        if (!local.CanRemove(b, index)) return "You can't remove that lineup";
        var (res, err) = await WorldServer.BuildingRemoveAsync(siteId, index);
        if (res == null) return BuildingError(err);
        local.ApplyServerDefenders(b, res.defenders);
        local.Save();
        return null;
    }

    static string BuildingError(string err) => err switch
    {
        "empty" => "EMPTY",
        "not_your_alliance" => "Only your alliance's buildings can be defended",
        "locked" => "It's under attack. Wait for the lock to end",
        "old_locked" => "Your lineup is in a locked fight at another building",
        "full" => "All 5 slots are taken",
        "hero_not_owned" or "skill_not_owned" => "The server doesn't have those heroes or skills yet. Try again in a moment",
        _ => "The server said no (" + err + ")",
    };
    public string CancelRally(int squad) => UseServerMarches ? "Please wait" : local.CancelRally(squad);
    public async Task<string> CancelRallyAsync(int squad)
    {
        var m = local.MarchOf(squad);
        if (!UseServerMarches || m == null || string.IsNullOrEmpty(m.marchId)) return local.CancelRally(squad);
        var err = await WorldServer.CancelRallyAsync(m.marchId);
        requestServerPoll = true;
        if (err != null) return err == "rally_set_off" ? LocalWorldService.RallySetOff : err == "offline" ? "The server didn't answer. Try again in a moment." : "There is no rally to call off";
        local.State.marches.RemoveAll(x => x.marchId == m.marchId);
        local.Save();
        return null;
    }
    public string DefendingAt => local.DefendingAt;
    public void Refresh() => local.Refresh();
    public string Buy(int index, List<RewardItem> got) => UseServerMarches ? "Please wait" : local.Buy(index, got);
    public async Task<string> BuyAsync(int index, List<RewardItem> got)
    {
        if (!UseServerMarches) return local.Buy(index, got);
        var (res, err) = await WorldServer.ShopBuyAsync(index);
        if (res == null) return ShopError(err);
        var me = local.Player;
        if (!string.IsNullOrEmpty(res.shieldUntilUtc)) me.shieldUntil = WorldMarchMapper.Ticks(res.shieldUntilUtc);
        if (res.shards > 0)
        {
            var hero = GameCatalog.Instance.Hero(res.heroId);
            if (hero != null) got.Add(RewardItem.HeroShards(hero, res.shards));
            _ = SaveSync.SyncHeroesAsync();
        }
        if (res.coins > 0) got.Add(RewardItem.Coins(res.coins));
        _ = SaveSync.SyncWalletAsync();
        local.SyncCastleStatsFromServer(res.honor, local.DefencePoints);
        local.Save();
        return null;
    }

    static string ShopError(string err) => err switch
    {
        "not_enough_honor" => "Not enough Honor. Beat Player-Castles to earn it",
        "not_enough_gems" => "Not enough gems",
        "no_heroes" => "You don't own any heroes yet",
        "squads_out" => "Bring every squad home first (rallies too)",
        "none_down" => "No heroes are down",
        "use_teleport" => "Pick a spot on the map first",
        "edge" or "near_castle" or "near_site" => "That spot is taken",
        _ => "The server said no (" + err + ")",
    };
    public string CanTeleport() => local.CanTeleport();
    public string CanPlace(int x, int y) => local.CanPlace(x, y);
    public string TeleportTo(int x, int y, int index) => UseServerMarches ? "Please wait" : local.TeleportTo(x, y, index);
    public async Task<string> TeleportToAsync(int x, int y, int index)
    {
        if (!UseServerMarches) return local.TeleportTo(x, y, index);
        var why = local.CanTeleport() ?? local.CanPlace(x, y);
        if (why != null) return why;
        var err = await WorldServer.TeleportAsync(x, y, index);
        if (err != null) return ShopError(err);
        var me = local.Player;
        me.x = x; me.y = y;
        local.Save();
        _ = RefreshShardAsync(); // honor and gems were spent on the server
        _ = SaveSync.SyncWalletAsync();
        return null;
    }
    public void Burn() => local.Burn();
    public int DouseCost() => local.DouseCost();
    public string Douse()
    {
        var err = local.Douse();
        if (err == null && UseServerMarches) _ = WorldServer.DouseAsync();   // others see the fire go out
        return err;
    }
    public int HealCost() => local.HealCost();
    public string HealAll() => UseServerMarches ? "Please wait" : local.HealAll();
    public async Task<string> HealAllAsync()
    {
        if (!UseServerMarches) return local.HealAll();
        var err = await WorldServer.HealAsync();
        if (err != null) return ShopError(err);
        local.State.down.Clear();
        local.Save();
        _ = SaveSync.SyncWalletAsync();
        return null;
    }

    public int HealCost(string hero) => local.HealCost(hero);
    public string HealHero(string hero) => UseServerMarches ? "Please wait" : local.HealHero(hero);
    public async Task<string> HealHeroAsync(string hero)
    {
        if (!UseServerMarches) return local.HealHero(hero);
        var err = await WorldServer.HealAsync(hero);
        if (err != null) return ShopError(err);
        local.State.down.RemoveAll(d => d.hero == hero);
        local.Save();
        _ = SaveSync.SyncWalletAsync();
        return null;
    }

    public string StartMarch(int squad, string siteId) => UseServerMarches ? "Please wait" : StartMarchAsync(squad, siteId).Result;
    public Task<string> StartMarchAsync(int squad, string siteId) => StartMarchAsync(squad, siteId, "");

    public async Task<string> OrderAsync(int squad, string targetId)
    {
        var m = local.MarchOf(squad);
        if (!UseServerMarches || m == null || string.IsNullOrEmpty(m.marchId)) return local.Order(squad, targetId);
        if (!string.IsNullOrEmpty(targetId) && local.ValidateOrderTarget(targetId) is { } no) return no;
        var (wire, err) = await WorldServer.MarchOrderAsync(m.marchId, targetId);
        requestServerPoll = true;
        if (wire == null) return err == "offline" ? "The server didn't answer. Try again in a moment." : MapServerMarchError(err);
        local.State.marches.RemoveAll(x => x.marchId == m.marchId);
        local.State.marches.Add(WorldMarchMapper.ToMarch(wire));
        local.Save();
        return null;
    }
    public Task<string> JoinRallyAsync(int squad, March rally) =>
        UseServerMarches ? StartMarchAsync(squad, rally.target, rally.marchId) : Task.FromResult("The World Map server can't be reached");

    /// <summary>rallyOf: the ally's rally the squad joins, "" for a march of its own.</summary>
    async Task<string> StartMarchAsync(int squad, string siteId, string rallyOf)
    {
        var gate = local.ValidateMarchStart(squad, siteId);
        if (gate != null) return gate;

        if (!UseServerMarches)
        {
            if (WorldOnlinePolicy.RequireServerForMarches)
                return "World server is offline";
            return local.StartMarch(squad, siteId);
        }

        var me = Player;
        var castle = Castle(siteId);
        var site = Site(siteId);
        bool camp = World.TryTile(siteId, out var tile);
        int toX = camp ? tile.x : castle != null ? castle.x : site.x;
        int toY = camp ? tile.y : castle != null ? castle.y : site.y;
        bool rally = site != null && site.NeedsRally;
        var ready = Ready(squad);

        var body = new WorldServer.WorldMarchStartBody
        {
            squad = squad,
            targetId = siteId,
            fromX = me.x,
            fromY = me.y,
            toX = toX,
            toY = toY,
            townHallLevel = PlayerBuildings.Current.Level(Buildings.TownHall),
            squadPower = SquadPower(squad),
            accountPower = PlayerPower.Total(),
            allianceTag = local.Player.tag ?? "",
            joinedJson = rally && rallyOf == "" ? local.BuildRallyJoinedJson(siteId) : "",
            rallyOf = rallyOf,
            rally = rally,
            heroes = ready.Select(e => e.hero).ToArray(),
            heroesLoadout = SquadLoadoutWrap.Json(ready),
        };
        var (wire, err) = await WorldServer.StartMarchAsync(body);
        if (wire == null)
        {
            if (err == "not_signed_in" && rallyOf == "") return local.StartMarch(squad, siteId);
            return MapServerMarchError(err);
        }

        if (castle != null) me.shieldUntil = 0;
        requestServerPoll = true;
        return null;
    }

    /// <summary>True once after something asked for news now (<see cref="WorldPoller"/> polls); it calls <see cref="ApplyServerTick"/> with the result.</summary>
    public bool ConsumePollRequest()
    {
        if (!requestServerPoll) return false;
        requestServerPoll = false;
        return true;
    }

    public void RequestServerPoll() => requestServerPoll = true;

    /// <summary>Local sim only (bots, respawns). Server marches are applied via <see cref="ApplyServerTick"/>.</summary>
    public List<WorldReport> Tick()
    {
        bool serverMarches = UseServerMarches;
        return local.Tick(simulateMarches: !serverMarches);
    }

    /// <summary>Apply authoritative tick JSON from <c>POST /world/tick</c> (call from a coroutine/async poll, not every visual frame).</summary>
    public List<WorldReport> ApplyServerTick(WorldServer.WorldTickReply? tick)
    {
        var reports = new List<WorldReport>();
        void Report(WorldReport rep, string marchId)
        {
            rep.march = local.State.marches.FirstOrDefault(m => !string.IsNullOrEmpty(marchId) && m.marchId == marchId);
            reports.Add(rep);
        }
        if (!UseServerMarches) return reports;

        if (tick == null)
        {
            SaveSync.MarkServerUnreachable();
            if (!WorldOnlinePolicy.AllowOfflineFallback)
                return reports;
            return local.Tick(simulateMarches: true);
        }

        SaveSync.MarkServerReachable();
        // a squad already home is missing from the answer that brings its fight: keep its march until the fight is
        // reported, or the report doesn't know who fought
        var known = local.State.marches;
        ApplyServerMarches(tick);
        var home = known.Where(m => !string.IsNullOrEmpty(m.marchId) && FightIds(tick).Contains(m.marchId)
                                    && local.State.marches.All(x => x.marchId != m.marchId)).ToList();
        local.State.marches.AddRange(home);
        if (tick.notices != null)
            foreach (var n in tick.notices)
                if (n != null) _ = Notice(n);
        if (tick.notices != null && tick.notices.Length > 0)   // maybe raided: show the fire and what was taken now
        {
            _ = RefreshShardAsync();
            _ = SaveSync.SyncWalletAsync();
        }
        if (tick.castleFights != null)
        {
            foreach (var cf in tick.castleFights)
            {
                if (cf == null) continue;
                Report(local.ApplyServerCastleFight(cf), cf.marchId);
                if (!string.IsNullOrEmpty(cf.marchId)) resolvedServerFights.Add(cf.marchId);
            }
            if (tick.castleFights.Length > 0) _ = SaveSync.SyncWalletAsync();
        }

        if (tick.pveFights != null)
        {
            foreach (var pf in tick.pveFights)
            {
                if (pf == null) continue;
                if (pf.siteKind == DragonFeast.Kind && !pf.noFight)   // no win or loss: it has a page of its own
                {
                    DragonFeast.LastHit = pf;
                    if (!string.IsNullOrEmpty(pf.marchId)) resolvedServerFights.Add(pf.marchId);
                    continue;
                }
                Report(local.ApplyServerPveFight(pf), pf.marchId);
                if (!string.IsNullOrEmpty(pf.marchId)) resolvedServerFights.Add(pf.marchId);
            }
            if (tick.pveFights.Length > 0)
            {
                _ = SaveSync.SyncWalletAsync();
                _ = SaveSync.SyncHeroesAsync();
            }
        }

        if (tick.buildingFights != null)
        {
            foreach (var bf in tick.buildingFights)
            {
                if (bf == null) continue;
                Report(local.ApplyServerBuildingFight(bf), bf.marchId);
                if (!string.IsNullOrEmpty(bf.marchId)) resolvedServerFights.Add(bf.marchId);
            }
            if (tick.buildingFights.Length > 0)
            {
                _ = SaveSync.SyncWalletAsync();
                _ = SaveSync.SyncHeroesAsync();
            }
        }

        if (tick.rallyFights != null)
        {
            foreach (var rf in tick.rallyFights)
            {
                if (rf == null) continue;
                Report(local.ApplyServerRallyFight(rf), rf.marchId);
                if (!string.IsNullOrEmpty(rf.marchId)) resolvedServerFights.Add(rf.marchId);
            }
            if (tick.rallyFights.Length > 0)
            {
                _ = SaveSync.SyncWalletAsync();
                _ = SaveSync.SyncHeroesAsync();
            }
        }
        if (tick.pveFights != null && tick.pveFights.Any(f => f != null && f.siteKind == Caravans.Kind && !string.IsNullOrEmpty(f.marchId))) _ = RefreshShardAsync();   // a raid gives Honor
        Caravans.Apply(tick.caravans, local.State);   // after the fights: a report still needs the caravan it was about
        Siege.Apply(tick.siege);
        DragonFeast.Apply(tick.dragon);
        Invasion.Apply(tick.invasion);   // after the fights: their reports still need the camps they cleared
        if (home.Count > 0) { local.State.marches.RemoveAll(home.Contains); local.Save(); }
        foreach (var m in local.State.marches)
        {
            if (!m.fought || string.IsNullOrEmpty(m.marchId) || resolvedServerFights.Contains(m.marchId)) continue;
            if (World.TryTile(m.target, out _)) continue;   // camping: nothing to fight
            if (WorldOnlinePolicy.WantsServerWorld && WorldFightTargets.IsServerResolved(m.target)) continue;
            reports.Add(local.ResolveMarchFight(m));
            resolvedServerFights.Add(m.marchId);
        }
        return reports;
    }

    static IEnumerable<string> FightIds(WorldServer.WorldTickReply t) =>
        (t.castleFights ?? Array.Empty<WorldServer.WorldCastleFightWire>()).Where(f => f != null).Select(f => f.marchId)
        .Concat((t.pveFights ?? Array.Empty<WorldServer.WorldPveFightWire>()).Where(f => f != null).Select(f => f.marchId))
        .Concat((t.buildingFights ?? Array.Empty<WorldServer.WorldBuildingFightWire>()).Where(f => f != null).Select(f => f.marchId))
        .Concat((t.rallyFights ?? Array.Empty<WorldServer.WorldRallyFightWire>()).Where(f => f != null).Select(f => f.marchId));

    public void PullMarchesFromServer() => requestServerPoll = true;

    void ApplyServerMarches(WorldServer.WorldTickReply tick)
    {
        if (tick?.others != null)
            serverOthers = tick.others.Where(o => o?.march != null).Select(o =>
            {
                var m = WorldMarchMapper.ToMarch(o.march);
                if (m == null) return null;
                m.owner = o.owner; m.ownerTag = o.ownerTag ?? ""; m.hostile = o.hostile;
                m.fought = true;   // their fight is resolved on their side; here it only shows for a moment at arrival
                return m;
            }).Where(m => m != null).ToList();
        if (tick?.marches == null) return;
        var list = new List<March>();
        foreach (var w in tick.marches)
        {
            var m = WorldMarchMapper.ToMarch(w);
            if (m != null) list.Add(m);
        }
        local.ReplaceMarches(list);
        var live = new HashSet<string>(list.Where(m => !string.IsNullOrEmpty(m.marchId)).Select(m => m.marchId));
        resolvedServerFights.RemoveWhere(id => !live.Contains(id));
    }

    static string MapServerMarchError(string code) => code switch
    {
        "not_camping" => "That squad isn't camping any more",
        "no_march" => "That squad is home already",
        "march_slot_locked" => "That march slot is locked",
        "squad_busy" => "That squad is already marching",
        "no_march_slots" => "No free march slots",
        "empty_squad" => "Every hero in this squad is down",
        "hero_down" => "A hero in this squad is down",
        "hero_busy" => "A hero in this squad is already marching",
        "invalid_target" => "Nothing there",
        "rally_gone" => "That rally isn't gathering any more",
        "rally_full" => $"That rally is full: {RallyRules.MaxSquads} squads",
        "already_rallying" => "You already have a rally going",
        "invasion_elsewhere" => "You took part in the invasion with another alliance this week. You can only go on with it there",
        "dragon_gone" => "The dragon is gone before your squad could be there",
        "dragon_no_attacks" => "You have no attacks left",
        "depot_limit" => $"You have {Caravans.PerDay} won depot raids a day, and squads on their way count",
        "caravan_gone" => "The caravan is home before your squad could be there",
        "caravan_guarded" => "That caravan already has a guard",
        "caravan_ally" => "You can't raid your own alliance",
        "dig_limit" => "You have no digs left today",
        "camp_needs_rally" => "A big camp takes a rally",
        "camp_no_rally" => "One squad is enough for a small camp",
        "not_same_alliance" => "Only members of its alliance can join",
        _ => "Could not start march on the server",
    };

    /// <summary>Polls <c>GET /world/shard</c> when signed in.</summary>
    public async Task<bool> RefreshShardAsync()
    {
        var reply = await WorldServer.GetWorldShardAsync();
        if (reply == null)
        {
            Shard = new WorldShardInfo { online = false };
            LastShardFetchUtc = null;
            SaveSync.MarkServerUnreachable();
            return false;
        }
        SaveSync.MarkServerReachable();
        var c = reply.castle;
        Shard = new WorldShardInfo
        {
            shardId = reply.shardId,
            kingdom = reply.kingdom,
            serverTimeUtc = reply.serverTime,
            playerId = reply.playerId,
            online = reply.online,
            castle = new WorldShardCastleSummary
            {
                honor = c?.honor ?? 0,
                defencePoints = c?.defencePoints ?? 0,
                x = c?.x ?? -1,
                y = c?.y ?? -1,
            },
        };
        LastShardFetchUtc = DateTime.UtcNow;
        if (UseServerMarches)
        {
            local.SyncCastleStatsFromServer(Shard.castle.honor, Shard.castle.defencePoints);
            // the server decides who is down, the castle shield and its latest hits (it burns)
            local.Player.shieldUntil = WorldMarchMapper.Ticks(reply.castle?.shieldUntilUtc);
            // merged: bots attack on the device, the server doesn't know those hits
            local.Player.hits = local.Player.hits.Union(WorldMarchMapper.Hits(reply.castle?.hitsJson)).ToList();
            long doused = WorldMarchMapper.Ticks(reply.castle?.dousedUtc);
            if (local.Player.BurnLeft(DateTime.UtcNow.Ticks) == 0 && local.Player.doused > doused) _ = WorldServer.DouseAsync();   // put out while offline
            local.Player.doused = Math.Max(local.Player.doused, doused);
            local.State.down = (reply.down ?? Array.Empty<WorldServer.DownHeroWire>())
                .Select(d => new DownHero { hero = d.hero, until = WorldMarchMapper.Ticks(d.untilUtc) }).ToList();
            local.Save();
        }
        if (UseServerMarches)
        {
            await PushCastleProfileAsync();
            var map = await WorldServer.GetWorldMapAsync();
            if (map != null) ApplyServerMap(map);
            PullMarchesFromServer();
        }
        return true;
    }

    /// <summary>The server owns the map: replace the device's castles and sites with the shard's (local-only extras such as
    /// building garrison teams and castle avatars are kept by id).</summary>
    void ApplyServerMap(WorldServer.WorldMapReply map)
    {
        var st = local.State;
        var me = local.Player;
        if (Shard.castle.x >= 0) { me.x = Shard.castle.x; me.y = Shard.castle.y; }

        var oldCastles = st.castles.Where(c => !c.isPlayer).ToDictionary(c => c.id);
        var heroes = GameCatalog.Instance != null ? GameCatalog.Instance.heroes.Where(h => h != null).Select(h => h.name).ToList() : new List<string>();
        st.castles = new List<MapCastle> { me };
        foreach (var w in map.castles ?? Array.Empty<WorldServer.CastleSyncEntry>())
        {
            var c = oldCastles.TryGetValue(w.id, out var had) ? had : new MapCastle { id = w.id };
            c.name = w.name; c.tag = w.tag ?? ""; c.power = w.power; c.x = w.x; c.y = w.y;
            c.shieldUntil = WorldMarchMapper.Ticks(w.shieldUntilUtc);
            c.hits = WorldMarchMapper.Hits(w.hitsJson);
            c.doused = WorldMarchMapper.Ticks(w.dousedUtc);
            c.honor = w.honor;
            c.cardJson = w.cardJson ?? "";
            if (!string.IsNullOrEmpty(w.avatar)) c.avatar = w.avatar;
            if (string.IsNullOrEmpty(c.avatar) && heroes.Count > 0) c.avatar = heroes[(w.id.GetHashCode() & 0x7fffffff) % heroes.Count];
            st.castles.Add(c);
        }

        var oldSites = st.sites.ToDictionary(x => x.id);
        MapSite Keep(string id, SiteKind kind) =>
            oldSites.TryGetValue(id, out var had) && had.kind == kind ? had : new MapSite { id = id, kind = kind };
        st.sites = new List<MapSite>();
        foreach (var w in map.sites ?? Array.Empty<WorldServer.SiteSyncEntry>())
        {
            var x = Keep(w.id, w.kind == 0 ? SiteKind.Beast : SiteKind.CoinPoint);
            x.name = w.name; x.level = w.level; x.x = w.x; x.y = w.y; x.look = w.look; x.spawn = w.spawn;
            x.respawnAt = WorldMarchMapper.Ticks(w.respawnUntilUtc);
            st.sites.Add(x);
        }
        foreach (var w in map.buildings ?? Array.Empty<WorldServer.BuildingSyncEntry>())
        {
            var x = Keep(w.id, SiteKind.Building);
            x.name = w.name; x.size = (BuildingSize)w.size; x.x = w.x; x.y = w.y; x.level = 10 + 10 * w.size;
            x.owner = w.ownerTag ?? ""; x.attacker = w.attackerTag ?? ""; x.playerBeat = w.playerBeat;
            x.shieldUntil = WorldMarchMapper.Ticks(w.shieldUntilUtc);
            x.lockUntil = WorldMarchMapper.Ticks(w.lockUntilUtc);
            // the server's lineups; an untouched building keeps the local garrison preview (the server makes its garrison on the first hit)
            var defs = string.IsNullOrEmpty(w.defendersJson) ? null : JsonUtility.FromJson<WorldServer.BuildingDefendersReply>(w.defendersJson)?.defenders;
            if (x.owner != "" || (defs != null && defs.Length > 0)) local.ApplyServerDefenders(x, defs);
            st.sites.Add(x);
        }
        foreach (var w in map.bosses ?? Array.Empty<WorldServer.BossSyncEntry>())
        {
            var x = Keep(w.id, SiteKind.Boss);
            x.name = w.name; x.level = w.level; x.x = w.x; x.y = w.y; x.look = BeastTypes.BossOf(w.name).look; x.spawn = w.spawn;
            x.hp = w.hp; x.maxHp = w.maxHp;
            x.leaveAt = WorldMarchMapper.Ticks(w.leaveUntilUtc);
            x.respawnAt = WorldMarchMapper.Ticks(w.respawnUntilUtc);
            st.sites.Add(x);
        }
        local.Save();
    }
}

[Serializable]
public struct WorldShardInfo
{
    public string shardId;
    public string kingdom;
    public string serverTimeUtc;
    public string playerId;
    public bool online;
    public WorldShardCastleSummary castle;
}

[Serializable]
public struct WorldShardCastleSummary
{
    public int honor;
    public int defencePoints;
    public int x;
    public int y;
}

[Serializable]
sealed class SquadLoadoutWrap
{
    public SquadHeroLoadoutEntry[] entries;

    /// <summary>A team as the server reads it: who, where, with which skills.</summary>
    public static string Json(IEnumerable<LineupEntry> team) => JsonUtility.ToJson(new SquadLoadoutWrap
    {
        entries = team.Select(e => new SquadHeroLoadoutEntry { hero = e.hero, x = e.cell.x, y = e.cell.y, equipped = e.equipped ?? new string[SkillLoadout.EquipSlotCount] }).ToArray(),
    });

    /// <summary>A team the server keeps (Json's form), back as lineup entries; null when there is none.</summary>
    public static List<LineupEntry> Team(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        var w = JsonUtility.FromJson<SquadLoadoutWrap>(json);
        return w?.entries?.Where(e => !string.IsNullOrEmpty(e.hero))
            .Select(e => new LineupEntry { hero = e.hero, cell = new Vector2Int(e.x, e.y), equipped = e.equipped ?? new string[SkillLoadout.EquipSlotCount] }).ToList();
    }
}

[Serializable]
sealed class SquadHeroLoadoutEntry
{
    public string hero;
    public string[] equipped;
    public int x, y;   // its place in the formation
}