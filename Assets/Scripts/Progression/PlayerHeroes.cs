using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Saved progression of the player's heroes (level, XP, rarity) and equip skills (level), on the device.
/// A hero or skill with no entry is level 1, Common, 0 XP. Rules live in <see cref="Progression"/>.
/// </summary>
[Serializable]
public class PlayerHeroes
{
    const string Key = "player.progress";

    [Serializable]
    public class HeroEntry
    {
        public string hero;
        public int level = 1;
        public int xp;
        public Rarity rarity = Rarity.Common;
    }

    [Serializable]
    public class SkillEntry
    {
        public string skill;
        public int level = 1;
    }

    public List<HeroEntry> heroes = new List<HeroEntry>();
    public List<SkillEntry> skills = new List<SkillEntry>();

    static PlayerHeroes current;
    public static PlayerHeroes Current => current ??= Load();

    /// <summary>Raised after any change (XP, level, star-up, skill upgrade).</summary>
    public static event Action Changed;

    // ---------------------------------------------------------------- heroes

    public HeroEntry Hero(string id)
    {
        var e = heroes.FirstOrDefault(h => h.hero == id);
        return e ?? new HeroEntry { hero = id };
    }

    HeroEntry Edit(string id)
    {
        var e = heroes.FirstOrDefault(h => h.hero == id);
        if (e == null) heroes.Add(e = new HeroEntry { hero = id });
        return e;
    }

    public int Level(string id) => Hero(id).level;

    /// <summary>Debug: every owned hero to the top rarity and its level cap, every owned skill to the max level.</summary>
    public int MaxAllOwned()
    {
        var inv = PlayerInventory.Current;
        var cat = GameCatalog.Instance;
        var top = (Rarity)(Enum.GetValues(typeof(Rarity)).Length - 1);
        int n = 0;
        foreach (var h in cat.heroes)
        {
            if (h == null || !inv.OwnsHero(h.name)) continue;
            var e = Edit(h.name);
            e.rarity = top;
            e.level = Progression.LevelCap(top);
            e.xp = 0;
            n++;
        }
        foreach (var s in cat.equipSkills)
        {
            if (s == null || !inv.OwnsSkill(s.name)) continue;
            var e = skills.FirstOrDefault(x => x.skill == s.name);
            if (e == null) skills.Add(e = new SkillEntry { skill = s.name });
            e.level = Progression.MaxSkillLevel;
            n++;
        }
        Save();
        return n;
    }
    public Rarity RarityOf(string id) => Hero(id).rarity;
    public bool AtCap(string id) { var e = Hero(id); return e.level >= Progression.LevelCap(e.rarity); }

    /// <summary>Stats of a hero at its level and rarity, plus the Academy's research bonuses (unless research is false).</summary>
    public HeroStats StatsOf(HeroDefinition def, bool research = true)
    {
        var e = Hero(def.name);
        if (!research) return Progression.Stats(def.baseStats, e.level, e.rarity);
        return PlayerResearch.Current.Stats(def.baseStats, Progression.StatFactor(e.level, e.rarity));
    }

    public int MaxHealthOf(HeroDefinition def, bool research = true)
    {
        var e = Hero(def.name);
        if (!research) return Progression.MaxHealth(def.maxHealth, e.level, e.rarity);
        return PlayerResearch.Current.Hp(def.maxHealth, Progression.StatFactor(e.level, e.rarity));
    }

    /// <summary>Adds XP; levels up as far as the rarity cap allows (XP past the cap is kept, up to one level's worth).
    /// Returns the number of levels gained.</summary>
    public int AddXp(string id, int amount, bool save = true)
    {
        if (amount <= 0) return 0;
        var e = Edit(id);
        int before = e.level, cap = Progression.LevelCap(e.rarity);
        e.xp += amount;
        while (e.level < cap && e.xp >= Progression.XpToNext(e.level))
        {
            e.xp -= Progression.XpToNext(e.level);
            e.level++;
        }
        if (e.level >= cap) e.xp = Mathf.Min(e.xp, Progression.XpToNext(e.level));
        if (amount > 0 && !SaveSync.applyingFromServer) SaveSync.EnqueueHeroOp(SaveSync.HeroOpAddXp, id, amount);
        if (save) Save();
        Quests.Report(Quests.HeroLevel, e.level - before);
        return e.level - before;
    }

