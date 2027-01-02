using System;

/// <summary>JSON shape of server/blueprint.json (JsonUtility).</summary>
[Serializable]
public class ServerBlueprintFile
{
    public int schemaVersion;
    public int version;
    public ServerFeatureFlags featureFlags;
    public ServerHeroEntry[] heroes;
    public ServerSkillEntry[] skills;
    public ServerQuestCatalogEntry[] questCatalog;
    public string[] dailyQuestIds;
    public string[] weeklyQuestIds;
    public ServerQuestChestEntry[] dailyChests;
    public ServerQuestChestEntry[] weeklyChests;
    public ServerRewardCatalogEntry[] rewardCatalog;
    public ServerSignInConfig signIn;
    public ServerOnboardingConfig onboarding;
    public ServerEventsConfig events;
    public ServerShopConfig shop;
    public ServerGachaConfig gacha;
    public ServerCampaignConfig campaign;
    public ServerTownFeaturesConfig townFeatures;
    public ServerTownSystemsConfig townSystems;
    public ServerGameRulesConfig gameRules;
    public ServerProgressionConfig progression;
    public ServerMailTemplatesConfig mail;
    public ServerStringsConfig strings;
}

[Serializable]
public class ServerShopConfig
{
    public ServerShopBundleEntry[] bundles;
    public ServerShopGrowthEntry[] growth;
    public ServerShopMonthlyCardEntry[] monthlyCards;
    public ServerShopPackDefaults heroPacks;
    public ServerShopPackDefaults skillPacks;
    public ServerShopCatalogPackEntry[] heroPackEntries;
    public ServerShopCatalogPackEntry[] skillPackEntries;
    public ServerShopStorePackEntry[] gemPacks;
    public ServerShopStorePackEntry[] coinPacks;
    public ServerShopResourcePackEntry[] resourcePacks;
}

[Serializable]
public class ServerShopBundleEntry
{
    public string skuId;
    public string id;
    public bool live;
    public string name;
    public string kicker;
    public string heroId;
    public string priceLabel;
    public string valueLabel;
    public string colorHex;
    public string edgeHex;
    public int periodDays;
    public int periodOffset;
    public int limit;
    public string[] rewardIds;
}

[Serializable]
public class ServerShopGrowthEntry
{
    public string skuId;
    public string id;
    public bool live;
    public int townHall;
    public int playerLevel;
    public string priceLabel;
    public string valueLabel;
    public string[] rewardIds;
}

[Serializable]
public class ServerShopMonthlyCardEntry
{
    public string skuId;
    public string id;
    public bool live;
    public string size;
    public string name;
    public string heroId;
    public string priceLabel;
    public string colorHex;
    public int nowCoins;
    public int nowGems;
    public int dailyCoins;
    public int dailyGems;
    public int dailySkillShards;
    public int weeklyGems;
    public string extraText;
}

[Serializable]
public class ServerShopPackDefaults
{
    public string defaultSkuId;
    public string priceLabel;
    public string valueLabel;
    public string[] rewardIds;
}

[Serializable]
public class ServerShopCatalogPackEntry
{
    public string id;
    public string skuId;
    public bool live;
    public string priceLabel;
    public string valueLabel;
    public string[] rewardIds;
}

[Serializable]
public class ServerShopStorePackEntry
{
    public string skuId;
    public string id;
    public bool live;
    public int amount;
    public string priceLabel;
    public string tag;
    public bool firstX2;
    public int extraPercent;
    public bool best;
    public float iconScale;
}

[Serializable]
public class ServerShopResourcePackEntry
{
    public string skuId;
    public string id;
    public bool live;
    public bool builder;
    public int icon;
    public string label;
    public int food;
    public int wood;
    public int stone;
    public int amount;
    public string priceLabel;
    public int giftCoins;
    public int giftGems;
    public bool firstX2;
    public string tag;
}

[Serializable]
public class ServerEventsConfig
{
    public ServerArenaConfig arena;
    public ServerPvpSeasonConfig pvpSeason;
    public ServerUnrankedConfig unranked;
    public ServerRankedConfig ranked;
}

[Serializable]
public class ServerArenaConfig
{
    public bool live;
    public int townHallUnlock;
    public int attacksPerDay;
    public int rivalCount;
    public int pointsPerFight;
    public int rankWindow;
    public int seasonDays;
    public bool runTownHallTutorial;
    public string featuredHeroId;
    public bool allowExtraAttack;
    public int extraAttackGemCost;
    public ServerEventRewardTier[] rewardTiers;
}

[Serializable]
public class ServerEventRewardTier
{
    public int rankUpTo;
    public string label;
    public string chest;
    public string[] rewardIds;
}

[Serializable]
public class ServerPvpSeasonConfig
{
    public bool useCalendarRosterWindows;
    public ServerPvpSeasonBlock current;
    public ServerPvpSeasonBlock next;
}

