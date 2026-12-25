using System;
using System.Linq;
using UnityEngine;

/// <summary>
/// The hero face the player picked as their avatar (Town HUD, map marker). Only owned heroes can be picked; if the
/// pick isn't owned (or none was made) it falls back to the first hero in the Lineup, then any owned hero.
/// </summary>
public static class PlayerAvatar
{
    public const string Key = "player.avatar";

    public static event Action Changed;

    public static string ChosenId => PlayerPrefs.GetString(Key, "");

    public static HeroDefinition Current()
    {
        var cat = GameCatalog.Instance;
        if (cat == null) return null;
        var inv = PlayerInventory.Current;
        var chosen = cat.Hero(ChosenId);
        if (chosen != null && inv.OwnsHero(chosen.name)) return chosen;
        return PlayerLineup.Load().entries.Select(e => cat.Hero(e.hero)).FirstOrDefault(h => h != null && inv.OwnsHero(h.name))
               ?? inv.OwnedHeroes(cat).FirstOrDefault();
    }

    public static void Set(string heroId)
    {
        PlayerPrefs.SetString(Key, heroId ?? "");
        PlayerPrefs.Save();
        SaveSync.ProfileChanged();   // name, avatar, lineups and tutorial steps live on the server too
        Changed?.Invoke();
    }

    public static void Reset()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
        SaveSync.ProfileChanged();   // name, avatar, lineups and tutorial steps live on the server too
        Changed?.Invoke();
    }
}
