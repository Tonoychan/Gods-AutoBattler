"use strict";

const fs = require("fs");
const fsp = fs.promises;
const path = require("path");

const SERVER_DIR = path.join(__dirname, "..");
const BLUEPRINT_PATH = path.join(SERVER_DIR, "blueprint.json");
const WORKSPACES_DIR = path.join(SERVER_DIR, "data", "workspaces");

function defaultOnboarding() {
  return {
    enabled: true,
    guideHeroId: "Vishvakarma",
    guideDisplayName: "Vishvakarma",
    stepDelaySeconds: 0.3,
    startCoins: 200,
    firstHeroId: "Hanuman",
    secondHeroId: "Ganesha",
    firstSkillId: "20_WarCry",
    thirdHeroId: "Agni",
    level0Coins: 500,
    level0XpPerHero: 100,
    level0MaxRounds: 50,
    level0EnemyPower: 0.5,
    level0EnemyHpHalf: true,
    level0EnemyIds: ["Kubera", "Kamadeva"],
  };
}

function ensureOnboarding(config) {
  if (!config.onboarding || typeof config.onboarding !== "object") {
    config.onboarding = defaultOnboarding();
    return true;
  }
  const o = config.onboarding;
  const def = defaultOnboarding();
  let changed = false;
  for (const k of Object.keys(def)) {
    if (o[k] === undefined) {
      o[k] = def[k];
      changed = true;
    }
  }
  return changed;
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
      ensureOnboarding(config);
      if (JSON.stringify(config) !== snap) {
        await fsp.writeFile(file, JSON.stringify(config, null, 2), "utf8");
        console.log("updated", path.relative(SERVER_DIR, file));
        n++;
      }
    } catch (err) {
      console.warn("skip", file, err.message);
    }
  }
  console.log(`ensure-onboarding: ${n} file(s) updated`);
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});