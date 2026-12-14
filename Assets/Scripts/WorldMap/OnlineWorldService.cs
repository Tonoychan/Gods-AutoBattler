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
    public void SaveSquad(int index, PlayerLineup lineup) => local.SaveSquad(index, lineup);
    public List<LineupEntry> Ready(int index) => local.Ready(index);
    public int SquadPower(int index) => local.SquadPower(index);
    public March MarchOf(int squad) => local.MarchOf(squad);
    public long DownUntil(string hero) => local.DownUntil(hero);
    public List<CustomBattle.Unit> Enemies(MapSite site) => local.Enemies(site);
    public int Honor => local.Honor;
    public int DefencePoints => local.DefencePoints;
    public List<LineupEntry> Defence() => local.Defence();
    public bool IsAlly(MapCastle c) => local.IsAlly(c);
    public List<CustomBattle.Unit> CastleTeam(MapCastle c) => local.CastleTeam(c);
    public List<BuildingDefender> Defenders(MapSite building) => local.Defenders(building);
    public string DefendBuilding(string siteId) => local.DefendBuilding(siteId);
    public bool CanRemove(MapSite building, int index) => local.CanRemove(building, index);
    public string RemoveDefender(string siteId, int index) => local.RemoveDefender(siteId, index);
    public string DefendingAt => local.DefendingAt;
    public void Refresh() => local.Refresh();
    public string Buy(int index, List<RewardItem> got) => local.Buy(index, got);
    public string CanTeleport() => local.CanTeleport();
    public string CanPlace(int x, int y) => local.CanPlace(x, y);
    public string TeleportTo(int x, int y, int index) => local.TeleportTo(x, y, index);
    public int HealCost() => local.HealCost();
    public string HealAll() => local.HealAll();

    public string StartMarch(int squad, string siteId)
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
        int toX = castle != null ? castle.x : site.x;
        int toY = castle != null ? castle.y : site.y;
        bool rally = site != null && site.kind == SiteKind.Boss;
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
            joinedJson = rally ? local.BuildRallyJoinedJson(siteId) : "",
            rally = rally,
            heroes = ready.Select(e => e.hero).ToArray(),
            heroesLoadout = JsonUtility.ToJson(new SquadLoadoutWrap
            {
                entries = ready.Select(e => new SquadHeroLoadoutEntry
                {
                    hero = e.hero,
                    equipped = e.equipped ?? new string[SkillLoadout.EquipSlotCount],
                }).ToArray(),
            }),
        };
        var (wire, err) = WorldServer.StartMarch(body);
        if (wire == null)
        {
            if (err == "not_signed_in") return local.StartMarch(squad, siteId);
            return MapServerMarchError(err);
        }

        if (castle != null) me.shieldUntil = 0;
        requestServerPoll = true;
        return null;
    }

    /// <summary>WorldMapController should poll the server on a timer; call <see cref="ApplyServerTick"/> with the result.</summary>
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
        if (!UseServerMarches) return reports;

        if (tick == null)
        {
            SaveSync.MarkServerUnreachable();
            if (!WorldOnlinePolicy.AllowOfflineFallback)
                return reports;
            return local.Tick(simulateMarches: true);
        }

        SaveSync.MarkServerReachable();
        ApplyServerMarches(tick);
        if (tick.castleFights != null)
        {
            foreach (var cf in tick.castleFights)
            {
                if (cf == null) continue;
                reports.Add(local.ApplyServerCastleFight(cf));
                if (!string.IsNullOrEmpty(cf.marchId)) resolvedServerFights.Add(cf.marchId);
            }
            if (tick.castleFights.Length > 0) _ = SaveSync.SyncWalletAsync();
        }

        if (tick.pveFights != null)
        {
            foreach (var pf in tick.pveFights)
            {
                if (pf == null) continue;
                reports.Add(local.ApplyServerPveFight(pf));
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
                reports.Add(local.ApplyServerBuildingFight(bf));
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
                reports.Add(local.ApplyServerRallyFight(rf));
                if (!string.IsNullOrEmpty(rf.marchId)) resolvedServerFights.Add(rf.marchId);
            }
            if (tick.rallyFights.Length > 0)
            {
                _ = SaveSync.SyncWalletAsync();
                _ = SaveSync.SyncHeroesAsync();
            }
        }
        foreach (var m in local.State.marches)
        {
            if (!m.fought || string.IsNullOrEmpty(m.marchId) || resolvedServerFights.Contains(m.marchId)) continue;
            if (WorldOnlinePolicy.WantsServerWorld && WorldFightTargets.IsServerResolved(m.target)) continue;
            reports.Add(local.ResolveMarchFight(m));
            resolvedServerFights.Add(m.marchId);
        }
        return reports;
    }

    public void PullMarchesFromServer() => requestServerPoll = true;

    void ApplyServerMarches(WorldServer.WorldTickReply tick)
    {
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
        "march_slot_locked" => "That march slot is locked",
        "squad_busy" => "That squad is already marching",
        "no_march_slots" => "No free march slots",
        "empty_squad" => "Every hero in this squad is down",
        "invalid_target" => "Nothing there",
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
            local.SyncCastleStatsFromServer(Shard.castle.honor, Shard.castle.defencePoints);
        if (UseServerMarches)
        {
            SyncCastlesToServer();
            SyncSitesToServer();
            SyncBuildingsToServer();
            SyncBossesToServer();
            PullMarchesFromServer();
        }
        return true;
    }

    public void SyncCastlesToServer()
    {
        if (!UseServerMarches) return;
        var shard = string.IsNullOrEmpty(Shard.shardId) ? "dev-1" : Shard.shardId;
        var entries = local.State.castles
            .Where(c => !c.isPlayer)
            .Select(c => new WorldServer.CastleSyncEntry
            {
                id = c.id,
                name = c.name,
                power = c.power,
                x = c.x,
                y = c.y,
                tag = c.tag ?? "",
                shieldUntilUtc = c.shieldUntil > 0
                    ? new DateTime(c.shieldUntil, DateTimeKind.Utc).ToString("O")
                    : "",
                hitsJson = "[]",
                isPlayer = false,
            }).ToArray();
        WorldServer.SyncCastles(shard, entries);
    }

    public void SyncSitesToServer()
    {
        if (!UseServerMarches) return;
        var shard = string.IsNullOrEmpty(Shard.shardId) ? "dev-1" : Shard.shardId;
        var entries = local.State.sites
            .Where(s => s.kind == SiteKind.Beast || s.kind == SiteKind.CoinPoint)
            .Select(s => new WorldServer.SiteSyncEntry
            {
                id = s.id,
                kind = s.kind == SiteKind.Beast ? 0 : 1,
                name = s.name ?? "",
                level = s.level,
                x = s.x,
                y = s.y,
                look = s.look ?? "",
                spawn = s.spawn,
                respawnUntilUtc = s.respawnAt > 0
                    ? new DateTime(s.respawnAt, DateTimeKind.Utc).ToString("O")
                    : "",
            }).ToArray();
        WorldServer.SyncSites(shard, entries);
    }

    public void SyncBuildingsToServer()
    {
        if (!UseServerMarches) return;
        var shard = string.IsNullOrEmpty(Shard.shardId) ? "dev-1" : Shard.shardId;
        var entries = local.State.sites
            .Where(s => s.kind == SiteKind.Building)
            .Select(s =>
            {
                local.Defenders(s);
                return new WorldServer.BuildingSyncEntry
                {
                    id = s.id,
                    name = s.name ?? "",
                    size = (int)s.size,
                    x = s.x,
                    y = s.y,
                    ownerTag = s.owner ?? "",
                    shieldUntilUtc = s.shieldUntil > 0
                        ? new DateTime(s.shieldUntil, DateTimeKind.Utc).ToString("O")
                        : "",
                    lockUntilUtc = s.lockUntil > 0
                        ? new DateTime(s.lockUntil, DateTimeKind.Utc).ToString("O")
                        : "",
                    attackerTag = s.attacker ?? "",
                    playerBeat = s.playerBeat,
                    defendersJson = LocalWorldService.SerializeBuildingDefenders(s.defenders),
                };
            }).ToArray();
        WorldServer.SyncBuildings(shard, entries);
    }

    public void SyncBossesToServer()
    {
        if (!UseServerMarches) return;
        var shard = string.IsNullOrEmpty(Shard.shardId) ? "dev-1" : Shard.shardId;
        var entries = local.State.sites
            .Where(s => s.kind == SiteKind.Boss)
            .Select(s => new WorldServer.BossSyncEntry
            {
                id = s.id,
                name = s.name ?? "",
                level = s.level,
                x = s.x,
                y = s.y,
                look = s.look ?? "",
                spawn = s.spawn,
                hp = s.hp,
                maxHp = s.maxHp,
                leaveUntilUtc = s.leaveAt > 0
                    ? new DateTime(s.leaveAt, DateTimeKind.Utc).ToString("O")
                    : "",
                respawnUntilUtc = s.respawnAt > 0
                    ? new DateTime(s.respawnAt, DateTimeKind.Utc).ToString("O")
                    : "",
            }).ToArray();
        WorldServer.SyncBosses(shard, entries);
    }
}

[Serializable]
public struct WorldShardInfo
{
    public string shardId;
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
}

[Serializable]
sealed class SquadHeroLoadoutEntry
{
    public string hero;
    public string[] equipped;
}