[Serializable]
public class ServerPvpSeasonBlock
{
    public string startDate;
    public string endDate;
    public string[] heroIds;
    public string[] skillIds;
}

[Serializable]
public class ServerUnrankedConfig
{
    public bool live;
    public int townHallUnlock;
    public bool quickMatchEnabled;
    public bool tournamentEnabled;
    public int heroXpPerWin;
    public int heroXpPerLoss;
    public int tournamentGemPrize;
}

[Serializable]
public class ServerRankedConfig
{
    public bool live;
    public int townHallUnlock;
    public bool quickMatchEnabled;
    public bool tournamentEnabled;
    public int ladderPlayers;
    public int eloWinMin;
    public int eloWinMax;
    public int eloLossMin;
    public int eloLossMax;
    public int coinsPerWin;
    public int tournamentGemPrize;
    public ServerEventRewardTier[] rewardTiers;
}

[Serializable]
public class ServerOnboardingConfig
{
    public bool enabled;
    public string guideHeroId;
    public string guideDisplayName;
    public float stepDelaySeconds;
    public int startCoins;
    public string firstHeroId;
    public string secondHeroId;
    public string firstSkillId;
    public string thirdHeroId;
    public int level0Coins;
    public int level0XpPerHero;
    public int level0MaxRounds;
    public float level0EnemyPower;
    public bool level0EnemyHpHalf;
    public string[] level0EnemyIds;
    public ServerOnboardingUnlocks unlocks;
    public ServerOnboardingSkipRules skipRules;
    public ServerOnboardingGachaPull[] gachaPulls;
    public ServerOnboardingLineupHints lineupHints;
    public ServerOnboardingStepEntry[] steps;
}

[Serializable]
public class ServerOnboardingUnlocks
{
    public int events;
    public int deals;
    public int mail;
    public int sidePanelExtras;
    public int heroes;
    public int skills;
    public int backpack;
    public int lineup;
    public int campaignLevel0;
    public int openSummon;
}

[Serializable]
public class ServerOnboardingSkipRules
{
    public bool skipIfShrineAlreadyBuilt;
    public int shrineBuiltStep;
}

[Serializable]
public class ServerOnboardingGachaPull
{
    public int stepId;
    public int pulls;
    public string mode;
    public string forcedId;
    public ServerOnboardingGachaWeight[] weights;
}

[Serializable]
public class ServerOnboardingGachaWeight
{
    public string id;
    public float weight;
}

[Serializable]
public class ServerOnboardingLineupHints
{
    public int hero1CellX;
    public int hero1CellY;
    public int hero2CellX;
    public int hero2CellY;
    public int moveHero2CellX;
    public int moveHero2CellY;
    public int equipSlotIndex;
    public string equipSkillId;
}

[Serializable]
public class ServerOnboardingStepEntry
{
    public int stepId;
    public string message;
    public string targetId;
    public bool tapAnywhere;
}

[Serializable]
public class ServerSignInConfig
{
    public int makeUpCost;
    public int ownedHeroShards;
    public string monthHeroStartId;
    public int monthHeroAnchorYear;
    public int monthHeroAnchorMonth;
    public string[] dayRewardIds;
}

[Serializable]
public class ServerFeatureFlags
{
    public bool maintenanceMode;
    public bool allowSummon;
    public bool allowShop;
    /// <summary>When false, skip all in-game tutorials (onboarding, quests, Town Hall III, battle/lineup guides).</summary>
    public bool allowTutorial;
    public bool allowWorldMap;
    public bool allowAlliances;
    public bool allowArena;
    public bool allowUnrankedPvp;
    public bool allowRankedPvp;
    public bool allowChat;
    public bool allowRealMoneyIap;
}

[Serializable]
public class ServerGachaConfig
{
    public bool live;
    public string displayName;
    public float heroWeight;
    public float skillWeight;
    public float heroShardWeight;
    public float skillShardWeight;
    public int shardsMin;
    public int shardsMax;
    public int summonCostAtShrineLevel1;
    public int summonCostDropPerTwoShrineLevels;
}

[Serializable]
public class ServerCampaignConfig
{
    public bool live;
    public int levelsPerArea;
    public int levelFirstClearGems;
    public int chapterBossGemBase;
    public int chapterBossGemPerArea;
    /// <summary>Each chapter's hero for its first clear (world-server CampaignFights.ChapterHero); empty = the built-in list.</summary>
    public string[] chapterHeroes;
    public ServerCampaignLevelOverride[] levelOverrides;
}

[Serializable]
public class ServerCampaignLevelOverride
{
    public string levelId;
    public bool live;
    public string[] rewardIds;
}

[Serializable]
public class ServerTownFeaturesConfig
{
    public ServerTownFeatureEntry[] features;
}

