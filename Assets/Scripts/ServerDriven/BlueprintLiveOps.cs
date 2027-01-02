using System.Collections.Generic;
using UnityEngine;

/// <summary>Live-ops tuning from blueprint (gacha, campaign gems, town features/systems, progression, strings).</summary>
public static class BlueprintLiveOps
{
    static ServerGachaConfig gacha;
    static ServerCampaignConfig campaign;
    static ServerTownFeaturesConfig townFeatures;
    static ServerTownSystemsConfig townSystems;
    static ServerGameRulesConfig rules;
    static ServerProgressionConfig progression;
    static ServerMailTemplatesConfig mail;
    static ServerStringsConfig strings;
    static readonly Dictionary<string, string> stringMap = new Dictionary<string, string>();
    static readonly Dictionary<string, ServerTownFeatureEntry> featureMap = new Dictionary<string, ServerTownFeatureEntry>();

    public static void SetConfig(
        ServerGachaConfig g,
        ServerCampaignConfig c,
        ServerTownFeaturesConfig tf,
        ServerTownSystemsConfig ts,
        ServerGameRulesConfig gr,
        ServerProgressionConfig p,
        ServerMailTemplatesConfig m,
        ServerStringsConfig s)
    {
        gacha = g;
        campaign = c;
        townFeatures = tf;
        townSystems = ts;
        rules = gr;
        progression = p;
        mail = m;
        strings = s;
        featureMap.Clear();
        stringMap.Clear();
        if (tf?.features != null)
        {
            foreach (var f in tf.features)
            {
                if (f != null && !string.IsNullOrEmpty(f.id))
                    featureMap[f.id] = f;
            }
        }
        if (s?.entries != null)
        {
            foreach (var e in s.entries)
            {
                if (e != null && !string.IsNullOrEmpty(e.key))
                    stringMap[e.key] = e.value ?? "";
            }
        }
    }

    public static bool GachaLive => gacha == null || gacha.live;
    public static float HeroWeight => gacha?.heroWeight > 0 ? gacha.heroWeight : 1f;
    public static float SkillWeight => gacha?.skillWeight > 0 ? gacha.skillWeight : 4f;
    public static float HeroShardWeight => gacha?.heroShardWeight > 0 ? gacha.heroShardWeight : 45f;
    public static float SkillShardWeight => gacha?.skillShardWeight > 0 ? gacha.skillShardWeight : 50f;
    public static int ShardsMin => gacha != null && gacha.shardsMin > 0 ? gacha.shardsMin : 1;
    public static int ShardsMax => gacha != null && gacha.shardsMax >= ShardsMin ? gacha.shardsMax : 3;

    public static int SummonCost(int shrineLevel)
    {
        int baseCost = gacha?.summonCostAtShrineLevel1 > 0 ? gacha.summonCostAtShrineLevel1 : 200;
        int drop = gacha?.summonCostDropPerTwoShrineLevels ?? 5;
        int lvl = Mathf.Clamp(shrineLevel, 1, Buildings.MaxLevel);
        return Mathf.Max(1, baseCost - drop * (lvl - 1) / 2);   // the server's SummonCost must give the same
    }

    public static int LevelsPerArea => campaign?.levelsPerArea > 0 ? campaign.levelsPerArea : 10;

    /// <summary>The hero a chapter's first clear gives (or 10 of its shards when owned): the server's list
    /// (CampaignFights.DefaultChapterHeroes, or the blueprint's), null when none.</summary>
    public static string ChapterHero(int area)
    {
        if (campaign?.chapterHeroes is { Length: > 0 } list) return area >= 0 && area < list.Length && !string.IsNullOrEmpty(list[area]) ? list[area] : null;
        return area >= 0 && area < DefaultChapterHeroes.Length ? DefaultChapterHeroes[area] : null;
    }
    static readonly string[] DefaultChapterHeroes =
    {
        "Lakshmi", "Ares", "Artemis", "Krishna", "Freya", "Osiris", "Rama", "Baldur", "Set", "Hera",
        "Kali", "Loki", "Guanyin", "Poseidon", "SunWukong", "Hades", "Amaterasu", "Ra", "Durga", "Shiva",
    };
    public static int LevelFirstClearGems => campaign?.levelFirstClearGems >= 0 ? campaign.levelFirstClearGems : 5;
    public static int ChapterBossGemBase => campaign?.chapterBossGemBase >= 0 ? campaign.chapterBossGemBase : 10;
    public static int ChapterBossGemPerArea => campaign?.chapterBossGemPerArea >= 0 ? campaign.chapterBossGemPerArea : 5;
    public static bool CampaignLive => campaign == null || campaign.live;

    public static bool IsChapterBossLevel(int levelIndex) =>
        levelIndex >= 0 && (levelIndex + 1) % LevelsPerArea == 0;

