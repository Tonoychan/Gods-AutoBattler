using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Scouting: the player's one Hamsa flies to a castle, beast, boss, resource point or Neutral-Building (5x march speed), notes what
/// defends it when it arrives, and its report lands in Mail when it is home. Free; one Hamsa out at a time.
/// </summary>
public partial class LocalWorldService
{
    public ScoutTrip Scout => s.scout;

    public string StartScout(string targetId)
    {
        if (s.scout.Out) return "Your Hamsa is out. It scouts one place at a time.";
        var me = Player;
        var castle = Castle(targetId);
        var site = castle == null ? Site(targetId) : null;
        if (castle == null && site == null) return "There is nothing there to scout.";
        if (castle != null && castle.isPlayer) return "That is your own castle.";
        int tx = castle != null ? castle.x : site.x, ty = castle != null ? castle.y : site.y;
        long now = Now;
        long trip = TimeSpan.FromSeconds(Mathf.Clamp(Vector2.Distance(new Vector2(me.x, me.y), new Vector2(tx, ty)) * WorldRules.SecondsPerTile,
            3f, WorldRules.MaxTripSeconds) / WorldRules.ScoutSpeed).Ticks;
        s.scout = new ScoutTrip { target = targetId, fromX = me.x, fromY = me.y, toX = tx, toY = ty, start = now, arrive = now + trip, back = now + 2 * trip };
        Save();
        return null;
    }

    public void TickScout() { if (TickScout(Now)) Save(); }

    /// <summary>The Hamsa notes the target when it arrives and mails the report when it is home. True when something changed.</summary>
    bool TickScout(long now)
    {
        var t = s.scout;
        if (!t.Out) return false;
        if (TreasureHunt.IsSite(t.target) && t.arrive <= now && !(Site(t.target)?.dig?.Known ?? false))
        {
            TreasureHunt.Refresh(1.5f);   // only the server knows what the Hamsa sees there
            if (now < t.back + TimeSpan.FromSeconds(10).Ticks) return false;
        }
        bool changed = false;
        if (!t.report.Has && t.arrive <= now) { t.report = Snapshot(t.target, t.arrive); changed = true; }
        if (t.back <= now)
        {
            PlayerMail.SendScout(t.report);
            s.scout = new ScoutTrip();
            changed = true;
        }
        return changed;
    }

