const express = require("express");
const cors = require("cors");
const fs = require("fs");
const fsp = fs.promises;
const path = require("path");
const { validateBlueprint } = require("./lib/validate");
const { applyAdminEdits } = require("./lib/applyAdminEdits");
const { normalizeFeatureFlags } = require("./lib/featureFlags");
const unityCatalog = require("./lib/unityCatalog");
const { mergeTownBuildings } = require("./lib/townBuildings");
const workspaces = require("./lib/workspaces");
const activeVersions = require("./lib/activeVersions");
const adminAuth = require("./lib/adminAuth");

const app = express();
const PORT = process.env.PORT || 3000;
const { BLUEPRINT_PATH } = require("./lib/dataDir");

app.use(cors());
app.use(express.json({ limit: "2mb" }));

app.use((req, res, next) => {
  console.log(`${new Date().toISOString()} ${req.method} ${req.originalUrl}`);
  next();
});

app.get("/health", (req, res) => {
  res.json({ status: "ok", service: "gods-blueprint", timestamp: new Date().toISOString() });
});

app.post("/auth/register", async (req, res) => {
  try {
    const { email, password, displayName } = req.body || {};
    const user = await adminAuth.register({ email, password, displayName });
    res.status(201).json({
      user,
      message: "Account created. An admin must approve your access before you can sign in.",
    });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("POST /auth/register failed:", err);
    res.status(500).json({ error: "Registration failed" });
  }
});

app.post("/auth/login", async (req, res) => {
  try {
    const { email, password } = req.body || {};
    const user = await adminAuth.login({ email, password });
    const token = adminAuth.createSession(user.id);
    adminAuth.setSessionCookie(res, token);
    res.json({ user: adminAuth.adminUsers.toPublicUser(user) });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("POST /auth/login failed:", err);
    res.status(500).json({ error: "Login failed" });
  }
});

app.post("/auth/logout", (req, res) => {
  const cookies = adminAuth.parseCookies(req);
  const token = cookies[adminAuth.SESSION_COOKIE];
  adminAuth.destroySession(token);
  adminAuth.clearSessionCookie(res);
  res.json({ ok: true });
});

app.get("/auth/me", async (req, res) => {
  const user = await adminAuth.getUserFromRequest(req);
  if (!user) {
    return res.status(401).json({ error: "Not signed in", code: "AUTH_REQUIRED" });
  }
  res.json({ user: adminAuth.adminUsers.toPublicUser(user) });
});

app.get("/auth/admin/notifications", adminAuth.requireApprovedAdmin, adminAuth.requireAdminRole, async (req, res) => {
  try {
    const pendingCount = await adminAuth.adminUsers.countPending();
    res.json({ pendingCount });
  } catch (err) {
    console.error("GET /auth/admin/notifications failed:", err);
    res.status(500).json({ error: "Failed to load notifications" });
  }
});

app.get("/auth/admin/users", adminAuth.requireApprovedAdmin, adminAuth.requireAdminRole, async (req, res) => {
  try {
    const status = req.query.status ? String(req.query.status) : undefined;
    const users = await adminAuth.adminUsers.listUsers({ status });
    res.json({ users: users.map(adminAuth.adminUsers.toPublicUser) });
  } catch (err) {
    console.error("GET /auth/admin/users failed:", err);
    res.status(500).json({ error: "Failed to list users" });
  }
});

app.post(
  "/auth/admin/users/:id/approve",
  adminAuth.requireApprovedAdmin,
  adminAuth.requireAdminRole,
  async (req, res) => {
    try {
      const user = await adminAuth.adminUsers.findById(req.params.id);
      if (!user) return res.status(404).json({ error: "User not found" });
      if (user.status === "approved") {
        return res.json({ user: adminAuth.adminUsers.toPublicUser(user) });
      }
      const updated = await adminAuth.adminUsers.updateUser(user.id, {
        status: "approved",
        reviewedAt: new Date().toISOString(),
        reviewedBy: req.adminUser.id,
      });
      res.json({ user: adminAuth.adminUsers.toPublicUser(updated) });
    } catch (err) {
      if (err.status) return res.status(err.status).json({ error: err.message });
      console.error("POST approve user failed:", err);
      res.status(500).json({ error: "Failed to approve user" });
    }
  }
);

