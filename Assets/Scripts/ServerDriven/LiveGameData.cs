using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime overlay from the server blueprint. Asset defaults stay in HeroDefinition / SkillDefinition;
/// this layer controls live/summon/roster and text overrides.
/// </summary>
public static class LiveGameData
{
    static readonly Dictionary<string, ServerHeroEntry> heroes = new Dictionary<string, ServerHeroEntry>(StringComparer.Ordinal);
    static readonly Dictionary<string, ServerSkillEntry> skills = new Dictionary<string, ServerSkillEntry>(StringComparer.Ordinal);

    public static int BlueprintVersion { get; private set; }
    public static string Workspace { get; private set; } = "offline";
    public static bool LoadedFromServer { get; private set; }
    public static ServerFeatureFlags FeatureFlags { get; private set; } = new ServerFeatureFlags
    {
        maintenanceMode = false,
        allowSummon = true,
        allowShop = true,
        allowTutorial = true,
        allowWorldMap = true,
        allowAlliances = true,
        allowArena = true,
        allowUnrankedPvp = true,
        allowRankedPvp = true,
        allowChat = true,
        allowRealMoneyIap = true,
    };

    public static bool AllowShop => FeatureFlags.allowShop;
    public static bool AllowTutorial => FeatureFlags.allowTutorial;
    public static bool AllowSummon => FeatureFlags.allowSummon && BlueprintLiveOps.GachaLive;
    public static bool AllowWorldMap => FeatureFlags.allowWorldMap;
    public static bool AllowAlliances => FeatureFlags.allowAlliances;
    public static bool AllowArena => FeatureFlags.allowArena;
    public static bool AllowUnrankedPvp => FeatureFlags.allowUnrankedPvp;
    public static bool AllowRankedPvp => FeatureFlags.allowRankedPvp;
    public static bool AllowChat => FeatureFlags.allowChat;
    public static bool AllowRealMoneyIap => FeatureFlags.allowRealMoneyIap;

    public static event Action Changed;

    public static void UseOfflineDefaults()
    {
        heroes.Clear();
        skills.Clear();
        BlueprintVersion = 0;
        Workspace = "offline";
        LoadedFromServer = false;
        FeatureFlags = new ServerFeatureFlags
        {
            maintenanceMode = false,
            allowSummon = true,
            allowShop = true,
            allowTutorial = true,
            allowWorldMap = true,
            allowAlliances = true,
            allowArena = true,
            allowUnrankedPvp = true,
            allowRankedPvp = true,
            allowChat = true,
            allowRealMoneyIap = true,
        };
        Quests.ClearServerQuests();
        BlueprintRewards.Clear();
        BlueprintSignIn.Clear();
        BlueprintOnboarding.Clear();
        PlayerDeals.InvalidateCatalogCaches();
        Changed?.Invoke();
    }

    public static void Apply(ServerBlueprintFile file, string workspaceLabel)
    {
        heroes.Clear();
        skills.Clear();
        if (file?.heroes != null)
        {
            for (int i = 0; i < file.heroes.Length; i++)
            {
                var h = file.heroes[i];
                if (h != null && !string.IsNullOrEmpty(h.id))
                    heroes[h.id] = h;
            }
        }
        if (file?.skills != null)
        {
            for (int i = 0; i < file.skills.Length; i++)
            {
                var s = file.skills[i];
                if (s != null && !string.IsNullOrEmpty(s.id))
                    skills[s.id] = s;
            }
        }

        BlueprintVersion = file != null ? file.version : 0;
        Workspace = string.IsNullOrEmpty(workspaceLabel) ? "live" : workspaceLabel;
        LoadedFromServer = true;
        FeatureFlags = file?.featureFlags ?? FeatureFlags;
        Quests.ApplyServerQuests(file?.questCatalog, file?.dailyQuestIds, file?.weeklyQuestIds);
        Quests.ApplyServerChests(file?.dailyChests, file?.weeklyChests);
        BlueprintRewards.SetCatalog(file?.rewardCatalog);
        BlueprintSignIn.SetConfig(file?.signIn);
        BlueprintOnboarding.SetConfig(file?.onboarding);
        BlueprintEvents.SetConfig(file?.events);
        BlueprintShop.SetConfig(file?.shop);
        BlueprintLiveOps.SetConfig(file?.gacha, file?.campaign, file?.townFeatures, file?.townSystems, file?.gameRules, file?.progression, file?.mail, file?.strings);
        PlayerDeals.InvalidateCatalogCaches();
        PlayerQuests.NotifyBlueprintReloaded();
        Changed?.Invoke();
    }

    static bool TryHero(string heroId, out ServerHeroEntry row)
    {
        if (string.IsNullOrEmpty(heroId)) { row = null; return false; }
        return heroes.TryGetValue(heroId, out row);
    }

    static bool TrySkill(string skillId, out ServerSkillEntry row)
    {
        if (string.IsNullOrEmpty(skillId)) { row = null; return false; }
        return skills.TryGetValue(skillId, out row);
    }

    /// <summary>When a hero is missing from the blueprint, treat as fully live (safe offline default).</summary>
    public static bool IsLive(string heroId) => !TryHero(heroId, out var r) || r.live;
    public static bool InSummonPool(string heroId) => IsLive(heroId) && (!TryHero(heroId, out var r) || r.inSummonPool);
    public static bool InDeals(string heroId) => IsLive(heroId) && (!TryHero(heroId, out var r) || r.inDeals);
    public static bool ShowInRoster(string heroId) => IsLive(heroId) && (!TryHero(heroId, out var r) || r.showInRoster);

    public static bool IsSkillLive(string skillId) => !TrySkill(skillId, out var r) || r.live;
    public static bool SkillInSummonPool(string skillId) => IsSkillLive(skillId) && (!TrySkill(skillId, out var r) || r.inSummonPool);
    public static bool SkillInDeals(string skillId) => IsSkillLive(skillId) && (!TrySkill(skillId, out var r) || r.inDeals);
    public static bool ShowInSkills(string skillId) => IsSkillLive(skillId) && (!TrySkill(skillId, out var r) || r.showInSkills);

    public static string DisplayName(HeroDefinition def)
    {
        if (def == null) return "";
        if (TryHero(def.name, out var r) && !string.IsNullOrWhiteSpace(r.displayNameOverride))
            return r.displayNameOverride.Trim();
        return def.displayName;
    }

    public static string DisplayName(SkillDefinition def)
    {
        if (def == null) return "";
        if (TrySkill(def.name, out var r) && !string.IsNullOrWhiteSpace(r.displayNameOverride))
            return r.displayNameOverride.Trim();
        return def.DisplayName;
    }

    public static IEnumerable<HeroDefinition> FilterRoster(IEnumerable<HeroDefinition> source)
    {
        if (source == null) yield break;
        foreach (var h in source)
            if (h != null && ShowInRoster(h.name))
                yield return h;
    }

    public static IEnumerable<HeroDefinition> FilterSummon(IEnumerable<HeroDefinition> source)
    {
        if (source == null) yield break;
        foreach (var h in source)
            if (h != null && InSummonPool(h.name))
                yield return h;
    }

    public static IEnumerable<SkillDefinition> FilterSkills(IEnumerable<SkillDefinition> source)
    {
        if (source == null) yield break;
        foreach (var s in source)
            if (s != null && ShowInSkills(s.name))
                yield return s;
    }

    public static IEnumerable<SkillDefinition> FilterSummonSkills(IEnumerable<SkillDefinition> source)
    {
        if (source == null) yield break;
        foreach (var s in source)
            if (s != null && SkillInSummonPool(s.name))
                yield return s;
    }
}