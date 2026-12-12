using UnityEngine;
using UnityEngine.UI;

/// <summary>First-launch tutorial tuning from server blueprint (guide hero, gacha grants, Level 0).</summary>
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

    public static void ApplyGuidePortrait(Image guideImage)
    {
        if (guideImage == null) return;
        var hero = GameCatalog.Instance?.Hero(GuideHeroId);
        if (hero == null) return;
        var spr = HeroMenuArt.Portrait(hero);
        if (spr != null) guideImage.sprite = spr;
    }
}