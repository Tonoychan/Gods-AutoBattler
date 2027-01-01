using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>One of the player's heroes on the grid, saved by asset name.</summary>
[Serializable]
public class LineupEntry
{
    public string hero;
    public Vector2Int cell;
    public string[] equipped = new string[SkillLoadout.EquipSlotCount];

    public string GetEquipped(int i) => equipped != null && i >= 0 && i < equipped.Length ? equipped[i] : null;

    public void SetEquipped(int i, string skill)
    {
        if (equipped == null || equipped.Length != SkillLoadout.EquipSlotCount) Array.Resize(ref equipped, SkillLoadout.EquipSlotCount);
        equipped[i] = skill;
    }
}

/// <summary>The player's lineup: up to 5 heroes on the 4x4 grid with their equip skills. Saved on the device.</summary>
[Serializable]
public class PlayerLineup
{
    public const string Key = "player.lineup";
    public List<LineupEntry> entries = new List<LineupEntry>();

    public LineupEntry At(Vector2Int cell) => entries.FirstOrDefault(e => e.cell == cell);
    public LineupEntry Of(string hero) => entries.FirstOrDefault(e => e.hero == hero);
    public bool IsFull => entries.Count >= FormationGrid.MaxUnits;

    /// <summary>The hero in the lineup that has this equip skill, or null (each skill once per team).</summary>
    public LineupEntry WithSkill(string skill) =>
        string.IsNullOrEmpty(skill) ? null : entries.FirstOrDefault(e => e.equipped != null && e.equipped.Contains(skill));

    public static PlayerLineup Load()
    {
        var json = PlayerPrefs.GetString(Key, "");
        PlayerLineup lineup = null;
        if (!string.IsNullOrEmpty(json))
        {
            try { lineup = JsonUtility.FromJson<PlayerLineup>(json); }
            catch (Exception e) { Debug.LogWarning("Saved lineup could not be read: " + e.Message); }
        }
        lineup ??= new PlayerLineup();

        // equip skills belong to the hero (PlayerLoadouts), shared with the Heroes / Skills screens:
        // a hero that has a loadout takes it; an older save's skills move into the loadouts once
        var loadouts = PlayerLoadouts.Current;
        bool migrated = false;
        foreach (var e in lineup.entries.Where(e => e != null))
        {
            if (loadouts.Has(e.hero))
                for (int i = 0; i < SkillLoadout.EquipSlotCount; i++) e.SetEquipped(i, loadouts.Get(e.hero, i));
            else
                for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
                {
                    var s = e.GetEquipped(i);
                    // only carry over what the sanitizer will keep (an owned hero and skill), or this would save on every load
                    if (!string.IsNullOrEmpty(s) && loadouts.OwnerOf(s) == null && PlayerInventory.Current.OwnsHero(e.hero) && PlayerInventory.Current.OwnsSkill(s))
                    { loadouts.Set(e.hero, i, s, false); migrated = true; }
                }
        }
        if (migrated) { loadouts.Sanitize(); loadouts.Save(); }

        lineup.Sanitize();
        return lineup;
    }

    public void Save()
    {
        Tracking.Event("lineup_change", ("heroes", entries.Count));
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        SaveSync.ProfileChanged();   // name, avatar, lineups and tutorial steps live on the server too

        // write the team's skills back to the heroes' loadouts (a skill equipped here leaves any other hero)
        var loadouts = PlayerLoadouts.Current;
        foreach (var e in entries)
            for (int i = 0; i < SkillLoadout.EquipSlotCount; i++) loadouts.Set(e.hero, i, e.GetEquipped(i), false);
        loadouts.Save();
    }