app.post(
  "/auth/admin/users/:id/decline",
  adminAuth.requireApprovedAdmin,
  adminAuth.requireAdminRole,
  async (req, res) => {
    try {
      const user = await adminAuth.adminUsers.findById(req.params.id);
      if (!user) return res.status(404).json({ error: "User not found" });
      if (user.role === "admin") {
        return res.status(400).json({ error: "Cannot decline an admin account" });
      }
      const updated = await adminAuth.adminUsers.updateUser(user.id, {
        status: "declined",
        reviewedAt: new Date().toISOString(),
        reviewedBy: req.adminUser.id,
      });
      res.json({ user: adminAuth.adminUsers.toPublicUser(updated) });
    } catch (err) {
      if (err.status) return res.status(err.status).json({ error: err.message });
      console.error("POST decline user failed:", err);
      res.status(500).json({ error: "Failed to decline user" });
    }
  }
);

app.use(adminAuth.requireApprovedAdmin);

// The Players page (public/players.html): who is on the World server and their data, read only. The World server answers
// these only with the shared key (WORLD_ADMIN_KEY here = AdminKey there); signed-in admins only (the middleware above).
// ?env=dev asks the Dev game server (WORLD_DEV_ADMIN_URL); anything else the testers' one.
const WORLD_ADMIN_URL = (process.env.WORLD_ADMIN_URL || "http://localhost:5080").replace(/\/$/, "");
const WORLD_DEV_ADMIN_URL = (process.env.WORLD_DEV_ADMIN_URL || "").replace(/\/$/, "");
const WORLD_ADMIN_KEY = process.env.WORLD_ADMIN_KEY || "";
async function worldAdmin(req, res, worldPath) {
  if (!WORLD_ADMIN_KEY) return res.status(503).json({ error: "WORLD_ADMIN_KEY is not set on the admin tool" });
  const dev = req.query.env === "dev";
  if (dev && !WORLD_DEV_ADMIN_URL) return res.status(503).json({ error: "There is no Dev game server here (WORLD_DEV_ADMIN_URL)" });
  try {
    const r = await fetch((dev ? WORLD_DEV_ADMIN_URL : WORLD_ADMIN_URL) + worldPath, { headers: { "X-Admin-Key": WORLD_ADMIN_KEY }, signal: AbortSignal.timeout(15000) });
    const text = await r.text();
    res.status(r.status).type("application/json").send(text || "{}");
  } catch (err) {
    res.status(502).json({ error: "The World server did not answer: " + (err.message || err) });
  }
}
app.get("/players-api", (req, res) => worldAdmin(req, res, "/admin/players"));
app.get("/players-api/:id", (req, res) => worldAdmin(req, res, "/admin/players/" + encodeURIComponent(req.params.id)));
// The Retention page (public/retention.html): D1/D3/D7 per first-play day, daily actives, server events (RetentionPlan step 1)
app.get("/retention-api", (req, res) => worldAdmin(req, res, "/admin/retention?days=" + (parseInt(req.query.days, 10) || 30)));
// The Analytics page (public/analytics.html): events by kind, each currency's sources and sinks (Docs/Analytics.md)
app.get("/analytics-api", (req, res) => worldAdmin(req, res, "/admin/analytics?days=" + (parseInt(req.query.days, 10) || 7)));

async function resolveVersionName(environment, versionQuery) {
  const env = workspaces.normalizeEnvironment(environment);
  if (versionQuery && versionQuery !== "live") {
    return String(versionQuery);
  }
  if (env === "Production") {
    const active = await activeVersions.getActiveVersion("Production");
    if (active) return active;
    const err = new Error(
      'No active Production version. Create a Production version in admin and Save Blueprint (with "Active for players" if needed).'
    );
    err.status = 400;
    throw err;
  }
  const err = new Error(`Query param "version" is required for ${env} (e.g. environment=${env}&version=dev_1.0)`);
  err.status = 400;
  throw err;
}

function parseBlueprintTarget(req) {
  const envQ = req.query.environment;
  const verQ = req.query.version || req.query.workspace;

  if (!envQ && verQ && verQ !== "live") {
    return { kind: "version", environment: "Development", version: String(verQ), draft: false };
  }

  const env = envQ ? workspaces.normalizeEnvironment(envQ) : "Production";
  return {
    kind: "version",
    environment: env,
    version: null,
    versionQuery: verQ,
    draft: req.query.draft === "1" || req.query.draft === "true",
  };
}

