using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>First-launch tutorial tuning from server blueprint (guide hero, gacha grants, Level 0, step overrides).</summary>
public static class BlueprintOnboarding
{
    static ServerOnboardingConfig config;

    public static void SetConfig(ServerOnboardingConfig entry) => config = entry;

    public static void Clear() => config = null;

    public static bool HasConfig => config != null;

    public static bool Enabled => !HasConfig || config.enabled;

    public static string GuideHeroId =>
        HasConfig && !string.IsNullOrWhiteSpace(config.guideHeroId) ? config.guideHeroId.Trim() : "Vishvakarma";

    public static string GuideDisplayName =>
        HasConfig && !string.IsNullOrWhiteSpace(config.guideDisplayName)
            ? config.guideDisplayName.Trim()
            : GuideHeroId;

    public static float StepDelaySeconds =>
        HasConfig && config.stepDelaySeconds > 0f ? config.stepDelaySeconds : 0.3f;

    public static int StartCoins => HasConfig ? Mathf.Max(0, config.startCoins) : Onboarding.LegacyStartCoins;

    public static string FirstHeroId =>
        HasConfig && !string.IsNullOrWhiteSpace(config.firstHeroId) ? config.firstHeroId.Trim() : Onboarding.LegacyFirstHeroId;

    public static string SecondHeroId =>
        HasConfig && !string.IsNullOrWhiteSpace(config.secondHeroId) ? config.secondHeroId.Trim() : Onboarding.LegacySecondHeroId;

    public static string FirstSkillId =>
        HasConfig && !string.IsNullOrWhiteSpace(config.firstSkillId) ? config.firstSkillId.Trim() : Onboarding.LegacyFirstSkillId;

    public static string ThirdHeroId =>
        HasConfig && !string.IsNullOrWhiteSpace(config.thirdHeroId) ? config.thirdHeroId.Trim() : Onboarding.LegacyThirdHeroId;

    public static int Level0Coins => HasConfig ? Mathf.Max(0, config.level0Coins) : Onboarding.LegacyLevel0Coins;

    public static int Level0XpPerHero => HasConfig ? Mathf.Max(0, config.level0XpPerHero) : Onboarding.LegacyLevel0Xp;

    public static int Level0MaxRounds => HasConfig ? Mathf.Max(1, config.level0MaxRounds) : 50;

    public static float Level0EnemyPower =>
        HasConfig ? Mathf.Clamp(config.level0EnemyPower, 0.05f, 2f) : 0.5f;

    public static bool Level0EnemyHpHalf => !HasConfig || config.level0EnemyHpHalf;

    public static string[] Level0EnemyIds
    {
        get
        {
            if (HasConfig && config.level0EnemyIds != null && config.level0EnemyIds.Length > 0)
                return config.level0EnemyIds;
            return Onboarding.LegacyLevel0EnemyIds;
        }
    }

    /// <summary>0 in JSON means use the client legacy step (JsonUtility default).</summary>
    static int Unlock(int value, int legacy) => value != 0 ? value : legacy;

    public static int UnlockEvents => HasConfig && config.unlocks != null
        ? Unlock(config.unlocks.events, Onboarding.Done)
        : Onboarding.Done;

    public static int UnlockDeals => HasConfig && config.unlocks != null
        ? Unlock(config.unlocks.deals, Onboarding.Done)
        : Onboarding.Done;

    public static int UnlockMail => HasConfig && config.unlocks != null
        ? Unlock(config.unlocks.mail, Onboarding.Done)
        : Onboarding.Done;

    public static int UnlockSidePanelExtras => HasConfig && config.unlocks != null
        ? Unlock(config.unlocks.sidePanelExtras, Onboarding.Done)
        : Onboarding.Done;

    public static int UnlockHeroes => HasConfig && config.unlocks != null
        ? Unlock(config.unlocks.heroes, Onboarding.OpenHeroes)
        : Onboarding.OpenHeroes;

    public static int UnlockSkills => HasConfig && config.unlocks != null
        ? Unlock(config.unlocks.skills, Onboarding.OpenSkills)
        : Onboarding.OpenSkills;

    public static int UnlockBackpack => HasConfig && config.unlocks != null
        ? Unlock(config.unlocks.backpack, Onboarding.OpenSkills)
        : Onboarding.OpenSkills;

    public static int UnlockLineup => HasConfig && config.unlocks != null
        ? Unlock(config.unlocks.lineup, Onboarding.OpenLineup)
        : Onboarding.OpenLineup;

    public static int UnlockTapLevel0 => HasConfig && config.unlocks != null
        ? Unlock(config.unlocks.campaignLevel0, Onboarding.TapLevel0)
        : Onboarding.TapLevel0;

    public static int UnlockHudSummon => HasConfig && config.unlocks != null
        ? Unlock(config.unlocks.openSummon, Onboarding.Done)
        : Onboarding.Done;

    public static bool SkipIfShrineAlreadyBuilt =>
        !HasConfig || config.skipRules == null || config.skipRules.skipIfShrineAlreadyBuilt;

    public static int ShrineBuiltSkipStep => HasConfig && config.skipRules != null
        ? Mathf.Max(Onboarding.RebuildShrine, config.skipRules.shrineBuiltStep)
        : Onboarding.Done;

