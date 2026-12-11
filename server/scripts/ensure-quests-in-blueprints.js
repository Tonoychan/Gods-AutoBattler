"use strict";

const fs = require("fs");
const fsp = fs.promises;
const path = require("path");

const REPO = path.join(__dirname, "..", "..");
const SERVER_DIR = path.join(__dirname, "..");
const BLUEPRINT_PATH = path.join(SERVER_DIR, "blueprint.json");
const WORKSPACES_DIR = path.join(SERVER_DIR, "data", "workspaces");

const QUEST_CATALOG = [
  { id: "d_win", name: "Win 3 campaign battles", kind: "win", goal: 3, points: 20, go: "Campaign", colorHex: "C0504A", iconImage: "" },
  { id: "d_summon", name: "Summon 2 times", kind: "summon", goal: 2, points: 15, go: "Summon", colorHex: "7A4FC8", iconImage: "" },
  { id: "d_level", name: "Level up any hero", kind: "heroLevel", goal: 1, points: 10, go: "Campaign", colorHex: "3D9A5A", iconImage: "" },
  { id: "d_mine", name: "Collect from the Coin Mine", kind: "mine", goal: 1, points: 10, go: "CoinMine", colorHex: "C9A020", iconImage: "" },
  { id: "d_upgrade", name: "Start a building upgrade", kind: "upgrade", goal: 1, points: 15, go: "Buildings", colorHex: "B07A3A", iconImage: "" },
  { id: "d_battle", name: "Fight 5 battles", kind: "battle", goal: 5, points: 10, go: "Campaign", colorHex: "3F6FB0", iconImage: "" },
  { id: "d_help", name: "Help an alliance member", kind: "help", goal: 1, points: 10, go: "Alliance", colorHex: "D0505F", iconImage: "" },
  { id: "d_spend", name: "Spend 2,000 coins", kind: "spend", goal: 2000, points: 10, go: "Summon", colorHex: "3F8A5A", iconImage: "" },
  { id: "w_win", name: "Win 20 campaign battles", kind: "win", goal: 20, points: 15, go: "Campaign", colorHex: "C0504A", iconImage: "" },
  { id: "w_summon", name: "Summon 15 times", kind: "summon", goal: 15, points: 15, go: "Summon", colorHex: "7A4FC8", iconImage: "" },
  { id: "w_level", name: "Level up heroes 10 times", kind: "heroLevel", goal: 10, points: 15, go: "Campaign", colorHex: "3D9A5A", iconImage: "" },
  { id: "w_mine", name: "Collect from the Coin Mine 10 times", kind: "mine", goal: 10, points: 10, go: "CoinMine", colorHex: "C9A020", iconImage: "" },
  { id: "w_upgrade", name: "Start 3 building upgrades", kind: "upgrade", goal: 3, points: 15, go: "Buildings", colorHex: "B07A3A", iconImage: "" },
  { id: "w_research", name: "Start 2 research projects", kind: "research", goal: 2, points: 10, go: "Academy", colorHex: "3F6FB0", iconImage: "" },
  { id: "w_help", name: "Help alliance members 10 times", kind: "help", goal: 10, points: 10, go: "Alliance", colorHex: "D0505F", iconImage: "" },
  { id: "w_spend", name: "Spend 20,000 coins", kind: "spend", goal: 20000, points: 10, go: "Summon", colorHex: "3F8A5A", iconImage: "" },
];

const DAILY_IDS = QUEST_CATALOG.filter((q) => q.id.startsWith("d_")).map((q) => q.id);
const WEEKLY_IDS = QUEST_CATALOG.filter((q) => q.id.startsWith("w_")).map((q) => q.id);

const OLD_DAILY_CHESTS = [
  { pointsRequired: 20, coins: 500, heroShards: 0, skillShards: 0 },
  { pointsRequired: 40, coins: 1000, heroShards: 0, skillShards: 0 },
  { pointsRequired: 60, coins: 1500, heroShards: 2, skillShards: 0 },
  { pointsRequired: 80, coins: 2000, heroShards: 0, skillShards: 2 },
  { pointsRequired: 100, coins: 3000, heroShards: 5, skillShards: 0 },
];

const OLD_WEEKLY_CHESTS = [
  { pointsRequired: 20, coins: 2000, heroShards: 0, skillShards: 0 },
  { pointsRequired: 40, coins: 3000, heroShards: 0, skillShards: 3 },
  { pointsRequired: 60, coins: 4000, heroShards: 5, skillShards: 0 },
  { pointsRequired: 80, coins: 5000, heroShards: 0, skillShards: 5 },
  { pointsRequired: 100, coins: 8000, heroShards: 10, skillShards: 0 },
];

