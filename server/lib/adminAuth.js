const crypto = require("crypto");
const { promisify } = require("util");
const adminUsers = require("./adminUsers");

const scryptAsync = promisify(crypto.scrypt);

const SESSION_COOKIE = "gab_admin_session";
const SESSION_TTL_MS = 7 * 24 * 60 * 60 * 1000;
const MIN_PASSWORD_LENGTH = 8;

/** @type {Map<string, { userId: string, expiresAt: number }>} */
const sessions = new Map();

function parseCookies(req) {
  const header = req.headers.cookie || "";
  const out = {};
  for (const part of header.split(";")) {
    const i = part.indexOf("=");
    if (i < 0) continue;
    const key = part.slice(0, i).trim();
    const val = part.slice(i + 1).trim();
    if (key) out[key] = decodeURIComponent(val);
  }
  return out;
}

function sessionCookieOptions() {
  const secure = process.env.ADMIN_COOKIE_SECURE === "1" || process.env.NODE_ENV === "production";
  return {
    httpOnly: true,
    sameSite: "Lax",
    path: "/",
    maxAge: Math.floor(SESSION_TTL_MS / 1000),
    secure,
  };
}

function setSessionCookie(res, token) {
  const opts = sessionCookieOptions();
  const parts = [
    `${SESSION_COOKIE}=${encodeURIComponent(token)}`,
    `Path=${opts.path}`,
    `Max-Age=${opts.maxAge}`,
    "HttpOnly",
    `SameSite=${opts.sameSite}`,
  ];
  if (opts.secure) parts.push("Secure");
  res.setHeader("Set-Cookie", parts.join("; "));
}

function clearSessionCookie(res) {
  const opts = sessionCookieOptions();
  const parts = [
    `${SESSION_COOKIE}=`,
    `Path=${opts.path}`,
    "Max-Age=0",
    "HttpOnly",
    `SameSite=${opts.sameSite}`,
  ];
  if (opts.secure) parts.push("Secure");
  res.setHeader("Set-Cookie", parts.join("; "));
}

function pruneSessions() {
  const now = Date.now();
  for (const [token, meta] of sessions) {
    if (meta.expiresAt <= now) sessions.delete(token);
  }
}

async function hashPassword(password) {
  const salt = crypto.randomBytes(16).toString("hex");
  const buf = await scryptAsync(password, salt, 64);
  return `${salt}:${buf.toString("hex")}`;
}

async function verifyPassword(password, stored) {
  if (!stored || typeof stored !== "string") return false;
  const [salt, hashHex] = stored.split(":");
  if (!salt || !hashHex) return false;
  const buf = await scryptAsync(password, salt, 64);
  const expected = Buffer.from(hashHex, "hex");
  if (expected.length !== buf.length) return false;
  return crypto.timingSafeEqual(expected, buf);
}

function createSession(userId) {
  pruneSessions();
  const token = crypto.randomBytes(32).toString("hex");
  sessions.set(token, { userId, expiresAt: Date.now() + SESSION_TTL_MS });
  return token;
}

function destroySession(token) {
  if (token) sessions.delete(token);
}

async function getUserFromRequest(req) {
  const cookies = parseCookies(req);
  const token = cookies[SESSION_COOKIE];
  if (!token) return null;
  const meta = sessions.get(token);
  if (!meta || meta.expiresAt <= Date.now()) {
    sessions.delete(token);
    return null;
  }
  return adminUsers.findById(meta.userId);
}

function validateEmail(email) {
  const norm = adminUsers.normalizeEmail(email);
  if (!norm || norm.length > 254) return "Enter a valid email address";
  if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(norm)) return "Enter a valid email address";
  return null;
}

function validatePassword(password) {
  if (typeof password !== "string" || password.length < MIN_PASSWORD_LENGTH) {
    return `Password must be at least ${MIN_PASSWORD_LENGTH} characters`;
  }
  return null;
}

async function register({ email, password, displayName }) {
  const emailErr = validateEmail(email);
  if (emailErr) {
    const err = new Error(emailErr);
    err.status = 400;
    throw err;
  }
  const passErr = validatePassword(password);
  if (passErr) {
    const err = new Error(passErr);
    err.status = 400;
    throw err;
  }
  const passwordHash = await hashPassword(password);
  const user = await adminUsers.createUser({
    email,
    passwordHash,
    displayName,
    status: "pending",
    role: "user",
  });
  return adminUsers.toPublicUser(user);
}