    /// <summary>The blueprint's lineup cells, or null for the built-in ones. JsonUtility never leaves the object null: a
    /// blueprint without them reads as all zeros (both heroes on one cell), which broke the lineup tutorial.</summary>
    static ServerOnboardingLineupHints Hints =>
        config?.lineupHints is { } h && (h.hero1CellX != h.hero2CellX || h.hero1CellY != h.hero2CellY) ? h : null;

    public static Vector2Int LineupHero1Cell => Cell(Hints?.hero1CellX, Hints?.hero1CellY, 0, 1);

    public static Vector2Int LineupHero2Cell => Cell(Hints?.hero2CellX, Hints?.hero2CellY, 0, 2);

    public static Vector2Int LineupMoveHero2Cell => Cell(Hints?.moveHero2CellX, Hints?.moveHero2CellY, 1, 2);

    public static int LineupEquipSlotIndex =>
        HasConfig && config.lineupHints != null ? Mathf.Clamp(config.lineupHints.equipSlotIndex, 0, 1) : 0;

    public static string LineupEquipSkillId =>
        HasConfig && !string.IsNullOrWhiteSpace(config.lineupHints?.equipSkillId)
            ? config.lineupHints.equipSkillId.Trim()
            : FirstSkillId;

    static Vector2Int Cell(int? x, int? y, int dx, int dy) =>
        new Vector2Int(x ?? dx, y ?? dy);

    public static string Message(int step, string fallback)
    {
        var entry = StepEntry(step);
        return entry != null && !string.IsNullOrWhiteSpace(entry.message) ? entry.message : fallback;
    }

    public static string TargetId(int step) => StepEntry(step)?.targetId?.Trim();

    public static bool TapAnywhere(int step, bool fallback = false)
    {
        var entry = StepEntry(step);
        return entry != null && entry.tapAnywhere ? true : fallback;
    }

    static ServerOnboardingStepEntry StepEntry(int step)
    {
        if (!HasConfig || config.steps == null) return null;
        foreach (var s in config.steps)
            if (s != null && s.stepId == step) return s;
        return null;
    }

 
    public static void ApplyGuidePortrait(Image guideImage)
    {
        if (guideImage == null) return;
        var hero = GameCatalog.Instance?.Hero(GuideHeroId);
        if (hero == null) return;
        var spr = HeroMenuArt.Portrait(hero);
        if (spr != null) guideImage.sprite = spr;
    }

    /// <summary>Clears forced pulls, then applies blueprint entry for this tutorial step (or legacy defaults).</summary>
    public static bool ApplyGachaForStep(int step)
    {
        GachaBanner.ForcedHero = null;
        GachaBanner.ForcedHeroShards = null;
        GachaBanner.ForcedSkillShards = null;

        // a chosen civilization gives its own heroes (Docs/Civilizations.md): the blueprint's hero pulls are another civ's,
        // and the server refuses those for this player (GachaService.TutorialIds)
        bool civ = CivClient.Mine != null;
        if (HasConfig && config.gachaPulls != null)
        {
            foreach (var p in config.gachaPulls)
            {
                if (p == null || p.stepId != step) continue;
                if (civ && p.mode != null && p.mode.Contains("Hero")) continue;
                switch (p.mode)
                {
                    case "forcedHero":
                        if (!string.IsNullOrWhiteSpace(p.forcedId)) GachaBanner.ForcedHero = p.forcedId.Trim();
                        return true;
                    case "forcedHeroShards":
                        if (!string.IsNullOrWhiteSpace(p.forcedId)) GachaBanner.ForcedHeroShards = p.forcedId.Trim();
                        return true;
                    case "forcedSkillShards":
                        if (!string.IsNullOrWhiteSpace(p.forcedId)) GachaBanner.ForcedSkillShards = p.forcedId.Trim();
                        return true;
                    case "weightedHero":
                        var h = PickWeighted(p.weights);
                        if (!string.IsNullOrEmpty(h)) GachaBanner.ForcedHero = h;
                        return true;
                    case "weightedHeroShards":
                        var hs = PickWeighted(p.weights);
                        if (!string.IsNullOrEmpty(hs)) GachaBanner.ForcedHeroShards = hs;
                        return true;
                    case "weightedSkillShards":
                        var ss = PickWeighted(p.weights);
                        if (!string.IsNullOrEmpty(ss)) GachaBanner.ForcedSkillShards = ss;
                        return true;
                }
            }
        }

        switch (step)
        {
            case Onboarding.SummonOnce:
                GachaBanner.ForcedHero = Onboarding.FirstHeroName;   // the civ's first hero, else the default
                return true;
            case Onboarding.SummonTenHero:
                GachaBanner.ForcedHeroShards = Onboarding.SecondHeroName;
                return true;
            case Onboarding.SummonTenSkill:
                GachaBanner.ForcedSkillShards = FirstSkillId;
                return true;
        }

        return false;
    }

    static string PickWeighted(ServerOnboardingGachaWeight[] weights)
    {
        if (weights == null || weights.Length == 0) return null;
        float total = 0f;
        foreach (var w in weights)
            if (w != null && w.weight > 0f && !string.IsNullOrWhiteSpace(w.id)) total += w.weight;
        if (total <= 0f) return null;
        float roll = UnityEngine.Random.value * total;
        foreach (var w in weights)
        {
            if (w == null || w.weight <= 0f || string.IsNullOrWhiteSpace(w.id)) continue;
            roll -= w.weight;
            if (roll <= 0f) return w.id.Trim();
        }

        return weights[weights.Length - 1].id.Trim();
    }
}