async function resolveTarget(req) {
  const target = parseBlueprintTarget(req);
  target.version = await resolveVersionName(target.environment, target.versionQuery);
  delete target.versionQuery;
  return target;
}

async function readBlueprintForTarget(target) {
  if (target.draft) {
    return workspaces.readDraftConfig(target.environment, target.version);
  }
  return workspaces.readSavedConfig(target.environment, target.version);
}

async function mirrorActiveProductionToLegacyFile(config) {
  await fsp.writeFile(BLUEPRINT_PATH, JSON.stringify(config, null, 2), "utf8");
}

async function readActiveProductionSaved() {
  const active = await activeVersions.getActiveVersion("Production");
  if (active) {
    return workspaces.readSavedConfig("Production", active);
  }
  try {
    const raw = await fsp.readFile(BLUEPRINT_PATH, "utf8");
    return JSON.parse(raw);
  } catch (err) {
    if (err.code === "ENOENT") {
      const err2 = new Error("No Production blueprint (create a Production version in admin).");
      err2.status = 404;
      throw err2;
    }
    throw err;
  }
}

app.get("/blueprint", async (req, res) => {
  try {
    const target = await resolveTarget(req);
    const blueprint = normalizeFeatureFlags(await readBlueprintForTarget(target));
    res.json(blueprint);
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    if (err instanceof SyntaxError) {
      return res.status(500).json({ error: "blueprint JSON is not valid" });
    }
    console.error("GET /blueprint failed:", err);
    res.status(500).json({ error: "Failed to read blueprint" });
  }
});

app.put("/blueprint/featureFlags", async (req, res) => {
  const keys = [
    "maintenanceMode",
    "allowSummon",
    "allowShop",
    "allowTutorial",
    "allowWorldMap",
    "allowAlliances",
    "allowArena",
    "allowUnrankedPvp",
    "allowRankedPvp",
    "allowChat",
    "allowRealMoneyIap",
  ];
  const missing = keys.filter((k) => typeof req.body?.[k] !== "boolean");
  if (missing.length) {
    return res.status(400).json({ error: `Missing or non-boolean: ${missing.join(", ")}` });
  }

  try {
    const target = await resolveTarget(req);
    const config = await workspaces.readDraftConfig(target.environment, target.version);
    config.featureFlags = { ...req.body };
    const errors = validateBlueprint(config);
    if (errors.length > 0) {
      return res.status(400).json({ error: "Draft would be invalid", details: errors });
    }
    await workspaces.writeDraftConfig(target.environment, target.version, config);
    res.json({
      saved: false,
      draft: true,
      featureFlags: config.featureFlags,
      message: "Draft updated. Use Save Blueprint to push to builds.",
    });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("PUT /blueprint/featureFlags failed:", err);
    res.status(500).json({ error: "Failed to update featureFlags" });
  }
});

app.put("/blueprint/heroes", async (req, res) => {
  if (!req.body || !Array.isArray(req.body.heroes)) {
    return res.status(400).json({ error: "Body must be { heroes: [...] }" });
  }
  try {
    const target = await resolveTarget(req);
    const config = await workspaces.readDraftConfig(target.environment, target.version);
    const prevIds = new Set(config.heroes.map((h) => h.id));
    const nextIds = new Set(req.body.heroes.map((h) => h?.id));
    if (prevIds.size !== nextIds.size || [...prevIds].some((id) => !nextIds.has(id))) {
      return res.status(400).json({
        error: "Hero list must keep the same ids (edit rows in place; add/remove heroes in Unity catalog first).",
      });
    }
    config.heroes = req.body.heroes;
    const errors = validateBlueprint(config);
    if (errors.length > 0) {
      return res.status(400).json({ error: "Draft would be invalid", details: errors });
    }
    await workspaces.writeDraftConfig(target.environment, target.version, config);
    res.json({
      saved: req.body.heroes.length,
      draft: true,
      message: "Hero draft saved. Builds still use last Save Blueprint until you save the blueprint.",
    });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("PUT /blueprint/heroes failed:", err);
    res.status(500).json({ error: "Failed to update heroes" });
  }
});

