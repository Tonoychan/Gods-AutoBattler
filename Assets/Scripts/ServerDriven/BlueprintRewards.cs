using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Grants blueprint reward catalog entries to inventory and builds RewardItem for UI.</summary>
public static class BlueprintRewards
{
    static readonly Dictionary<string, ServerRewardCatalogEntry> Catalog = new Dictionary<string, ServerRewardCatalogEntry>(System.StringComparer.Ordinal);

    public static void SetCatalog(ServerRewardCatalogEntry[] entries)
    {
        Catalog.Clear();
        if (entries == null) return;
        for (int i = 0; i < entries.Length; i++)
        {
            var e = entries[i];
            if (e != null && !string.IsNullOrEmpty(e.id))
                Catalog[e.id] = e;
        }
    }

    public static void Clear() => Catalog.Clear();

    /// <summary>Adds entries the server sent with a feature (e.g. the beginner login) that the catalog doesn't have yet.</summary>
    public static void AddMissing(ServerRewardCatalogEntry[] entries)
    {
        if (entries == null) return;
        foreach (var e in entries)
            if (e != null && !string.IsNullOrEmpty(e.id) && !Catalog.ContainsKey(e.id)) Catalog[e.id] = e;
    }

    public static bool HasCatalog => Catalog.Count > 0;

    public static List<RewardItem> Preview(string[] rewardIds, string arenaFeaturedHeroId = null) =>
        CollectRewardItems(rewardIds, grant: false, arenaFeaturedHeroId);

    public static List<RewardItem> Grant(string[] rewardIds, string arenaFeaturedHeroId = null) =>
        CollectRewardItems(rewardIds, grant: true, arenaFeaturedHeroId);

    static List<RewardItem> CollectRewardItems(string[] rewardIds, bool grant, string arenaFeaturedHeroId)
    {
        var list = new List<RewardItem>();
        if (rewardIds == null) return list;
        for (int i = 0; i < rewardIds.Length; i++)
        {
            var item = ToRewardItem(rewardIds[i], grant, arenaFeaturedHeroId);
            if (item != null) list.Add(item);
        }
        return RewardItem.Merge(list);
    }

    static HeroDefinition ResolveArenaFeaturedHero(GameCatalog cat, string catalogHeroId, string seasonFeaturedId)
    {
        if (cat == null) return null;
        if (!string.IsNullOrWhiteSpace(catalogHeroId))
            return cat.Hero(catalogHeroId.Trim());
        if (!string.IsNullOrWhiteSpace(seasonFeaturedId))
            return cat.Hero(seasonFeaturedId.Trim());
        var forced = BlueprintEvents.ArenaFeaturedHeroId;
        if (!string.IsNullOrWhiteSpace(forced))
            return cat.Hero(forced);
        return Arena.FeaturedHero();
    }

    static HeroDefinition ResolveHero(GameCatalog cat, string heroId)
    {
        if (cat == null) return null;
        if (!string.IsNullOrWhiteSpace(heroId))
            return cat.Hero(heroId.Trim());
        var heroes = cat.heroes.Where(h => h != null).ToList();
        return heroes.Count > 0 ? heroes[Random.Range(0, heroes.Count)] : null;
    }

    static SkillDefinition ResolveSkill(GameCatalog cat, string skillId)
    {
        if (cat == null) return null;
        if (!string.IsNullOrWhiteSpace(skillId))
            return cat.Skill(skillId.Trim());
        var skills = cat.equipSkills.Where(s => s != null).ToList();
        return skills.Count > 0 ? skills[Random.Range(0, skills.Count)] : null;
    }

    static RewardItem ToRewardItem(string rewardId, bool grant, string arenaFeaturedHeroId = null)
    {
        if (string.IsNullOrEmpty(rewardId) || !Catalog.TryGetValue(rewardId, out var e))
            return null;
        var cat = GameCatalog.Instance;
        var inv = grant ? PlayerInventory.Current : null;
        var type = (e.type ?? "").Trim().ToLowerInvariant();
        int amount = Mathf.Max(1, e.amount);

        switch (type)
        {
            case "coins":
                if (grant) inv.AddCoins(amount);
                return RewardItem.Coins(amount);
            case "gems":
                if (grant) inv.AddGems(amount);
                return RewardItem.Gems(amount);
            case "alliancecoins":
                // Alliance wallet is separate from PlayerInventory — preview only until hooked up.
                return RewardItem.AllianceCoins(amount);
            case "hero":
                var h = cat?.Hero(e.heroId);
                if (h == null) return null;
                if (grant) inv.GrantHero(h.name, true);
                return RewardItem.NewHero(h);
            case "arenafeaturedhero":
                var featured = ResolveArenaFeaturedHero(cat, e.heroId, arenaFeaturedHeroId);
                if (featured == null) return null;
                if (grant) inv.GrantHero(featured.name, true);
                return RewardItem.NewHero(featured);
            case "skill":
                var s = cat?.Skill(e.skillId);
                if (s == null) return null;
                if (grant) inv.GrantSkill(s.name, true);
                return RewardItem.NewSkill(s);
            case "monthhero":
                var monthH = BlueprintSignIn.MonthHero(GameClock.Now);
                if (monthH == null) return null;
                if (grant)
                {
                    if (inv.GrantHero(monthH.name))
                        return RewardItem.NewHero(monthH);
                    inv.AddHeroShards(monthH.name, BlueprintSignIn.OwnedHeroShards);
                    return RewardItem.HeroShards(monthH, BlueprintSignIn.OwnedHeroShards);
                }
                var checkInv = PlayerInventory.Current;
                if (checkInv != null && checkInv.OwnsHero(monthH.name))
                    return RewardItem.HeroShards(monthH, BlueprintSignIn.OwnedHeroShards);
                return RewardItem.NewHero(monthH);
            case "monthheroshards":
                var monthHs = BlueprintSignIn.MonthHero(GameClock.Now);
                if (monthHs == null) return null;
                if (grant) inv.AddHeroShards(monthHs.name, amount);
                return RewardItem.HeroShards(monthHs, amount);
            case "heroshards":
                var hh = ResolveHero(cat, e.heroId);
                if (hh == null) return null;
                if (grant) inv.AddHeroShards(hh.name, amount);
                return RewardItem.HeroShards(hh, amount);
            case "skillshards":
                var ss = ResolveSkill(cat, e.skillId);
                if (ss == null) return null;
                if (grant) inv.AddSkillShards(ss.name, amount);
                return RewardItem.SkillShards(ss, amount);
            case "xpscroll":
                // Future: inventory hook
                return new RewardItem { kind = RewardKind.XpScroll, amount = amount };
            case "summon":   // the server rolls them when the chest opens; here only shown
                return new RewardItem { kind = RewardKind.Summon, amount = amount };
            case "upgradestone":
                return new RewardItem { kind = RewardKind.UpgradeStone, amount = amount };
            default:
                Debug.LogWarning($"Blueprint reward '{rewardId}': unknown type '{e.type}'");
                return null;
        }
    }
}