async function login({ email, password }) {
  const user = await adminUsers.findByEmail(email);
  if (!user) {
    const err = new Error("Invalid email or password");
    err.status = 401;
    throw err;
  }
  const ok = await verifyPassword(password, user.passwordHash);
  if (!ok) {
    const err = new Error("Invalid email or password");
    err.status = 401;
    throw err;
  }
  if (user.status === "pending") {
    const err = new Error("Your account is waiting for admin approval");
    err.status = 403;
    throw err;
  }
  if (user.status === "declined") {
    const err = new Error("Your access request was declined");
    err.status = 403;
    throw err;
  }
  return user;
}

async function ensureBootstrapAdmin() {
  const users = await adminUsers.readAll();
  if (users.length > 0) return null;

  // hosted: no built-in login, ever; the first admin comes from the server's .env
  if (process.env.NODE_ENV === "production") {
    const p = process.env.ADMIN_BOOTSTRAP_PASSWORD || "";
    if (!process.env.ADMIN_BOOTSTRAP_EMAIL || p.length < 12 || p === "changeme")
      throw new Error("Set ADMIN_BOOTSTRAP_EMAIL and ADMIN_BOOTSTRAP_PASSWORD (12+ characters) for the first admin.");
  }
  const email = process.env.ADMIN_BOOTSTRAP_EMAIL || "admin@local";
  const password = process.env.ADMIN_BOOTSTRAP_PASSWORD || "changeme";
  const passErr = validatePassword(password);
  if (passErr) {
    console.warn("  Admin bootstrap skipped:", passErr, "(set ADMIN_BOOTSTRAP_PASSWORD)");
    return null;
  }
  const passwordHash = await hashPassword(password);
  const user = await adminUsers.createUser({
    email,
    passwordHash,
    displayName: "Admin",
    status: "approved",
    role: "admin",
  });
  console.warn(
    `  Created bootstrap admin account (${user.email}). Change ADMIN_BOOTSTRAP_EMAIL/PASSWORD and log in immediately.`
  );
  return user;
}

/** Paths that stay public (Unity client + health + auth pages). */
function isPublicRequest(req) {
  const method = req.method.toUpperCase();
  const url = req.originalUrl.split("?")[0];

  if (url === "/health") return true;
  if (url === "/unity-catalog" && method === "GET") return true;
  if (url === "/blueprint" && method === "GET" && req.query.draft !== "1" && req.query.draft !== "true") {
    return true;
  }
  if (url.startsWith("/auth/") && !url.startsWith("/auth/admin/")) return true;
  if (method === "GET" && (url === "/login.html" || url === "/register.html")) return true;
  if (method === "GET" && (url === "/" || url === "/index.html")) return true;   // its route sends a visitor without a session to /login.html
  if (method === "GET" && url === "/players.html") return true;   // an empty page: its data (/players-api) needs the login
  if (method === "GET" && (url === "/style.css" || url === "/auth.js")) return true;

  return false;
}

function requireApprovedAdmin(req, res, next) {
  if (isPublicRequest(req)) return next();

  getUserFromRequest(req)
    .then((user) => {
      if (!user) {
        return res.status(401).json({ error: "Login required", code: "AUTH_REQUIRED" });
      }
      if (user.status !== "approved") {
        return res.status(403).json({ error: "Account not approved", code: "NOT_APPROVED" });
      }
      req.adminUser = user;
      next();
    })
    .catch((err) => {
      console.error("auth middleware:", err);
      res.status(500).json({ error: "Authentication failed" });
    });
}

function requireAdminRole(req, res, next) {
  if (!req.adminUser || req.adminUser.role !== "admin") {
    return res.status(403).json({ error: "Admin role required" });
  }
  next();
}

module.exports = {
  SESSION_COOKIE,
  MIN_PASSWORD_LENGTH,
  parseCookies,
  setSessionCookie,
  clearSessionCookie,
  createSession,
  destroySession,
  getUserFromRequest,
  register,
  login,
  ensureBootstrapAdmin,
  isPublicRequest,
  requireApprovedAdmin,
  requireAdminRole,
  adminUsers,
};