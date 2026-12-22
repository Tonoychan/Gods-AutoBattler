"use strict";

const fs = require("fs");
const fsp = fs.promises;
const path = require("path");
const { mergeOnboarding } = require("../lib/onboardingDefaults");

const SERVER_DIR = path.join(__dirname, "..");
const BLUEPRINT_PATH = path.join(SERVER_DIR, "blueprint.json");
const WORKSPACES_DIR = path.join(SERVER_DIR, "data", "workspaces");

function baseOnboarding() {
  return {
    enabled: true,
    guideHeroId: "Vishvakarma",
    guideDisplayName: "Vishvakarma",
    stepDelaySeconds: 0.3,
    startCoins: 200,
    firstHeroId: "Hanuman",
    secondHeroId: "Ganesha",
    firstSkillId: "20_WarCry",
    thirdHeroId: "Ganesha",
    level0Coins: 500,
    level0XpPerHero: 100,
    level0MaxRounds: 50,
    level0EnemyPower: 0.5,
    level0EnemyHpHalf: true,
    level0EnemyIds: ["DraugrFoe", "RakshasaFoe"],
  };
}

function ensureOnboarding(config) {
  const snap = JSON.stringify(config.onboarding);
  config.onboarding = mergeOnboarding(config.onboarding, baseOnboarding());
  return JSON.stringify(config.onboarding) !== snap;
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
      if (ensureOnboarding(config)) {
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