[Serializable]
public class ServerTownFeatureEntry
{
    public string id;
    public bool live;
    public string displayName;
    public int townHall;
    public int stage = -1;   // campaign levels cleared that open it (10 = 1-10), 0 = the Town Hall does; -1 = not set
    public bool built;
    public string description;
}

/// <summary>Admin: Live ops > Game rules. The depots' and caravans' part is the world server's (GameRules.cs), which tells the game.</summary>
[Serializable]
public class ServerGameRulesConfig { public ServerResearchRules allianceResearch; public ServerCountdownRules battleCountdown; public ServerAnalyticsRules analytics; public ServerAdsRules ads; public ServerCampaignRules campaign; }
/// <summary>Admin: Game rules &gt; Campaign XP (world-server GameRules.CampaignWinXp). 0 = built in.</summary>
[Serializable]
public class ServerCampaignRules { public int winXp; }
/// <summary>Admin: Live ops &gt; Game rules &gt; Rewarded ads (Store &gt; Free; world-server GameRules.AdOffer). 0 = built in.</summary>
[Serializable]
public class ServerAdsRules { public bool rewarded = true; public int coins, coinsPerDay, gems, gemsPerDay, shards, shardsPerDay; }
/// <summary>Admin: Live ops &gt; Game rules &gt; Analytics (Docs/Analytics.md). Every switch starts on: a missing one (an
/// older blueprint) keeps its initializer, so nothing is switched off by accident.</summary>
[Serializable]
public class ServerAnalyticsRules
{
    public bool on = true, currency = true, resources = true, shards = true, unlocks = true, activity = true, world = true,
        rewards = true, achievements = true, lineup = true, levels = true, screens = true, purchases = true, ads = true;
}
/// <summary>JsonUtility makes an empty one of a missing one: without its numbers a switch means nothing.</summary>
[Serializable]
public class ServerResearchRules { public bool limitOn; public int coinsPerDay, coinsPerLevel, coinsPerAllianceCoin; }
[Serializable]
public class ServerCountdownRules { public bool live; public float secondsPerNumber; }

[Serializable]
public class ServerTownSystemsConfig
{
    public ServerCoinMineConfig coinMine;
    public ServerGurukulConfig gurukul;
    public ServerKuberaMarketConfig kuberaMarket;
    public ServerYagnaConfig yagna;
    public ServerTirthaConfig tirtha;
}

[Serializable]
public class ServerCoinMineConfig { public int rateBasePerHour; public int ratePerLevel; }
[Serializable]
public class ServerGurukulConfig { public bool live; public int foodPerHour; public int xpPerHour; public int maxSlots; public float bonusPercentPerLevel; }
[Serializable]
public class ServerKuberaMarketConfig { public int tradeBackPercentAtLevel1; public int tradeBackPercentAtMaxLevel; public int dailyLimitAtLevel1; public int dailyLimitAtMaxLevel; }
[Serializable]
public class ServerYagnaConfig
{
    public int baseDurationMinutes, durationMinutesPerLevel, foodWoodCostPerLevel;
    public float strengthPercentPerLevel, stoneCostFactor;
    public float harvestBonus, builderReduction, scholarReduction, teacherBonus, fortuneBonus;   // 0.15 = 15% at Altar level I
}
[Serializable]
public class ServerTirthaConfig { public int offersPerDayAtLevel1; }

[Serializable]
public class ServerProgressionConfig
{
    public int shardsPerUnit;
    public int coinsPerGem;
    public bool starUpUsesRarityTable;
}

[Serializable]
public class ServerMailTemplatesConfig
{
    public ServerMailTemplateEntry[] templates;
}

[Serializable]
public class ServerMailTemplateEntry
{
    public string id;
    public bool live;
    public string title;
    public string body;
    public string[] rewardIds;
}

[Serializable]
public class ServerStringsConfig
{
    public ServerStringEntry[] entries;
}

[Serializable]
public class ServerStringEntry
{
    public string key;
    public string value;
}

[Serializable]
public class ServerHeroEntry
{
    public string id;
    public bool live;
    public bool inSummonPool;
    public bool inDeals;
    public bool showInRoster;
    public string displayNameOverride;
    public string descriptionOverride;
    public string signatureSkillId;
    public int maxHealthOverride;
}

[Serializable]
public class ServerSkillEntry
{
    public string id;
    public bool live;
    public bool inSummonPool;
    public bool inDeals;
    public bool showInSkills;
    public string displayNameOverride;
    public string descriptionOverride;
}

[Serializable]
public class ServerQuestCatalogEntry
{
    public string id;
    public string name;
    public string kind;
    public int goal;
    public int points;
    public string iconImage;
    public string go;
    public string colorHex;
}

[Serializable]
public class ServerQuestChestEntry
{
    public int pointsRequired;
    public string chestSprite;
    public string[] rewardIds;
}

[Serializable]
public class ServerRewardCatalogEntry
{
    public string id;
    public string type;
    public int amount;
    public string heroId;
    public string skillId;
}