    public static int ChapterFirstClearGems(int levelIndex)
    {
        if (levelIndex < 0) return 0;
        if (!IsChapterBossLevel(levelIndex)) return LevelFirstClearGems;
        int area = levelIndex / LevelsPerArea;
        return ChapterBossGemBase + ChapterBossGemPerArea * area;
    }

    public static int RequiredTownHall(string featureId)
    {
        if (featureMap.TryGetValue(featureId, out var f) && f.live && f.townHall > 0)
            return f.townHall;
        return TownFeatures.LegacyRequiredTownHall(featureId);
    }

    /// <summary>The blueprint's campaign stage for a feature, or -1 when it doesn't say.</summary>
    public static int RequiredStage(string featureId) =>
        featureMap.TryGetValue(featureId, out var f) && f.live ? f.stage : -1;

    public static bool FeatureLive(string featureId)
    {
        if (!featureMap.TryGetValue(featureId, out var f)) return true;
        return f.live;
    }

    public static int ShardsPerUnit => progression?.shardsPerUnit > 0 ? progression.shardsPerUnit : PlayerInventory.LegacyShardsPerUnit;
    public static int CoinsPerGem => progression?.coinsPerGem > 0 ? progression.coinsPerGem : Gems.LegacyCoinsPerGem;

    public static string StringOrDefault(string key, string fallback) =>
        stringMap.TryGetValue(key, out var v) && !string.IsNullOrEmpty(v) ? v : fallback;

    /// <summary>A blueprint number, or the built-in one when it is missing (0). The world server does the same (Blueprint.Number).</summary>
    public static int Or(int? v, int fallback) => v > 0 ? v.Value : fallback;
    public static float Or(float? v, float fallback) => v > 0f ? v.Value : fallback;

    /// <summary>Coins a player may give to alliance research a day; int.MaxValue = no limit. The world server has the same rules (GameRules.cs).</summary>
    public static int ResearchPerDay => rules?.allianceResearch is { coinsPerDay: > 0 } r ? r.limitOn ? r.coinsPerDay : int.MaxValue : 20000;
    public static int ResearchCoinsPerLevel => Or(rules?.allianceResearch?.coinsPerLevel, 20000);
    public static int ResearchCoinsPerAllianceCoin => Or(rules?.allianceResearch?.coinsPerAllianceCoin, 100);
    /// <summary>Seconds for each of 3, 2, 1 before a fight; 0 = no countdown.</summary>
    /// <summary>An analytics category switched on in the admin tool (Tracking.Event checks it); on without a blueprint.</summary>
    public static bool Track(string category)
    {
        var a = rules?.analytics;
        if (a == null) return true;
        if (!a.on) return false;
        return category switch
        {
            "currency" => a.currency, "resources" => a.resources, "shards" => a.shards, "unlocks" => a.unlocks, "activity" => a.activity,
            "world" => a.world, "rewards" => a.rewards, "achievements" => a.achievements, "lineup" => a.lineup, "levels" => a.levels,
            "screens" => a.screens, "purchases" => a.purchases, "ads" => a.ads, _ => true,
        };
    }

    /// <summary>XP each hero gets for a campaign win, any stage (the admin's number; the server's counts).</summary>
    public static int CampaignWinXp => Or(rules?.campaign?.winXp, 60);

    /// <summary>Store &gt; Free on (the admin's switch); the server refuses the reward when it is off.</summary>
    public static bool RewardedAds => rules?.ads?.rewarded ?? true;
    /// <summary>Store &gt; Free: (id, amount, views a day) of coins, gems and hero shards; the world server has the same (GameRules.AdOffer).</summary>
    public static (string id, int amount, int perDay)[] AdOffers
    {
        get
        {
            var a = rules?.ads;
            return new[] { ("coins", Or(a?.coins, 1000), Or(a?.coinsPerDay, 5)), ("gems", Or(a?.gems, 10), Or(a?.gemsPerDay, 3)), ("shards", Or(a?.shards, 3), Or(a?.shardsPerDay, 3)) };
        }
    }

    public static float CountdownSeconds => rules?.battleCountdown is { secondsPerNumber: > 0f } c ? c.live ? c.secondsPerNumber : 0f : 0.8f;

    public static ServerCoinMineConfig CoinMine => townSystems?.coinMine;
    public static ServerKuberaMarketConfig Market => townSystems?.kuberaMarket;
    public static ServerYagnaConfig Yagna => townSystems?.yagna;
    public static ServerTirthaConfig Tirtha => townSystems?.tirtha;
    public static ServerGurukulConfig Gurukul => townSystems?.gurukul;
    public static bool GurukulLive => townSystems?.gurukul == null || townSystems.gurukul.live;
}