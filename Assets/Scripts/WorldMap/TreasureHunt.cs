using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>What makes a map site a dig site (<see cref="MapSite.dig"/>).</summary>
public class DigInfo
{
    /// <summary>-1 = the player's Hamsa hasn't been there, else 0 poor, 1 rich, 2 guarded.</summary>
    public int hint = -1;
    /// <summary>Until when a squad digs here (UTC ticks); 0 = nobody.</summary>
    public long ends;
    /// <summary>It is the player's squad.</summary>
    public bool mine;
    public bool Known => hint >= 0;
    public string HintName => hint switch { 0 => "Poor", 1 => "Rich", 2 => "Guarded", _ => "Not scouted" };
}

/// <summary>
/// Kubera's Treasure Hunt (event 16) as the server last told it (world-server TreasureHunt.State). Like the invasion's camps, its dig
/// sites aren't part of the saved map: they are here while the event runs.
/// </summary>
public static class TreasureHunt
{
    public const string Type = "treasureHunt", SiteName = "Treasure site";

    /// <summary>Null = none runs, or not asked yet.</summary>
    public static WorldServer.HuntWire Now { get; private set; }
    public static readonly List<MapSite> Sites = new List<MapSite>();
    public static int DigsLeft => Now == null ? 0 : Mathf.Max(0, Now.perDay - Now.used);

    static float asked;
    static bool asking;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Apply(null); asked = -999f; asking = false; }   // the editor keeps statics between Plays (domain reload is off)

    public static bool IsSite(string target) => !string.IsNullOrEmpty(target) && target[0] == 'd';
    public static MapSite Site(string id) => Sites.Find(s => s.id == id);

    /// <summary>What a scouted site can hold.</summary>
    public static WorldServer.HuntFindWire[] Finds(int hint) =>
        (Now == null ? null : hint switch { 0 => Now.poor, 1 => Now.rich, 2 => Now.guarded, _ => null }) ?? new WorldServer.HuntFindWire[0];

    /// <summary>Asks the server when its last answer is older than that many seconds.</summary>
    public static async void Refresh(float olderThan)
    {
        if (asking || !Account.SignedIn || !SaveSync.ServerReachable || Time.realtimeSinceStartup - asked < olderThan) return;
        asking = true;
        asked = Time.realtimeSinceStartup;
        try
        {
            var (reply, _) = await WorldServer.TreasureHuntAsync();
            if (reply != null) Apply(reply.state);   // no answer: the sites stay as they were
        }
        finally { asking = false; }
    }

    static void Apply(WorldServer.HuntWire w)
    {
        Now = w == null || string.IsNullOrEmpty(w.endsUtc) ? null : w;   // JsonUtility makes an empty one of a missing one
        var list = Now?.sites ?? new WorldServer.HuntSiteWire[0];
        Sites.RemoveAll(s => list.All(x => x.id != s.id));
        foreach (var x in list)
        {
            var s = Site(x.id);
            if (s == null) Sites.Add(s = new MapSite { id = x.id, kind = SiteKind.Dig, name = SiteName, x = x.x, y = x.y });
            s.dig = new DigInfo { hint = x.hint, ends = WorldMarchMapper.Ticks(x.digEndsUtc), mine = x.mine };
            if (x.heroes != null && x.heroes.Length > 0) SetGuards(s, x.heroes, x.level, x.power);
        }
    }

    public static void SetGuards(MapSite s, string[] heroes, int level, int power)
    {
        s.level = level;
        s.look = heroes[0];
        s.camp = new CampInfo { heroes = heroes, power = power };
    }
}
