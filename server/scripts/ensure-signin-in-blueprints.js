"use strict";

const fs = require("fs");
const fsp = fs.promises;
const path = require("path");

const SERVER_DIR = path.join(__dirname, "..");
const BLUEPRINT_PATH = path.join(SERVER_DIR, "blueprint.json");
const WORKSPACES_DIR = path.join(SERVER_DIR, "data", "workspaces");
const SIGN_IN_DAYS = 31;

function defaultRewardForDay(day) {
  const id = `signin_d${String(day).padStart(2, "0")}`;
  if (day === 31) return { id, type: "monthHero", amount: 1, heroId: "", skillId: "" };
  if (day === 30) return { id, type: "skillShards", amount: 5, heroId: "", skillId: "" };
  if (day === 29) return { id, type: "coins", amount: 5000, heroId: "", skillId: "" };
  const week = Math.floor((day - 1) / 7);
  const k = (day - 1) % 7;
  const coins = (n) => Math.round(n * (1 + 0.5 * week));
  if (k === 0) return { id, type: "coins", amount: coins(1000), heroId: "", skillId: "" };
  if (k === 1) return { id, type: "skillShards", amount: 2, heroId: "", skillId: "" };
  if (k === 2) return { id, type: "coins", amount: coins(2000), heroId: "", skillId: "" };
  if (k === 3) return { id, type: "heroShards", amount: 3, heroId: "", skillId: "" };
  if (k === 4) return { id, type: "coins", amount: coins(3000), heroId: "", skillId: "" };
  if (k === 5) return { id, type: "skillShards", amount: 3, heroId: "", skillId: "" };
  if (week === 0) return { id, type: "heroShards", amount: 5, heroId: "", skillId: "" };
  if (week === 1) return { id, type: "monthHeroShards", amount: 10, heroId: "", skillId: "" };
  if (week === 2) return { id, type: "skillShards", amount: 10, heroId: "", skillId: "" };
  return { id, type: "heroShards", amount: 5, heroId: "", skillId: "" };
}

function defaultSignIn() {
  const dayRewardIds = [];
  for (let d = 1; d <= SIGN_IN_DAYS; d++) dayRewardIds.push(`signin_d${String(d).padStart(2, "0")}`);
  return {
    makeUpCost: 2000,
    ownedHeroShards: 20,
    monthHeroStartId: "Parvati",
    monthHeroAnchorYear: 2026,
    monthHeroAnchorMonth: 12,
    dayRewardIds,
  };
}

function upsertRewards(config) {
  if (!Array.isArray(config.rewardCatalog)) config.rewardCatalog = [];
  const byId = new Map(config.rewardCatalog.filter(Boolean).map((r) => [r.id, r]));
  for (let d = 1; d <= SIGN_IN_DAYS; d++) {
    const seed = defaultRewardForDay(d);
    const hit = byId.get(seed.id);
    if (hit) {
      hit.type = hit.type || seed.type;
      if (hit.amount == null) hit.amount = seed.amount;
      if (hit.heroId == null) hit.heroId = "";
      if (hit.skillId == null) hit.skillId = "";
      if (d === 28 && hit.type === "monthHero") {
        hit.type = "heroShards";
        hit.amount = 5;
      }
    } else {
      config.rewardCatalog.push({ ...seed });
      byId.set(seed.id, seed);
    }
  }
}

function ensureSignIn(config) {
  upsertRewards(config);
  if (!config.signIn || typeof config.signIn !== "object") {
    config.signIn = defaultSignIn();
    return true;
  }
  const s = config.signIn;
  const def = defaultSignIn();
  let changed = false;
  for (const k of Object.keys(def)) {
    if (s[k] === undefined) {
      s[k] = def[k];
      changed = true;
    }
  }
  if (!Array.isArray(s.dayRewardIds) || s.dayRewardIds.length < 1) {
    s.dayRewardIds = def.dayRewardIds;
    changed = true;
  } else if (s.dayRewardIds.length > SIGN_IN_DAYS) {
    s.dayRewardIds = s.dayRewardIds.slice(0, SIGN_IN_DAYS);
    changed = true;
  }
  return changed;
}

async function processFile(filePath) {
  const raw = await fsp.readFile(filePath, "utf8");
  const config = JSON.parse(raw);
  const before = JSON.stringify(config.signIn);
  ensureSignIn(config);
  const after = JSON.stringify(config.signIn);
  if (before !== after || ensureSignIn(config)) {
    await fsp.writeFile(filePath, JSON.stringify(config, null, 2), "utf8");
    return true;
  }
  return false;
}

async function walkJson(dir) {
  const out = [];
  let entries;
  try {
    entries = await fsp.readdir(dir, { withFileTypes: true });
  } catch {
    return out;
  }
  for (const e of entries) {
    const p = path.join(dir, e.name);
    if (e.isDirectory()) out.push(...(await walkJson(p)));
    else if (e.isFile() && e.name.endsWith(".json") && !e.name.includes("index")) out.push(p);
  }
  return out;
}

async function main() {
  const targets = new Set([BLUEPRINT_PATH]);
  for (const p of await walkJson(WORKSPACES_DIR)) targets.add(p);
  let n = 0;
  for (const file of targets) {
    if (!fs.existsSync(file)) continue;
    try {
      const raw = await fsp.readFile(file, "utf8");
      const config = JSON.parse(raw);
      if (!config.heroes) continue;
      const snap = JSON.stringify(config);
      ensureSignIn(config);
      if (JSON.stringify(config) !== snap) {
        await fsp.writeFile(file, JSON.stringify(config, null, 2), "utf8");
        console.log("updated", path.relative(SERVER_DIR, file));
        n++;
      }
    } catch (err) {
      console.warn("skip", file, err.message);
    }
  }
  console.log(`ensure-signin: ${n} file(s) updated`);
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});