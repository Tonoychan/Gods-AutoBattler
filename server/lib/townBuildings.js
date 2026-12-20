"use strict";

const fs = require("fs");
const path = require("path");

const REPO_ROOT = path.join(__dirname, "..", "..");
const ART_ROOT = path.join(REPO_ROOT, "Assets", "Art", "Buildings");

/** Matches Buildings.cs ids and display copy (tuning still computed in Unity until wired). */
const BUILDING_CATALOG = [
  {
    id: "TownHall",
    displayName: "Town Hall",
    description:
      "The heart of your town. No other building can be higher than the Town Hall, and each level unlocks new features.",
    original: true,
    townHallRequired: 1,
    producer: false,
    producerCurrency: "",
  },
  {
    id: "SummonShrine",
    displayName: "Summon Shrine",
    description:
      "Summon heroes, skills and their shards with coins. Upgrading it makes every summon cheaper.",
    original: true,
    townHallRequired: 1,
    producer: false,
    producerCurrency: "",
  },
  {
    id: "CoinMine",
    displayName: "Coin Mine",
    description:
      "Produces coins over time, even while you're away. Collect from its screen or the coin above it. Upgrading it digs faster and stores more.",
    original: true,
    townHallRequired: 1,
    producer: true,
    producerCurrency: "coins",
  },
  {
    id: "Academy",
    displayName: "Academy",
    description:
      "Research upgrades for all your heroes' stats. One research at a time; upgrading it opens more research and makes it cheaper. Opens at Town Hall 2.",
    original: true,
    townHallRequired: 3,
    producer: false,
    producerCurrency: "",
  },
  {
    id: "AllianceTower",
    displayName: "Alliance Tower",
    description:
      "Your alliance's meeting place. Upgrading it makes your allies' help count for more. Opens at Town Hall 3.",
    original: true,
    townHallRequired: 3,
    producer: false,
    producerCurrency: "",
  },
  {
    id: "Farm",
    displayName: "Farm",
    description:
      "Grows Food over time, even while you're away, for buildings and research. Collect from its screen or the bubble above it. Upgrading it grows more.",
    original: false,
    townHallRequired: 1,
    producer: true,
    producerCurrency: "food",
  },
  {
    id: "LumberMill",
    displayName: "Lumber Mill",
    description:
      "Cuts Wood over time, even while you're away, for buildings and research. Collect from its screen or the bubble above it. Upgrading it cuts more.",
    original: false,
    townHallRequired: 1,
    producer: true,
    producerCurrency: "wood",
  },
  {
    id: "Quarry",
    displayName: "Quarry",
    description:
      "Cuts Stone over time, even while you're away, for buildings from level 5 and deeper research. Opens at Town Hall 4. Upgrading it cuts more.",
    original: false,
    townHallRequired: 4,
    producer: true,
    producerCurrency: "stone",
  },
  {
    id: "Workshop",
    displayName: "Vishvakarma's Workshop",
    description: "Vishvakarma's craftsmen speed up every build and research you start. Opens at Town Hall 2.",
    original: false,
    townHallRequired: 2,
    producer: false,
    producerCurrency: "",
  },
  {
    id: "Storehouse",
    displayName: "Storehouse",
    description:
      "Lets your Coin Mine, Farm, Lumber Mill and Quarry hold more, and keeps some of your Food, Wood and Stone safe from raids. Opens at Town Hall 2.",
    original: false,
    townHallRequired: 2,
    producer: false,
    producerCurrency: "",
  },
  {
    id: "KuberaMarket",
    displayName: "Kubera's Market",
    description: "Trade one resource for another, or buy them with gems. Opens at Town Hall 4.",
    original: false,
    townHallRequired: 4,
    producer: false,
    producerCurrency: "",
  },
  {
    id: "Gurukul",
    displayName: "Gurukul",
    description: "Train heroes for XP while you're away; they can still fight. Opens at Town Hall 3.",
    original: false,
    townHallRequired: 3,
    producer: false,
    producerCurrency: "",
  },
  {
    id: "YagnaAltar",
    displayName: "Yagna Altar",
    description: "Offer resources to the sacred fire for a timed blessing. Opens at Town Hall 5.",
    original: false,
    townHallRequired: 5,
    producer: false,
    producerCurrency: "",
  },
  {
    id: "TirthaHall",
    displayName: "Tirtha Hall",
    description: "Send heroes to holy places for rewards each day; they can still fight. Opens at Town Hall 5.",
    original: false,
    townHallRequired: 5,
    producer: false,
    producerCurrency: "",
  },
];

