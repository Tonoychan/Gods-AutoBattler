"use strict";

const fs = require("fs");
const fsp = fs.promises;
const path = require("path");
const { mergeTownBuildings, defaultTownBuildings } = require("../lib/townBuildings");

const SERVER_DIR = path.join(__dirname, "..");
const BLUEPRINT_PATH = path.join(SERVER_DIR, "blueprint.json");
const WORKSPACES_DIR = path.join(SERVER_DIR, "data", "workspaces");

function ensureTownBuildings(config) {
  if (!config.townBuildings || !Array.isArray(config.townBuildings.buildings)) {
    config.townBuildings = defaultTownBuildings();
    return true;
  }
  const merged = mergeTownBuildings(config.townBuildings);
  const snap = JSON.stringify(config.townBuildings);
  config.townBuildings = merged;
  return JSON.stringify(config.townBuildings) !== snap;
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
      ensureTownBuildings(config);
      if (JSON.stringify(config) !== snap) {
        await fsp.writeFile(file, JSON.stringify(config, null, 2), "utf8");
        console.log("updated", path.relative(SERVER_DIR, file));
        n++;
      }
    } catch (e) {
      console.warn("skip", file, e.message);
    }
  }
  console.log(n ? `Done (${n} file(s)).` : "No changes needed.");
}

main().catch((e) => {
  console.error(e);
  process.exit(1);
});