using UnityEngine;

/// <summary>The Dragon Feast (event 39) as the server's last map news had it (world-server DragonFeast.OnMap). Like the invasion's camps the dragon
/// isn't part of the saved map: it is here while it stands.</summary>
public static class DragonFeast
{
    /// <summary>Its id as a march's target, and what its fights are called in the server's news.</summary>
    public const string Id = "wdragon", Kind = "dragon";

    /// <summary>Null = none is there or comes within minutes.</summary>
    public static WorldServer.DragonWire Now { get; private set; }
    /// <summary>The dragon on the map, or null.</summary>
    public static MapSite Site { get; private set; }
    /// <summary>The player's attack that was fought last, until its page has shown.</summary>
    public static WorldServer.WorldPveFightWire LastHit;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Apply(null); LastHit = null; }   // the editor keeps statics between Plays (domain reload is off)

    public static MapSite Find(string id) => id == Id ? Site : null;

    public static void Apply(WorldServer.DragonWire w)
    {
        Now = w == null || string.IsNullOrEmpty(w.endsUtc) ? null : w;   // JsonUtility makes an empty one of a missing one
        if (Now == null || !Now.on) { Site = null; return; }
        Site ??= new MapSite { id = Id, kind = SiteKind.Camp };
        (Site.name, Site.level, Site.x, Site.y, Site.look) = (w.name, w.level, w.x, w.y, w.hero);
        Site.camp = new CampInfo { heroes = new[] { w.hero }, lord = true };
    }
}