app.put("/blueprint/skills", async (req, res) => {
  if (!req.body || !Array.isArray(req.body.skills)) {
    return res.status(400).json({ error: "Body must be { skills: [...] }" });
  }
  try {
    const target = await resolveTarget(req);
    const config = await workspaces.readDraftConfig(target.environment, target.version);
    const prevIds = new Set((config.skills || []).map((s) => s.id));
    const nextIds = new Set(req.body.skills.map((s) => s?.id));
    if (prevIds.size !== nextIds.size || [...prevIds].some((id) => !nextIds.has(id))) {
      return res.status(400).json({
        error: "Skill list must keep the same ids (edit rows in place; add/remove skills in Unity catalog first).",
      });
    }
    config.skills = req.body.skills;
    const errors = validateBlueprint(config);
    if (errors.length > 0) {
      return res.status(400).json({ error: "Draft would be invalid", details: errors });
    }
    await workspaces.writeDraftConfig(target.environment, target.version, config);
    res.json({
      saved: req.body.skills.length,
      draft: true,
      message: "Skill draft saved. Builds still use last Save Blueprint until you save the blueprint.",
    });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("PUT /blueprint/skills failed:", err);
    res.status(500).json({ error: "Failed to update skills" });
  }
});

app.put("/blueprint/questCatalog", async (req, res) => {
  if (!req.body || !Array.isArray(req.body.questCatalog)) {
    return res.status(400).json({ error: "Body must be { questCatalog: [...] }" });
  }
  try {
    const target = await resolveTarget(req);
    const config = await workspaces.readDraftConfig(target.environment, target.version);
    config.questCatalog = req.body.questCatalog;
    const catalogIds = new Set(config.questCatalog.map((q) => q && q.id).filter(Boolean));
    config.dailyQuestIds = (config.dailyQuestIds || []).filter((id) => catalogIds.has(id));
    config.weeklyQuestIds = (config.weeklyQuestIds || []).filter((id) => catalogIds.has(id));
    const errors = validateBlueprint(config);
    if (errors.length > 0) {
      return res.status(400).json({ error: "Draft would be invalid", details: errors });
    }
    await workspaces.writeDraftConfig(target.environment, target.version, config);
    res.json({
      saved: req.body.questCatalog.length,
      draft: true,
      message: "Quest catalog draft saved. Save Blueprint to push to builds.",
    });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("PUT /blueprint/questCatalog failed:", err);
    res.status(500).json({ error: "Failed to update quest catalog" });
  }
});

app.put("/blueprint/rewardCatalog", async (req, res) => {
  if (!req.body || !Array.isArray(req.body.rewardCatalog)) {
    return res.status(400).json({ error: "Body must be { rewardCatalog: [...] }" });
  }
  try {
    const target = await resolveTarget(req);
    const config = await workspaces.readDraftConfig(target.environment, target.version);
    config.rewardCatalog = req.body.rewardCatalog;
    const catalogIds = new Set(config.rewardCatalog.map((r) => r && r.id).filter(Boolean));
    const strip = (chests) =>
      (chests || []).map((c) => ({
        ...c,
        rewardIds: (c.rewardIds || []).filter((id) => catalogIds.has(id)),
      }));
    config.dailyChests = strip(config.dailyChests);
    config.weeklyChests = strip(config.weeklyChests);
    const errors = validateBlueprint(config);
    if (errors.length > 0) {
      return res.status(400).json({ error: "Draft would be invalid", details: errors });
    }
    await workspaces.writeDraftConfig(target.environment, target.version, config);
    res.json({
      saved: req.body.rewardCatalog.length,
      draft: true,
      message: "Reward catalog draft saved. Chests referencing removed ids were updated.",
    });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("PUT /blueprint/rewardCatalog failed:", err);
    res.status(500).json({ error: "Failed to update reward catalog" });
  }
});

app.put("/blueprint/questBoards", async (req, res) => {
  if (
    !req.body ||
    !Array.isArray(req.body.dailyQuestIds) ||
    !Array.isArray(req.body.weeklyQuestIds) ||
    !Array.isArray(req.body.dailyChests) ||
    !Array.isArray(req.body.weeklyChests)
  ) {
    return res.status(400).json({
      error: "Body must be { dailyQuestIds, weeklyQuestIds, dailyChests, weeklyChests }",
    });
  }
  try {
    const target = await resolveTarget(req);
    const config = await workspaces.readDraftConfig(target.environment, target.version);
    config.dailyQuestIds = req.body.dailyQuestIds;
    config.weeklyQuestIds = req.body.weeklyQuestIds;
    config.dailyChests = req.body.dailyChests;
    config.weeklyChests = req.body.weeklyChests;
    const errors = validateBlueprint(config);
    if (errors.length > 0) {
      return res.status(400).json({ error: "Draft would be invalid", details: errors });
    }
    await workspaces.writeDraftConfig(target.environment, target.version, config);
    res.json({
      draft: true,
      message: "Daily/weekly quest boards saved to draft. Save Blueprint to push to builds.",
    });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("PUT /blueprint/questBoards failed:", err);
    res.status(500).json({ error: "Failed to update quest boards" });
  }
});

