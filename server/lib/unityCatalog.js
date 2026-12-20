"use strict";

const fs = require("fs");
const path = require("path");

const REPO_ROOT = path.join(__dirname, "..", "..");
const HERO_DEFS_DIR = path.join(REPO_ROOT, "Assets", "Heroes", "Definitions");
const EQUIP_SKILLS_DIR = path.join(REPO_ROOT, "Assets", "Heroes", "Skills", "Equip");

function listAssetBaseNames(dir) {
  if (!fs.existsSync(dir)) return [];
  return fs
    .readdirSync(dir)
    .filter((f) => f.endsWith(".asset"))
    .map((f) => f.slice(0, -".asset".length))
    .sort((a, b) => a.localeCompare(b));
}

// Hero definitions that are not playable heroes: the World Map's scout bird (GameCatalog.scout). Never summonable.
const NOT_HEROES = new Set(["Hamsa"]);

function listHeroIds() {
  return listAssetBaseNames(HERO_DEFS_DIR).filter((id) => !NOT_HEROES.has(id));
}

function listEquipSkillIds() {
  return listAssetBaseNames(EQUIP_SKILLS_DIR);
}

function defaultHeroRow(id) {
  return {
    id,
    live: true,
    inSummonPool: true,
    inDeals: true,
    showInRoster: true,
    displayNameOverride: "",
    descriptionOverride: "",
    signatureSkillId: "",
    maxHealthOverride: null,
    notes: "",
  };
}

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

/** @returns {{ added: string[], removed: string[] }} */
function mergeHeroes(config, catalogIds) {
  const ids = catalogIds ?? listHeroIds();
  const existing = Array.isArray(config.heroes) ? config.heroes : [];
  const byId = new Map(existing.filter((h) => h && h.id).map((h) => [h.id, h]));
  const prevIds = new Set(byId.keys());
  const added = [];
  const merged = ids.map((id) => {
    if (!byId.has(id)) added.push(id);
    const row = byId.get(id) || defaultHeroRow(id);
    if (!row.id) row.id = id;
    return row;
  });
  const removed = [...prevIds].filter((id) => !ids.includes(id));
  config.heroes = merged;
  return { added, removed };
}

/** @returns {{ added: string[], removed: string[] }} */
function mergeSkills(config, catalogIds) {
  const ids = catalogIds ?? listEquipSkillIds();
  const existing = Array.isArray(config.skills) ? config.skills : [];
  const byId = new Map(existing.filter((s) => s && s.id).map((s) => [s.id, s]));
  const prevIds = new Set(byId.keys());
  const added = [];
  const merged = ids.map((id) => {
    if (!byId.has(id)) added.push(id);
    const row = byId.get(id) || defaultSkillRow(id);
    if (!row.id) row.id = id;
    return row;
  });
  const removed = [...prevIds].filter((id) => !ids.includes(id));
  config.skills = merged;
  return { added, removed };
}

module.exports = {
  REPO_ROOT,
  HERO_DEFS_DIR,
  EQUIP_SKILLS_DIR,
  listHeroIds,
  listEquipSkillIds,
  defaultHeroRow,
  defaultSkillRow,
  mergeHeroes,
  mergeSkills,
};