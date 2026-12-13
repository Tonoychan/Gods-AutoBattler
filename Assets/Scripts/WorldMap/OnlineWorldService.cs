using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Step 5.1: same offline map rules as <see cref="LocalWorldService"/>, plus shard metadata from the world server.
/// Authoritative marches and map state land in later step-5 slices.
/// </summary>
public sealed class OnlineWorldService : IWorldService
{
    readonly LocalWorldService local = new LocalWorldService();

    public WorldShardInfo Shard { get; private set; }
    public DateTime? LastShardFetchUtc { get; private set; }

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
    public string StartMarch(int squad, string siteId) => local.StartMarch(squad, siteId);
    public List<WorldReport> Tick() => local.Tick();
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

    /// <summary>Polls <c>GET /world/shard</c> when signed in. Map play stays local until step 5.3+.</summary>
    public async Task<bool> RefreshShardAsync()
    {
        var reply = await WorldServer.GetWorldShardAsync();
        if (reply == null)
        {
            Shard = new WorldShardInfo { online = false };
            LastShardFetchUtc = null;
            return false;
        }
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
        return true;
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