app.put("/blueprint/heroes/:id", async (req, res) => {
  const id = req.params.id;
  try {
    const target = await resolveTarget(req);
    const config = await workspaces.readDraftConfig(target.environment, target.version);
    const hero = config.heroes.find((h) => h.id === id);
    if (!hero) return res.status(404).json({ error: `No hero '${id}' in blueprint` });

    const allowed = [
      "live",
      "inSummonPool",
      "inDeals",
      "showInRoster",
      "displayNameOverride",
      "descriptionOverride",
      "signatureSkillId",
      "maxHealthOverride",
      "notes",
    ];
    for (const k of allowed) {
      if (req.body && Object.prototype.hasOwnProperty.call(req.body, k)) {
        hero[k] = req.body[k];
      }
    }

    const errors = validateBlueprint(config);
    if (errors.length > 0) {
      return res.status(400).json({ error: "Draft would be invalid", details: errors });
    }
    await workspaces.writeDraftConfig(target.environment, target.version, config);
    res.json({ ...hero, draft: true });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("PUT /blueprint/heroes/:id failed:", err);
    res.status(500).json({ error: "Failed to update hero" });
  }
});

async function listBlueprintVersions(req, res) {
  try {
    const envFilter = req.query.environment || undefined;
    const [entries, live, activeProduction] = await Promise.all([
      workspaces.listWorkspaces(envFilter),
      readActiveProductionSaved(),
      activeVersions.getActiveVersion("Production"),
    ]);
    res.json({
      environments: workspaces.ENVIRONMENTS,
      activeProduction,
      live: { version: live.version, schemaVersion: live.schemaVersion },
      workspaces: entries,
      versions: entries,
    });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("GET /workspaces failed:", err);
    res.status(500).json({ error: "Failed to list versions" });
  }
}

app.get("/workspaces", listBlueprintVersions);
app.get("/versions", listBlueprintVersions);

async function readCloneSource(cloneFrom, cloneEnvironment, environment) {
  if (!cloneFrom || cloneFrom === "live") {
    return {
      config: await readActiveProductionSaved(),
      clonedFrom: "live",
      basedOnVersion: (await readActiveProductionSaved()).version,
    };
  }
  if (typeof cloneFrom === "object" && cloneFrom.environment && cloneFrom.name) {
    const config = await workspaces.readSavedConfig(cloneFrom.environment, cloneFrom.name);
    return {
      config,
      clonedFrom: `${cloneFrom.environment}/${cloneFrom.name}`,
      basedOnVersion: config.version,
    };
  }
  const ce = cloneEnvironment || environment;
  const config = await workspaces.readSavedConfig(ce, String(cloneFrom));
  return {
    config,
    clonedFrom: `${ce}/${cloneFrom}`,
    basedOnVersion: config.version,
  };
}

app.post("/workspaces", async (req, res) => {
  const { environment, name, author, cloneFrom, cloneEnvironment } = req.body || {};
  if (!name || typeof name !== "string") {
    return res.status(400).json({ error: "name is required" });
  }
  if (!environment) {
    return res.status(400).json({ error: "environment is required (Production, Staging, or Development)" });
  }
  try {
    const { config: sourceConfig, clonedFrom, basedOnVersion } = await readCloneSource(
      cloneFrom,
      cloneEnvironment,
      environment
    );
    const meta = await workspaces.createWorkspace({
      environment,
      name: name.trim(),
      author: typeof author === "string" ? author : "",
      sourceConfig,
      basedOnVersion,
      clonedFrom,
    });
    res.status(201).json(meta);
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("POST /workspaces failed:", err);
    res.status(500).json({ error: "Failed to create workspace" });
  }
});

