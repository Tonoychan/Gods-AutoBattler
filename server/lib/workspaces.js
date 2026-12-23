"use strict";

const fs = require("fs");
const fsp = fs.promises;
const path = require("path");

const DATA_DIR = path.join(__dirname, "..", "data");
const WORKSPACES_DIR = path.join(DATA_DIR, "workspaces");
const INDEX_PATH = path.join(DATA_DIR, "workspaces-index.json");

const ENVIRONMENTS = ["Production", "Staging", "Development"];
const NAME_RE = /^[a-z0-9][a-z0-9._-]{0,63}$/i;
const RESERVED_NAMES = new Set(["live", "blueprint"]);

class WorkspaceError extends Error {
  constructor(status, message) {
    super(message);
    this.status = status;
  }
}

function normalizeEnvironment(env) {
  const s = String(env || "Production").trim();
  const hit = ENVIRONMENTS.find((e) => e.toLowerCase() === s.toLowerCase());
  if (!hit) throw new WorkspaceError(400, `environment must be one of: ${ENVIRONMENTS.join(", ")}`);
  return hit;
}

function validateVersionName(name) {
  if (typeof name !== "string" || !NAME_RE.test(name)) {
    return "Version name must be 1-64 characters: letters, digits, dot, underscore or hyphen.";
  }
  if (RESERVED_NAMES.has(name.toLowerCase())) {
    return `"${name}" is a reserved name.`;
  }
  return null;
}

function ensureDataDirs() {
  fs.mkdirSync(WORKSPACES_DIR, { recursive: true });
}

function savedFilePath(environment, name) {
  return path.join(WORKSPACES_DIR, environment, `${name}.json`);
}

function draftFilePath(environment, name) {
  return path.join(WORKSPACES_DIR, environment, `${name}.draft.json`);
}

/** @deprecated flat file from before environment folders */
function legacyFilePath(name) {
  return path.join(WORKSPACES_DIR, `${name}.json`);
}

function metaKey(environment, name) {
  return `${environment}\0${name}`;
}

function isDraftFileName(fileName) {
  return fileName.endsWith(".draft.json");
}

function versionNameFromSavedFile(fileName) {
  if (!fileName.endsWith(".json") || isDraftFileName(fileName)) return null;
  const name = fileName.slice(0, -5);
  return validateVersionName(name) ? null : name;
}

async function readIndex() {
  ensureDataDirs();
  try {
    const raw = await fsp.readFile(INDEX_PATH, "utf8");
    const entries = JSON.parse(raw);
    return Array.isArray(entries) ? entries : [];
  } catch (err) {
    if (err.code === "ENOENT") return [];
    throw err;
  }
}

async function writeIndex(entries) {
  ensureDataDirs();
  await fsp.writeFile(INDEX_PATH, JSON.stringify(entries, null, 2), "utf8");
}

function normalizeEntry(raw) {
  const e = raw.environment && raw.name ? raw : raw.name && !raw.environment
    ? { ...raw, environment: "Development", name: raw.name }
    : raw;
  if (e.hasUnsavedChanges === undefined) e.hasUnsavedChanges = false;
  return e;
}

function findEntry(entries, environment, name) {
  return entries.find(
    (w) => w.environment === environment && w.name.toLowerCase() === String(name).toLowerCase()
  );
}

async function listWorkspaces(environmentFilter) {
  const env = environmentFilter ? normalizeEnvironment(environmentFilter) : null;
  const entries = (await readIndex()).map(normalizeEntry);
  if (!env) return entries;
  return entries.filter((e) => e.environment === env);
}

async function getWorkspaceMeta(environment, name) {
  const entries = (await readIndex()).map(normalizeEntry);
  return findEntry(entries, environment, name) || null;
}