function defaultGlobals() {
  return {
    maxLevel: 25,
    researchRows: 11,
    rebuildSeconds: 5,
    rebuildFood: 500,
    rebuildWood: 500,
    maxBuilders: 2,
    upgradeCost: {
      foodWoodBase: 500,
      stoneBase: 400,
      powPerLevel: 1.33,
      roundTo: 10,
      townHallMultiplier: 1.5,
      stoneFromLevel: 5,
    },
    upgradeTime: {
      baseSeconds: 60,
      powPerLevel: 1.507,
    },
    summonCostAtShrineLevel1: 200,
    summonCostDropPerTwoShrineLevels: 5,
  };
}

function roundCost(v, roundTo) {
  return Math.round(v / roundTo) * roundTo;
}

/** Mirrors Buildings.UpgradeCost (no alliance/workshop/yagna on baseline table). */
function upgradeCostFor(id, toLevel, globals) {
  const c = globals.upgradeCost;
  const k = Math.pow(c.powPerLevel, Math.max(0, toLevel - 2)) * (id === "TownHall" ? c.townHallMultiplier : 1);
  return {
    food: roundCost(c.foodWoodBase * k, c.roundTo),
    wood: roundCost(c.foodWoodBase * k, c.roundTo),
    stone: toLevel >= c.stoneFromLevel ? roundCost(c.stoneBase * k, c.roundTo) : 0,
  };
}

/** Baseline seconds (alliance/workshop/yagna blessings apply in-game). */
function upgradeSecondsFor(toLevel, globals) {
  const t = globals.upgradeTime;
  return Math.round(t.baseSeconds * Math.pow(t.powPerLevel, Math.max(0, toLevel - 2)));
}

function upgradeRowForLevel(id, toLevel, globals) {
  const cost = upgradeCostFor(id, toLevel, globals);
  return {
    toLevel,
    food: cost.food,
    wood: cost.wood,
    stone: cost.stone,
    seconds: upgradeSecondsFor(toLevel, globals),
  };
}

function buildUpgradeTable(id, globals, maxLevel) {
  const rows = [];
  for (let toLevel = 2; toLevel <= maxLevel; toLevel++) rows.push(upgradeRowForLevel(id, toLevel, globals));
  return rows;
}

/** Keep edited rows by toLevel; fill gaps / trim when maxLevel changes. */
function resizeUpgradeTable(existingTable, id, globals, maxLevel) {
  const byLevel = new Map((existingTable || []).map((r) => [r.toLevel, { ...r }]));
  const rows = [];
  for (let toLevel = 2; toLevel <= maxLevel; toLevel++) {
    rows.push(byLevel.has(toLevel) ? byLevel.get(toLevel) : upgradeRowForLevel(id, toLevel, globals));
  }
  return rows;
}

function scanSpriteTiers(buildingId) {
  const dir = path.join(ART_ROOT, buildingId);
  const tiers = [];
  for (let t = 1; t <= 5; t++) {
    const sourceName = `${buildingId}_T${t}_Source.png`;
    const spriteName = `${buildingId}_T${t}.png`;
    const sourcePath = path.join(dir, sourceName);
    const spritePath = path.join(dir, spriteName);
    tiers.push({
      tier: t,
      levels: `${(t - 1) * 5 + 1}–${t * 5}`,
      sourceFile: sourceName,
      spriteFile: spriteName,
      artFolder: `Assets/Art/Buildings/${buildingId}`,
      hasSource: fs.existsSync(sourcePath),
      hasSprite: fs.existsSync(spritePath),
    });
  }
  return tiers;
}

function defaultBuildingEntry(cat, globals) {
  const maxLevel = globals.maxLevel;
  return {
    id: cat.id,
    displayName: cat.displayName,
    description: cat.description,
    live: true,
    original: cat.original,
    townHallRequired: cat.townHallRequired,
    producer: cat.producer,
    producerCurrency: cat.producerCurrency,
    maxLevel,
    spriteTiers: scanSpriteTiers(cat.id),
    upgradeTable: buildUpgradeTable(cat.id, globals, maxLevel),
  };
}

function defaultTownBuildings() {
  const globals = defaultGlobals();
  return {
    globals,
    buildings: BUILDING_CATALOG.map((c) => defaultBuildingEntry(c, globals)),
  };
}

/**
 * Refresh sprite scan + upgrade tables; preserve live/name/description/maxLevel/townHallRequired overrides.
 */
