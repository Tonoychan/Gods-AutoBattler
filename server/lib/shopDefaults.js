"use strict";

function bundle(id, skuId, extra = {}) {
  return {
    skuId,
    id,
    name: extra.name || id,
    kicker: extra.kicker || "",
    heroId: extra.heroId || "",
    priceLabel: extra.priceLabel || "$0.99",
    valueLabel: extra.valueLabel || "",
    colorHex: extra.colorHex || "C2672C",
    edgeHex: extra.edgeHex || "FFE3A8",
    periodDays: extra.periodDays ?? 7,
    periodOffset: extra.periodOffset ?? 0,
    limit: extra.limit ?? 1,
    live: extra.live !== false,
    rewardIds: extra.rewardIds || [],
  };
}

function growth(id, skuId, extra = {}) {
  return {
    skuId,
    id,
    townHall: extra.townHall ?? 0,
    playerLevel: extra.playerLevel ?? 0,
    priceLabel: extra.priceLabel || "$0.99",
    valueLabel: extra.valueLabel || "500%",
    live: extra.live !== false,
    rewardIds: extra.rewardIds || [],
  };
}

function monthlyCard(id, skuId, extra = {}) {
  return {
    skuId,
    id,
    size: extra.size || "Small",
    name: extra.name || id,
    heroId: extra.heroId || "",
    priceLabel: extra.priceLabel || "$0.99",
    colorHex: extra.colorHex || "B4592A",
    nowCoins: extra.nowCoins ?? 0,
    nowGems: extra.nowGems ?? 0,
    dailyCoins: extra.dailyCoins ?? 0,
    dailyGems: extra.dailyGems ?? 0,
    dailySkillShards: extra.dailySkillShards ?? 0,
    weeklyGems: extra.weeklyGems ?? 0,
    extraText: extra.extraText || "",
    live: extra.live !== false,
  };
}

function storePack(id, skuId, extra = {}) {
  return {
    skuId,
    id,
    priceLabel: extra.priceLabel || "$0.99",
    tag: extra.tag || "",
    live: extra.live !== false,
    ...extra,
  };
}

