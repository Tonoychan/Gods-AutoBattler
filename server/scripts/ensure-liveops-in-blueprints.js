"use strict";

const fs = require("fs");
const fsp = fs.promises;
const path = require("path");
const { mergeLiveOps, mergeFeatureFlags } = require("../lib/liveOpsDefaults");

const SERVER_DIR = path.join(__dirname, "..");
const BLUEPRINT_PATH = path.join(SERVER_DIR, "blueprint.json");
const WORKSPACES_DIR = path.join(SERVER_DIR, "data", "workspaces");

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

async function patchFile(file) {
  if (!fs.existsSync(file)) return false;
  const raw = await fsp.readFile(file, "utf8");
  const config = JSON.parse(raw);
  if (!config.heroes) return false;
  const before = JSON.stringify({
    gacha: config.gacha,
    campaign: config.campaign,
    townFeatures: config.townFeatures,
    townSystems: config.townSystems,
    progression: config.progression,
    mail: config.mail,
    strings: config.strings,
    featureFlags: config.featureFlags,
  });
  const merged = mergeLiveOps(config);
  config.gacha = merged.gacha;
  config.campaign = merged.campaign;
  config.townFeatures = merged.townFeatures;
  config.townSystems = merged.townSystems;
  config.progression = merged.progression;
  config.mail = merged.mail;
  config.strings = merged.strings;
  config.featureFlags = mergeFeatureFlags(config.featureFlags);
  if (!config.townBuildings?.globals) return false;
  if (config.townBuildings.globals.summonCostAtShrineLevel1 === undefined) {
    config.townBuildings.globals.summonCostAtShrineLevel1 = 200;
    config.townBuildings.globals.summonCostDropPerTwoShrineLevels = 5;
  }
  const after = JSON.stringify({
    gacha: config.gacha,
    campaign: config.campaign,
    townFeatures: config.townFeatures,
    townSystems: config.townSystems,
    progression: config.progression,
    mail: config.mail,
    strings: config.strings,
    featureFlags: config.featureFlags,
  });
  if (before !== after || config.townBuildings.globals.summonCostAtShrineLevel1 !== undefined) {
    await fsp.writeFile(file, JSON.stringify(config, null, 2), "utf8");
    return true;
  }
  return false;
}

async function main() {
  const targets = new Set([BLUEPRINT_PATH]);
  for (const p of await walkJson(WORKSPACES_DIR)) targets.add(p);
  let n = 0;
  for (const file of targets) {
    try {
      if (await patchFile(file)) {
        console.log("updated", path.relative(SERVER_DIR, file));
        n++;
      }
    } catch (err) {
      console.warn("skip", file, err.message);
    }
  }
  console.log(`ensure-liveops: ${n} file(s) updated`);
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});