using UnityEngine;

/// <summary>
/// What the player's alliance adds to their own game: alliance research (and, later, temples held) raise hero stats,
/// shorten building upgrades and grow the Coin Mine. Read by research stats, build times and the mine.
/// </summary>
public static class AllianceBonus
{
    static AllianceInfo Mine => Alliance.Service.Mine;

    /// <summary>Percent added to a hero stat.</summary>
    public static int StatPercent(ResearchStat stat)
    {
        var a = Mine;
        if (a == null) return 0;
        float p = 0f;
        foreach (var r in Alliance.Researches)
            if (r.stat == stat && r.id != "swift" && r.id != "veins") p += r.perLevel * a.ResearchLevel(r.id);
        if (stat != ResearchStat.All) p += Alliance.Service.TempleBonus(stat);
        p += WorldBonus.StatPercent(stat);   // Neutral-Buildings the alliance holds on the World Map
        return Mathf.RoundToInt(p);
    }

    /// <summary>Multiplies building upgrade times (Swift Hands: 3% less a level).</summary>
    public static float BuildTimeFactor
    {
        get
        {
            var a = Mine;
            return a == null ? 1f : 1f - 0.03f * a.ResearchLevel("swift");
        }
    }

    /// <summary>Multiplies the Coin Mine's output (Golden Veins: 4% a level, and Kashi if held).</summary>
    public static float MineFactor
    {
        get
        {
            var a = Mine;
            return a == null ? 1f : 1f + 0.04f * a.ResearchLevel("veins") + Alliance.Service.TempleBonus(ResearchStat.All) / 100f;
        }
    }
}
