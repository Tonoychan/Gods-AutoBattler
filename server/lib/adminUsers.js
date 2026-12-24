const fs = require("fs");
const fsp = fs.promises;
const path = require("path");
const { randomUUID } = require("crypto");

const USERS_PATH = path.join(require("./dataDir").DATA_DIR, "admin", "users.json");

/** @typedef {'pending'|'approved'|'declined'} AdminUserStatus */
/** @typedef {'user'|'admin'} AdminUserRole */

/**
 * @typedef {object} AdminUserRecord
 * @property {string} id
 * @property {string} email
 * @property {string} displayName
 * @property {string} passwordHash
 * @property {AdminUserStatus} status
 * @property {AdminUserRole} role
 * @property {string} createdAt
 * @property {string|null} reviewedAt
 * @property {string|null} reviewedBy
 */

async function ensureUsersFile() {
  await fsp.mkdir(path.dirname(USERS_PATH), { recursive: true });
  try {
    await fsp.access(USERS_PATH);
  } catch {
    await fsp.writeFile(USERS_PATH, "[]\n", "utf8");
  }
}

async function readAll() {
  await ensureUsersFile();
  const raw = await fsp.readFile(USERS_PATH, "utf8");
  const list = JSON.parse(raw);
  if (!Array.isArray(list)) throw new Error("admin users file is invalid");
  return /** @type {AdminUserRecord[]} */ (list);
}

async function writeAll(users) {
  await ensureUsersFile();
  const tmp = USERS_PATH + ".tmp";
  await fsp.writeFile(tmp, JSON.stringify(users, null, 2) + "\n", "utf8");
  await fsp.rename(tmp, USERS_PATH);
}

function normalizeEmail(email) {
  return String(email || "")
    .trim()
    .toLowerCase();
}

async function findByEmail(email) {
  const norm = normalizeEmail(email);
  const users = await readAll();
  return users.find((u) => u.email === norm) || null;
}

async function findById(id) {
  const users = await readAll();
  return users.find((u) => u.id === id) || null;
}

async function countByRole(role) {
  const users = await readAll();
  return users.filter((u) => u.role === role).length;
}

/**
 * @param {object} opts
 * @param {string} opts.email
 * @param {string} opts.passwordHash
 * @param {string} [opts.displayName]
 * @param {AdminUserStatus} [opts.status]
 * @param {AdminUserRole} [opts.role]
 */
async function createUser(opts) {
  const email = normalizeEmail(opts.email);
  if (!email) {
    const err = new Error("Email is required");
    err.status = 400;
    throw err;
  }
  if (await findByEmail(email)) {
    const err = new Error("An account with this email already exists");
    err.status = 409;
    throw err;
  }
  const user = /** @type {AdminUserRecord} */ ({
    id: randomUUID(),
    email,
    displayName: (opts.displayName || email.split("@")[0] || "User").trim().slice(0, 80),
    passwordHash: opts.passwordHash,
    status: opts.status || "pending",
    role: opts.role || "user",
    createdAt: new Date().toISOString(),
    reviewedAt: opts.status === "approved" ? new Date().toISOString() : null,
    reviewedBy: opts.status === "approved" ? "bootstrap" : null,
  });
  const users = await readAll();
  users.push(user);
  await writeAll(users);
  return user;
}

async function updateUser(id, patch) {
  const users = await readAll();
  const idx = users.findIndex((u) => u.id === id);
  if (idx < 0) {
    const err = new Error("User not found");
    err.status = 404;
    throw err;
  }
  users[idx] = { ...users[idx], ...patch };
  await writeAll(users);
  return users[idx];
}

async function listUsers({ status } = {}) {
  let users = await readAll();
  if (status) {
    users = users.filter((u) => u.status === status);
  }
  users.sort((a, b) => (a.createdAt < b.createdAt ? 1 : -1));
  return users;
}

async function countPending() {
  const users = await readAll();
  return users.filter((u) => u.status === "pending").length;
}

function toPublicUser(user) {
  if (!user) return null;
  return {
    id: user.id,
    email: user.email,
    displayName: user.displayName,
    status: user.status,
    role: user.role,
    createdAt: user.createdAt,
    reviewedAt: user.reviewedAt,
  };
}

module.exports = {
  USERS_PATH,
  normalizeEmail,
  readAll,
  findByEmail,
  findById,
  countByRole,
  createUser,
  updateUser,
  listUsers,
  countPending,
  toPublicUser,
};