async function createWorkspace({ environment, name, author, sourceConfig, basedOnVersion, clonedFrom }) {
  const env = normalizeEnvironment(environment);
  const nameError = validateVersionName(name);
  if (nameError) throw new WorkspaceError(400, nameError);

  const entries = (await readIndex()).map(normalizeEntry);
  if (entries.some((w) => w.environment === env && w.name.toLowerCase() === name.toLowerCase())) {
    throw new WorkspaceError(409, `Version "${name}" already exists in ${env}.`);
  }

  ensureDataDirs();
  fs.mkdirSync(path.join(WORKSPACES_DIR, env), { recursive: true });
  const now = new Date().toISOString();
  const meta = {
    environment: env,
    name,
    author: author || "",
    clonedFrom: clonedFrom || "live",
    basedOnVersion,
    createdAt: now,
    lastModified: now,
    hasUnsavedChanges: false,
  };

  await fsp.writeFile(savedFilePath(env, name), JSON.stringify(sourceConfig, null, 2), "utf8");
  await fsp.unlink(draftFilePath(env, name)).catch((err) => {
    if (err.code !== "ENOENT") throw err;
  });
  entries.push(meta);
  await writeIndex(entries);
  return meta;
}

/** Saved blueprint — what Unity / GET /blueprint serves (no ?draft). */
async function readSavedConfig(environment, name) {
  const env = normalizeEnvironment(environment);
  try {
    const raw = await fsp.readFile(savedFilePath(env, name), "utf8");
    return JSON.parse(raw);
  } catch (err) {
    if (err.code === "ENOENT" && env === "Development") {
      try {
        const raw = await fsp.readFile(legacyFilePath(name), "utf8");
        return JSON.parse(raw);
      } catch (err2) {
        if (err2.code === "ENOENT") {
          throw new WorkspaceError(404, `No version "${name}" in ${env}.`);
        }
        throw err2;
      }
    }
    if (err.code === "ENOENT") throw new WorkspaceError(404, `No version "${name}" in ${env}.`);
    throw err;
  }
}

/** Admin working copy; falls back to saved when no draft file exists. */
async function readDraftConfig(environment, name) {
  const env = normalizeEnvironment(environment);
  try {
    const raw = await fsp.readFile(draftFilePath(env, name), "utf8");
    return JSON.parse(raw);
  } catch (err) {
    if (err.code === "ENOENT") return readSavedConfig(env, name);
    throw err;
  }
}

async function writeDraftConfig(environment, name, config) {
  const env = normalizeEnvironment(environment);
  const entries = (await readIndex()).map(normalizeEntry);
  const entry = findEntry(entries, env, name);
  if (!entry) throw new WorkspaceError(404, `No version "${name}" in ${env}.`);

  fs.mkdirSync(path.join(WORKSPACES_DIR, env), { recursive: true });
  await fsp.writeFile(draftFilePath(env, name), JSON.stringify(config, null, 2), "utf8");
  entry.hasUnsavedChanges = true;
  entry.lastModified = new Date().toISOString();
  await writeIndex(entries);
}

async function writeSavedConfig(environment, name, config) {
  const env = normalizeEnvironment(environment);
  const entries = (await readIndex()).map(normalizeEntry);
  const entry = findEntry(entries, env, name);
  if (!entry) throw new WorkspaceError(404, `No version "${name}" in ${env}.`);

  fs.mkdirSync(path.join(WORKSPACES_DIR, env), { recursive: true });
  await fsp.writeFile(savedFilePath(env, name), JSON.stringify(config, null, 2), "utf8");
  entry.lastModified = new Date().toISOString();
  await writeIndex(entries);
}

/** Promote draft → saved (Save Blueprint). Bumps saved revision; clears unsaved flag. */
async function commitDraftToSaved(environment, name) {
  const env = normalizeEnvironment(environment);
  const draft = await readDraftConfig(env, name);
  const saved = await readSavedConfig(env, name);
  const next = { ...draft, version: (saved.version || 0) + 1 };
  await writeSavedConfig(env, name, next);
  // no draft stays behind: it would hide later changes to the saved file, and the next save would undo them
  await fsp.rm(draftFilePath(env, name), { force: true });

  const entries = (await readIndex()).map(normalizeEntry);
  const entry = findEntry(entries, env, name);
  if (entry) {
    entry.hasUnsavedChanges = false;
    entry.basedOnVersion = next.version;
    entry.lastModified = new Date().toISOString();
    await writeIndex(entries);
  }
  return next;
}