function mergeTownBuildings(existing) {
  const globals = { ...defaultGlobals(), ...(existing?.globals || {}) };
  globals.upgradeCost = { ...defaultGlobals().upgradeCost, ...(existing?.globals?.upgradeCost || {}) };
  globals.upgradeTime = { ...defaultGlobals().upgradeTime, ...(existing?.globals?.upgradeTime || {}) };

  const prevById = new Map((existing?.buildings || []).map((b) => [b.id, b]));
  const buildings = BUILDING_CATALOG.map((cat) => {
    const prev = prevById.get(cat.id);
    const maxLevel = Math.min(
      globals.maxLevel,
      Math.max(1, Number(prev?.maxLevel) || globals.maxLevel)
    );
    const entry = {
      ...defaultBuildingEntry(cat, globals),
      live: prev?.live !== false,
      displayName: prev?.displayName?.trim() || cat.displayName,
      description: prev?.description?.trim() || cat.description,
      townHallRequired: Number.isFinite(prev?.townHallRequired)
        ? prev.townHallRequired
        : cat.townHallRequired,
      maxLevel,
    };
    if (prev?.spriteTiers?.length === 5) {
      for (let i = 0; i < 5; i++) {
        if (prev.spriteTiers[i]?.spriteFile) entry.spriteTiers[i].spriteFile = prev.spriteTiers[i].spriteFile;
        if (prev.spriteTiers[i]?.sourceFile) entry.spriteTiers[i].sourceFile = prev.spriteTiers[i].sourceFile;
      }
    }
    entry.spriteTiers = scanSpriteTiers(cat.id).map((tier, i) => ({
      ...tier,
      spriteFile: entry.spriteTiers[i]?.spriteFile || tier.spriteFile,
      sourceFile: entry.spriteTiers[i]?.sourceFile || tier.sourceFile,
    }));
    if (prev?.customUpgradeTable) {
      entry.customUpgradeTable = true;
      entry.upgradeTable = resizeUpgradeTable(prev.upgradeTable, cat.id, globals, maxLevel);
    } else {
      entry.upgradeTable = buildUpgradeTable(cat.id, globals, maxLevel);
    }
    return entry;
  });

  return { globals, buildings };
}

function validateTownBuildings(tb, errors, require) {
  require(tb && typeof tb === "object", "townBuildings: required object");
  const g = tb.globals || {};
  require(Number.isInteger(g.maxLevel) && g.maxLevel >= 1 && g.maxLevel <= 99, "townBuildings.globals.maxLevel: int 1–99");
  require(Number.isInteger(g.researchRows) && g.researchRows >= 1, "townBuildings.globals.researchRows: int >= 1");

  const list = Array.isArray(tb.buildings) ? tb.buildings : [];
  require(list.length === BUILDING_CATALOG.length, `townBuildings.buildings: need ${BUILDING_CATALOG.length} entries (sync from Unity)`);
  const catalogIds = new Set(BUILDING_CATALOG.map((c) => c.id));
  const seen = new Set();
  for (const b of list) {
    require(typeof b.id === "string" && catalogIds.has(b.id), `townBuildings: unknown or missing building id '${b?.id}'`);
    require(!seen.has(b.id), `townBuildings: duplicate id '${b.id}'`);
    seen.add(b.id);
    require(typeof b.live === "boolean", `townBuildings '${b.id}': live must be boolean`);
    require(typeof b.displayName === "string" && b.displayName.length > 0, `townBuildings '${b.id}': displayName required`);
    require(Number.isInteger(b.townHallRequired) && b.townHallRequired >= 1, `townBuildings '${b.id}': townHallRequired int >= 1`);
    require(Number.isInteger(b.maxLevel) && b.maxLevel >= 1 && b.maxLevel <= g.maxLevel, `townBuildings '${b.id}': maxLevel invalid`);
    require(Array.isArray(b.spriteTiers) && b.spriteTiers.length === 5, `townBuildings '${b.id}': need 5 sprite tiers`);
    const expectRows = Math.max(0, b.maxLevel - 1);
    require(
      Array.isArray(b.upgradeTable) && b.upgradeTable.length === expectRows,
      `townBuildings '${b.id}': upgradeTable needs ${expectRows} rows (levels 2–${b.maxLevel})`
    );
    for (const row of b.upgradeTable) {
      const label = `townBuildings '${b.id}' level ${row?.toLevel}`;
      require(Number.isInteger(row?.toLevel) && row.toLevel >= 2 && row.toLevel <= b.maxLevel, `${label}: invalid toLevel`);
      require(Number.isInteger(row?.food) && row.food >= 0, `${label}: food int >= 0`);
      require(Number.isInteger(row?.wood) && row.wood >= 0, `${label}: wood int >= 0`);
      require(Number.isInteger(row?.stone) && row.stone >= 0, `${label}: stone int >= 0`);
      require(Number.isInteger(row?.seconds) && row.seconds >= 0, `${label}: seconds int >= 0`);
    }
    if (b.customUpgradeTable !== undefined) {
      require(typeof b.customUpgradeTable === "boolean", `townBuildings '${b.id}': customUpgradeTable must be boolean`);
    }
  }
  for (const id of catalogIds) {
    require(seen.has(id), `townBuildings.buildings: missing '${id}'`);
  }
}

module.exports = {
  BUILDING_CATALOG,
  defaultTownBuildings,
  mergeTownBuildings,
  buildUpgradeTable,
  upgradeRowForLevel,
  resizeUpgradeTable,
  upgradeCostFor,
  upgradeSecondsFor,
  validateTownBuildings,
  scanSpriteTiers,
};