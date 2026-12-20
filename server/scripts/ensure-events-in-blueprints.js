"use strict";

const fs = require("fs");
const fsp = fs.promises;
const path = require("path");
const { mergeEvents, migrateEventTiers } = require("../lib/eventsDefaults");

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
      const before = JSON.stringify({ events: config.events, rewardCatalog: config.rewardCatalog });
      config.events = mergeEvents(config.events);
      migrateEventTiers(config);
      if (JSON.stringify({ events: config.events, rewardCatalog: config.rewardCatalog }) !== before) {
        await fsp.writeFile(file, JSON.stringify(config, null, 2), "utf8");
        console.log("updated", path.relative(SERVER_DIR, file));
        n++;
      }
    } catch (err) {
      console.warn("skip", file, err.message);
    }
  }
  console.log(`ensure-events: ${n} file(s) updated`);
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});