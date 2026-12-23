using System;
using UnityEngine;

/// <summary>The Barbarian Siege of the player's alliance as the server's last map news had it (world-server BarbarianSiege.OnMap).</summary>
public static class Siege
{
    /// <summary>Null = none runs or comes soon.</summary>
    public static WorldServer.SiegeWire Now { get; private set; }
    /// <summary>The camp stands on the map (else it only counts down to its start).</summary>
    public static bool Stands => Now != null && Now.waves > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Apply(null);   // the editor keeps statics between Plays (domain reload is off)

    public static void Apply(WorldServer.SiegeWire w)
    {
        Now = w == null || string.IsNullOrEmpty(w.startsUtc) ? null : w;   // JsonUtility makes an empty one of a missing one
        if (Now != null) Now.members ??= new WorldServer.SiegeMemberWire[0];
    }

    public static DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);
    /// <summary>"0:34", or hours for longer.</summary>
    public static string Until(string iso)
    {
        var t = Utc(iso) - LiveEvents.Now;
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return t.TotalHours >= 1 ? LiveEvents.Left(Utc(iso)) : $"{(int)t.TotalMinutes}:{t.Seconds:00}";
    }
}