function defaultShop() {
  return {
    bundles: [
      bundle("durga", "com.gods.deals.bundle.durga", {
        name: "Durga Starter",
        kicker: "LIMITED · MYTHIC",
        heroId: "Durga",
        priceLabel: "$4.99",
        valueLabel: "500% value",
        colorHex: "A63A6E",
        periodDays: 3,
        limit: 1,
      }),
      bundle("warrior", "com.gods.deals.bundle.warrior", {
        name: "Warrior Pack",
        kicker: "WEEKLY",
        heroId: "Hanuman",
        priceLabel: "$1.99",
        valueLabel: "300% value",
        colorHex: "C2672C",
        periodDays: 7,
        periodOffset: 3,
        limit: 2,
      }),
      bundle("arena", "com.gods.deals.bundle.arena", {
        name: "Arena Champion",
        kicker: "SEASON",
        heroId: "Kartik",
        priceLabel: "$9.99",
        valueLabel: "400% value",
        colorHex: "2F67A8",
        periodDays: 7,
        periodOffset: 3,
        limit: 1,
      }),
      bundle("scholar", "com.gods.deals.bundle.scholar", {
        name: "Scholar's Chest",
        kicker: "WEEKLY · SKILLS",
        heroId: "Saraswati",
        priceLabel: "$2.99",
        valueLabel: "350% value",
        colorHex: "2E7D5B",
        periodDays: 7,
        periodOffset: 3,
        limit: 3,
      }),
    ],
    growth: [
      growth("th3", "com.gods.deals.growth.th3", { townHall: 3, priceLabel: "$0.99", valueLabel: "600%" }),
      growth("th5", "com.gods.deals.growth.th5", { townHall: 5, priceLabel: "$2.99", valueLabel: "500%" }),
      growth("lv20", "com.gods.deals.growth.lv20", { playerLevel: 20, priceLabel: "$4.99", valueLabel: "500%" }),
      growth("th7", "com.gods.deals.growth.th7", { townHall: 7, priceLabel: "$7.99", valueLabel: "450%" }),
      growth("lv40", "com.gods.deals.growth.lv40", { playerLevel: 40, priceLabel: "$9.99", valueLabel: "400%" }),
    ],
    monthlyCards: [
      monthlyCard("small", "com.gods.deals.card.small", {
        size: "Small",
        name: "Blessing of Hanuman",
        heroId: "Hanuman",
        priceLabel: "$0.99",
        colorHex: "B4592A",
        nowCoins: 300,
        dailyCoins: 100,
        dailyGems: 5,
        extraText: "+ 5 gems a day",
      }),
      monthlyCard("medium", "com.gods.deals.card.medium", {
        size: "Medium",
        name: "Blessing of Lakshmi",
        heroId: "Lakshmi",
        priceLabel: "$4.99",
        colorHex: "553C9E",
        nowCoins: 2500,
        nowGems: 100,
        dailyCoins: 1000,
        weeklyGems: 100,
        extraText: "+ 100 gems every week",
      }),
      monthlyCard("big", "com.gods.deals.card.big", {
        size: "Big",
        name: "Blessing of Vishnu",
        heroId: "Vishnu",
        priceLabel: "$9.99",
        colorHex: "236AA6",
        nowCoins: 6000,
        nowGems: 300,
        dailyCoins: 2500,
        dailyGems: 20,
        dailySkillShards: 2,
        extraText: "+ 20 gems and 2 skill shards a day",
      }),
    ],
    heroPacks: {
      defaultSkuId: "com.gods.deals.pack.hero",
      priceLabel: "$4.99",
      valueLabel: "400% value",
      rewardIds: [],
    },
    skillPacks: {
      defaultSkuId: "com.gods.deals.pack.skill",
      priceLabel: "$2.99",
      valueLabel: "350% value",
      rewardIds: [],
    },
    gemPacks: [
      storePack("g1", "com.gods.store.gems.g1", { gems: true, amount: 60, priceLabel: "$0.99", firstX2: true, iconScale: 0.6 }),
      storePack("g2", "com.gods.store.gems.g2", { gems: true, amount: 330, priceLabel: "$4.99", firstX2: true, extraPercent: 10, tag: "+10%", iconScale: 0.7 }),
      storePack("g3", "com.gods.store.gems.g3", { gems: true, amount: 720, priceLabel: "$9.99", extraPercent: 20, tag: "+20%", iconScale: 0.8 }),
      storePack("g4", "com.gods.store.gems.g4", { gems: true, amount: 1560, priceLabel: "$19.99", firstX2: true, extraPercent: 30, tag: "+30%", iconScale: 0.88 }),
      storePack("g5", "com.gods.store.gems.g5", { gems: true, amount: 4200, priceLabel: "$49.99", extraPercent: 40, tag: "BEST", best: true, iconScale: 0.95 }),
      storePack("g6", "com.gods.store.gems.g6", { gems: true, amount: 9000, priceLabel: "$99.99", firstX2: true, extraPercent: 50, tag: "+50%", iconScale: 1 }),
    ],
    coinPacks: [
      storePack("c1", "com.gods.store.coins.c1", { amount: 1000, priceLabel: "$0.99", firstX2: true, iconScale: 0.6 }),
      storePack("c2", "com.gods.store.coins.c2", { amount: 5500, priceLabel: "$4.99", firstX2: true, extraPercent: 10, tag: "+10%", iconScale: 0.7 }),
      storePack("c3", "com.gods.store.coins.c3", { amount: 12000, priceLabel: "$9.99", extraPercent: 20, tag: "+20%", iconScale: 0.8 }),
      storePack("c4", "com.gods.store.coins.c4", { amount: 26000, priceLabel: "$19.99", firstX2: true, extraPercent: 30, tag: "+30%", iconScale: 0.88 }),
      storePack("c5", "com.gods.store.coins.c5", { amount: 70000, priceLabel: "$49.99", extraPercent: 40, tag: "BEST", best: true, iconScale: 0.95 }),
      storePack("c6", "com.gods.store.coins.c6", { amount: 150000, priceLabel: "$99.99", firstX2: true, extraPercent: 50, tag: "+50%", iconScale: 1 }),
    ],
    resourcePacks: [
      storePack("r_food_s", "com.gods.store.res.food_s", { icon: 0, label: "Small", food: 10000, amount: 10000, priceLabel: "$0.99", giftCoins: 500, giftGems: 10, firstX2: true }),
      storePack("r_food_m", "com.gods.store.res.food_m", { icon: 0, label: "Medium", food: 55000, amount: 55000, priceLabel: "$4.99", giftCoins: 3000, giftGems: 60, tag: "+10%" }),
      storePack("r_food_l", "com.gods.store.res.food_l", { icon: 0, label: "Large", food: 120000, amount: 120000, priceLabel: "$9.99", giftCoins: 7000, giftGems: 150, tag: "+20%" }),
      storePack("r_stone_s", "com.gods.store.res.stone_s", { icon: 2, label: "Small", stone: 8000, amount: 8000, priceLabel: "$0.99", giftCoins: 500, giftGems: 10, firstX2: true }),
      storePack("r_stone_m", "com.gods.store.res.stone_m", { icon: 2, label: "Medium", stone: 44000, amount: 44000, priceLabel: "$4.99", giftCoins: 3000, giftGems: 60, tag: "+10%" }),
      storePack("r_stone_l", "com.gods.store.res.stone_l", { icon: 2, label: "Large", stone: 96000, amount: 96000, priceLabel: "$9.99", giftCoins: 7000, giftGems: 150, tag: "+20%" }),
      storePack("r_wood_s", "com.gods.store.res.wood_s", { icon: 1, label: "Small", wood: 10000, amount: 10000, priceLabel: "$0.99", giftCoins: 500, giftGems: 10, firstX2: true }),
      storePack("r_wood_m", "com.gods.store.res.wood_m", { icon: 1, label: "Medium", wood: 55000, amount: 55000, priceLabel: "$4.99", giftCoins: 3000, giftGems: 60, tag: "+10%" }),
      storePack("r_wood_l", "com.gods.store.res.wood_l", { icon: 1, label: "Large", wood: 120000, amount: 120000, priceLabel: "$9.99", giftCoins: 7000, giftGems: 150, tag: "+20%" }),
      storePack("r_bundle", "com.gods.store.res.bundle", {
        icon: 3,
        label: "Builder's bundle",
        food: 130000,
        wood: 130000,
        stone: 104000,
        amount: 130000,
        priceLabel: "$19.99",
        giftCoins: 15000,
        giftGems: 400,
        tag: "BEST",
      }),
      storePack("builder", "com.gods.store.builder", { builder: true, icon: 4, label: "2nd builder", priceLabel: "$4.99", giftGems: 100 }),
    ],
    heroPackEntries: [],
    skillPackEntries: [],
    heroPackSkus: {},
    skillPackSkus: {},
  };
}

