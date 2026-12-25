using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Which equip skills each hero carries, for every owned hero (in the team or not). Each equip skill is on at most
/// one hero: equipping it somewhere takes it off whoever had it. The Lineup's entries copy from here when loaded
/// and write back when saved (see <see cref="PlayerLineup"/>). Saved on the device.
/// </summary>
[Serializable]
public class PlayerLoadouts
{
    public const string Key = "player.loadouts";

    [Serializable]
    public class Loadout
    {
        public string hero;
        public string[] equipped = new string[SkillLoadout.EquipSlotCount];
    }

    public List<Loadout> heroes = new List<Loadout>();

    static PlayerLoadouts current;
    public static PlayerLoadouts Current => current ??= Load();
    /// <summary>Forgets the copy in memory: the next Current reads PlayerPrefs (after the server's profile is applied).</summary>
    public static void Reload() => current = null;

    /// <summary>Raised after any change is saved.</summary>
    public static event Action Changed;

    public string Get(string hero, int slot)
    {
        var l = heroes.FirstOrDefault(h => h.hero == hero);
        return l != null && l.equipped != null && slot >= 0 && slot < l.equipped.Length ? l.equipped[slot] : null;
    }

    public bool Has(string hero) => heroes.Any(h => h.hero == hero);

    /// <summary>The hero carrying this skill, or null.</summary>
    public string OwnerOf(string skill) =>
        string.IsNullOrEmpty(skill) ? null : heroes.FirstOrDefault(h => h.equipped != null && h.equipped.Contains(skill))?.hero;

    /// <summary>Puts a skill (or null to clear) in a hero's slot, taking it off any other hero / slot first.</summary>
    public void Set(string hero, int slot, string skill, bool save = true)
    {
        if (slot < 0 || slot >= SkillLoadout.EquipSlotCount || string.IsNullOrEmpty(hero)) return;
        if (!string.IsNullOrEmpty(skill))
            foreach (var other in heroes)
                for (int i = 0; i < other.equipped.Length; i++)
                    if (other.equipped[i] == skill) other.equipped[i] = null;
        var l = heroes.FirstOrDefault(h => h.hero == hero);
        if (l == null) heroes.Add(l = new Loadout { hero = hero });
        if (l.equipped == null || l.equipped.Length != SkillLoadout.EquipSlotCount) Array.Resize(ref l.equipped, SkillLoadout.EquipSlotCount);
        l.equipped[slot] = string.IsNullOrEmpty(skill) ? null : skill;
        if (save) Save();
    }

    public static PlayerLoadouts Load()
    {
        var json = PlayerPrefs.GetString(Key, "");
        PlayerLoadouts data = null;
        if (!string.IsNullOrEmpty(json))
        {
            try { data = JsonUtility.FromJson<PlayerLoadouts>(json); }
            catch (Exception e) { Debug.LogWarning("Saved loadouts could not be read: " + e.Message); }
        }
        data ??= new PlayerLoadouts();
        data.Sanitize();
        return data;
    }

    public void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        SaveSync.ProfileChanged();   // name, avatar, lineups and tutorial steps live on the server too
        Changed?.Invoke();
    }

    /// <summary>Drops heroes / skills that no longer exist or aren't owned, and duplicate skills.</summary>
    public void Sanitize()
    {
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;
        var used = new HashSet<string>();
        heroes = heroes.Where(h => h != null && !string.IsNullOrEmpty(h.hero) && (cat == null || cat.Hero(h.hero) != null) && inv.OwnsHero(h.hero))
                       .GroupBy(h => h.hero).Select(g => g.First()).ToList();
        foreach (var h in heroes)
        {
            if (h.equipped == null || h.equipped.Length != SkillLoadout.EquipSlotCount) Array.Resize(ref h.equipped, SkillLoadout.EquipSlotCount);
            for (int i = 0; i < h.equipped.Length; i++)
            {
                var s = h.equipped[i];
                if (string.IsNullOrEmpty(s)) { h.equipped[i] = null; continue; }
                if ((cat != null && cat.Skill(s) == null) || !inv.OwnsSkill(s) || !used.Add(s)) h.equipped[i] = null;
            }
        }
    }

    /// <summary>Wipes all loadouts (debug reset).</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
        current = new PlayerLoadouts();
        Changed?.Invoke();
    }
}
