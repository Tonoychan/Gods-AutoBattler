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

    /// <summary>The teams each hero fights in, one tag a line ("LINEUP", "SQUAD 2"): shown when picking heroes for a duty.
    /// Arena and PvP teams are left out: a hero on a duty still fights there.</summary>
    public static Dictionary<string, string> Teams()
    {
        var teams = new Dictionary<string, string>();
        void Add(List<LineupEntry> team, string tag)
        {
            foreach (var e in team) teams[e.hero] = teams.TryGetValue(e.hero, out var had) ? had + "\n" + tag : tag;
        }
        Add(PlayerLineup.Load().entries, "LINEUP");
        if (!TownFeatures.IsUnlocked(TownFeatures.WorldMap)) return teams;
        for (int i = 0; i < WorldRules.MaxSquads; i++) Add(World.Service.Squad(i).team, $"SQUAD {i + 1}");
        Add(World.Service.Squad(WorldRules.CastleDefence).team, "CASTLE");
        Add(World.Service.Squad(WorldRules.BuildingDefence).team, "BUILDING");
        return teams;
    }
}