function catalogPackEntry(id, skuId, extra = {}) {
  return {
    id,
    skuId,
    live: extra.live !== false,
    priceLabel: extra.priceLabel || "",
    valueLabel: extra.valueLabel || "",
    rewardIds: extra.rewardIds || [],
  };
}

function buildPackEntriesFromLegacy(skus, defaultSkuFn, baseSku) {
  return Object.entries(skus || {}).map(([id, skuId]) => catalogPackEntry(id, skuId || defaultSkuFn(id, baseSku)));
}

function ensureCatalogPackEntries(shop, config, kind) {
  const isHero = kind === "hero";
  const entriesKey = isHero ? "heroPackEntries" : "skillPackEntries";
  const skusKey = isHero ? "heroPackSkus" : "skillPackSkus";
  const packsKey = isHero ? "heroPacks" : "skillPacks";
  const catalog = isHero ? config.heroes : config.skills;
  const defaultSkuFn = isHero ? defaultHeroPackSku : defaultSkillPackSku;
  const baseSku = shop[packsKey]?.defaultSkuId;

  if (Array.isArray(shop[entriesKey]) && shop[entriesKey].length > 0) return;

  const fromSkus = buildPackEntriesFromLegacy(shop[skusKey], defaultSkuFn, baseSku);
  if (fromSkus.length) {
    shop[entriesKey] = fromSkus;
    return;
  }

  shop[entriesKey] = (catalog || [])
    .filter((e) => e && e.id && e.inDeals !== false)
    .map((e) => catalogPackEntry(e.id, defaultSkuFn(e.id, baseSku)));
}

function mergeShop(existing, config) {
  const d = defaultShop();
  if (!existing || typeof existing !== "object") return d;
  const pickList = (key) => (Array.isArray(existing[key]) ? existing[key] : d[key]);
  const merged = {
    bundles: pickList("bundles"),
    growth: pickList("growth"),
    monthlyCards: pickList("monthlyCards"),
    heroPacks: { ...d.heroPacks, ...(existing.heroPacks || {}) },
    skillPacks: { ...d.skillPacks, ...(existing.skillPacks || {}) },
    gemPacks: pickList("gemPacks"),
    coinPacks: pickList("coinPacks"),
    resourcePacks: pickList("resourcePacks"),
    heroPackEntries: Array.isArray(existing.heroPackEntries) ? existing.heroPackEntries : d.heroPackEntries,
    skillPackEntries: Array.isArray(existing.skillPackEntries) ? existing.skillPackEntries : d.skillPackEntries,
    heroPackSkus: { ...d.heroPackSkus, ...(existing.heroPackSkus || {}) },
    skillPackSkus: { ...d.skillPackSkus, ...(existing.skillPackSkus || {}) },
  };
  if (config) {
    ensureCatalogPackEntries(merged, config, "hero");
    ensureCatalogPackEntries(merged, config, "skill");
  }
  return merged;
}

function defaultHeroPackSku(heroId, baseSku) {
  const base = (baseSku || "com.gods.deals.pack.hero").replace(/\.$/, "");
  const slug = String(heroId || "")
    .replace(/[^a-zA-Z0-9]+/g, "_")
    .replace(/^_|_$/g, "")
    .toLowerCase();
  return `${base}.${slug || "unknown"}`;
}

function defaultSkillPackSku(skillId, baseSku) {
  const base = (baseSku || "com.gods.deals.pack.skill").replace(/\.$/, "");
  const slug = String(skillId || "")
    .replace(/[^a-zA-Z0-9]+/g, "_")
    .replace(/^_|_$/g, "")
    .toLowerCase();
  return `${base}.${slug || "unknown"}`;
}

module.exports = {
  defaultShop,
  mergeShop,
  defaultHeroPackSku,
  defaultSkillPackSku,
  ensureCatalogPackEntries,
  catalogPackEntry,
};