    /// <summary>Drops heroes / skills that no longer exist or the player doesn't own (Gacha), duplicates and overflow.</summary>
    public void Sanitize()
    {
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;
        var usedCells = new HashSet<Vector2Int>();
        var usedHeroes = new HashSet<string>();
        var usedSkills = new HashSet<string>();
        entries = entries.Where(e => e != null && (cat == null || cat.Hero(e.hero) != null) && inv.OwnsHero(e.hero)
                                     && FormationGrid.InBounds(e.cell) && usedCells.Add(e.cell) && usedHeroes.Add(e.hero))
                         .Take(FormationGrid.MaxUnits).ToList();
        foreach (var e in entries)
            for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
            {
                var s = e.GetEquipped(i);
                if (string.IsNullOrEmpty(s)) continue;
                if ((cat != null && cat.Skill(s) == null) || !inv.OwnsSkill(s) || !usedSkills.Add(s)) e.SetEquipped(i, null);
            }
    }

    /// <summary>
    /// A starter lineup so the Battle scene also works when opened directly: the player's own heroes, or (owning
    /// none, e.g. the Level Editor's Test button on a fresh save) the first heroes in the catalog.
    /// </summary>
    public static PlayerLineup Default()
    {
        var lineup = new PlayerLineup();
        var cat = GameCatalog.Instance;
        if (cat == null) return lineup;
        var cells = new[] { new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(1, 0), new Vector2Int(1, 3), new Vector2Int(2, 1) };
        var owned = PlayerInventory.Current.OwnedHeroes(cat).ToList();
        var pool = owned.Count > 0 ? owned : cat.heroes.Where(h => h != null).ToList();
        foreach (var (h, i) in pool.Take(FormationGrid.MaxUnits).Select((h, i) => (h, i)))
            lineup.entries.Add(new LineupEntry { hero = h.name, cell = cells[i] });
        return lineup;
    }

    /// <summary>Clears the campaign team grid (debug full reset).</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
    }
}

/// <summary>Which levels the player has cleared, and which level the next battle loads. Saved on the device.</summary>
public static class PlayerProgress
{
    const string ClearedKey = "progress.highestCleared";
    const string SelectedKey = "progress.selectedLevel";

    /// <summary>Index (in the LevelDatabase) of the highest cleared level, -1 = none.</summary>
    public static int HighestCleared
    {
        get => PlayerPrefs.GetInt(ClearedKey, -1);
        private set { PlayerPrefs.SetInt(ClearedKey, value); PlayerPrefs.Save(); }
    }

    /// <summary>Levels up to here can be played (every cleared level and the next one).</summary>
    public static int HighestUnlocked => HighestCleared + 1;

    public static bool IsUnlocked(int index) => index >= 0 && index <= HighestUnlocked;

    public static void MarkCleared(int index)
    {
        if (index > HighestCleared)
        {
            HighestCleared = index;
            SaveSync.ScheduleProgressPush();
            SaveSync.FlushProgressPush();
        }
    }

    /// <summary>The level the Battle scene loads (set by the lineup screen or the Level Editor's Test button).</summary>
    public static int SelectedLevel
    {
        get => PlayerPrefs.GetInt(SelectedKey, 0);
        set
        {
            PlayerPrefs.SetInt(SelectedKey, Mathf.Max(0, value));
            PlayerPrefs.Save();
            SaveSync.ScheduleProgressPush();
            SaveSync.FlushProgressPush();
        }
    }

    internal static void ApplyServer(int highestCleared, int selectedLevel)
    {
        PlayerPrefs.SetInt(ClearedKey, highestCleared);
        PlayerPrefs.SetInt(SelectedKey, Mathf.Max(0, selectedLevel));
        PlayerPrefs.Save();
    }

    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(ClearedKey);
        PlayerPrefs.DeleteKey(SelectedKey);
        PlayerPrefs.Save();
    }
}

/// <summary>Scene names used by the game flow.</summary>
public static class GameScenes
{
    public const string Town = "Town";
    public const string Lineup = "Lineup";
    public const string Battle = "Battle";
    public const string WorldMap = "WorldMap";
}
