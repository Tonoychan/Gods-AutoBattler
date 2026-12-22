using System.Collections.Generic;

/// <summary>
/// Heroes away on Town duties (user decision 2026-12-17): training at the Gurukul or on a Tirtha Hall pilgrimage.
/// They can't fight campaign battles, march or defend on the World Map, or take the other duty until they're back.
/// shortcut: device-side only (both duties live in the device save); the World server doesn't check it yet.
/// </summary>
public static class HeroDuties
{
    /// <summary>Why the hero is busy ("Training at the Gurukul"...), or null when free.</summary>
    public static string Busy(string hero)
    {
        if (string.IsNullOrEmpty(hero)) return null;
        if (PlayerGurukul.Current.IsTraining(hero)) return "Training at the Gurukul";
        if (PlayerTirtha.Current.IsAway(hero)) return "On a pilgrimage";
        return null;
    }

    public static bool IsBusy(string hero) => Busy(hero) != null;

    /// <summary>The duty as a short tag for a hero's face ("TRAINING", "AWAY"), or null when free.</summary>
    public static string Tag(string hero) =>
        string.IsNullOrEmpty(hero) ? null : PlayerGurukul.Current.IsTraining(hero) ? "TRAINING" : PlayerTirtha.Current.IsAway(hero) ? "AWAY" : null;

    public const string Campaign = "CAMPAIGN", ArenaTeam = "ARENA", Unranked = "PVP", Ranked = "RANKED";

    /// <summary>The teams each hero fights in ("CAMPAIGN", "SQUAD 2"): shown when picking heroes for a duty, which takes them
    /// out of these. A hero on a duty still fights in Arena and PvP.</summary>
    public static Dictionary<string, List<string>> Teams()
    {
        var teams = new Dictionary<string, List<string>>();
        Add(teams, PlayerLineup.Load().entries, Campaign);
        AddSquads(teams);
        if (!TownFeatures.IsUnlocked(TownFeatures.WorldMap)) return teams;
        Add(teams, World.Service.Squad(WorldRules.CastleDefence).team, "CASTLE");
        Add(teams, World.Service.Squad(WorldRules.BuildingDefence).team, "BUILDING");
        return teams;
    }

    /// <summary>For the Heroes screen: campaign, Arena, PvP and World Map march lineups.</summary>
    public static Dictionary<string, List<string>> Lineups()
    {
        var teams = new Dictionary<string, List<string>>();
        Add(teams, PlayerLineup.Load().entries, Campaign);
        Add(teams, Arena.Lineup, ArenaTeam);
        Add(teams, Pvp.Lineup(false), Unranked);
        Add(teams, Pvp.Lineup(true), Ranked);
        AddSquads(teams);
        return teams;
    }

    static void AddSquads(Dictionary<string, List<string>> teams)
    {
        if (!TownFeatures.IsUnlocked(TownFeatures.WorldMap)) return;
        for (int i = 0; i < WorldRules.MaxSquads; i++) Add(teams, World.Service.Squad(i).team, $"SQUAD {i + 1}");
    }

    static void Add(Dictionary<string, List<string>> teams, List<LineupEntry> team, string tag)
    {
        foreach (var e in team)
        {
            if (e == null || string.IsNullOrEmpty(e.hero)) continue;
            if (!teams.TryGetValue(e.hero, out var list)) teams[e.hero] = list = new List<string>();
            list.Add(tag);
        }
    }
}
