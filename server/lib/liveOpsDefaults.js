"use strict";

const TOWN_FEATURE_IDS = [
  { id: "DailyQuests", name: "Daily Quests", townHall: 2, stage: 5, built: true },
  { id: "Research", name: "Research", townHall: 3, stage: 0, built: true },
  { id: "Alliances", name: "Alliances", townHall: 3, stage: 15, built: true },
  { id: "Arena", name: "Arena", townHall: 3, stage: 10, built: true },
  { id: "WorldMap", name: "World Map", townHall: 3, stage: 11, built: true },
  { id: "Storehouse", name: "Storehouse", townHall: 2, stage: 0, built: true },
  { id: "Workshop", name: "Vishvakarma's Workshop", townHall: 2, stage: 0, built: true },
  { id: "Gurukul", name: "Gurukul", townHall: 3, stage: 0, built: true },
  { id: "Quarry", name: "Quarry", townHall: 4, stage: 0, built: true },
  { id: "KuberaMarket", name: "Kubera's Market", townHall: 4, stage: 0, built: true },
  { id: "YagnaAltar", name: "Yagna Altar", townHall: 5, stage: 0, built: true },
  { id: "TirthaHall", name: "Tirtha Hall", townHall: 5, stage: 0, built: true },
  { id: "UnrankedPvp", name: "Unranked PvP", townHall: 4, stage: 0, built: true },
  { id: "RankedPvp", name: "Ranked PvP", townHall: 4, stage: 0, built: true },
  { id: "Events", name: "Events", townHall: 1, stage: 15, built: true },   // stage = campaign levels cleared (15 = 2-5); 0 = Town Hall only
];

function defaultGacha() {
  return {
    live: true,
    displayName: "Divine Summon",
    description: "Summon heroes, equip skills and their shards.",
    heroWeight: 1,
    skillWeight: 4,
    heroShardWeight: 45,
    skillShardWeight: 50,
    shardsMin: 1,
    shardsMax: 3,
    summonCostAtShrineLevel1: 200,
    summonCostDropPerTwoShrineLevels: 5,
  };
}

function defaultCampaign() {
  return {
    live: true,
    levelsPerArea: 10,
    levelFirstClearGems: 5,
    chapterBossGemBase: 10,
    chapterBossGemPerArea: 5,
    levelOverrides: [],
  };
}

function defaultTownFeatures() {
  return {
    features: TOWN_FEATURE_IDS.map((f) => ({
      id: f.id,
      live: true,
      displayName: f.name,
      townHall: f.townHall,
      stage: f.stage,
      built: f.built,
      description: "",
    })),
  };
}

function defaultTownSystems() {
  return {
    coinMine: {
      rateBasePerHour: 120,
      ratePerLevel: 108,
    },
    gurukul: {
      live: true,
      foodPerHour: 900,
      xpPerHour: 250,
      maxSlots: 4,
      trainingHours: [1, 4, 8],
      bonusPercentPerLevel: 5,
    },
    kuberaMarket: {
      live: true,
      tradeBackPercentAtLevel1: 50,
      tradeBackPercentAtMaxLevel: 75,
      dailyLimitAtLevel1: 5000,
      dailyLimitAtMaxLevel: 100000,
      gemPackCosts: [10, 50, 200],
      gemPackFoodWoodPer10Gems: 1000,
      gemPackStonePer10Gems: 800,
    },
    yagna: {
      live: true,
      baseDurationMinutes: 240,
      durationMinutesPerLevel: 5,
      strengthPercentPerLevel: 2.5,
      foodWoodCostPerLevel: 400,
      stoneCostFactor: 0.6667,
      harvestBonus: 0.25,
      builderReduction: 0.15,
      scholarReduction: 0.15,
      teacherBonus: 0.5,
      fortuneBonus: 0.25,
    },
    tirtha: {
      live: true,
      offersPerDayAtLevel1: 3,
      extraOfferAtLevels: [9, 17, 25],
      hourChoices: [1, 2, 4, 6, 8],
    },
  };
}

function defaultProgression() {
  return {
    shardsPerUnit: 10,
    coinsPerGem: 500,
    starUpUsesRarityTable: true,
  };
}

