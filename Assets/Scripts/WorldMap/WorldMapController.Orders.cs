using System;
using System.Linq;
using UnityEngine;

/// <summary>
/// New orders for a camping squad (user, 2026-12-24): tap the squad where it camps for a card with Attack, Guard, March and
/// Return. Attack, Guard and March then ask for a tap on the map: the squad goes there from its camp and walks home to the
/// castle afterwards. Only a squad camping on an empty tile takes new orders; marching squads keep theirs.
/// </summary>
public partial class WorldMapController
{
    enum OrderKind { Attack, Guard, March }

    /// <summary>The squad waiting for its new target (-1 = none) and what it is to do there.</summary>
    int ordering = -1;
    OrderKind orderKind;

    /// <summary>The player's squad camping on (or right next to) this tile, or null.</summary>
    static March CampingAt(Vector2Int p)
    {
        long now = DateTime.UtcNow.Ticks;
        return World.Service.State.marches.FirstOrDefault(m => m.owner == "" && !m.rally && World.TryTile(m.target, out _)
            && m.arrive <= now && now < m.HomeFrom && Mathf.Abs(m.toX - p.x) <= 1 && Mathf.Abs(m.toY - p.y) <= 1);
    }

    void OpenCamp(March m)
    {
        int n = m.squad + 1;
        Select(m.toX, m.toY, 2f * World.HalfW);
        string title = $"Squad {n} · camping at X {m.toX} · Y {m.toY} · {Clock(m.HomeFrom - DateTime.UtcNow.Ticks)} left";
        hud.ShowCampCard(title,
            () => AskTarget(m.squad, OrderKind.Attack, $"Tap what Squad {n} should attack: a beast, a point, a castle or a caravan"),
            () => AskTarget(m.squad, OrderKind.Guard, $"Tap the caravan Squad {n} should guard: yours or an ally's"),
            () => AskTarget(m.squad, OrderKind.March, $"Tap the spot where Squad {n} should camp next"),
            () => SendOrder(m.squad, "", $"Squad {n} is coming home"));
    }

    void AskTarget(int squad, OrderKind kind, string hint)
    {
        hud.HideTileCard();
        ordering = squad;
        orderKind = kind;
        hud.Toast(hint);
    }

    /// <summary>The tap after Attack, Guard or March: what is there, checked against the order, then sent.</summary>
    void PickOrderTarget(Vector2Int p, Vector2Int below)
    {
        int squad = ordering;
        ordering = -1;
        long now = DateTime.UtcNow.Ticks;
        bool Near(int x, int y) => Mathf.Max(Mathf.Abs(x - p.x), Mathf.Abs(y - p.y)) <= 1 || Mathf.Max(Mathf.Abs(x - below.x), Mathf.Abs(y - below.y)) <= 1;
        var s = World.Service.State;
        var site = s.sites.Where(x => !x.Gone(now) && Near(x.x, x.y)).OrderBy(x => Mathf.Abs(x.x - p.x) + Mathf.Abs(x.y - p.y)).FirstOrDefault();
        var castle = site == null ? s.castles.FirstOrDefault(c => Near(c.x, c.y)) : null;
        string id;
        string no = null;
        switch (orderKind)
        {
            case OrderKind.Guard:
                var caravan = site != null ? Caravans.Find(site.id) : null;
                id = caravan?.wire.id;
                if (caravan == null) no = "Tap a caravan to guard";
                else if (!caravan.wire.mine && !caravan.wire.ally) no = "Only your own or an ally's caravan can be guarded";
                break;
            case OrderKind.March:
                id = World.TileId(p.x, p.y);
                if (site != null || castle != null) no = "Tap an empty spot to camp at";
                break;
            default:
                id = site?.id ?? castle?.id;
                if (id == null) no = "There is nothing there to attack";
                else if (castle != null && (castle.isPlayer || castle.tag != "" && castle.tag == World.Service.Player.tag)) no = "That castle is your own alliance's";
                else if (site != null && Caravans.Find(site.id) is { } own && (own.wire.mine || own.wire.ally)) no = "That caravan is your alliance's: guard it instead";
                break;
        }
        if (no != null) { hud.Toast(no); return; }
        SendOrder(squad, id, $"Squad {squad + 1} is on its way");
    }

    async void SendOrder(int squad, string targetId, string done)
    {
        hud.HideTileCard();
        var err = await World.Service.OrderAsync(squad, targetId);
        hud.Toast(err ?? done);
    }
}
