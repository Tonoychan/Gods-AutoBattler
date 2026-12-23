using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>The Asura Invasion on the map: tents and the Demon Lord while they stand, their card, and the banner with the alliance's progress.</summary>
public partial class WorldMapController
{
    readonly Dictionary<string, (Transform root, TMP_Text label, float width)> camps = new Dictionary<string, (Transform, TMP_Text, float)>();

    /// <summary>Puts up new camps and dig sites and takes cleared ones away, once the squads there have stopped fighting.</summary>
    void SyncCamps(long now)
    {
        foreach (var s in Invasion.Camps)
        {
            if (!camps.TryGetValue(s.id, out var c))
            {
                float width = s.camp.lord ? 3f : s.camp.rally ? 2.6f : 1.8f;
                var root = s.camp.lord ? AddCreature(s, "Lord_", "", 1.9f) : Place("Camp", Resources.Load<Sprite>(s.camp.rally ? "Map/CampBig" : "Map/CampSmall"), s.x, s.y, width, "", s.camp.rally ? Hostile : Other);
                camps[s.id] = c = (root, root.GetComponentInChildren<TMP_Text>(), width);
                var site = s;
                tappables.Add((() => new Vector2(site.x, site.y), s.camp.rally ? 1.6f : 1.2f, () => OpenCamp(site), site));
            }
            c.label.text = Invasion.Label(s) + (s.camp.rally ? $"\n<size=80%>HP {Mathf.CeilToInt(100f * s.hp / Math.Max(1, s.maxHp))}%</size>" : "");
        }
        SyncDigs(now);
        SyncDragon();
        if (camps.Count == Invasion.Camps.Count + TreasureHunt.Sites.Count + (DragonFeast.Site != null ? 1 : 0)) return;
        long fight = TimeSpan.FromSeconds(FightSec).Ticks;
        var marches = Enumerable.Range(0, WorldRules.MaxSquads).Select(World.Service.MarchOf).Where(m => m != null).Concat(World.Service.OtherMarches).ToList();
        foreach (string id in camps.Keys.Where(k => World.Service.Site(k) == null).ToList())
        {
            if (marches.Any(m => m.target == id && now >= m.arrive && now < m.arrive + fight)) continue;
            Destroy(camps[id].root.gameObject);
            camps.Remove(id);
            creatures.Remove(id);
            siteObjects.Remove(id);
            tappables.RemoveAll(t => t.site != null && t.site.id == id);
            if (openSite != null && openSite.id == id) hud.HideCard();
        }
    }

    void TickInvasion()
    {
        var w = Invasion.Now;
        if (hud.Invasion == null) return;
        hud.Invasion.gameObject.SetActive(w != null);
        if (w == null) return;
        DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);
        hud.Invasion.Show(w, Invasion.Running ? LiveEvents.Left(Utc(w.late ? w.endsUtc : w.lordUtc)) : LiveEvents.Left(Utc(w.startsUtc)), Invasion.Camps.Any(c => c.camp.lord));
    }

    void OpenCamp(MapSite s) { Select(s.x, s.y, s.camp.rally ? 3f : 2.2f); hud.ShowSiteCard(CampData(s)); }

    /// <summary>A place that is on the map now: its card (the rally pill, a chat link).</summary>
    void OpenSite(MapSite s) { if (s == DragonFeast.Site) OpenDragon(); else if (s.kind == SiteKind.Camp) OpenCamp(s); else if (s.kind == SiteKind.Dig) OpenDig(s); else if (Caravans.Find(s.id) is { } c) OpenCaravan(c); else OpenBoss(s); }

    SiteCardView.Data CampData(MapSite s)
    {
        openSite = s;
        var w = World.Service;
        long now = DateTime.UtcNow.Ticks;
        var def = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(s.look) : null;
        string label = Invasion.Label(s), place = $"X {s.x} · Y {s.y}", shareText = $"{label} · {place}";
        var d = new SiteCardView.Data
        {
            picture = def != null ? def.PreviewSprite : null, name = s.camp.lord && def != null ? def.displayName : s.name, coords = place, kind = "Asura Invasion", kindColor = new Color(0.42f, 0.16f, 0.36f), level = s.camp.lord ? "Demon Lord" : $"Lv {s.level}",
            power = LocalWorldService.EnemyPower(w.Enemies(s)),
            rewardsLabel = s.camp.rally ? $"EVERYONE IN THE RALLY THAT CLEARS IT: +{s.camp.points} POINTS" : $"CLEARED: +{s.camp.points} POINTS FOR YOU AND YOUR ALLIANCE",
            rewards = new List<SiteCardView.Reward> { new SiteCardView.Reward { kind = RewardKind.XpScroll, amount = (s.level * WorldRules.BeastXpPerLevel).ToString("N0"), tag = "each" } },
            shareGlobal = () => { GameChat.SendWorld(shareText); hud.Toast("Shared in Global chat"); },
            shareAlliance = () => { Alliance.Service.SendChat(shareText); hud.Toast("Shared in Alliance chat"); },
            scout = () => StartScout(s.id), scoutBusy = ScoutBusy(now),
        };
        if (!s.camp.rally) { d.actionLabel = "Attack"; d.action = () => OpenSquads(s.id, label); return d; }
        d.hp = s.maxHp > 0 ? (float)s.hp / s.maxHp : 0f;
        d.hpText = BossHpLine(s, now);
        RallyAction(ref d, s, label, now);
        return d;
    }

    /// <summary>The button of a card only a rally may go to: the player's own rally there, an ally's to join, or a new one.</summary>
    void RallyAction(ref SiteCardView.Data d, MapSite s, string label, long now)
    {
        var mine = World.Service.State.marches.FirstOrDefault(m => m.rally && !m.fought && m.target == s.id);
        if (mine == null && AllyRally(s.id, now) is March ally) { d.actionLabel = "Join rally"; d.action = () => OpenJoin(ally); }
        else if (mine == null) { d.actionLabel = "Rally"; d.action = () => OpenSquads(s.id, label); }
        else
        {
            string progress = now < mine.start ? $"Your rally: {1 + mine.joined.Count(j => j.joinAt <= now)} squads, sets off in {Clock(mine.start - now)}"
                : $"Your rally arrives in {Clock(mine.arrive - now)}";
            d.actionLabel = "Rally out";
            d.action = () => hud.Toast(progress);
        }
    }
}