app.delete("/workspaces/:environment/:name", async (req, res) => {
  try {
    const { environment, name } = req.params;
    const active = await activeVersions.getActiveVersion("Production");
    if (environment === "Production" && active && active.toLowerCase() === name.toLowerCase()) {
      return res.status(400).json({
        error: `Cannot delete active Production version "${name}". Set another version active first.`,
      });
    }
    await workspaces.deleteWorkspace(environment, name);
    res.json({ deleted: { environment, name } });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("DELETE /workspaces failed:", err);
    res.status(500).json({ error: "Failed to delete workspace" });
  }
});

async function handleSaveBlueprint(req, res) {
  const { environment, name } = req.params;
  const setActiveProduction = !!(req.body && req.body.setActiveProduction === true);

  try {
    const meta = await workspaces.getWorkspaceMeta(environment, name);
    if (!meta) return res.status(404).json({ error: `No version "${name}" in ${environment}` });

    const draft = await workspaces.readDraftConfig(environment, name);
    if (req.body && req.body.admin && typeof req.body.admin === "object") {
      applyAdminEdits(draft, req.body.admin);
    }
    const errors = validateBlueprint(draft);
    if (errors.length > 0) {
      return res.status(400).json({ error: "Blueprint is invalid", details: errors });
    }
    await workspaces.writeDraftConfig(environment, name, draft);

    const saved = await workspaces.commitDraftToSaved(environment, name);

    if (environment === "Production" && setActiveProduction) {
      await activeVersions.setActiveVersion("Production", name);
      await mirrorActiveProductionToLegacyFile(saved);
    } else if (environment === "Production") {
      const active = await activeVersions.getActiveVersion("Production");
      if (active && active.toLowerCase() === name.toLowerCase()) {
        await mirrorActiveProductionToLegacyFile(saved);
      }
    }

    res.json({
      ...saved,
      activeProduction: await activeVersions.getActiveVersion("Production"),
    });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("POST save-blueprint failed:", err);
    res.status(500).json({ error: "Failed to save blueprint" });
  }
}

app.post("/workspaces/:environment/:name/save-blueprint", handleSaveBlueprint);

/** @deprecated Use save-blueprint (promotes draft within this environment/version). */
app.post("/workspaces/:environment/:name/publish", handleSaveBlueprint);

app.post("/workspaces/Production/:name/activate", async (req, res) => {
  const { name } = req.params;
  try {
    const meta = await workspaces.getWorkspaceMeta("Production", name);
    if (!meta) return res.status(404).json({ error: `No Production version "${name}"` });
    const saved = await workspaces.readSavedConfig("Production", name);
    if (meta.hasUnsavedChanges) {
      return res.status(400).json({
        error: "Version has unsaved draft changes. Save Blueprint first.",
      });
    }
    await activeVersions.setActiveVersion("Production", name);
    await mirrorActiveProductionToLegacyFile(saved);
    res.json({ activeProduction: name, version: saved.version });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("POST activate failed:", err);
    res.status(500).json({ error: "Failed to activate Production version" });
  }
});

app.post("/workspaces/:environment/:name/sync-unity-catalog", async (req, res) => {
  const { environment, name } = req.params;
  const syncHeroes = !!(req.body && req.body.heroes);
  const syncSkills = !!(req.body && req.body.skills);
  if (!syncHeroes && !syncSkills) {
    return res.status(400).json({ error: "Body must include heroes and/or skills: true" });
  }
  try {
    const meta = await workspaces.getWorkspaceMeta(environment, name);
    if (!meta) return res.status(404).json({ error: `No version "${name}" in ${environment}` });

    const config = await workspaces.readDraftConfig(environment, name);
    const summary = { heroes: null, skills: null };
    if (syncHeroes) {
      const { added, removed } = unityCatalog.mergeHeroes(config);
      summary.heroes = {
        count: config.heroes.length,
        added,
        removed,
        source: "Assets/Heroes/Definitions",
      };
    }
    if (syncSkills) {
      const { added, removed } = unityCatalog.mergeSkills(config);
      summary.skills = {
        count: config.skills.length,
        added,
        removed,
        source: "Assets/Heroes/Skills/Equip",
      };
    }
    const errors = validateBlueprint(config);
    if (errors.length > 0) {
      return res.status(400).json({ error: "Draft would be invalid after sync", details: errors });
    }
    await workspaces.writeDraftConfig(environment, name, config);
    res.json({
      draft: true,
      message: "Draft updated from Unity asset folders. Save Blueprint to push to builds.",
      ...summary,
    });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("POST sync-unity-catalog failed:", err);
    res.status(500).json({ error: "Failed to sync catalog" });
  }
});

