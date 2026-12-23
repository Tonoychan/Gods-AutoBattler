using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>Caravans on the map: the carts on their way home, and their card (guard your own, raid another player's).</summary>
public partial class WorldMapController
{
    class Cart { public Transform root; public LineRenderer path; public TMP_Text label; public Vector3 lift; }
    readonly Dictionary<string, Cart> carts = new Dictionary<string, Cart>();
    static Sprite CartSprite => Resources.Load<Sprite>("Map/Caravan");
    // Caravan.png faces down-left (towards the viewer); CaravanBack.png faces up-left. Flip for right.
    static Sprite CartSpriteGoing(bool up) => up && Resources.Load<Sprite>("Map/CaravanBack") is { } back ? back : CartSprite;

    /// <summary>Puts up new caravans, takes away those that are home or raided, and moves the rest. Every frame.</summary>
    void MoveCaravans(long now)
    {
        foreach (var c in Caravans.List)
        {
            if (c.home <= now) continue;
            Caravans.Move(c, now);
            var at = c.At(now);
            var feet = World.TileToWorld(at.x, at.y);
            if (!carts.TryGetValue(c.wire.id, out var cart))
            {
                var color = c.wire.mine ? Mine : c.wire.ally ? Ally : Hostile;
                var home = World.TileToWorld(c.wire.toX, c.wire.toY);
                var root = Place("Caravan", CartSpriteGoing(home.y > feet.y), at.x, at.y, 2f, "", color, home.x > feet.x);
                carts[c.wire.id] = cart = new Cart { root = root, label = root.GetComponentInChildren<TMP_Text>(), lift = root.position - feet };
                cart.path = DottedPath("CaravanPath", World.TileToWorld(c.wire.fromX, c.wire.fromY), home, 0.12f, new Color(color.r, color.g, color.b, 0.6f));
                var mine = c;
                tappables.Add((() => new Vector2(mine.site.x, mine.site.y), 1.2f, () => OpenCaravan(mine), mine.site));
            }
            cart.root.position = feet + cart.lift;
            cart.root.GetComponent<SpriteRenderer>().sortingOrder = 29400;   // over its path, as squads are
            if (view.Contains(feet) && Time.frameCount % LabelEvery == 0)
                cart.label.text = $"{(c.wire.mine ? c.Load : c.wire.name)} · {Clock(c.home - now)}{(c.wire.guardPower > 0 ? "\n<size=80%>Guarded</size>" : "")}";
            if (openSite == c.site) Select(c.site.x, c.site.y, 2.2f);
        }
        if (carts.Count == 0) return;
        foreach (string id in carts.Keys.Where(k => !(Caravans.Find(k) is { } c && c.home > now)).ToList())
        {
            Destroy(carts[id].root.gameObject);
            Destroy(carts[id].path.gameObject);
            carts.Remove(id);
            tappables.RemoveAll(t => t.site != null && t.site.id == id);
            if (openSite != null && openSite.id == id) hud.HideCard();
        }
    }

    string shownCaravan;
    static string CaravanState(Caravans.Caravan c) => $"{c.wire.id} {c.wire.guardPower} {GuardOf(c) != null}";
    static March GuardOf(Caravans.Caravan c) => c.wire.mine ? World.Service.State.marches.FirstOrDefault(m => m.target == c.wire.id) : null;

    void OpenCaravan(Caravans.Caravan c) { Select(c.site.x, c.site.y, 2.2f); hud.ShowSiteCard(CaravanData(c)); }

    SiteCardView.Data CaravanData(Caravans.Caravan c)
    {
        openSite = c.site;
        shownCaravan = CaravanState(c);
        long now = DateTime.UtcNow.Ticks;
        var w = c.wire;
        var guard = GuardOf(c);
        bool guarded = w.guardPower > 0;
        string place = $"X {c.site.x} · Y {c.site.y}", shareText = $"{(w.mine ? PlayerProfile.Name + "'s caravan" : c.site.name)}, {c.Load} · {place}";
        var d = new SiteCardView.Data
        {
            picture = CartSprite, name = c.site.name, coords = place,
            kind = guard != null && now < guard.arrive ? "Guard on its way" : guarded ? "Guarded" : "No guard", kindColor = guarded ? new Color(0.18f, 0.44f, 0.72f) : new Color(0.71f, 0.22f, 0.18f),
            level = HomeIn(c, now), power = w.guardPower, rewardsLabel = "IT CARRIES" + (string.IsNullOrEmpty(w.tag) || w.mine ? "" : $"  ·  ALLIANCE [{w.tag}]"),
            rewards = new List<SiteCardView.Reward> { new SiteCardView.Reward { kind = TreasureKind(w.kind), amount = RewardItem.Short(w.amount) } },
            note = w.mine ? (guarded ? "Your squad walks with it, fights for it, and is free again when it is home." : "Other players can raid it on the way. A guard fights for it; without one it is lost at once.")
                : w.ally ? "It belongs to a member of your alliance: you can't raid it."
                : guarded ? $"You win: all of it is yours, and +{w.honor} Honor. You lose: your heroes rest for {WorldRules.DownMinutes} minutes." : $"Nobody guards it: no fight, all of it is yours, and +{w.honor} Honor.",
            shareGlobal = () => { GameChat.SendWorld(shareText); hud.Toast("Shared in Global chat"); },
            shareAlliance = Alliance.Service.Mine != null ? () => { Alliance.Service.SendChat(shareText); hud.Toast("Shared in Alliance chat"); } : (Action)null,
        };
        if (w.ally || w.mine && guarded) return d;
        d.actionLabel = w.mine ? "Guard" : "Raid";
        d.action = () => OpenSquads(w.id, c.site.name);
        return d;
    }

    static string HomeIn(Caravans.Caravan c, long now) => $"Home {Clock(c.home - now)}";

    /// <summary>What a depot's card says of the day's raids.</summary>
    static void AddRaids(ref SiteCardView.Data d)
    {
        if (Caravans.PerDay == 0) return;
        (d.raidsLeft, d.raidsPerDay) = (Caravans.RaidsLeft(World.Service.State), Caravans.PerDay);
        d.note = RaidsNote();
    }
    static string RaidsNote() => $"Coin, Food, Wood and Stone Points together. Only a win uses one. New ones in {Clock((GameClock.UtcNow.Date.AddDays(1) - GameClock.UtcNow).Ticks)}.";
}