function defaultMail() {
  return {
    templates: [
      {
        id: "arena_weekly",
        live: true,
        title: "Arena weekly rewards",
        body: "Your Arena ranking pays out this week.",
        rewardIds: [],
      },
      {
        id: "ranked_season",
        live: true,
        title: "Ranked season rewards",
        body: "Season rewards for your ladder rank.",
        rewardIds: [],
      },
      {
        id: "maintenance_gift",
        live: true,
        title: "Sorry for the downtime",
        body: "Please accept this gift.",
        rewardIds: [],
      },
    ],
  };
}

function defaultStrings() {
  return {
    entries: [
      { key: "toast.shop_disabled", value: "Deals are unavailable" },
      { key: "toast.summon_disabled", value: "Summon is unavailable" },
      { key: "toast.tutorial_locked", value: "Follow the tutorial to unlock this" },
    ],
  };
}

function defaultExtendedFeatureFlags() {
  return {
    allowWorldMap: true,
    allowAlliances: true,
    allowArena: true,
    allowUnrankedPvp: true,
    allowRankedPvp: true,
    allowChat: true,
    allowRealMoneyIap: true,
  };
}

function mergeSection(existing, defaults, pickListKeys = []) {
  if (!existing || typeof existing !== "object") return defaults;
  const out = { ...defaults, ...existing };
  for (const key of pickListKeys) {
    if (Array.isArray(existing[key])) out[key] = existing[key];
  }
  return out;
}

/** Fills each system's missing numbers. Values saved before the game read them (marked by the Coin Mine's unused
 *  capacity) become what the game really used, so nothing changes until someone edits them. */
function mergeTownSystems(existing) {
  const d = defaultTownSystems();
  const out = {};
  for (const key of Object.keys(d)) out[key] = { ...d[key], ...(existing?.[key] || {}) };
  if (out.coinMine.capacityBase !== undefined) {
    if (out.coinMine.ratePerLevel === 40) out.coinMine.ratePerLevel = d.coinMine.ratePerLevel;
    if (out.kuberaMarket.dailyLimitAtLevel1 === 50000) out.kuberaMarket.dailyLimitAtLevel1 = d.kuberaMarket.dailyLimitAtLevel1;
    if (out.kuberaMarket.dailyLimitAtMaxLevel === 200000) out.kuberaMarket.dailyLimitAtMaxLevel = d.kuberaMarket.dailyLimitAtMaxLevel;
    if (out.yagna.stoneCostFactor === 0.2) out.yagna.stoneCostFactor = d.yagna.stoneCostFactor;
    delete out.coinMine.capacityBase;
    delete out.coinMine.capacityPerLevel;
  }
  return out;
}

function mergeTownFeaturesList(existing) {
  const d = defaultTownFeatures();
  if (!existing?.features?.length) return d;
  const prev = new Map(existing.features.map((f) => [f.id, f]));
  return {
    features: d.features.map((row) => ({ ...row, ...(prev.get(row.id) || {}) })),
  };
}

function mergeLiveOps(config) {
  const out = {
    gacha: mergeSection(config?.gacha, defaultGacha()),
    campaign: mergeSection(config?.campaign, defaultCampaign(), ["levelOverrides"]),
    townFeatures: mergeTownFeaturesList(config?.townFeatures),
    townSystems: mergeTownSystems(config?.townSystems),
    progression: mergeSection(config?.progression, defaultProgression()),
    mail: mergeSection(config?.mail, defaultMail(), ["templates"]),
    strings: mergeSection(config?.strings, defaultStrings(), ["entries"]),
  };
  return out;
}

function mergeFeatureFlags(flags) {
  const base = flags && typeof flags === "object" ? { ...flags } : {};
  const ext = defaultExtendedFeatureFlags();
  for (const k of Object.keys(ext)) {
    if (base[k] === undefined) base[k] = ext[k];
  }
  return base;
}

module.exports = {
  defaultGacha,
  defaultCampaign,
  defaultTownFeatures,
  defaultTownSystems,
  defaultProgression,
  defaultMail,
  defaultStrings,
  defaultExtendedFeatureFlags,
  mergeLiveOps,
  mergeFeatureFlags,
  TOWN_FEATURE_IDS,
};