app.post("/workspaces/:environment/:name/sync-town-buildings", async (req, res) => {
  const { environment, name } = req.params;
  try {
    const meta = await workspaces.getWorkspaceMeta(environment, name);
    if (!meta) return res.status(404).json({ error: `No version "${name}" in ${environment}` });

    const config = await workspaces.readDraftConfig(environment, name);
    config.townBuildings = mergeTownBuildings(config.townBuildings);
    const errors = validateBlueprint(config);
    if (errors.length > 0) {
      return res.status(400).json({ error: "Draft would be invalid after sync", details: errors });
    }
    await workspaces.writeDraftConfig(environment, name, config);
    res.json({
      draft: true,
      message: "Town buildings refreshed from Unity art folders + default tuning tables.",
      buildings: config.townBuildings.buildings.length,
    });
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    console.error("POST sync-town-buildings failed:", err);
    res.status(500).json({ error: "Failed to sync town buildings" });
  }
});

app.get("/unity-catalog", (req, res) => {
  res.json({
    heroes: unityCatalog.listHeroIds(),
    skills: unityCatalog.listEquipSkillIds(),
  });
});

app.post("/workspaces/:environment/:name/discard-draft", async (req, res) => {
  const { environment, name } = req.params;
  try {
    const saved = await workspaces.discardDraft(environment, name);
    res.json(saved);
  } catch (err) {
    if (err.status) return res.status(err.status).json({ error: err.message });
    res.status(500).json({ error: "Failed to discard draft" });
  }
});

async function bootstrapProductionFromLegacyFile() {
  const prodVersions = await workspaces.listWorkspaces("Production");
  if (prodVersions.length > 0) {
    const active = await activeVersions.getActiveVersion("Production");
    if (!active) {
      await activeVersions.setActiveVersion("Production", prodVersions[0].name);
    }
    return;
  }
  try {
    // a new GODS_DATA_DIR is empty: start from the blueprint in the repo
    const raw = await fsp.readFile(BLUEPRINT_PATH, "utf8").catch((err) =>
      err.code === "ENOENT" ? fsp.readFile(path.join(__dirname, "blueprint.json"), "utf8") : Promise.reject(err));
    const config = JSON.parse(raw);
    const bootstrapName = "prod_bootstrap";
    await workspaces.createWorkspace({
      environment: "Production",
      name: bootstrapName,
      author: "migration",
      sourceConfig: config,
      basedOnVersion: config.version,
      clonedFrom: "legacy-blueprint.json",
    });
    await activeVersions.setActiveVersion("Production", bootstrapName);
    await mirrorActiveProductionToLegacyFile(config);   // the world server's copy
    console.log(`  Migrated blueprint.json → Production/${bootstrapName} (active for players).`);
  } catch (err) {
    if (err.code !== "ENOENT") console.warn("  Production bootstrap skipped:", err.message);
  }
}

app.get(["/", "/index.html"], async (req, res) => {
  const user = await adminAuth.getUserFromRequest(req);
  if (!user || user.status !== "approved") {
    return res.redirect("/login.html");
  }
  res.sendFile(path.join(__dirname, "public", "index.html"));
});

app.use(express.static(path.join(__dirname, "public")));

async function runStartupMigrations() {
  await adminAuth.ensureBootstrapAdmin();   // outside the try: a hosted server without its admin login must not start
  try {
    const added = await workspaces.syncIndexFromDisk();
    if (added > 0) {
      console.log(`  Rebuilt workspaces index: registered ${added} version file(s) from disk.`);
    }
    await bootstrapProductionFromLegacyFile();
  } catch (err) {
    console.warn("  Startup migration failed:", err.message);
  }
}

async function main() {
  await runStartupMigrations();

  const server = app.listen(PORT, () => {
    console.log(`Gods blueprint server: http://localhost:${PORT}`);
    console.log(`  Clients read SAVED blueprint per environment+version; admin edits DRAFT until Save Blueprint.`);
  });

  server.on("error", (err) => {
    if (err.code === "EADDRINUSE") {
      console.error(`Port ${PORT} is already in use. Close the other server (or old nodemon tab) and try again.`);
    } else {
      console.error("Server failed to start:", err);
    }
    process.exit(1);
  });
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});