async function discardDraft(environment, name) {
  const env = normalizeEnvironment(environment);
  const saved = await readSavedConfig(env, name);
  await fsp.unlink(draftFilePath(env, name)).catch((err) => {
    if (err.code !== "ENOENT") throw err;
  });
  const entries = (await readIndex()).map(normalizeEntry);
  const entry = findEntry(entries, env, name);
  if (entry) {
    entry.hasUnsavedChanges = false;
    await writeIndex(entries);
  }
  return saved;
}

// Back-compat aliases used elsewhere during refactor
const readWorkspaceConfig = readSavedConfig;
const writeWorkspaceConfig = writeSavedConfig;

async function updateWorkspaceBasedOnVersion(environment, name, version) {
  const entries = (await readIndex()).map(normalizeEntry);
  const entry = findEntry(entries, environment, name);
  if (!entry) throw new WorkspaceError(404, `No version "${name}" in ${environment}.`);
  entry.basedOnVersion = version;
  entry.lastModified = new Date().toISOString();
  await writeIndex(entries);
}

async function syncIndexFromDisk() {
  ensureDataDirs();
  const entries = (await readIndex()).map(normalizeEntry);
  const known = new Set(entries.map((e) => metaKey(e.environment, e.name)));

  const diskFiles = [];
  if (fs.existsSync(WORKSPACES_DIR)) {
    for (const dirent of fs.readdirSync(WORKSPACES_DIR, { withFileTypes: true })) {
      if (dirent.isFile()) {
        const name = versionNameFromSavedFile(dirent.name);
        if (name) diskFiles.push({ environment: "Development", name });
      } else if (dirent.isDirectory() && ENVIRONMENTS.includes(dirent.name)) {
        const env = dirent.name;
        for (const file of fs.readdirSync(path.join(WORKSPACES_DIR, env))) {
          const name = versionNameFromSavedFile(file);
          if (name) diskFiles.push({ environment: env, name });
        }
      }
    }
  }

  let added = 0;
  const now = new Date().toISOString();
  for (const { environment, name } of diskFiles) {
    const key = metaKey(environment, name);
    if (known.has(key)) continue;
    const draftExists = fs.existsSync(draftFilePath(environment, name));
    entries.push({
      environment,
      name,
      author: "",
      clonedFrom: "live",
      basedOnVersion: undefined,
      createdAt: now,
      lastModified: now,
      hasUnsavedChanges: draftExists,
    });
    known.add(key);
    added++;
  }
  if (added > 0) await writeIndex(entries);
  return added;
}

async function deleteWorkspace(environment, name) {
  const env = normalizeEnvironment(environment);
  const entries = (await readIndex()).map(normalizeEntry);
  const idx = entries.findIndex((w) => w.environment === env && w.name.toLowerCase() === String(name).toLowerCase());
  if (idx === -1) throw new WorkspaceError(404, `No version "${name}" in ${env}.`);

  entries.splice(idx, 1);
  await writeIndex(entries);
  await fsp.unlink(savedFilePath(env, name)).catch((err) => {
    if (err.code !== "ENOENT") throw err;
  });
  await fsp.unlink(draftFilePath(env, name)).catch((err) => {
    if (err.code !== "ENOENT") throw err;
  });
  await fsp.unlink(legacyFilePath(name)).catch((err) => {
    if (err.code !== "ENOENT") throw err;
  });
}

module.exports = {
  WorkspaceError,
  ENVIRONMENTS,
  normalizeEnvironment,
  validateVersionName,
  listWorkspaces,
  getWorkspaceMeta,
  createWorkspace,
  readSavedConfig,
  readDraftConfig,
  writeDraftConfig,
  writeSavedConfig,
  commitDraftToSaved,
  discardDraft,
  readWorkspaceConfig,
  writeWorkspaceConfig,
  updateWorkspaceBasedOnVersion,
  deleteWorkspace,
  syncIndexFromDisk,
  metaKey,
  savedFilePath,
  draftFilePath,
};