    /// <summary>Can this hero star up now (owned, not Mythic, enough spare shards)?</summary>
    public bool CanStarUp(string id)
    {
        var inv = PlayerInventory.Current;
        var r = RarityOf(id);
        return inv.OwnsHero(id) && r < Progression.TopRarity && inv.HeroShards(id) >= Progression.StarUpCost(r);
    }

    /// <summary>Spends the shards and raises the rarity one step (which also raises the level cap).</summary>
    public bool StarUp(string id)
    {
        if (!CanStarUp(id)) return false;
        var e = Edit(id);
        int cost = Progression.StarUpCost(e.rarity);
        var inv = PlayerInventory.Current;
        if (inv.HeroShards(id) < cost) return false;
        if (!inv.AdjustHeroShardsLocal(id, -cost)) return false; // star_up op spends on the server
        e.rarity++;
        // XP banked at the old cap now counts towards the next level
        int cap = Progression.LevelCap(e.rarity);
        while (e.level < cap && e.xp >= Progression.XpToNext(e.level)) { e.xp -= Progression.XpToNext(e.level); e.level++; }
        if (!SaveSync.applyingFromServer) SaveSync.EnqueueHeroOp(SaveSync.HeroOpStarUp, id);
        Save();
        PlayerXp.Add(PlayerXp.HeroStarUp);
        return true;
    }

    // ---------------------------------------------------------------- skills

    public int SkillLevel(string id) => skills.FirstOrDefault(s => s.skill == id)?.level ?? 1;

    /// <summary>Owned, not max level, and the player can pay this step's shards and coins.</summary>
    public bool CanUpgradeSkill(string id)
    {
        var inv = PlayerInventory.Current;
        int lvl = SkillLevel(id);
        return inv.OwnsSkill(id) && lvl < Progression.MaxSkillLevel &&
            inv.SkillShards(id) >= Progression.SkillShardCost(lvl) &&
            inv.coins >= Progression.SkillUpgradeCost(lvl);
    }

    /// <summary>Spends this level's skill shards and coins and raises the skill one level. Never jumps to the cap.</summary>
    public bool UpgradeSkill(string id)
    {
        if (!CanUpgradeSkill(id)) return false;
        int lvl = SkillLevel(id);
        int shards = Progression.SkillShardCost(lvl);
        int coins = Progression.SkillUpgradeCost(lvl);
        var inv = PlayerInventory.Current;
        if (!inv.PayLocal(id, shards, coins)) return false;   // the skill_upgrade op pays on the server
        Quests.Report(Quests.Spend, coins);
        var e = skills.FirstOrDefault(s => s.skill == id);
        if (e == null) skills.Add(e = new SkillEntry { skill = id });
        e.level = lvl + 1;
        if (!SaveSync.applyingFromServer) SaveSync.EnqueueHeroOp(SaveSync.SkillOpUpgrade, id);
        inv.Save();
        Save();
        PlayerXp.Add(PlayerXp.SkillUpgrade(e.level));
        return true;
    }

    // ---------------------------------------------------------------- save

    static PlayerHeroes Load()
    {
        var json = PlayerPrefs.GetString(Key, "");
        PlayerHeroes p = null;
        if (!string.IsNullOrEmpty(json))
        {
            try { p = JsonUtility.FromJson<PlayerHeroes>(json); }
            catch (Exception e) { Debug.LogWarning("Saved hero progress could not be read: " + e.Message); }
        }
        p ??= new PlayerHeroes();
        p.heroes = p.heroes.Where(h => h != null && !string.IsNullOrEmpty(h.hero)).ToList();
        p.skills = p.skills.Where(s => s != null && !string.IsNullOrEmpty(s.skill)).ToList();
        foreach (var h in p.heroes)
        {
            h.rarity = (Rarity)Mathf.Clamp((int)h.rarity, 0, (int)Progression.TopRarity);
            h.level = Mathf.Clamp(h.level, 1, Progression.LevelCap(h.rarity));
            h.xp = Mathf.Max(0, h.xp);
        }
        foreach (var s in p.skills) s.level = Mathf.Clamp(s.level, 1, Progression.MaxSkillLevel);
        return p;
    }

    public void Save()
    {
        SaveSync.FlushPendingHeroOps();
        SaveWithoutHeroFlush();
    }

    internal void SaveWithoutHeroFlush()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
        current = new PlayerHeroes();
        Changed?.Invoke();
    }
}