    /// <summary>What defends the target right now, as a scout report.</summary>
    ScoutReport Snapshot(string targetId, long at)
    {
        var rep = new ScoutReport { target = targetId, taken = at };
        var castle = Castle(targetId);
        if (castle != null)
        {
            rep.kind = "Castle";
            rep.name = castle.name;
            rep.tag = castle.tag ?? "";
            rep.x = castle.x; rep.y = castle.y;
            rep.info = "Castle Defence";
            if (!castle.id.StartsWith("u:", StringComparison.Ordinal))   // a real player's loot is known to the server only
            {
                var l = WorldRules.BotLoot(castle.power);
                rep.loot = LootText(l.coins, l.food, l.wood, l.stone);
            }
            rep.lineups.Add(Lineup("Castle Defence", castle.name, false, CastleTeam(castle)));
            return rep;
        }
        var site = Site(targetId);
        if (site == null) { rep.kind = "Gone"; rep.name = "Nothing"; rep.info = "It was gone when the Hamsa got there."; return rep; }
        rep.x = site.x; rep.y = site.y;
        if (site.kind == SiteKind.Building)
        {
            rep.kind = "Building";
            rep.name = site.name;
            rep.tag = site.owner ?? "";
            rep.info = $"{site.size} Neutral-Building" + (site.Locked(at) ? $" · fight ends in {Clock(site.lockUntil - at)} · {Count(site)}" : "");
            var defenders = Defenders(site);
            for (int i = 0; i < defenders.Count; i++)
            {
                var d = defenders[i];
                rep.lineups.Add(Lineup($"Lineup {i + 1}", $"{Side(d.tag)} {d.name}", false, d.team));
            }
            return rep;
        }
        if (site.Gone(at)) { rep.kind = "Gone"; rep.name = site.name; rep.info = "It was gone when the Hamsa got there."; return rep; }
        if (site.kind == SiteKind.Dig)
        {
            if (!site.dig.Known) { rep.kind = "Gone"; rep.name = site.name; rep.info = "Your Hamsa could not see what it is."; return rep; }
            rep.kind = rep.name = site.name;
            rep.info = $"{site.dig.HintName} · {TreasureHunt.Now?.digMinutes ?? 0} minutes of digging";
            if (site.camp != null) rep.lineups.Add(Lineup("Treasure guards", site.name, false, Enemies(site)));
            return rep;
        }
        bool boss = site.NeedsRally;
        rep.kind = site.kind == SiteKind.Camp ? "Demon camp" : boss ? "Rally boss" : site.kind == SiteKind.Beast ? "Beast" : WorldRules.PointName(site);
        rep.name = boss || site.kind == SiteKind.Camp ? Invasion.Label(site) : site.kind == SiteKind.Beast ? $"Lv {site.level} {site.name}" : $"Lv {site.level} {WorldRules.PointName(site)}";
        rep.info = site.kind == SiteKind.Boss ? $"Rally boss · Tier {site.level}" : $"{rep.kind} · Lv {site.level}";
        if (boss)
        {
            rep.hp = site.maxHp > 0 ? (float)site.hp / site.maxHp : 0f;
            rep.hpLine = $"HP {site.hp:N0} / {site.maxHp:N0}";
        }
        rep.lineups.Add(Lineup(rep.kind, site.name, false, Enemies(site)));
        return rep;
    }

    static string LootText(int coins, int food, int wood, int stone) => $"+{coins:N0} coins, +{food:N0} Food, +{wood:N0} Wood, +{stone:N0} Stone";

    static string Clock(long ticks)
    {
        var t = TimeSpan.FromTicks(Math.Max(0, ticks));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }

    static ScoutLineup Lineup(string title, string placedBy, bool beaten, List<CustomBattle.Unit> team)
    {
        var l = new ScoutLineup { title = title, placedBy = placedBy, beaten = beaten };
        foreach (var u in team ?? new List<CustomBattle.Unit>())
            l.units.Add(new ScoutUnit
            {
                hero = u.hero, x = u.cell.x, y = u.cell.y, level = u.level, rarity = u.rarity, skillLevel = u.skillLevel,
                skills = u.skills ?? new string[0], power = EnemyPower(new List<CustomBattle.Unit> { u }),
            });
        l.power = l.units.Sum(x => x.power);
        return l;
    }

    /// <summary>Online: the server's copy of another player's Castle Defence replaces the device's estimate.</summary>
    public void ApplyServerScout(string targetId, WorldServer.WorldScoutReply reply)
    {
        var t = s.scout;
        if (reply?.units == null || t.target != targetId) return;
        var castle = Castle(targetId);
        var l = new ScoutLineup { title = "Castle Defence", placedBy = reply.name };
        foreach (var u in reply.units)
            l.units.Add(new ScoutUnit { hero = u.hero, x = u.column % FormationGrid.Columns, y = u.column / FormationGrid.Columns, level = u.level, rarity = u.rarity, skills = u.skills ?? new string[0], power = u.power });
        l.power = l.units.Sum(x => x.power);
        // shortcut: the server keeps no formation cells for castle defence, so heroes stand front to back by order; store cells server-side to show the real formation
        t.report = new ScoutReport
        {
            target = targetId, kind = "Castle", name = reply.name, tag = reply.tag ?? "", info = "Castle Defence",
            x = castle != null ? castle.x : t.toX, y = castle != null ? castle.y : t.toY, taken = t.arrive,
            loot = reply.loot != null ? LootText(reply.loot.coins, reply.loot.food, reply.loot.wood, reply.loot.stone) : "",
        };
        t.report.lineups.Add(l);
        Save();
    }
}
