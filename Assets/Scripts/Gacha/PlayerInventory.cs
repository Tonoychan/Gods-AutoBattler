using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>A counted item in the save, by asset name (JsonUtility can't store dictionaries).</summary>
[Serializable]
public class ItemCount
{
    public string id;
    public int count;
}

/// <summary>
/// What the player has collected, saved on the device: coins, owned heroes and equip skills, and shards.
/// 10 shards of a hero / skill can be combined into it (in the Backpack). Shards are kept after that (and a duplicate
/// pull turns into 10 shards), for the star-up system that comes later.
/// Heroes and skills are stored by asset name, looked up in the GameCatalog.
/// </summary>
[Serializable]
public class PlayerInventory
{
    const string Key = "player.inventory";
    public const int LegacyShardsPerUnit = 10;
    public static int ShardsPerUnit => BlueprintLiveOps.ShardsPerUnit;

    /// <summary>The in-game currency (the Coin Mine will produce it; debug menu for now).</summary>
    public int coins;
    /// <summary>Premium currency: rewards, IAP, top-tier PvP / Arena, chapter clears; store packs and currency refills.</summary>
    public int gems;
    /// <summary>Town resources: building upgrades, rebuilds and research cost these (Docs/TownResources.md).</summary>
    public int food, wood, stone;
    public List<string> heroes = new List<string>();
    public List<string> skills = new List<string>();
    public List<ItemCount> heroShards = new List<ItemCount>();
    public List<ItemCount> skillShards = new List<ItemCount>();

    /// <summary>Raised after any change (coins, shards, owned items).</summary>
    public static event Action Changed;

    static PlayerInventory current;
    public static PlayerInventory Current => current ??= Load();

    // ================================================================ queries

    /// <summary>Owned and playable: a seasonal hero that is switched off stays in the save but counts as not owned.</summary>
    public bool OwnsHero(string id) => heroes.Contains(id) && !GameCatalog.IsSeasonal(id);
    public bool OwnsSkill(string id) => skills.Contains(id);
    public int HeroShards(string id) => heroShards.FirstOrDefault(s => s.id == id)?.count ?? 0;
    public int SkillShards(string id) => skillShards.FirstOrDefault(s => s.id == id)?.count ?? 0;
    public bool CanCombineHero(string id) => !heroes.Contains(id) && HeroShards(id) >= ShardsPerUnit;
    public bool CanCombineSkill(string id) => !OwnsSkill(id) && SkillShards(id) >= ShardsPerUnit;

    /// <summary>The owned heroes, in catalog order.</summary>
    public IEnumerable<HeroDefinition> OwnedHeroes(GameCatalog cat) => cat.heroes.Where(h => h != null && OwnsHero(h.name));
    public IEnumerable<SkillDefinition> OwnedSkills(GameCatalog cat) => cat.equipSkills.Where(s => s != null && OwnsSkill(s.name));

    // ================================================================ changes

    /// <param name="reason">Why, for the server (a mock store purchase says "mock_purchase:...", which the server can refuse).</param>
    public void AddCoins(int amount, string reason = "coins")
    {
        if (amount <= 0) return;
        SaveSync.ChangeWallet(SaveSync.Currency.Coins, amount, reason);
    }

    public bool SpendCoins(int amount)
    {
        if (amount < 0) return false;
        if (!SaveSync.ChangeWallet(SaveSync.Currency.Coins, -amount, "spend_coins")) return false;
        Quests.Report(Quests.Spend, amount);
        return true;
    }

    public void AddGems(int amount, string reason = "gems")
    {
        if (amount <= 0) return;
        SaveSync.ChangeWallet(SaveSync.Currency.Gems, amount, reason);
    }

    public bool SpendGems(int amount)
    {
        if (amount < 0) return false;
        return SaveSync.ChangeWallet(SaveSync.Currency.Gems, -amount, "spend_gems");
    }

    // ---------------------------------------------------------------- Town resources

    public int Amount(SaveSync.Currency c) => c switch
    {
        SaveSync.Currency.Coins => coins, SaveSync.Currency.Gems => gems,
        SaveSync.Currency.Food => food, SaveSync.Currency.Wood => wood, _ => stone,
    };

    public void AddResource(SaveSync.Currency c, int amount, string reason = "resource")
    {
        if (amount > 0) SaveSync.ChangeWallet(c, amount, reason);
    }

    public bool CanAfford(ResourceCost cost) => food >= cost.food && wood >= cost.wood && stone >= cost.stone;

    /// <summary>The first resource the bundle needs more of than the player has, or null when it is affordable.</summary>
    public SaveSync.Currency? Short(ResourceCost cost) =>
        food < cost.food ? SaveSync.Currency.Food : wood < cost.wood ? SaveSync.Currency.Wood : stone < cost.stone ? SaveSync.Currency.Stone : (SaveSync.Currency?)null;

    /// <summary>Spends the whole bundle, or nothing when any part is short.</summary>
    public bool Spend(ResourceCost cost, string reason = "spend_resources")
    {
        if (!CanAfford(cost)) return false;
        if (cost.food > 0) SaveSync.ChangeWallet(SaveSync.Currency.Food, -cost.food, reason);
        if (cost.wood > 0) SaveSync.ChangeWallet(SaveSync.Currency.Wood, -cost.wood, reason);
        if (cost.stone > 0) SaveSync.ChangeWallet(SaveSync.Currency.Stone, -cost.stone, reason);
        return true;
    }

    /// <summary>Gives the whole bundle (a refund, a reward, a Store pack).</summary>
    public void Grant(ResourceCost r, string reason = "resources")
    {
        AddResource(SaveSync.Currency.Food, r.food, reason);
        AddResource(SaveSync.Currency.Wood, r.wood, reason);
        AddResource(SaveSync.Currency.Stone, r.stone, reason);
    }

    /// <summary>Uses spare shards of a hero you own (star-up).</summary>
    public bool SpendHeroShards(string id, int n)
    {
        if (n < 0 || HeroShards(id) < n) return false;
        Add(heroShards, id, -n);
        if (!SaveSync.applyingFromServer) SaveSync.EnqueueHeroOp(SaveSync.HeroOpSpendShards, id, n);
        Save();
        return true;
    }

    public bool SpendSkillShards(string id, int n)
    {
        if (n < 0 || SkillShards(id) < n) return false;
        Add(skillShards, id, -n);
        if (!SaveSync.applyingFromServer) SaveSync.EnqueueHeroOp(SaveSync.SkillOpSpendShards, id, n);
        Save();
        return true;
    }

    /// <summary>A whole hero: owned now, or (already owned) 10 of its shards. Returns true if it was new.</summary>
    public bool GrantHero(string id, bool save = true)
    {
        bool isNew = !heroes.Contains(id);
        if (isNew) heroes.Add(id);
        else Add(heroShards, id, ShardsPerUnit);
        if (!SaveSync.applyingFromServer) SaveSync.EnqueueHeroOp(SaveSync.HeroOpGrant, id);
        if (save) Save();
        return isNew;
    }

    public bool GrantSkill(string id, bool save = true)
    {
        bool isNew = !OwnsSkill(id);
        if (isNew) skills.Add(id);
        else Add(skillShards, id, ShardsPerUnit);
        if (!SaveSync.applyingFromServer) SaveSync.EnqueueHeroOp(SaveSync.SkillOpGrant, id);
        if (save) Save();
        return isNew;
    }

    public void AddHeroShards(string id, int n, bool save = true)
    {
        if (n <= 0) return;
        Add(heroShards, id, n);
        if (!SaveSync.applyingFromServer) SaveSync.EnqueueHeroOp(SaveSync.HeroOpGrantShards, id, n);
        if (save) Save();
    }

    /// <summary>Changes shard count without a server op (e.g. star-up bundles spend into one server call).</summary>
    internal bool AdjustHeroShardsLocal(string id, int delta)
    {
        if (delta == 0) return true;
        if (delta < 0 && HeroShards(id) < -delta) return false;
        Add(heroShards, id, delta);
        return true;
    }
    public void AddSkillShards(string id, int n, bool save = true)
    {
        if (n <= 0) return;
        Add(skillShards, id, n);
        if (!SaveSync.applyingFromServer) SaveSync.EnqueueHeroOp(SaveSync.SkillOpGrantShards, id, n);
        if (save) Save();
    }

    /// <summary>Skill shards and coins without server ops (a skill upgrade pays for both in one server call).</summary>
    internal bool PayLocal(string skillId, int shards, int coinCost)
    {
        if (SkillShards(skillId) < shards || coins < coinCost) return false;
        Add(skillShards, skillId, -shards);
        coins -= coinCost;
        return true;
    }

    /// <summary>Turns 10 shards into the hero. False if it is owned already or there are not enough shards.</summary>
    public bool CombineHero(string id)
    {
        if (!CanCombineHero(id)) return false;
        Add(heroShards, id, -ShardsPerUnit);
        heroes.Add(id);
        if (!SaveSync.applyingFromServer) SaveSync.EnqueueHeroOp(SaveSync.HeroOpCombine, id);
        Save();
        return true;
    }

    public bool CombineSkill(string id)
    {
        if (!CanCombineSkill(id)) return false;
        Add(skillShards, id, -ShardsPerUnit);
        skills.Add(id);
        // the server has no skill combine: the same as spending the shards and getting the skill (it used to stay
        // device-only, so the next sync brought the shards back and asked to combine again)
        if (!SaveSync.applyingFromServer)
        {
            SaveSync.EnqueueHeroOp(SaveSync.SkillOpSpendShards, id, ShardsPerUnit);
            SaveSync.EnqueueHeroOp(SaveSync.SkillOpGrant, id);
        }
        Save();
        return true;
    }

    static void Add(List<ItemCount> list, string id, int n)
    {
        var e = list.FirstOrDefault(s => s.id == id);
        if (e == null) list.Add(e = new ItemCount { id = id });
        e.count = Mathf.Max(0, e.count + n);
        if (e.count == 0) list.Remove(e);
    }

    // ================================================================ save

    static PlayerInventory Load()
    {
        var json = PlayerPrefs.GetString(Key, "");
        PlayerInventory inv = null;
        if (!string.IsNullOrEmpty(json))
        {
            try { inv = JsonUtility.FromJson<PlayerInventory>(json); }
            catch (Exception e) { Debug.LogWarning("Saved inventory could not be read: " + e.Message); }
        }
        inv ??= new PlayerInventory();
        inv.Sanitize();
        return inv;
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

    /// <summary>Drops heroes / skills that no longer exist and duplicate entries.</summary>
    void Sanitize()
    {
        var cat = GameCatalog.Instance;
        heroes = heroes.Where(h => !string.IsNullOrEmpty(h) && (cat == null || cat.Hero(h) != null)).Distinct().ToList();
        skills = skills.Where(s => !string.IsNullOrEmpty(s) && (cat == null || cat.Skill(s) != null)).Distinct().ToList();
        heroShards = heroShards.Where(s => s != null && s.count > 0 && (cat == null || cat.Hero(s.id) != null)).ToList();
        skillShards = skillShards.Where(s => s != null && s.count > 0 && (cat == null || cat.Skill(s.id) != null)).ToList();
    }

    /// <summary>Wipes the collection (debug): no coins, heroes, skills or shards.</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
        current = new PlayerInventory();
        SummonLog.ResetAll();
        PlayerLoadouts.ResetAll();
        PlayerHeroes.ResetAll();
        Changed?.Invoke();
    }
}
