"use strict";

function emptySeason() {
  return { startDate: "", endDate: "", heroIds: [], skillIds: [] };
}

function tierShell(rankUpTo, label, chest) {
  return { rankUpTo, label, chest, rewardIds: [] };
}

function ensureCatalogEntry(catalog, id, entry) {
  if (!id) return;
  if (!Array.isArray(catalog)) return;
  if (catalog.some((r) => r && r.id === id)) return;
  catalog.push({
    id,
    type: entry.type,
    amount: entry.amount ?? 1,
    heroId: entry.heroId || "",
    skillId: entry.skillId || "",
  });
}

/** When tiers still use legacy coins/gems/shards, mint catalog rows + rewardIds once. */
function migrateEventTiers(config) {
  if (!config.events) return;
  const catalog = config.rewardCatalog || (config.rewardCatalog = []);

  const fromLegacy = (prefix, t) => {
    if (Array.isArray(t.rewardIds) && t.rewardIds.length) return t.rewardIds;
    const ids = [];
    const push = (suffix, def) => {
      const id = `${prefix}_${t.rankUpTo}_${suffix}`;
      ensureCatalogEntry(catalog, id, def);
      ids.push(id);
    };
    if (t.coins > 0) push("coins", { type: "coins", amount: t.coins });
    if (t.gems > 0) push("gems", { type: "gems", amount: t.gems });
    if (t.heroShards > 0) push("heroshards", { type: "heroShards", amount: t.heroShards });
    if (t.skillShards > 0) push("skillshards", { type: "skillShards", amount: t.skillShards });
    if (t.grantFeaturedHero) push("featured_hero", { type: "arenaFeaturedHero", amount: 1, heroId: "" });
    const { coins, gems, heroShards, skillShards, grantFeaturedHero, ...rest } = t;
    return { ...rest, rewardIds: ids };
  };

  if (config.events.arena?.rewardTiers) {
    config.events.arena.rewardTiers = config.events.arena.rewardTiers.map((t) =>
      fromLegacy("arena", t)
    );
  }
  if (config.events.ranked?.rewardTiers) {
    config.events.ranked.rewardTiers = config.events.ranked.rewardTiers.map((t) =>
      fromLegacy("ranked", t)
    );
  }
}

function defaultEvents() {
  return {
    arena: {
      live: true,
      townHallUnlock: 3,
      attacksPerDay: 5,
      rivalCount: 3,
      pointsPerFight: 5,
      rankWindow: 8,
      seasonDays: 7,
      runTownHallTutorial: true,
      featuredHeroId: "",
      allowExtraAttack: false,
      extraAttackGemCost: 50,
      rewardTiers: [
        tierShell(1, "#1", "podium"),
        tierShell(3, "#2 – 3", "gold"),
        tierShell(10, "#4 – 10", "silver"),
        tierShell(25, "#11 – 25", "wood"),
        tierShell(50, "#26 – 50", "wood"),
      ],
    },
    pvpSeason: {
      useCalendarRosterWindows: true,
      current: emptySeason(),
      next: emptySeason(),
    },
    unranked: {
      live: true,
      townHallUnlock: 4,
      quickMatchEnabled: true,
      tournamentEnabled: true,
      heroXpPerWin: 25,
      heroXpPerLoss: 10,
      tournamentGemPrize: 15,
    },
    ranked: {
      live: true,
      townHallUnlock: 4,
      quickMatchEnabled: true,
      tournamentEnabled: true,
      ladderPlayers: 1000,
      eloWinMin: 5,
      eloWinMax: 10,
      eloLossMin: -7,
      eloLossMax: -1,
      coinsPerWin: 200,
      tournamentGemPrize: 40,
      rewardTiers: [
        tierShell(1, "#1", "podium"),
        tierShell(3, "#2 – 3", "gold"),
        tierShell(10, "#4 – 10", "silver"),
        tierShell(50, "#11 – 50", "wood"),
        tierShell(200, "#51 – 200", "wood"),
        tierShell(1000, "#201+", "wood"),
      ],
    },
  };
}

function mergeEvents(existing) {
  const d = defaultEvents();
  if (!existing || typeof existing !== "object") return d;
  const out = { ...d, ...existing };
  out.arena = { ...d.arena, ...(existing.arena || {}) };
  out.arena.rewardTiers =
    Array.isArray(existing.arena?.rewardTiers) && existing.arena.rewardTiers.length
      ? existing.arena.rewardTiers
      : d.arena.rewardTiers;
  out.pvpSeason = { ...d.pvpSeason, ...(existing.pvpSeason || {}) };
  out.pvpSeason.current = { ...d.pvpSeason.current, ...(existing.pvpSeason?.current || {}) };
  out.pvpSeason.next = { ...d.pvpSeason.next, ...(existing.pvpSeason?.next || {}) };
  out.unranked = { ...d.unranked, ...(existing.unranked || {}) };
  out.ranked = { ...d.ranked, ...(existing.ranked || {}) };
  out.ranked.rewardTiers =
    Array.isArray(existing.ranked?.rewardTiers) && existing.ranked.rewardTiers.length
      ? existing.ranked.rewardTiers
      : d.ranked.rewardTiers;
  return out;
}

module.exports = { defaultEvents, mergeEvents, migrateEventTiers, emptySeason };