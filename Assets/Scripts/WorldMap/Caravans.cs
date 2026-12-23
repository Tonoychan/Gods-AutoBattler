using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The day's raids on Coin, Food, Wood and Stone Points, and the caravans that bring part of their loot home (world-server Caravans.cs), as the
/// server's last map news had them. Like the invasion's camps, caravans aren't part of the saved map.
/// </summary>
public static class Caravans
{
    public const string Kind = "caravan";   // its fights in the server's news

    public class Caravan
    {
        public WorldServer.CaravanWire wire;
        public MapSite site;   // x, y: the tile it is on now
        public long start, home;

        /// <summary>Where it is on its way, in tiles.</summary>
        public Vector2 At(long now)
        {
            float k = home <= start ? 1f : Mathf.Clamp01((float)((double)(now - start) / (home - start)));
            return Vector2.Lerp(new Vector2(wire.fromX, wire.fromY), new Vector2(wire.toX, wire.toY), k);
        }
        public string Load => $"{RewardItem.Short(wire.amount)} {(wire.kind == "coins" ? "coins" : WorldRules.ResourceName(wire.kind))}";
    }

    public static readonly List<Caravan> List = new List<Caravan>();
    /// <summary>Won raids a day; 0 = no limit.</summary>
    public static int PerDay { get; private set; } = 9;
    /// <summary>How much of a point's loot its caravan brings; 0 = none are sent.</summary>
    public static float Load { get; private set; }
    static bool asked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { List.Clear(); PerDay = 9; Load = 0f; asked = false; }   // the editor keeps statics between Plays (domain reload is off)

    public static bool IsCaravan(string target) => !string.IsNullOrEmpty(target) && target[0] == 'v';
    public static Caravan Find(string id) => List.Find(c => c.wire.id == id);
    public static MapSite Site(string id) => Find(id)?.site;

    static string Today => GameClock.UtcNow.ToString("yyyyMMdd");   // the server's day
    static int Used(WorldState s) => s.depotDay == Today ? s.depotWins : 0;
    public static int RaidsLeft(WorldState s) => PerDay == 0 ? int.MaxValue : Mathf.Max(0, PerDay - Used(s));
    public static string NoneLeft => $"You have won {PerDay} depot raids today. New ones at {GameClock.UtcNow.Date.AddDays(1).ToLocalTime():HH:mm}";

    /// <summary>A win the device decided itself (offline).</summary>
    public static void CountWin(WorldState s) { s.depotWins = Used(s) + 1; s.depotDay = Today; }

    /// <summary>One of the player's got home, or nobody has asked since the game started: the server pays when it is asked.</summary>
    public static bool Due(long now) => !asked || List.Exists(c => c.wire.mine && c.home <= now);

    /// <summary>The march is a guard that walks with its caravan now (it is home when the caravan is).</summary>
    public static bool WalksAlong(March m, long now) => IsCaravan(m.target) && now >= m.arrive && Find(m.target) is { } c && Math.Abs(m.back - c.home) < TimeSpan.TicksPerSecond;

    public static void Apply(WorldServer.CaravansWire w, WorldState s)
    {
        asked = true;
        var list = w?.list ?? new WorldServer.CaravanWire[0];
        List.RemoveAll(c => !Array.Exists(list, x => x.id == c.wire.id));
        if (w == null) return;
        (PerDay, Load, s.depotWins, s.depotDay) = (w.perDay, w.load, w.used, Today);
        foreach (var x in list)
        {
            var c = Find(x.id);
            if (c == null) List.Add(c = new Caravan { site = new MapSite { id = x.id, kind = SiteKind.Caravan, look = "" } });
            (c.wire, c.start, c.home) = (x, WorldMarchMapper.Ticks(x.startUtc), WorldMarchMapper.Ticks(x.homeUtc));
            c.site.name = x.mine ? "Your caravan" : $"{x.name}'s caravan";
            Move(c, DateTime.UtcNow.Ticks);
        }
    }

    public static void Move(Caravan c, long now)
    {
        var at = c.At(now);
        (c.site.x, c.site.y) = (Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.y));
    }
}
