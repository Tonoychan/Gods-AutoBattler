using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Daily sign-in calendar from server blueprint (Events → Calendar tab).</summary>
public static class BlueprintSignIn
{
    static ServerSignInConfig config;

    public static void SetConfig(ServerSignInConfig entry)
    {
        config = entry;
    }

    public static void Clear() => config = null;

    /// <summary>0 when no usable calendar is loaded. Otherwise the blueprint day count (1–31).</summary>
    public static int ConfiguredDayCount
    {
        get
        {
            if (config == null || config.dayRewardIds == null) return 0;
            int n = config.dayRewardIds.Length;
            return n >= 1 && n <= SignIn.MaxDays ? n : 0;
        }
    }

    public static bool HasConfig => ConfiguredDayCount > 0;

    public static int MakeUpCost => HasConfig ? Mathf.Max(0, config.makeUpCost) : SignIn.LegacyMakeUpCost;

    public static int OwnedHeroShards =>
        HasConfig ? Mathf.Max(1, config.ownedHeroShards) : SignIn.LegacyOwnedHeroShards;

    public static HeroDefinition MonthHero(DateTime when)
    {
        if (!HasConfig) return SignIn.LegacyMonthHero(when);
        var cat = GameCatalog.Instance;
        if (cat == null) return null;
        var heroes = cat.heroes.Where(h => h != null).OrderBy(h => h.name, StringComparer.Ordinal).ToList();
        if (heroes.Count == 0) return null;
        int start = Mathf.Max(0, heroes.FindIndex(h => h.name == config.monthHeroStartId.Trim()));
        int months = (when.Year - config.monthHeroAnchorYear) * 12 + (when.Month - config.monthHeroAnchorMonth);
        int i = ((start + months) % heroes.Count + heroes.Count) % heroes.Count;
        return heroes[i];
    }

    public static RewardItem Preview(int day, DateTime when)
    {
        if (!HasConfig || day < 1 || day > ConfiguredDayCount) return SignIn.LegacyPreview(day, when);
        var id = config.dayRewardIds[day - 1];
        var list = BlueprintRewards.Preview(new[] { id });
        if (list == null || list.Count == 0) return SignIn.LegacyPreview(day, when);
        return list[0];
    }

    public static List<RewardItem> Grant(int day, DateTime when)
    {
        if (!HasConfig || day < 1 || day > ConfiguredDayCount) return null;
        var id = config.dayRewardIds[day - 1];
        return BlueprintRewards.Grant(new[] { id });
    }
}