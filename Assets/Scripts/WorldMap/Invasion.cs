using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>What makes a map site a demon camp (<see cref="MapSite.camp"/>): its villains (the leader first), and what clearing it gives.</summary>
public class CampInfo
{
    public string[] heroes = new string[0];
    public int power, points;
    /// <summary>A big camp or the Demon Lord: only a rally may go there, and its leader's HP stays down.</summary>
    public bool rally, lord;
}

/// <summary>
/// The Asura Invasion of the player's alliance as the server's last map news had it (world-server AsuraInvasion.OnMap). The camps aren't
/// part of the saved map: they are here while they stand.
/// </summary>
public static class Invasion
{
    /// <summary>Null = none runs or comes soon.</summary>
    public static WorldServer.InvasionWire Now { get; private set; }
    public static readonly List<MapSite> Camps = new List<MapSite>();
    /// <summary>The camps stand (else it only counts down to its start).</summary>
    public static bool Running => Now != null && !string.IsNullOrEmpty(Now.endsUtc);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Apply(null);   // the editor keeps statics between Plays (domain reload is off)

    public static MapSite Camp(string id) => Camps.Find(c => c.id == id);

    public static void Apply(WorldServer.InvasionWire w)
    {
        Now = w == null || string.IsNullOrEmpty(w.endsUtc) && string.IsNullOrEmpty(w.startsUtc) ? null : w;   // JsonUtility makes an empty one of a missing one
        var list = Running ? w.camps ?? new WorldServer.CampWire[0] : new WorldServer.CampWire[0];
        Camps.RemoveAll(c => list.All(x => x.id != c.id));
        foreach (var x in list)
        {
            var c = Camp(x.id);
            if (c == null) Camps.Add(c = new MapSite { id = x.id, kind = SiteKind.Camp });
            (c.name, c.level, c.x, c.y, c.hp, c.maxHp) = (x.name, x.level, x.x, x.y, x.hp, x.maxHp);
            c.look = x.heroes != null && x.heroes.Length > 0 ? x.heroes[0] : "";
            c.camp = new CampInfo { heroes = x.heroes ?? new string[0], power = x.power, points = x.points, rally = x.kind > 0, lord = x.kind == 2 };
        }
    }

    /// <summary>A rally's target, or a camp, as reports and buttons call it.</summary>
    public static string Label(MapSite s) => s.kind == SiteKind.Dig ? s.name : s.kind == SiteKind.Boss ? $"T{s.level} {s.name}" : s.camp != null && s.camp.lord ? s.name : $"Lv {s.level} {s.name}";

    /// <summary>Its team as on the server (AsuraInvasion.Team): in a rally the leader has the camp's HP and no skill of his own.</summary>
    public static List<CustomBattle.Unit> Team(MapSite s, long hp, Vector2Int[] cells) => s.camp.heroes.Select((h, i) => new CustomBattle.Unit
    {
        hero = h, cell = cells[i % cells.Length], level = s.level, rarity = Mathf.Min(5, (s.level - 1) / Progression.LevelsPerRarity), skills = new string[0],
        hp = s.camp.rally && i == 0 ? (int)System.Math.Min(int.MaxValue, System.Math.Max(1, hp)) : 0, useUnique = !(s.camp.rally && i == 0),
        scale = !s.camp.rally || i > 0 ? 1f : s.camp.lord ? 1.45f : 1.25f,
    }).ToList();
}
