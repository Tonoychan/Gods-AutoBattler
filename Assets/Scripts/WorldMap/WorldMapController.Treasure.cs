using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>The Treasure Hunt on the map: dig sites with what the player knows of them, their card, and the banner with today's digs.</summary>
public partial class WorldMapController
{
    static readonly Color RichColor = new Color(0.72f, 0.45f, 0.05f), PoorColor = new Color(0.42f, 0.32f, 0.25f), UnknownColor = new Color(0.17f, 0.3f, 0.55f), GuardedColor = new Color(0.66f, 0.2f, 0.16f);

    /// <summary>What the open card of a dig site shows (<see cref="DigState"/>).</summary>
    string shownDig;
    /// <summary>The site the banner's button went to last.</summary>
    string lastDig;

    /// <summary>Puts up new dig sites; SyncCamps takes the used ones away.</summary>
    void SyncDigs(long now)
    {
        foreach (var s in TreasureHunt.Sites)
        {
            if (!camps.TryGetValue(s.id, out var c))
            {
                var root = Place("Dig", DigSprite(s), s.x, s.y, 1.7f, "", Other);
                camps[s.id] = c = (root, root.GetComponentInChildren<TMP_Text>(), 1.7f);
                var site = s;
                tappables.Add((() => new Vector2(site.x, site.y), 1.2f, () => OpenDig(site), site));
            }
            c.root.GetComponent<SpriteRenderer>().sprite = DigSprite(s);
            c.label.text = s.dig.ends > now ? s.dig.mine ? "" : "Someone is digging" : s.camp != null ? $"Guarded · Lv {s.level}" : s.dig.HintName;   // the player's own squad has its clock
            c.label.color = s.dig.hint == 1 ? Gold : s.dig.hint == 2 ? Hostile : Neutral;
        }
    }

    static Sprite DigSprite(MapSite s) => Resources.Load<Sprite>(s.dig.hint == 1 ? "Map/DigRich" : "Map/DigSite");

    void TickHunt(long now)
    {
        // a squad or the Hamsa just got to a site: what it shows changes now
        bool news = World.Service.State.marches.Any(m => TreasureHunt.IsSite(m.target) && m.arrive <= now && now < m.back - (m.arrive - m.start) && !(TreasureHunt.Site(m.target)?.dig.mine ?? true));
        TreasureHunt.Refresh(news ? 2f : TreasureHunt.Now != null ? 10f : 60f);
        if (hud.Hunt == null) return;
        var w = TreasureHunt.Now;
        hud.Hunt.gameObject.SetActive(w != null);
        if (w != null) hud.Hunt.Show(w, NextDig);
    }

    /// <summary>Goes to the next site worth a visit: the rich ones first, then from the castle outward; poor ones last.</summary>
    void NextDig()
    {
        var me = World.Service.Player;
        var list = TreasureHunt.Sites.Where(s => s.dig.ends == 0).OrderBy(s => s.dig.hint == 1 ? 0 : s.dig.hint == 0 ? 2 : 1)
            .ThenBy(s => (s.x - me.x) * (s.x - me.x) + (s.y - me.y) * (s.y - me.y)).ToList();
        if (list.Count == 0) { hud.Toast(TreasureHunt.Now == null ? "Looking for dig sites. Try again in a moment." : "Every site is dug up. New ones come tomorrow."); return; }
        var next = list[(list.FindIndex(s => s.id == lastDig) + 1) % list.Count];
        lastDig = next.id;
        mapCamera.LookAt(World.TileToWorld(next.x, next.y));
        OpenDig(next);
    }

    void OpenDig(MapSite s) { Select(s.x, s.y, 2.2f); hud.ShowSiteCard(DigData(s)); }

    static string DigState(MapSite s) => $"{s.id} {s.dig.hint} {s.dig.ends} {TreasureHunt.DigsLeft > 0} {TreasureHunt.Site(s.id) != null}";

    SiteCardView.Data DigData(MapSite s)
    {
        openSite = s;
        shownDig = DigState(s);
        long now = DateTime.UtcNow.Ticks;
        int minutes = TreasureHunt.Now?.digMinutes ?? 0;
        bool taken = s.dig.ends > 0;
        string place = $"X {s.x} · Y {s.y}", shareText = $"{(s.dig.Known ? s.dig.HintName + " treasure site" : s.name)} · {place}";
        var d = new SiteCardView.Data
        {
            picture = DigSprite(s), name = s.name, coords = place, kind = s.dig.HintName, level = $"{minutes} min",
            kindColor = s.dig.hint switch { 0 => PoorColor, 1 => RichColor, 2 => GuardedColor, _ => UnknownColor },
            power = s.camp != null ? LocalWorldService.EnemyPower(World.Service.Enemies(s)) : 0,
            rewardsLabel = taken ? (s.dig.mine ? "YOUR SQUAD IS DIGGING HERE" : "SOMEONE IS DIGGING HERE") : s.dig.Known ? (s.camp != null ? "BEAT THE GUARDS, THEN DIG UP ONE OF THESE" : "IT HOLDS ONE OF THESE")
                : "RICH, POOR OR GUARDED? YOUR HAMSA CAN FIND OUT",
            rewards = taken ? null : TreasureHunt.Finds(s.dig.hint).Select(f => new SiteCardView.Reward { kind = TreasureKind(f.kind), amount = Amount(f.min, f.max), tag = $"{f.percent}%" }).ToList(),
            shareGlobal = () => { GameChat.SendWorld(shareText); hud.Toast("Shared in Global chat"); },
            shareAlliance = () => { Alliance.Service.SendChat(shareText); hud.Toast("Shared in Alliance chat"); },
        };
        if (taken) return d;
        if (!s.dig.Known) { d.scout = () => StartScout(s.id); d.scoutBusy = ScoutBusy(now); }
        d.actionLabel = "Dig";
        d.action = () => { if (TreasureHunt.DigsLeft > 0) OpenSquads(s.id, "the treasure site"); else hud.Toast("You have no digs left today"); };
        return d;
    }

    static RewardKind TreasureKind(string kind) => kind switch
    {
        "gems" => RewardKind.Gems, "food" => RewardKind.Food, "wood" => RewardKind.Wood, "stone" => RewardKind.Stone, "heroShards" => RewardKind.HeroShards, _ => RewardKind.Coins,
    };

    /// <summary>"0.8-1.6K", "20-60", "x5".</summary>
    static string Amount(int min, int max)
    {
        string K(int n) => (n / 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        return min == max ? $"x{min}" : max >= 1000 ? $"{K(min)}-{K(max)}K" : $"{min}-{max}";
    }
}
