"use strict";

const fs = require("fs");
const fsp = fs.promises;
const path = require("path");

const DATA_DIR = path.join(__dirname, "..", "data");
const ACTIVE_PATH = path.join(DATA_DIR, "active-versions.json");

async function readActiveMap() {
  try {
    const raw = await fsp.readFile(ACTIVE_PATH, "utf8");
    const data = JSON.parse(raw);
    return data && typeof data === "object" ? data : {};
  } catch (err) {
    if (err.code === "ENOENT") return {};
    throw err;
  }
}

async function writeActiveMap(map) {
  fs.mkdirSync(DATA_DIR, { recursive: true });
  await fsp.writeFile(ACTIVE_PATH, JSON.stringify(map, null, 2), "utf8");
}

async function getActiveVersion(environment) {
  const map = await readActiveMap();
  return map[environment] || null;
}

async function setActiveVersion(environment, versionName) {
  const map = await readActiveMap();
  map[environment] = versionName;
  await writeActiveMap(map);
  return versionName;
}

module.exports = {
  getActiveVersion,
  setActiveVersion,
  readActiveMap,
};