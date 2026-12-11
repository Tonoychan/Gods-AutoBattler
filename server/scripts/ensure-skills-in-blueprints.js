"use strict";

const fs = require("fs");
const fsp = fs.promises;
const path = require("path");

const REPO = path.join(__dirname, "..", "..");
const EQUIP_DIR = path.join(REPO, "Assets", "Heroes", "Skills", "Equip");
const SERVER_DIR = path.join(__dirname, "..");
const BLUEPRINT_PATH = path.join(SERVER_DIR, "blueprint.json");
const WORKSPACES_DIR = path.join(SERVER_DIR, "data", "workspaces");

function defaultSkillRow(id) {
  return {
    id,
    live: true,
    inSummonPool: true,
    inDeals: true,
    showInSkills: true,
    displayNameOverride: "",
    descriptionOverride: "",
    notes: "",
  };
}

function listEquipSkillIds() {
  return fs
    .readdirSync(EQUIP_DIR)
    .filter((f) => f.endsWith(".asset"))
    .map((f) => f.slice(0, -".asset".length))
    .sort();
}

function mergeSkills(config, catalogIds) {
  const existing = Array.isArray(config.skills) ? config.skills : [];
  const byId = new Map(existing.filter((s) => s && s.id).map((s) => [s.id, s]));
  const merged = catalogIds.map((id) => {
    const row = byId.get(id) || defaultSkillRow(id);
    if (!row.id) row.id = id;
    return row;
  });
  config.skills = merged;
  return config;
}

async function patchFile(filePath, catalogIds) {
  const raw = await fsp.readFile(filePath, "utf8");
  const config = JSON.parse(raw);
  mergeSkills(config, catalogIds);
  await fsp.writeFile(filePath, JSON.stringify(config, null, 2), "utf8");
  console.log("  updated", path.relative(REPO, filePath));
}

async function walkWorkspaceJson(dir) {
  const out = [];
  if (!fs.existsSync(dir)) return out;
  for (const ent of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, ent.name);
    if (ent.isDirectory()) out.push(...(await walkWorkspaceJson(full)));
    else if (ent.name.endsWith(".json") && !ent.name.endsWith(".draft.json")) out.push(full);
  }
  return out;
}

async function main() {
  const catalogIds = listEquipSkillIds();
  if (catalogIds.length === 0) {
    console.error("No equip skills found under Assets/Heroes/Skills/Equip");
    process.exit(1);
  }
  console.log(`Merging ${catalogIds.length} equip skill ids into blueprints…`);
  await patchFile(BLUEPRINT_PATH, catalogIds);
  const workspaceFiles = await walkWorkspaceJson(WORKSPACES_DIR);
  for (const f of workspaceFiles) {
    await patchFile(f, catalogIds);
  }
  const draftGlob = [];
  for (const ent of await fsp.readdir(WORKSPACES_DIR, { withFileTypes: true }).catch(() => [])) {
    if (!ent.isDirectory()) continue;
    const envDir = path.join(WORKSPACES_DIR, ent.name);
    for (const file of fs.readdirSync(envDir)) {
      if (file.endsWith(".draft.json")) draftGlob.push(path.join(envDir, file));
    }
  }
  for (const f of draftGlob) {
    await patchFile(f, catalogIds);
  }
  console.log("Done.");
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});