const CHEST_SPRITES = ["Chest_Common", "Chest_Rare", "Chest_Epic", "Chest_Divine", "Chest_Divine"];

function ensureReward(config, entry) {
  if (!Array.isArray(config.rewardCatalog)) config.rewardCatalog = [];
  const hit = config.rewardCatalog.find((r) => r && r.id === entry.id);
  if (hit) return hit.id;
  config.rewardCatalog.push({
    heroId: "",
    skillId: "",
    amount: 1,
    ...entry,
  });
  return entry.id;
}

function migrateChests(config, listKey, prefix, oldDefaults) {
  let list = config[listKey];
  if (!Array.isArray(list) || list.length === 0) list = oldDefaults.map((c) => ({ ...c }));

  if (list[0] && Array.isArray(list[0].rewardIds)) {
    config[listKey] = list.map((c, i) => ({
      pointsRequired: c.pointsRequired,
      chestSprite: c.chestSprite || CHEST_SPRITES[i % CHEST_SPRITES.length],
      rewardIds: c.rewardIds,
    }));
    return;
  }

  config[listKey] = list.map((c, i) => {
    const rewardIds = [];
    if (c.coins > 0) {
      rewardIds.push(
        ensureReward(config, { id: `${prefix}_c${i}_coins`, type: "coins", amount: c.coins, heroId: "", skillId: "" })
      );
    }
    if (c.heroShards > 0) {
      rewardIds.push(
        ensureReward(config, {
          id: `${prefix}_c${i}_heroshards`,
          type: "heroShards",
          amount: c.heroShards,
          heroId: "",
          skillId: "",
        })
      );
    }
    if (c.skillShards > 0) {
      rewardIds.push(
        ensureReward(config, {
          id: `${prefix}_c${i}_skillshards`,
          type: "skillShards",
          amount: c.skillShards,
          heroId: "",
          skillId: "",
        })
      );
    }
    if (rewardIds.length === 0) {
      rewardIds.push(
        ensureReward(config, { id: `${prefix}_c${i}_coins`, type: "coins", amount: 1, heroId: "", skillId: "" })
      );
    }
    return {
      pointsRequired: c.pointsRequired,
      chestSprite: c.chestSprite || CHEST_SPRITES[i % CHEST_SPRITES.length],
      rewardIds,
    };
  });
}

function mergeQuests(config) {
  const existing = Array.isArray(config.questCatalog) ? config.questCatalog : [];
  const byId = new Map(existing.filter((q) => q && q.id).map((q) => [q.id, q]));
  config.questCatalog = QUEST_CATALOG.map((seed) => ({ ...seed, ...byId.get(seed.id), id: seed.id }));
  if (!Array.isArray(config.dailyQuestIds) || config.dailyQuestIds.length === 0) {
    config.dailyQuestIds = [...DAILY_IDS];
  }
  if (!Array.isArray(config.weeklyQuestIds) || config.weeklyQuestIds.length === 0) {
    config.weeklyQuestIds = [...WEEKLY_IDS];
  }
  migrateChests(config, "dailyChests", "daily", OLD_DAILY_CHESTS);
  migrateChests(config, "weeklyChests", "weekly", OLD_WEEKLY_CHESTS);
  return config;
}

async function patchFile(filePath) {
  const raw = await fsp.readFile(filePath, "utf8");
  const config = JSON.parse(raw);
  mergeQuests(config);
  await fsp.writeFile(filePath, JSON.stringify(config, null, 2), "utf8");
  console.log("  updated", path.relative(REPO, filePath));
}

async function walkJson(dir, includeDraft) {
  const out = [];
  if (!fs.existsSync(dir)) return out;
  for (const ent of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, ent.name);
    if (ent.isDirectory()) out.push(...(await walkJson(full, includeDraft)));
    else if (ent.name.endsWith(".json") && (includeDraft || !ent.name.endsWith(".draft.json"))) out.push(full);
  }
  return out;
}

async function main() {
  console.log("Merging quests, reward catalog, and chests into blueprints…");
  await patchFile(BLUEPRINT_PATH);
  for (const f of await walkJson(WORKSPACES_DIR, true)) await patchFile(f);
  console.log("Done.");
}

main().catch((e) => {
  console.error(e);
  process.exit(1);
});