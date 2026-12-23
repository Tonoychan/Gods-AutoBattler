"use strict";

let blueprint = null;
let currentEnvironment = "Development";
let currentVersion = "";
let versionsList = [];
let liveMeta = { version: 0, schemaVersion: 0 };
let activeProduction = "";
let uiDirty = false;
let selectedTownBuildingId = "";
/** @type {{ id: string, email: string, displayName: string, status: string, role: string } | null} */
let currentUser = null;

function markUiDirty() {
  uiDirty = true;
  renderWorkspaceStatus();
}

function clearUiDirty() {
  uiDirty = false;
  renderWorkspaceStatus();
}

function maybeConfirmDiscardUiEdits() {
  if (!uiDirty) return true;
  return confirm("You have unsaved edits on these tabs. Leave without saving?");
}

function blueprintQuery(includeDraft) {
  const p = new URLSearchParams();
  p.set("environment", currentEnvironment);
  if (currentVersion) {
    p.set("version", currentVersion);
  }
  if (includeDraft) {
    p.set("draft", "1");
  }
  return "?" + p.toString();
}

function configUrl(path, includeDraft) {
  return path + blueprintQuery(includeDraft !== false);
}

let statusTimer = null;
function showStatus(message, isError) {
  const banner = document.getElementById("status-banner");
  banner.textContent = message;
  banner.className = "status-banner " + (isError ? "error" : "success");
  banner.hidden = false;
  clearTimeout(statusTimer);
  statusTimer = setTimeout(() => { banner.hidden = true; }, 8000);
}

async function api(method, url, body) {
  const res = await fetch(url, {
    method,
    credentials: "include",
    headers: body ? { "Content-Type": "application/json" } : undefined,
    body: body ? JSON.stringify(body) : undefined,
  });
  const data = await res.json().catch(() => ({}));
  if (!res.ok) {
    if (res.status === 401 && data.code === "AUTH_REQUIRED") {
      window.location.href = "/login.html";
      throw new Error("Sign in required");
    }
    const detail = Array.isArray(data.details) ? ": " + data.details.join("; ") : "";
    throw new Error((data.error || `HTTP ${res.status}`) + detail);
  }
  return data;
}

function renderHeaderUser() {
  const label = document.getElementById("header-user-label");
  const logoutBtn = document.getElementById("logout-btn");
  const adminTab = document.getElementById("admin-users-tab-btn");
  if (!currentUser) {
    if (label) label.textContent = "";
    if (logoutBtn) logoutBtn.hidden = true;
    if (adminTab) adminTab.hidden = true;
    return;
  }
  if (label) {
    label.textContent =
      currentUser.displayName + " (" + currentUser.email + ")" + (currentUser.role === "admin" ? " · admin" : "");
  }
  if (logoutBtn) logoutBtn.hidden = false;
  if (adminTab) adminTab.hidden = currentUser.role !== "admin";
}

async function refreshAdminNotifications() {
  if (!currentUser || currentUser.role !== "admin") return;
  try {
    const data = await api("GET", "/auth/admin/notifications");
    const badge = document.getElementById("admin-pending-badge");
    if (!badge) return;
    const n = data.pendingCount || 0;
    if (n > 0) {
      badge.textContent = String(n);
      badge.hidden = false;
      badge.title = n + " pending access request(s)";
    } else {
      badge.hidden = true;
      badge.textContent = "";
    }
  } catch {
    /* ignore */
  }
}

function escapeHtml(s) {
  return String(s)
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

function formatIsoShort(iso) {
  if (!iso) return "—";
  try {
    return new Date(iso).toLocaleString();
  } catch {
    return iso;
  }
}

async function renderAdminUsersPanel() {
  if (currentUser?.role !== "admin") return;
  const tbody = document.querySelector("#admin-users-table tbody");
  if (!tbody) return;
  tbody.innerHTML = "";
  const data = await api("GET", "/auth/admin/users");
  const users = data.users || [];
  if (users.length === 0) {
    const tr = document.createElement("tr");
    tr.innerHTML = '<td colspan="6">No admin users yet.</td>';
    tbody.appendChild(tr);
    return;
  }
  for (const u of users) {
    const tr = document.createElement("tr");
    const actions = document.createElement("td");
    actions.className = "actions";
    if (u.status === "pending") {
      const approve = document.createElement("button");
      approve.type = "button";
      approve.className = "btn-success btn-sm";
      approve.textContent = "Approve";
      approve.addEventListener("click", async () => {
        await api("POST", "/auth/admin/users/" + encodeURIComponent(u.id) + "/approve");
        showStatus("Approved " + u.email, false);
        await renderAdminUsersPanel();
        await refreshAdminNotifications();
      });
      const decline = document.createElement("button");
      decline.type = "button";
      decline.className = "btn-danger btn-sm";
      decline.textContent = "Decline";
      decline.style.marginLeft = "0.35rem";
      decline.addEventListener("click", async () => {
        if (!confirm("Decline access for " + u.email + "?")) return;
        await api("POST", "/auth/admin/users/" + encodeURIComponent(u.id) + "/decline");
        showStatus("Declined " + u.email, false);
        await renderAdminUsersPanel();
        await refreshAdminNotifications();
      });
      actions.appendChild(approve);
      actions.appendChild(decline);
    } else {
      actions.textContent = u.status === "approved" ? "Approved" : "Declined";
    }
    tr.innerHTML =
      "<td>" +
      escapeHtml(u.email) +
      "</td><td>" +
      escapeHtml(u.displayName) +
      "</td><td>" +
      escapeHtml(u.status) +
      "</td><td>" +
      escapeHtml(u.role) +
      "</td><td>" +
      escapeHtml(formatIsoShort(u.createdAt)) +
      "</td>";
    tr.appendChild(actions);
    tbody.appendChild(tr);
  }
  await refreshAdminNotifications();
}

async function ensureAuthenticated() {
  const data = await api("GET", "/auth/me");
  currentUser = data.user;
  renderHeaderUser();
  await refreshAdminNotifications();
}

async function fetchVersionCatalog(environment) {
  const qs = environment ? "?environment=" + encodeURIComponent(environment) : "";
  return api("GET", "/workspaces" + qs);
}

async function refreshVersions() {
  const data = await fetchVersionCatalog(currentEnvironment);
  liveMeta = data.live;
  activeProduction = data.activeProduction || "";
  versionsList = data.versions || data.workspaces || [];
  if (!currentVersion && versionsList.length > 0) {
    if (currentEnvironment === "Production" && activeProduction) {
      currentVersion = activeProduction;
    } else {
      currentVersion = versionsList[0].name;
    }
  }
  if (currentVersion && !versionsList.some((v) => v.name === currentVersion)) {
    currentVersion = versionsList.length ? versionsList[0].name : "";
  }
  renderVersionSelect();
  renderWorkspaceStatus();
}

function renderVersionSelect() {
  const select = document.getElementById("version-select");
  select.innerHTML = "";
  if (versionsList.length === 0) {
    const o = document.createElement("option");
    o.value = "";
    o.textContent = "(no versions — create one)";
    select.appendChild(o);
    return;
  }
  versionsList.forEach((v) => {
    const o = document.createElement("option");
    o.value = v.name;
    let label = v.name;
    if (v.hasUnsavedChanges) label += " *";
    if (currentEnvironment === "Production" && v.name === activeProduction) label += " (active)";
    o.textContent = label;
    select.appendChild(o);
  });
  select.value = currentVersion;
}

function renderWorkspaceStatus() {
  const status = document.getElementById("workspace-status");
  const saveBtn = document.getElementById("save-blueprint-btn");
  const deleteBtn = document.getElementById("delete-draft-btn");
  const discardBtn = document.getElementById("discard-draft-btn");
  const activateBtn = document.getElementById("activate-prod-btn");

  if (!currentVersion) {
    status.textContent = `Select or create a version in ${currentEnvironment}`;
    saveBtn.hidden = true;
    deleteBtn.hidden = true;
    discardBtn.hidden = true;
    activateBtn.hidden = true;
    return;
  }

  const meta = versionsList.find((w) => w.name === currentVersion);
  const draftNote = meta?.hasUnsavedChanges ? " · saved file behind draft on disk" : "";
  const localNote = uiDirty ? " · unsaved tab edits (use Save Blueprint)" : "";
  const activeNote =
    currentEnvironment === "Production" && currentVersion === activeProduction ? " · active for players" : "";
  status.textContent = `${currentEnvironment} / ${currentVersion} · saved rev ${blueprint?.version ?? "?"}${localNote}${draftNote}${activeNote}`;

  saveBtn.hidden = false;
  deleteBtn.hidden = false;
  discardBtn.hidden = !meta?.hasUnsavedChanges;
  activateBtn.hidden = currentEnvironment !== "Production" || currentVersion === activeProduction;
}

async function loadBlueprint() {
  if (!currentVersion) {
    blueprint = null;
    renderHeroes();
    renderSkills();
    renderQuestCatalog();
    renderRewardCatalog();
    renderSignInCalendar();
    renderOnboardingPanel();
    renderQuestBoards();
    renderTownBuildingsTab();
    renderEventsPanel();
    renderShopPanel();
    renderLiveOpsPanel();
    return;
  }
  blueprint = await api("GET", configUrl("/blueprint", true));
  renderHeroes();
  renderSkills();
  renderQuestCatalog();
  renderRewardCatalog();
  renderSignInCalendar();
  renderOnboardingPanel();
  renderQuestBoards();
  renderTownBuildingsTab();
  renderEventsPanel();
  renderShopPanel();
  renderLiveOpsPanel();
  renderFlags();
  clearUiDirty();
  renderWorkspaceStatus();
}

function renderFlags() {
  if (!blueprint?.featureFlags) return;
  const f = blueprint.featureFlags;
  document.getElementById("flag-maintenance").checked = f.maintenanceMode;
  document.getElementById("flag-summon").checked = f.allowSummon;
  document.getElementById("flag-shop").checked = f.allowShop;
  document.getElementById("flag-tutorial").checked = f.allowTutorial !== false;
  document.getElementById("flag-worldmap").checked = f.allowWorldMap !== false;
  document.getElementById("flag-alliances").checked = f.allowAlliances !== false;
  document.getElementById("flag-arena").checked = f.allowArena !== false;
  document.getElementById("flag-unranked").checked = f.allowUnrankedPvp !== false;
  document.getElementById("flag-ranked").checked = f.allowRankedPvp !== false;
  document.getElementById("flag-chat").checked = f.allowChat !== false;
  document.getElementById("flag-iap").checked = f.allowRealMoneyIap !== false;
}

function renderHeroes() {
  const tbody = document.querySelector("#heroes-table tbody");
  tbody.innerHTML = "";
  if (!blueprint?.heroes) return;
  blueprint.heroes.forEach((h) => {
    const tr = document.createElement("tr");
    tr.dataset.id = h.id;

    const mkCheck = (field) => {
      const td = document.createElement("td");
      const cb = document.createElement("input");
      cb.type = "checkbox";
      cb.checked = h[field];
      cb.dataset.field = field;
      td.appendChild(cb);
      return td;
    };

    const idTd = document.createElement("td");
    idTd.textContent = h.id;
    tr.appendChild(idTd);
    tr.appendChild(mkCheck("live"));
    tr.appendChild(mkCheck("inSummonPool"));
    tr.appendChild(mkCheck("inDeals"));
    tr.appendChild(mkCheck("showInRoster"));

    const nameTd = document.createElement("td");
    const nameIn = document.createElement("input");
    nameIn.type = "text";
    nameIn.value = h.displayNameOverride || "";
    nameIn.placeholder = "(default from Unity)";
    nameIn.dataset.field = "displayNameOverride";
    nameTd.appendChild(nameIn);
    tr.appendChild(nameTd);

    const skillTd = document.createElement("td");
    const skillIn = document.createElement("input");
    skillIn.type = "text";
    skillIn.value = h.signatureSkillId || "";
    skillIn.placeholder = "Skill asset name";
    skillIn.dataset.field = "signatureSkillId";
    skillTd.appendChild(skillIn);
    tr.appendChild(skillTd);

    tbody.appendChild(tr);
  });
}

function renderSkills() {
  const tbody = document.querySelector("#skills-table tbody");
  tbody.innerHTML = "";
  if (!blueprint?.skills) return;
  blueprint.skills.forEach((s) => {
    const tr = document.createElement("tr");
    tr.dataset.id = s.id;

    const mkCheck = (field) => {
      const td = document.createElement("td");
      const cb = document.createElement("input");
      cb.type = "checkbox";
      cb.checked = s[field];
      cb.dataset.field = field;
      td.appendChild(cb);
      return td;
    };

    const idTd = document.createElement("td");
    idTd.textContent = s.id;
    tr.appendChild(idTd);
    tr.appendChild(mkCheck("live"));
    tr.appendChild(mkCheck("inSummonPool"));
    tr.appendChild(mkCheck("inDeals"));
    tr.appendChild(mkCheck("showInSkills"));

    const nameTd = document.createElement("td");
    const nameIn = document.createElement("input");
    nameIn.type = "text";
    nameIn.value = s.displayNameOverride || "";
    nameIn.placeholder = "(default from Unity)";
    nameIn.dataset.field = "displayNameOverride";
    nameTd.appendChild(nameIn);
    tr.appendChild(nameTd);

    tbody.appendChild(tr);
  });
}

const QUEST_GO_OPTIONS = ["Campaign", "Summon", "Heroes", "CoinMine", "Buildings", "Academy", "Alliance"];

function mkTextInput(value, field, placeholder) {
  const inp = document.createElement("input");
  inp.type = "text";
  inp.value = value || "";
  inp.dataset.field = field;
  if (placeholder) inp.placeholder = placeholder;
  return inp;
}

function mkNumberInput(value, field, min) {
  const inp = document.createElement("input");
  inp.type = "number";
  inp.min = String(min ?? 1);
  inp.value = value ?? 0;
  inp.dataset.field = field;
  return inp;
}

function defaultQuestRow() {
  return {
    id: "",
    name: "New quest",
    kind: "win",
    goal: 1,
    points: 10,
    go: "Campaign",
    colorHex: "808080",
    iconImage: "",
    _new: true,
  };
}

function appendQuestCatalogRow(q) {
  const tbody = document.querySelector("#quest-catalog-table tbody");
  const isNew = !!q._new || !q.id;
  const tr = document.createElement("tr");
  if (!isNew) tr.dataset.id = q.id;

  const idTd = document.createElement("td");
  if (isNew) {
    tr.dataset.newRow = "1";
    const idIn = mkTextInput(q.id || "", "id", "unique id e.g. d_extra");
    idTd.appendChild(idIn);
  } else {
    idTd.textContent = q.id;
  }
  tr.appendChild(idTd);
    const nameTd = document.createElement("td");
    nameTd.appendChild(mkTextInput(q.name, "name"));
    tr.appendChild(nameTd);
    const kindTd = document.createElement("td");
    kindTd.appendChild(mkTextInput(q.kind, "kind", "win, summon, ..."));
    tr.appendChild(kindTd);
    const goalTd = document.createElement("td");
    goalTd.appendChild(mkNumberInput(q.goal, "goal", 1));
    tr.appendChild(goalTd);
    const ptsTd = document.createElement("td");
    ptsTd.appendChild(mkNumberInput(q.points, "points", 1));
    tr.appendChild(ptsTd);
    const iconTd = document.createElement("td");
    iconTd.appendChild(mkTextInput(q.iconImage, "iconImage", "Resources sprite path"));
    tr.appendChild(iconTd);
    const goTd = document.createElement("td");
    const sel = document.createElement("select");
    sel.dataset.field = "go";
    QUEST_GO_OPTIONS.forEach((g) => {
      const o = document.createElement("option");
      o.value = g;
      o.textContent = g;
      sel.appendChild(o);
    });
    sel.value = q.go || "Campaign";
    goTd.appendChild(sel);
    tr.appendChild(goTd);
    const colTd = document.createElement("td");
    colTd.appendChild(mkTextInput(q.colorHex || "", "colorHex", "RRGGBB"));
    tr.appendChild(colTd);
  const actTd = document.createElement("td");
  const rm = document.createElement("button");
  rm.type = "button";
  rm.className = "btn-danger btn-sm";
  rm.textContent = "Remove";
  rm.addEventListener("click", () => {
    const rows = tbody.querySelectorAll("tr");
    if (rows.length <= 1) {
      showStatus("Need at least one quest in the catalog.", true);
      return;
    }
    tr.remove();
    refreshQuestBoardDropdowns();
    markUiDirty();
  });
  actTd.appendChild(rm);
  tr.appendChild(actTd);
  tbody.appendChild(tr);
}

function renderQuestCatalog() {
  const tbody = document.querySelector("#quest-catalog-table tbody");
  tbody.innerHTML = "";
  const list = blueprint?.questCatalog?.length ? blueprint.questCatalog : [];
  if (list.length === 0) {
    appendQuestCatalogRow(defaultQuestRow());
    return;
  }
  list.forEach((q) => appendQuestCatalogRow(q));
}

function collectQuestCatalogIdsFromDom() {
  return [...document.querySelectorAll("#quest-catalog-table tbody tr")].map((tr) => {
    if (tr.dataset.newRow === "1") {
      const inp = tr.querySelector('[data-field="id"]');
      return inp ? inp.value.trim() : "";
    }
    return tr.dataset.id || "";
  });
}

function refreshQuestBoardDropdowns() {
  const daily = collectBoardIds("daily-quests-table");
  const weekly = collectBoardIds("weekly-quests-table");
  renderQuestBoardTable("daily-quests-table", daily.length ? daily : [""]);
  renderQuestBoardTable("weekly-quests-table", weekly.length ? weekly : [""]);
}

function catalogIdOptions() {
  const fromDom = collectQuestCatalogIdsFromDom().filter(Boolean);
  const set = new Set(fromDom);
  for (const id of [...(blueprint?.dailyQuestIds || []), ...(blueprint?.weeklyQuestIds || [])]) {
    if (id) set.add(id);
  }
  return [...set].sort((a, b) => a.localeCompare(b));
}

function questCatalogIdSetFromDom() {
  return new Set(collectQuestCatalogIdsFromDom().filter(Boolean));
}

function renderQuestBoardTable(tableId, ids) {
  const tbody = document.querySelector(`#${tableId} tbody`);
  tbody.innerHTML = "";
  const list = ids && ids.length ? ids : [""];
  const options = catalogIdOptions();
  const inCatalog = questCatalogIdSetFromDom();
  list.forEach((id, index) => {
    const tr = document.createElement("tr");
    const num = document.createElement("td");
    num.textContent = String(index + 1);
    tr.appendChild(num);
    const idTd = document.createElement("td");
    const sel = document.createElement("select");
    sel.className = "quest-board-select";
    const empty = document.createElement("option");
    empty.value = "";
    empty.textContent = "(pick id)";
    sel.appendChild(empty);
    options.forEach((oid) => {
      const o = document.createElement("option");
      o.value = oid;
      o.textContent = inCatalog.has(oid) ? oid : `${oid} (missing from Quest data)`;
      sel.appendChild(o);
    });
    sel.value = id || "";
    idTd.appendChild(sel);
    tr.appendChild(idTd);
    const rmTd = document.createElement("td");
    const rm = document.createElement("button");
    rm.type = "button";
    rm.className = "btn-danger btn-sm";
    rm.textContent = "Remove";
    rm.addEventListener("click", () => {
      tr.remove();
      renderQuestBoardTable(tableId, collectBoardIds(tableId));
      markUiDirty();
    });
    rmTd.appendChild(rm);
    tr.appendChild(rmTd);
    tbody.appendChild(tr);
  });
}

function collectBoardIds(tableId) {
  return [...document.querySelectorAll(`#${tableId} tbody select.quest-board-select`)]
    .map((s) => s.value.trim())
    .filter(Boolean);
}

const MAX_CHESTS = 5;
const SIGN_IN_DAYS = 31;
const REWARD_TYPES = [
  "coins",
  "gems",
  "heroShards",
  "skillShards",
  "hero",
  "skill",
  "monthHero",
  "monthHeroShards",
  "allianceCoins",
  "xpScroll",
  "upgradeStone",
  "arenaFeaturedHero",
];

function defaultChestRow() {
  return { pointsRequired: 20, chestSprite: "Chest_Common", rewardIds: [] };
}

function defaultRewardRow() {
  return { id: "", type: "coins", amount: 100, heroId: "", skillId: "", _new: true };
}

function blueprintHeroOptions() {
  return (blueprint?.heroes || [])
    .filter((h) => h?.id)
    .map((h) => {
      const dn = (h.displayNameOverride || "").trim();
      return {
        value: h.id,
        label: dn ? `${h.id} — ${dn}` : h.id,
        searchText: `${h.id} ${dn}`.toLowerCase(),
      };
    })
    .sort((a, b) => a.value.localeCompare(b.value));
}

function blueprintSkillOptions() {
  return (blueprint?.skills || [])
    .filter((s) => s?.id)
    .map((s) => {
      const dn = (s.displayNameOverride || "").trim();
      return {
        value: s.id,
        label: dn ? `${s.id} — ${dn}` : s.id,
        searchText: `${s.id} ${dn}`.toLowerCase(),
      };
    })
    .sort((a, b) => a.value.localeCompare(b.value));
}

let idComboboxDocListener = false;

function resetIdComboboxPanelStyle(panel) {
  panel.style.position = "";
  panel.style.left = "";
  panel.style.top = "";
  panel.style.width = "";
  panel.style.zIndex = "";
}

function closeIdCombobox(wrap) {
  wrap.classList.remove("open");
  const uid = wrap.dataset.comboboxUid;
  const panel =
    (uid && document.querySelector(`.id-combobox-panel[data-for-combobox="${uid}"]`)) ||
    wrap.querySelector(".id-combobox-panel");
  if (!panel) return;
  panel.hidden = true;
  resetIdComboboxPanelStyle(panel);
  wrap.appendChild(panel);
}

function ensureIdComboboxCloseListener() {
  if (idComboboxDocListener) return;
  idComboboxDocListener = true;
  document.addEventListener("click", (e) => {
    if (e.target.closest(".id-combobox")) return;
    document.querySelectorAll(".id-combobox.open").forEach((c) => closeIdCombobox(c));
  });
}

/** Searchable hero/skill id picker; empty = random shard where the game allows. */
function mkSearchableCatalogIdSelect(currentValue, field, catalogOptions, emptyLabel, opts = {}) {
  const allowEmpty = opts.allowEmpty !== false;
  ensureIdComboboxCloseListener();
  const wrap = document.createElement("div");
  wrap.className = "id-combobox";
  wrap.dataset.field = field;
  wrap.dataset.comboboxUid = `cb_${field}_${Math.random().toString(36).slice(2, 10)}`;
  const val = (currentValue || "").trim();
  wrap.dataset.value = val;

  const byValue = new Map(catalogOptions.map((o) => [o.value, o]));
  const allOptions = [];
  if (allowEmpty) allOptions.push({ value: "", label: emptyLabel, searchText: "" });
  if (val && !byValue.has(val)) {
    allOptions.push({ value: val, label: val, searchText: val.toLowerCase(), unknown: true });
  }
  catalogOptions.forEach((o) => allOptions.push(o));

  const trigger = document.createElement("button");
  trigger.type = "button";
  trigger.className = "id-combobox-trigger";

  const panel = document.createElement("div");
  panel.className = "id-combobox-panel";
  panel.dataset.forCombobox = wrap.dataset.comboboxUid;
  panel.hidden = true;

  const search = document.createElement("input");
  search.type = "search";
  search.className = "id-combobox-search";
  search.placeholder = field === "heroId" ? "Search by id or name…" : "Search by id or name…";
  search.autocomplete = "off";

  const list = document.createElement("ul");
  list.className = "id-combobox-list";
  list.setAttribute("role", "listbox");

  function updateTriggerLabel() {
    const v = wrap.dataset.value;
    if (!v) {
      trigger.textContent = allowEmpty ? emptyLabel : emptyLabel || "(select)";
      trigger.classList.add("is-empty");
      return;
    }
    trigger.classList.remove("is-empty");
    const hit = byValue.get(v);
    if (hit) trigger.textContent = hit.label;
    else trigger.textContent = `${v} (unknown id)`;
  }

  function renderList(filter) {
    list.innerHTML = "";
    const q = (filter || "").trim().toLowerCase();
    const shown = allOptions.filter(
      (o) => !q || o.searchText.includes(q) || o.label.toLowerCase().includes(q)
    );
    for (const o of shown) {
      const li = document.createElement("li");
      const pick = document.createElement("button");
      pick.type = "button";
      pick.className = "id-combobox-option";
      pick.textContent = o.unknown ? `${o.label} (unknown id)` : o.label;
      if (o.value === wrap.dataset.value) pick.classList.add("selected");
      pick.addEventListener("click", (ev) => {
        ev.stopPropagation();
        wrap.dataset.value = o.value;
        updateTriggerLabel();
        closeIdCombobox(wrap);
        markUiDirty();
        opts.onPick?.(o.value);
      });
      li.appendChild(pick);
      list.appendChild(li);
    }
    if (shown.length === 0) {
      const li = document.createElement("li");
      li.className = "id-combobox-empty";
      li.textContent = "No matches";
      list.appendChild(li);
    }
  }

  function openPanel() {
    document.querySelectorAll(".id-combobox.open").forEach((c) => {
      if (c !== wrap) closeIdCombobox(c);
    });
    wrap.classList.add("open");
    const r = trigger.getBoundingClientRect();
    document.body.appendChild(panel);
    panel.hidden = false;
    panel.style.position = "fixed";
    panel.style.left = `${Math.max(8, Math.min(r.left, window.innerWidth - 280))}px`;
    panel.style.top = `${Math.min(r.bottom + 2, window.innerHeight - 16)}px`;
    panel.style.width = `${Math.max(r.width, 256)}px`;
    panel.style.zIndex = "1000";
    search.value = "";
    renderList("");
    setTimeout(() => search.focus(), 0);
  }

  trigger.addEventListener("click", (e) => {
    e.stopPropagation();
    if (wrap.classList.contains("open")) closeIdCombobox(wrap);
    else openPanel();
  });

  search.addEventListener("input", () => renderList(search.value));
  search.addEventListener("keydown", (e) => {
    if (e.key === "Escape") closeIdCombobox(wrap);
  });

  panel.appendChild(search);
  panel.appendChild(list);
  wrap.appendChild(trigger);
  wrap.appendChild(panel);
  updateTriggerLabel();

  return wrap;
}

function mountComboboxValue(mountId) {
  return document.querySelector(`#${mountId} .id-combobox`)?.dataset.value?.trim() || "";
}

function remountHeroPicker(mountId, field, value, placeholder, allowEmpty = false) {
  const mount = document.getElementById(mountId);
  if (!mount) return;
  mount.innerHTML = "";
  mount.appendChild(
    mkSearchableCatalogIdSelect(value || "", field, blueprintHeroOptions(), placeholder, { allowEmpty })
  );
}

function remountSkillPicker(mountId, field, value) {
  const mount = document.getElementById(mountId);
  if (!mount) return;
  mount.innerHTML = "";
  mount.appendChild(
    mkSearchableCatalogIdSelect(value || "", field, blueprintSkillOptions(), "Select skill…", {
      allowEmpty: false,
    })
  );
}

function defaultOnboardingConfig() {
  return {
    enabled: true,
    guideHeroId: "Vishvakarma",
    guideDisplayName: "Vishvakarma",
    stepDelaySeconds: 0.3,
    startCoins: 200,
    firstHeroId: "Hanuman",
    secondHeroId: "Ganesha",
    firstSkillId: "20_WarCry",
    thirdHeroId: "Ganesha",
    level0Coins: 500,
    level0XpPerHero: 100,
    level0MaxRounds: 50,
    level0EnemyPower: 0.5,
    level0EnemyHpHalf: true,
    level0EnemyIds: ["DraugrFoe", "RakshasaFoe"],
  };
}

function defaultOnboardingSteps() {
  return Array.from({ length: 45 }, (_, stepId) => ({
    stepId,
    message: "",
    targetId: "",
    tapAnywhere: false,
  }));
}

function mergeOnboardingClient(existing) {
  const base = { ...defaultOnboardingConfig(), ...(existing || {}) };
  const out = {
    ...base,
    unlocks: {
      events: 99,
      deals: 99,
      mail: 99,
      sidePanelExtras: 99,
      heroes: 5,
      skills: 11,
      backpack: 11,
      lineup: 18,
      campaignLevel0: 35,
      openSummon: 99,
      ...(existing?.unlocks || {}),
    },
    skipRules: {
      skipIfShrineAlreadyBuilt: true,
      shrineBuiltStep: 99,
      ...(existing?.skipRules || {}),
    },
    gachaPulls:
      Array.isArray(existing?.gachaPulls) && existing.gachaPulls.length
        ? existing.gachaPulls
        : [
            { stepId: 2, pulls: 1, mode: "forcedHero", forcedId: base.firstHeroId },
            { stepId: 8, pulls: 10, mode: "forcedHeroShards", forcedId: base.secondHeroId },
            { stepId: 9, pulls: 10, mode: "forcedSkillShards", forcedId: base.firstSkillId },
          ],
    lineupHints: {
      hero1CellX: 0,
      hero1CellY: 1,
      hero2CellX: 0,
      hero2CellY: 2,
      moveHero2CellX: 1,
      moveHero2CellY: 2,
      equipSlotIndex: 0,
      equipSkillId: base.firstSkillId,
      ...(existing?.lineupHints || {}),
    },
    steps:
      Array.isArray(existing?.steps) && existing.steps.length === 45
        ? existing.steps.map((s, i) => ({ ...defaultOnboardingSteps()[i], ...s, stepId: i }))
        : defaultOnboardingSteps(),
  };
  return out;
}

const ONBOARDING_UNLOCK_LABELS = [
  ["heroes", "Heroes tab"],
  ["skills", "Skills tab"],
  ["backpack", "Backpack tab"],
  ["lineup", "Lineup tab"],
  ["campaignLevel0", "Fight / Level 0"],
  ["openSummon", "HUD Summon"],
  ["events", "Events"],
  ["deals", "Deals"],
  ["mail", "Mail"],
  ["sidePanelExtras", "Side panel (unused today)"],
];

const GACHA_MODES = [
  "forcedHero",
  "forcedHeroShards",
  "forcedSkillShards",
  "weightedHero",
  "weightedHeroShards",
  "weightedSkillShards",
];

function renderOnboardingPanel() {
  const ob = mergeOnboardingClient(blueprint?.onboarding);
  document.getElementById("onboarding-enabled").checked = ob.enabled !== false;
  document.getElementById("onboarding-guide-name").value = ob.guideDisplayName || "";
  document.getElementById("onboarding-step-delay").value = ob.stepDelaySeconds ?? 0.3;
  document.getElementById("onboarding-start-coins").value = ob.startCoins ?? 200;
  document.getElementById("onboarding-level0-coins").value = ob.level0Coins ?? 500;
  document.getElementById("onboarding-level0-xp").value = ob.level0XpPerHero ?? 100;
  document.getElementById("onboarding-level0-rounds").value = ob.level0MaxRounds ?? 50;
  document.getElementById("onboarding-level0-power").value = ob.level0EnemyPower ?? 0.5;
  document.getElementById("onboarding-level0-hp-half").checked = ob.level0EnemyHpHalf !== false;
  document.getElementById("onboarding-level0-enemies").value = (ob.level0EnemyIds || []).join(", ");
  remountHeroPicker("ob-guide-hero-mount", "guideHeroId", ob.guideHeroId, "Select guide hero…", false);
  remountHeroPicker("ob-first-hero-mount", "firstHeroId", ob.firstHeroId, "Select hero…", false);
  remountHeroPicker("ob-second-hero-mount", "secondHeroId", ob.secondHeroId, "Select hero…", false);
  remountHeroPicker("ob-third-hero-mount", "thirdHeroId", ob.thirdHeroId, "Select hero…", false);
  remountSkillPicker("ob-first-skill-mount", "firstSkillId", ob.firstSkillId);

  const unlockMount = document.getElementById("onboarding-unlocks-mount");
  if (unlockMount) {
    unlockMount.innerHTML = ONBOARDING_UNLOCK_LABELS.map(
      ([key, label]) =>
        `<label>${label}<input type="number" min="0" max="99" data-ob-unlock="${key}" value="${ob.unlocks[key] ?? 99}" /></label>`
    ).join("");
    unlockMount.querySelectorAll("input").forEach((el) => el.addEventListener("change", () => markUiDirty()));
  }

  const skipMount = document.getElementById("onboarding-skip-mount");
  if (skipMount) {
    skipMount.innerHTML = `
      <label class="tutorial-toggle"><input type="checkbox" id="ob-skip-shrine" ${ob.skipRules.skipIfShrineAlreadyBuilt !== false ? "checked" : ""} />
        Skip tutorial when Summon Shrine is already built (returning / legacy saves)</label>
      <label>Step when skipped <input type="number" id="ob-skip-shrine-step" min="0" max="99" value="${ob.skipRules.shrineBuiltStep ?? 99}" /></label>`;
    skipMount.querySelectorAll("input").forEach((el) => el.addEventListener("change", () => markUiDirty()));
  }

  const gachaMount = document.getElementById("onboarding-gacha-mount");
  if (gachaMount) {
    gachaMount.innerHTML = `
      <table class="data-table"><thead><tr><th>Step</th><th>Pulls</th><th>Mode</th><th>Forced id</th><th>Weights JSON</th><th></th></tr></thead>
      <tbody id="onboarding-gacha-body"></tbody></table>
      <button type="button" class="btn-secondary btn-sm" id="onboarding-gacha-add">+ Add pull rule</button>`;
    const body = gachaMount.querySelector("#onboarding-gacha-body");
    body.innerHTML = "";
    (ob.gachaPulls || []).forEach((row, i) => appendGachaPullRow(body, row, i));
    gachaMount.querySelector("#onboarding-gacha-add").addEventListener("click", () => {
      appendGachaPullRow(body, { stepId: 2, pulls: 1, mode: "forcedHero", forcedId: ob.firstHeroId, weights: [] }, body.children.length);
      markUiDirty();
    });
  }

  const lineupMount = document.getElementById("onboarding-lineup-mount");
  if (lineupMount) {
    const h = ob.lineupHints || {};
    lineupMount.innerHTML = `
      <label>Hero 1 cell X<input type="number" id="ob-lh-h1x" value="${h.hero1CellX ?? 0}" /></label>
      <label>Hero 1 cell Y<input type="number" id="ob-lh-h1y" value="${h.hero1CellY ?? 1}" /></label>
      <label>Hero 2 cell X<input type="number" id="ob-lh-h2x" value="${h.hero2CellX ?? 0}" /></label>
      <label>Hero 2 cell Y<input type="number" id="ob-lh-h2y" value="${h.hero2CellY ?? 2}" /></label>
      <label>Move hero 2 to X<input type="number" id="ob-lh-mx" value="${h.moveHero2CellX ?? 1}" /></label>
      <label>Move hero 2 to Y<input type="number" id="ob-lh-my" value="${h.moveHero2CellY ?? 2}" /></label>
      <label>Equip slot index (0–1)<input type="number" id="ob-lh-slot" min="0" max="1" value="${h.equipSlotIndex ?? 0}" /></label>
      <label class="signin-hero-label">Equip skill id <span id="ob-lineup-skill-mount" class="signin-hero-mount"></span></label>`;
    lineupMount.querySelectorAll("input").forEach((el) => el.addEventListener("change", () => markUiDirty()));
    remountSkillPicker("ob-lineup-skill-mount", "lineupEquipSkillId", h.equipSkillId || ob.firstSkillId);
  }

  renderOnboardingStepsTable(ob);
}

function appendGachaPullRow(tbody, row, index) {
  const tr = document.createElement("tr");
  const weightsJson = row.weights?.length ? JSON.stringify(row.weights) : "";
  tr.innerHTML = `
    <td><input type="number" min="0" max="44" class="ob-gacha-step" value="${row.stepId ?? 0}" /></td>
    <td><input type="number" min="1" class="ob-gacha-pulls" value="${row.pulls ?? 1}" /></td>
    <td><select class="ob-gacha-mode">${GACHA_MODES.map((m) => `<option value="${m}" ${row.mode === m ? "selected" : ""}>${m}</option>`).join("")}</select></td>
    <td><input type="text" class="ob-gacha-forced" spellcheck="false" value="${row.forcedId || ""}" placeholder="Hanuman / 20_WarCry" /></td>
    <td><input type="text" class="ob-gacha-weights" spellcheck="false" value="${weightsJson.replace(/"/g, "&quot;")}" placeholder='[{"id":"Hanuman","weight":1}]' /></td>
    <td><button type="button" class="btn-secondary btn-sm ob-gacha-del">×</button></td>`;
  tr.querySelector(".ob-gacha-del").addEventListener("click", () => {
    tr.remove();
    markUiDirty();
  });
  tr.querySelectorAll("input,select").forEach((el) => el.addEventListener("change", () => markUiDirty()));
  tbody.appendChild(tr);
}

function renderOnboardingStepsTable(ob) {
  const mount = document.getElementById("onboarding-steps-mount");
  const onlyCustom = document.getElementById("onboarding-steps-only-custom");
  if (!mount) return;
  const steps = ob.steps || defaultOnboardingSteps();
  const filterCustom = onlyCustom?.checked;

  mount.innerHTML = `<table class="data-table"><thead><tr><th>Step</th><th>Target id</th><th>Tap anywhere</th><th>Message override</th></tr></thead><tbody></tbody></table>`;
  const tbody = mount.querySelector("tbody");
  steps.forEach((s) => {
    if (filterCustom && !s.message?.trim() && !s.targetId?.trim() && !s.tapAnywhere) return;
    const tr = document.createElement("tr");
    tr.innerHTML = `
      <td>${s.stepId}</td>
      <td><input type="text" class="ob-step-target" data-step="${s.stepId}" value="${s.targetId || ""}" spellcheck="false" placeholder="hud.heroes" /></td>
      <td><input type="checkbox" class="ob-step-anywhere" data-step="${s.stepId}" ${s.tapAnywhere ? "checked" : ""} /></td>
      <td><textarea class="ob-step-msg" data-step="${s.stepId}" rows="2" placeholder="(client default)">${s.message || ""}</textarea></td>`;
    tr.querySelectorAll("input,textarea").forEach((el) => el.addEventListener("change", () => markUiDirty()));
    tbody.appendChild(tr);
  });
  if (onlyCustom && !onlyCustom.dataset.wired) {
    onlyCustom.dataset.wired = "1";
    onlyCustom.addEventListener("change", () => renderOnboardingStepsTable(mergeOnboardingClient(collectOnboardingFromUI())));
  }
}

function renderTownBuildingsTab() {
  const mount = document.getElementById("town-globals-mount");
  const summaryBody = document.querySelector("#town-buildings-summary tbody");
  const detail = document.getElementById("town-building-detail");
  if (!mount || !summaryBody) return;

  if (!blueprint?.townBuildings) {
    mount.innerHTML = "<p class='hint'>No townBuildings section — run <code>npm run ensure-buildings</code> or use Sync below after picking a version.</p>";
    summaryBody.innerHTML = "";
    if (detail) detail.hidden = true;
    return;
  }

  const g = blueprint.townBuildings.globals || {};
  const uc = g.upgradeCost || {};
  const ut = g.upgradeTime || {};
  mount.innerHTML = `
    <h3>Global tuning</h3>
    <div class="signin-settings">
      <label>Max level<input type="number" id="tb-max-level" min="1" max="99" value="${g.maxLevel ?? 25}" /></label>
      <label>Research rows cap<input type="number" id="tb-research-rows" min="1" value="${g.researchRows ?? 11}" /></label>
      <label>Rebuild seconds<input type="number" id="tb-rebuild-sec" min="1" value="${g.rebuildSeconds ?? 5}" /></label>
      <label>Rebuild food<input type="number" id="tb-rebuild-food" min="0" value="${g.rebuildFood ?? 500}" /></label>
      <label>Rebuild wood<input type="number" id="tb-rebuild-wood" min="0" value="${g.rebuildWood ?? 500}" /></label>
      <label>Cost pow / level<input type="number" step="0.01" id="tb-cost-pow" value="${uc.powPerLevel ?? 1.33}" /></label>
      <label>Time pow / level<input type="number" step="0.001" id="tb-time-pow" value="${ut.powPerLevel ?? 1.507}" /></label>
      <label>TH cost ×<input type="number" step="0.1" id="tb-th-mul" value="${uc.townHallMultiplier ?? 1.5}" /></label>
    </div>`;
  mount.querySelectorAll("input").forEach((el) => el.addEventListener("change", () => markUiDirty()));

  summaryBody.innerHTML = "";
  for (const b of blueprint.townBuildings.buildings || []) {
    const tr = document.createElement("tr");
    tr.dataset.id = b.id;
    if (b.id === selectedTownBuildingId) tr.classList.add("row-selected");
    const tiersOk = (b.spriteTiers || []).filter((t) => t.hasSprite).length;
    tr.innerHTML = `
      <td><button type="button" class="linkish tb-pick" data-id="${b.id}">${b.id}</button>${b.original ? " <span class='hint'>(orig)</span>" : ""}</td>
      <td><input type="checkbox" class="tb-live" data-id="${b.id}" ${b.live !== false ? "checked" : ""} /></td>
      <td><input type="text" class="tb-name" data-id="${b.id}" value="${escapeAttr(b.displayName || "")}" /></td>
      <td><input type="number" class="tb-th" data-id="${b.id}" min="1" max="25" value="${b.townHallRequired ?? 1}" style="width:4rem" /></td>
      <td><input type="number" class="tb-max" data-id="${b.id}" min="1" max="99" value="${b.maxLevel ?? g.maxLevel ?? 25}" style="width:4rem" /></td>
      <td>${b.producer ? b.producerCurrency || "yes" : "—"}</td>
      <td>${tiersOk}/5 sprites</td>`;
    summaryBody.appendChild(tr);
  }

  summaryBody.querySelectorAll(".tb-live, .tb-name, .tb-th, .tb-max").forEach((el) => {
    el.addEventListener("change", () => markUiDirty());
    el.addEventListener("input", () => markUiDirty());
  });
  summaryBody.querySelectorAll(".tb-pick").forEach((btn) => {
    btn.addEventListener("click", () => {
      flushTownBuildingDetailToBlueprint();
      selectedTownBuildingId = btn.dataset.id || "";
      summaryBody.querySelectorAll("tr").forEach((r) => r.classList.toggle("row-selected", r.dataset.id === selectedTownBuildingId));
      renderTownBuildingDetail();
    });
  });

  if (!selectedTownBuildingId && blueprint.townBuildings.buildings?.length) {
    selectedTownBuildingId = blueprint.townBuildings.buildings[0].id;
  }
  renderTownBuildingDetail();
}

function escapeAttr(s) {
  return String(s).replace(/&/g, "&amp;").replace(/"/g, "&quot;").replace(/</g, "&lt;");
}

function flushTownBuildingDetailToBlueprint() {
  if (!blueprint?.townBuildings || !selectedTownBuildingId) return;
  const b = blueprint.townBuildings.buildings.find((x) => x.id === selectedTownBuildingId);
  if (!b) return;
  const descEl = document.getElementById("town-building-description");
  if (descEl) b.description = descEl.value.trim();

  document.querySelectorAll("#town-building-sprites tbody tr").forEach((tr, i) => {
    if (!b.spriteTiers) b.spriteTiers = [];
    while (b.spriteTiers.length <= i) b.spriteTiers.push({});
    b.spriteTiers[i].sourceFile = tr.querySelector(".tb-src-file")?.value?.trim() || b.spriteTiers[i].sourceFile;
    b.spriteTiers[i].spriteFile = tr.querySelector(".tb-spr-file")?.value?.trim() || b.spriteTiers[i].spriteFile;
  });

  const rows = [];
  let edited = false;
  document.querySelectorAll("#town-building-upgrades tbody tr").forEach((tr) => {
    const toLevel = parseInt(tr.dataset.toLevel, 10);
    if (!toLevel) return;
    const food = parseInt(tr.querySelector(".tb-up-food")?.value, 10);
    const wood = parseInt(tr.querySelector(".tb-up-wood")?.value, 10);
    const stone = parseInt(tr.querySelector(".tb-up-stone")?.value, 10);
    const seconds = parseInt(tr.querySelector(".tb-up-sec")?.value, 10);
    rows.push({
      toLevel,
      food: Number.isFinite(food) ? food : 0,
      wood: Number.isFinite(wood) ? wood : 0,
      stone: Number.isFinite(stone) ? stone : 0,
      seconds: Number.isFinite(seconds) ? seconds : 0,
    });
    const prev = (b.upgradeTable || []).find((r) => r.toLevel === toLevel);
    if (
      !prev ||
      prev.food !== rows[rows.length - 1].food ||
      prev.wood !== rows[rows.length - 1].wood ||
      prev.stone !== rows[rows.length - 1].stone ||
      prev.seconds !== rows[rows.length - 1].seconds
    ) {
      edited = true;
    }
  });
  if (rows.length > 0) {
    b.upgradeTable = rows;
    if (edited) b.customUpgradeTable = true;
  }
}

function clientFormulaUpgradeTable(buildingId, globals, maxLevel) {
  const c = globals.upgradeCost || {};
  const t = globals.upgradeTime || {};
  const roundTo = c.roundTo ?? 10;
  const round = (v) => Math.round(v / roundTo) * roundTo;
  const rows = [];
  for (let toLevel = 2; toLevel <= maxLevel; toLevel++) {
    const k = Math.pow(c.powPerLevel ?? 1.33, Math.max(0, toLevel - 2)) * (buildingId === "TownHall" ? (c.townHallMultiplier ?? 1.5) : 1);
    rows.push({
      toLevel,
      food: round((c.foodWoodBase ?? 500) * k),
      wood: round((c.foodWoodBase ?? 500) * k),
      stone: toLevel >= (c.stoneFromLevel ?? 5) ? round((c.stoneBase ?? 400) * k) : 0,
      seconds: Math.round((t.baseSeconds ?? 60) * Math.pow(t.powPerLevel ?? 1.507, Math.max(0, toLevel - 2))),
    });
  }
  return rows;
}

function resizeClientUpgradeTable(existing, buildingId, globals, maxLevel) {
  const by = new Map((existing || []).map((r) => [r.toLevel, { ...r }]));
  const rows = [];
  for (let toLevel = 2; toLevel <= maxLevel; toLevel++) {
    if (by.has(toLevel)) rows.push(by.get(toLevel));
    else rows.push(clientFormulaUpgradeTable(buildingId, globals, maxLevel).find((r) => r.toLevel === toLevel));
  }
  return rows;
}

function renderTownBuildingDetail() {
  const detail = document.getElementById("town-building-detail");
  if (!detail || !blueprint?.townBuildings) return;
  const b = (blueprint.townBuildings.buildings || []).find((x) => x.id === selectedTownBuildingId);
  if (!b) {
    detail.hidden = true;
    return;
  }
  detail.hidden = false;
  const customNote = b.customUpgradeTable ? " · custom costs" : "";
  document.getElementById("town-building-detail-title").textContent = `${b.displayName} (${b.id})${customNote}`;
  const desc = document.getElementById("town-building-description");
  desc.value = b.description || "";
  desc.onchange = () => markUiDirty();

  const spBody = document.querySelector("#town-building-sprites tbody");
  spBody.innerHTML = "";
  (b.spriteTiers || []).forEach((t, i) => {
    const tr = document.createElement("tr");
    const disk = t.hasSource || t.hasSprite ? `${t.hasSource ? "src" : ""}${t.hasSource && t.hasSprite ? "+" : ""}${t.hasSprite ? "sprite" : ""}` : "missing";
    tr.innerHTML = `
      <td>T${t.tier}</td>
      <td>${t.levels || ""}</td>
      <td><input type="text" class="tb-src-file" data-tier="${i}" value="${escapeAttr(t.sourceFile || "")}" /></td>
      <td><input type="text" class="tb-spr-file" data-tier="${i}" value="${escapeAttr(t.spriteFile || "")}" /></td>
      <td>${disk}</td>`;
    spBody.appendChild(tr);
  });
  spBody.querySelectorAll("input").forEach((el) => {
    el.addEventListener("change", () => markUiDirty());
  });

  const globals = { ...blueprint.townBuildings.globals, ...collectTownBuildingsGlobals() };
  const maxLevel = b.maxLevel ?? globals.maxLevel ?? 25;
  if (!b.upgradeTable || b.upgradeTable.length !== maxLevel - 1) {
    b.upgradeTable = resizeClientUpgradeTable(b.upgradeTable, b.id, globals, maxLevel);
  }

  const upBody = document.querySelector("#town-building-upgrades tbody");
  upBody.innerHTML = "";
  for (const row of b.upgradeTable || []) {
    const tr = document.createElement("tr");
    tr.dataset.toLevel = String(row.toLevel);
    tr.innerHTML = `
      <td>${row.toLevel}</td>
      <td><input type="number" class="tb-up-food" min="0" step="1" value="${row.food}" /></td>
      <td><input type="number" class="tb-up-wood" min="0" step="1" value="${row.wood}" /></td>
      <td><input type="number" class="tb-up-stone" min="0" step="1" value="${row.stone}" /></td>
      <td><input type="number" class="tb-up-sec" min="0" step="1" value="${row.seconds}" /></td>`;
    upBody.appendChild(tr);
  }
  upBody.querySelectorAll("input").forEach((el) => {
    el.addEventListener("change", () => {
      markUiDirty();
      b.customUpgradeTable = true;
    });
    el.addEventListener("input", () => markUiDirty());
  });

  const recalcBtn = document.getElementById("tb-recalc-building");
  if (recalcBtn) {
    recalcBtn.onclick = () => {
      const g = collectTownBuildingsGlobals();
      const ml = b.maxLevel ?? g.maxLevel ?? 25;
      b.upgradeTable = clientFormulaUpgradeTable(b.id, { upgradeCost: g.upgradeCost, upgradeTime: g.upgradeTime }, ml);
      b.customUpgradeTable = false;
      markUiDirty();
      renderTownBuildingDetail();
    };
  }
}

function collectTownBuildingsGlobals() {
  const maxLevel = parseInt(document.getElementById("tb-max-level")?.value, 10) || 25;
  return {
    maxLevel,
    researchRows: parseInt(document.getElementById("tb-research-rows")?.value, 10) || 11,
    rebuildSeconds: parseInt(document.getElementById("tb-rebuild-sec")?.value, 10) || 5,
    rebuildFood: parseInt(document.getElementById("tb-rebuild-food")?.value, 10) || 500,
    rebuildWood: parseInt(document.getElementById("tb-rebuild-wood")?.value, 10) || 500,
    maxBuilders: blueprint?.townBuildings?.globals?.maxBuilders ?? 2,
    upgradeCost: {
      foodWoodBase: blueprint?.townBuildings?.globals?.upgradeCost?.foodWoodBase ?? 500,
      stoneBase: blueprint?.townBuildings?.globals?.upgradeCost?.stoneBase ?? 400,
      powPerLevel: parseFloat(document.getElementById("tb-cost-pow")?.value) || 1.33,
      roundTo: blueprint?.townBuildings?.globals?.upgradeCost?.roundTo ?? 10,
      townHallMultiplier: parseFloat(document.getElementById("tb-th-mul")?.value) || 1.5,
      stoneFromLevel: blueprint?.townBuildings?.globals?.upgradeCost?.stoneFromLevel ?? 5,
    },
    upgradeTime: {
      baseSeconds: blueprint?.townBuildings?.globals?.upgradeTime?.baseSeconds ?? 60,
      powPerLevel: parseFloat(document.getElementById("tb-time-pow")?.value) || 1.507,
    },
    summonCostAtShrineLevel1: blueprint?.townBuildings?.globals?.summonCostAtShrineLevel1 ?? 200,   // not read: the price is on Live ops > Gacha
    summonCostDropPerTwoShrineLevels: blueprint?.townBuildings?.globals?.summonCostDropPerTwoShrineLevels ?? 5,
  };
}

function collectTownBuildingsFromUI() {
  flushTownBuildingDetailToBlueprint();
  const globals = collectTownBuildingsGlobals();
  const list = blueprint?.townBuildings?.buildings || [];
  document.querySelectorAll("#town-buildings-summary tbody tr").forEach((tr) => {
    const id = tr.dataset.id;
    const b = list.find((x) => x.id === id);
    if (!id || !b) return;
    b.live = tr.querySelector(`.tb-live[data-id="${id}"]`)?.checked !== false;
    b.displayName = tr.querySelector(`.tb-name[data-id="${id}"]`)?.value?.trim() || b.displayName;
    b.townHallRequired = parseInt(tr.querySelector(`.tb-th[data-id="${id}"]`)?.value, 10) || 1;
    const newMax = parseInt(tr.querySelector(`.tb-max[data-id="${id}"]`)?.value, 10) || globals.maxLevel || 25;
    if (newMax !== b.maxLevel) {
      b.maxLevel = newMax;
      b.upgradeTable = resizeClientUpgradeTable(b.upgradeTable, id, globals, newMax);
    } else {
      b.maxLevel = newMax;
    }
  });
  for (const b of list) {
    const need = Math.max(0, (b.maxLevel ?? globals.maxLevel) - 1);
    if (!b.upgradeTable || b.upgradeTable.length !== need) {
      b.upgradeTable = resizeClientUpgradeTable(b.upgradeTable, b.id, globals, b.maxLevel ?? globals.maxLevel);
    }
  }
  return {
    globals,
    buildings: list.map((b) => ({
      ...b,
      spriteTiers: (b.spriteTiers || []).map((t) => ({ ...t })),
      upgradeTable: (b.upgradeTable || []).map((r) => ({ ...r })),
    })),
  };
}

function collectOnboardingFromUI() {
  const enemyRaw = document.getElementById("onboarding-level0-enemies").value;
  const unlocks = {};
  document.querySelectorAll("[data-ob-unlock]").forEach((el) => {
    unlocks[el.dataset.obUnlock] = parseInt(el.value, 10) || 0;
  });
  const gachaPulls = [];
  document.querySelectorAll("#onboarding-gacha-body tr").forEach((tr) => {
    let weights;
    const wRaw = tr.querySelector(".ob-gacha-weights")?.value?.trim();
    if (wRaw) {
      try {
        weights = JSON.parse(wRaw);
      } catch {
        weights = [];
      }
    }
    gachaPulls.push({
      stepId: parseInt(tr.querySelector(".ob-gacha-step")?.value, 10) || 0,
      pulls: parseInt(tr.querySelector(".ob-gacha-pulls")?.value, 10) || 1,
      mode: tr.querySelector(".ob-gacha-mode")?.value || "forcedHero",
      forcedId: tr.querySelector(".ob-gacha-forced")?.value?.trim() || "",
      ...(weights?.length ? { weights } : {}),
    });
  });
  const steps = defaultOnboardingSteps();
  document.querySelectorAll(".ob-step-msg").forEach((el) => {
    const id = parseInt(el.dataset.step, 10);
    if (steps[id]) steps[id].message = el.value;
  });
  document.querySelectorAll(".ob-step-target").forEach((el) => {
    const id = parseInt(el.dataset.step, 10);
    if (steps[id]) steps[id].targetId = el.value.trim();
  });
  document.querySelectorAll(".ob-step-anywhere").forEach((el) => {
    const id = parseInt(el.dataset.step, 10);
    if (steps[id]) steps[id].tapAnywhere = el.checked;
  });
  return {
    enabled: document.getElementById("onboarding-enabled").checked,
    guideHeroId: mountComboboxValue("ob-guide-hero-mount"),
    guideDisplayName: document.getElementById("onboarding-guide-name").value.trim(),
    stepDelaySeconds: parseFloat(document.getElementById("onboarding-step-delay").value) || 0,
    startCoins: parseInt(document.getElementById("onboarding-start-coins").value, 10) || 0,
    firstHeroId: mountComboboxValue("ob-first-hero-mount"),
    secondHeroId: mountComboboxValue("ob-second-hero-mount"),
    firstSkillId: mountComboboxValue("ob-first-skill-mount"),
    thirdHeroId: mountComboboxValue("ob-third-hero-mount"),
    level0Coins: parseInt(document.getElementById("onboarding-level0-coins").value, 10) || 0,
    level0XpPerHero: parseInt(document.getElementById("onboarding-level0-xp").value, 10) || 0,
    level0MaxRounds: parseInt(document.getElementById("onboarding-level0-rounds").value, 10) || 1,
    level0EnemyPower: parseFloat(document.getElementById("onboarding-level0-power").value) || 0.5,
    level0EnemyHpHalf: document.getElementById("onboarding-level0-hp-half").checked,
    level0EnemyIds: enemyRaw
      .split(",")
      .map((s) => s.trim())
      .filter(Boolean),
    unlocks,
    skipRules: {
      skipIfShrineAlreadyBuilt: document.getElementById("ob-skip-shrine")?.checked !== false,
      shrineBuiltStep: parseInt(document.getElementById("ob-skip-shrine-step")?.value, 10) || 99,
    },
    gachaPulls,
    lineupHints: {
      hero1CellX: parseInt(document.getElementById("ob-lh-h1x")?.value, 10) || 0,
      hero1CellY: parseInt(document.getElementById("ob-lh-h1y")?.value, 10) || 1,
      hero2CellX: parseInt(document.getElementById("ob-lh-h2x")?.value, 10) || 0,
      hero2CellY: parseInt(document.getElementById("ob-lh-h2y")?.value, 10) || 2,
      moveHero2CellX: parseInt(document.getElementById("ob-lh-mx")?.value, 10) || 1,
      moveHero2CellY: parseInt(document.getElementById("ob-lh-my")?.value, 10) || 2,
      equipSlotIndex: parseInt(document.getElementById("ob-lh-slot")?.value, 10) || 0,
      equipSkillId: mountComboboxValue("ob-lineup-skill-mount") || mountComboboxValue("ob-first-skill-mount"),
    },
    steps,
  };
}

function validateOnboardingFromUI(ob, heroes, skills) {
  const heroIds = new Set((heroes || []).map((h) => h.id));
  const skillIds = new Set((skills || []).map((s) => s.id));
  if (!ob.guideHeroId) return "Tutorial: Guide hero is required.";
  if (!heroIds.has(ob.guideHeroId)) return `Tutorial: unknown guide hero "${ob.guideHeroId}".`;
  if (!ob.firstHeroId || !heroIds.has(ob.firstHeroId)) return "Tutorial: pick a valid first summon hero.";
  if (!ob.secondHeroId || !heroIds.has(ob.secondHeroId)) return "Tutorial: pick a valid second hero (shards).";
  if (!ob.thirdHeroId || !heroIds.has(ob.thirdHeroId)) return "Tutorial: pick a valid Level 0 reward hero.";
  if (!ob.firstSkillId || !skillIds.has(ob.firstSkillId)) return "Tutorial: pick a valid first skill.";
  if (ob.level0EnemyIds.length < 1 || ob.level0EnemyIds.length > 5) {
    return "Tutorial: Level 0 needs 1–5 enemy hero ids (comma-separated).";
  }
  if (ob.level0MaxRounds < 1) return "Tutorial: Level 0 max rounds must be >= 1.";
  if (ob.level0EnemyPower <= 0) return "Tutorial: Level 0 enemy power must be > 0.";
  if (ob.steps?.length !== 45) return "Tutorial: need 45 step rows (ids 0–44). Save after running ensure-onboarding.";
  if (ob.gachaPulls?.length) {
    for (const p of ob.gachaPulls) {
      if (!GACHA_MODES.includes(p.mode)) return `Tutorial: unknown gacha mode "${p.mode}".`;
      if (p.mode.startsWith("forced")) {
        const id = p.forcedId;
        if (!id) return "Tutorial: forced gacha rules need a forced id.";
        if (p.mode.includes("Skill") && !skillIds.has(id)) return `Tutorial: gacha skill "${id}" unknown.`;
        if (!p.mode.includes("Skill") && !heroIds.has(id)) return `Tutorial: gacha hero "${id}" unknown.`;
      }
      if (p.mode.startsWith("weighted")) {
        if (!Array.isArray(p.weights) || !p.weights.length) return "Tutorial: weighted gacha needs weights JSON.";
      }
    }
  }
  const lineupSkill = ob.lineupHints?.equipSkillId;
  if (lineupSkill && !skillIds.has(lineupSkill)) return `Tutorial: lineup equip skill "${lineupSkill}" unknown.`;
  return null;
}

function renderRewardCatalog() {
  const tbody = document.querySelector("#reward-catalog-table tbody");
  tbody.innerHTML = "";
  const list = blueprint?.rewardCatalog?.length ? blueprint.rewardCatalog : [];
  if (list.length === 0) {
    appendRewardRow(defaultRewardRow());
    return;
  }
  list.forEach((r) => appendRewardRow(r));
}

function appendRewardRow(r) {
  const tbody = document.querySelector("#reward-catalog-table tbody");
  const isNew = !!r._new || !r.id;
  const tr = document.createElement("tr");
  if (!isNew) tr.dataset.id = r.id;
  else tr.dataset.newRow = "1";

  const idTd = document.createElement("td");
  if (isNew) idTd.appendChild(mkTextInput(r.id || "", "id", "e.g. rew_coins_500"));
  else idTd.textContent = r.id;
  tr.appendChild(idTd);

  const typeTd = document.createElement("td");
  const sel = document.createElement("select");
  sel.dataset.field = "type";
  REWARD_TYPES.forEach((t) => {
    const o = document.createElement("option");
    o.value = t;
    o.textContent = t;
    sel.appendChild(o);
  });
  sel.value = r.type || "coins";
  typeTd.appendChild(sel);
  tr.appendChild(typeTd);

  const amtTd = document.createElement("td");
  amtTd.appendChild(mkNumberInput(r.amount ?? 1, "amount", 1));
  tr.appendChild(amtTd);

  const heroTd = document.createElement("td");
  heroTd.appendChild(
    mkSearchableCatalogIdSelect(
      r.heroId || "",
      "heroId",
      blueprintHeroOptions(),
      "(none — random hero shard)"
    )
  );
  tr.appendChild(heroTd);

  const skillTd = document.createElement("td");
  skillTd.appendChild(
    mkSearchableCatalogIdSelect(
      r.skillId || "",
      "skillId",
      blueprintSkillOptions(),
      "(none — random skill shard)"
    )
  );
  tr.appendChild(skillTd);

  const actTd = document.createElement("td");
  const rm = document.createElement("button");
  rm.type = "button";
  rm.className = "btn-danger btn-sm";
  rm.textContent = "Remove";
  rm.addEventListener("click", () => {
    if (tbody.querySelectorAll("tr").length <= 1) {
      showStatus("Need at least one reward in the catalog.", true);
      return;
    }
    tr.remove();
    renderSignInCalendar();
    markUiDirty();
  });
  actTd.appendChild(rm);
  tr.appendChild(actTd);
  tbody.appendChild(tr);
}

function collectRewardCatalog() {
  return [...document.querySelectorAll("#reward-catalog-table tbody tr")].map((tr) => {
    const get = (field) => {
      const el = tr.querySelector(`[data-field="${field}"]`);
      if (!el) return "";
      if (el.classList.contains("id-combobox")) return el.dataset.value || "";
      return el.tagName === "SELECT" ? el.value : el.value.trim();
    };
    const id = tr.dataset.newRow === "1" ? get("id") : tr.dataset.id || "";
    return {
      id,
      type: get("type") || "coins",
      amount: parseInt(get("amount"), 10) || 1,
      heroId: get("heroId"),
      skillId: get("skillId"),
    };
  });
}

function validateRewardCatalog(rewardCatalog) {
  const ids = new Set();
  for (const r of rewardCatalog) {
    if (!r.id) return "Every reward needs an id.";
    if (!/^[a-z0-9][a-z0-9._-]{0,63}$/i.test(r.id)) {
      return `Invalid reward id "${r.id}".`;
    }
    if (ids.has(r.id)) return `Duplicate reward id "${r.id}".`;
    ids.add(r.id);
  }
  return null;
}

function validateQuestCatalog(questCatalog) {
  const idSet = new Set();
  for (const q of questCatalog) {
    if (!q.id) return "Every quest needs an id (new rows: fill the Id column).";
    if (!/^[a-z0-9][a-z0-9._-]{0,63}$/i.test(q.id)) {
      return `Invalid quest id "${q.id}".`;
    }
    if (idSet.has(q.id)) return `Duplicate quest id "${q.id}".`;
    idSet.add(q.id);
  }
  return null;
}

function collectFeatureFlags() {
  return {
    maintenanceMode: document.getElementById("flag-maintenance").checked,
    allowSummon: document.getElementById("flag-summon").checked,
    allowShop: document.getElementById("flag-shop").checked,
    allowTutorial: document.getElementById("flag-tutorial").checked,
    allowWorldMap: document.getElementById("flag-worldmap").checked,
    allowAlliances: document.getElementById("flag-alliances").checked,
    allowArena: document.getElementById("flag-arena").checked,
    allowUnrankedPvp: document.getElementById("flag-unranked").checked,
    allowRankedPvp: document.getElementById("flag-ranked").checked,
    allowChat: document.getElementById("flag-chat").checked,
    allowRealMoneyIap: document.getElementById("flag-iap").checked,
  };
}

function rewardCatalogIdOptions() {
  const fromDom = collectRewardCatalog()
    .map((r) => r.id)
    .filter(Boolean);
  const set = new Set(fromDom);
  for (const r of blueprint?.rewardCatalog || []) {
    if (r?.id) set.add(r.id);
  }
  for (const id of blueprint?.signIn?.dayRewardIds || []) {
    if (id) set.add(id);
  }
  return [...set].sort((a, b) => a.localeCompare(b));
}

function defaultSignInConfig() {
  const dayRewardIds = [];
  for (let d = 1; d <= SIGN_IN_DAYS; d++) {
    dayRewardIds.push(`signin_d${String(d).padStart(2, "0")}`);
  }
  return {
    makeUpCost: 2000,
    ownedHeroShards: 20,
    monthHeroStartId: "Athena",
    monthHeroAnchorYear: 2026,
    monthHeroAnchorMonth: 12,
    dayRewardIds,
  };
}

function collectSignInDayIds() {
  return [...document.querySelectorAll("#signin-days-table tbody select[data-field=rewardId]")].map((sel) =>
    sel.value.trim()
  );
}

function renderSignInCalendar(dayRewardIds) {
  const fromBlueprint = !Array.isArray(dayRewardIds);
  const s = { ...defaultSignInConfig(), ...(blueprint?.signIn || {}) };
  if (!fromBlueprint) s.dayRewardIds = dayRewardIds.slice();
  else if (!Array.isArray(s.dayRewardIds) || s.dayRewardIds.length < 1 || s.dayRewardIds.length > SIGN_IN_DAYS) {
    s.dayRewardIds = defaultSignInConfig().dayRewardIds;
  }
  if (fromBlueprint) {
    document.getElementById("signin-makeup-cost").value = s.makeUpCost ?? 2000;
    document.getElementById("signin-owned-shards").value = s.ownedHeroShards ?? 20;
    const monthHeroMount = document.getElementById("signin-month-hero-id-mount");
    monthHeroMount.innerHTML = "";
    monthHeroMount.appendChild(
      mkSearchableCatalogIdSelect(
        s.monthHeroStartId || "",
        "monthHeroStartId",
        blueprintHeroOptions(),
        "Select month hero…",
        { allowEmpty: false }
      )
    );
    document.getElementById("signin-anchor-year").value = s.monthHeroAnchorYear ?? 2026;
    document.getElementById("signin-anchor-month").value = s.monthHeroAnchorMonth ?? 12;
  }

  const tbody = document.querySelector("#signin-days-table tbody");
  tbody.innerHTML = "";
  const options = rewardCatalogIdOptions();
  for (const id of s.dayRewardIds) {
    if (id && !options.includes(id)) options.push(id);
  }
  options.sort((a, b) => a.localeCompare(b));
  const inCatalog = new Set(
    collectRewardCatalog()
      .map((r) => r.id)
      .filter(Boolean)
  );
  const count = s.dayRewardIds.length;
  for (let i = 0; i < count; i++) {
    const d = i + 1;
    const tr = document.createElement("tr");
    const dayTd = document.createElement("td");
    dayTd.textContent = String(d);
    if (d % 7 === 0 || d === count) dayTd.className = "signin-big-day";
    tr.appendChild(dayTd);
    const idTd = document.createElement("td");
    const sel = document.createElement("select");
    sel.dataset.field = "rewardId";
    sel.dataset.day = String(d);
    const empty = document.createElement("option");
    empty.value = "";
    empty.textContent = "(pick reward id)";
    sel.appendChild(empty);
    options.forEach((rid) => {
      const o = document.createElement("option");
      o.value = rid;
      o.textContent = inCatalog.has(rid) ? rid : `${rid} (add on Rewards tab)`;
      sel.appendChild(o);
    });
    sel.value = s.dayRewardIds[i] || "";
    idTd.appendChild(sel);
    tr.appendChild(idTd);
    const rmTd = document.createElement("td");
    const rm = document.createElement("button");
    rm.type = "button";
    rm.className = "btn-danger btn-sm";
    rm.textContent = "Remove";
    rm.addEventListener("click", () => {
      const ids = collectSignInDayIds();
      if (ids.length <= 1) {
        showStatus("Calendar needs at least one day.", true);
        return;
      }
      ids.splice(i, 1);
      renderSignInCalendar(ids);
      markUiDirty();
    });
    rmTd.appendChild(rm);
    tr.appendChild(rmTd);
    tbody.appendChild(tr);
  }
}

function collectSignInFromUI() {
  const dayRewardIds = collectSignInDayIds();
  return {
    makeUpCost: parseInt(document.getElementById("signin-makeup-cost").value, 10) || 0,
    ownedHeroShards: parseInt(document.getElementById("signin-owned-shards").value, 10) || 1,
    monthHeroStartId:
      document.querySelector("#signin-month-hero-id-mount .id-combobox")?.dataset.value?.trim() || "",
    monthHeroAnchorYear: parseInt(document.getElementById("signin-anchor-year").value, 10) || 2026,
    monthHeroAnchorMonth: parseInt(document.getElementById("signin-anchor-month").value, 10) || 12,
    dayRewardIds,
  };
}

function validateSignInFromUI(signIn) {
  if (signIn.makeUpCost < 0) return "Calendar: make-up cost must be >= 0.";
  if (signIn.ownedHeroShards < 1) return "Calendar: owned-hero shards must be >= 1.";
  if (!signIn.monthHeroStartId) return "Calendar: Month Hero ID is required.";
  if (signIn.dayRewardIds.length < 1 || signIn.dayRewardIds.length > SIGN_IN_DAYS) {
    return `Calendar: use 1–${SIGN_IN_DAYS} days.`;
  }
  for (let i = 0; i < signIn.dayRewardIds.length; i++) {
    if (!signIn.dayRewardIds[i]) return `Calendar: day ${i + 1} needs a reward catalog id.`;
  }
  return null;
}

function collectDraftFromUI() {
  return {
    heroes: collectAllHeroes(),
    skills: collectAllSkills(),
    featureFlags: collectFeatureFlags(),
    questCatalog: collectQuestCatalog(),
    rewardCatalog: collectRewardCatalog(),
    dailyQuestIds: collectBoardIds("daily-quests-table"),
    weeklyQuestIds: collectBoardIds("weekly-quests-table"),
    dailyChests: collectChests("daily-chests-table"),
    weeklyChests: collectChests("weekly-chests-table"),
    signIn: collectSignInFromUI(),
    onboarding: collectOnboardingFromUI(),
    townBuildings: collectTownBuildingsFromUI(),
    events: collectEventsFromUI(),
    shop: collectShopFromUI(),
    ...(collectLiveOpsFromUI() || {}),
  };
}

function validateDraftFromUI(draft) {
  const questErr = validateQuestCatalog(draft.questCatalog);
  if (questErr) return questErr;
  const rewardErr = validateRewardCatalog(draft.rewardCatalog);
  if (rewardErr) return rewardErr;
  const catalogIds = new Set(draft.questCatalog.map((q) => q.id));
  for (const id of draft.dailyQuestIds) {
    if (!catalogIds.has(id)) {
      return `Daily lists "${id}" but it is not in Quest data. Add a catalog row with that id.`;
    }
  }
  for (const id of draft.weeklyQuestIds) {
    if (!catalogIds.has(id)) {
      return `Weekly lists "${id}" but it is not in Quest data. Add a catalog row with that id.`;
    }
  }
  if (draft.dailyQuestIds.length === 0 || draft.weeklyQuestIds.length === 0) {
    return "Each board needs at least one quest id.";
  }
  const dailyChestErr = chestListValidationError("Daily", draft.dailyChests);
  if (dailyChestErr) return dailyChestErr;
  const weeklyChestErr = chestListValidationError("Weekly", draft.weeklyChests);
  if (weeklyChestErr) return weeklyChestErr;
  const signInErr = validateSignInFromUI(draft.signIn);
  if (signInErr) return signInErr;
  const rewardIds = new Set(draft.rewardCatalog.map((r) => r.id));
  for (let i = 0; i < draft.signIn.dayRewardIds.length; i++) {
    const rid = draft.signIn.dayRewardIds[i];
    if (!rewardIds.has(rid)) {
      return `Calendar day ${i + 1}: reward id "${rid}" is not in the Rewards catalog.`;
    }
  }
  const onboardingErr = validateOnboardingFromUI(draft.onboarding, draft.heroes, draft.skills);
  if (onboardingErr) return onboardingErr;
  const eventsErr = validateEventsFromUI(draft.events, draft.heroes, draft.skills, draft.rewardCatalog);
  if (eventsErr) return eventsErr;
  const shopErr = validateShopFromUI(draft.shop, draft.heroes, draft.skills, draft.rewardCatalog);
  if (shopErr) return shopErr;
  const liveOpsErr = validateLiveOpsFromUI(
    {
      gacha: draft.gacha,
      campaign: draft.campaign,
      townFeatures: draft.townFeatures,
      townSystems: draft.townSystems,
      progression: draft.progression,
      mail: draft.mail,
      strings: draft.strings,
    },
    draft.rewardCatalog
  );
  if (liveOpsErr) return liveOpsErr;
  if (!draft.townBuildings?.buildings?.length) return "Town buildings: section missing — sync or ensure-buildings.";
  for (const b of draft.townBuildings.buildings) {
    const need = Math.max(0, (b.maxLevel || 1) - 1);
    if (!b.upgradeTable || b.upgradeTable.length !== need) {
      return `Town buildings '${b.id}': upgrade table must have ${need} rows (levels 2–${b.maxLevel}).`;
    }
    for (const row of b.upgradeTable) {
      if (!Number.isFinite(row.food) || row.food < 0) return `${b.id} level ${row.toLevel}: invalid food.`;
      if (!Number.isFinite(row.wood) || row.wood < 0) return `${b.id} level ${row.toLevel}: invalid wood.`;
      if (!Number.isFinite(row.stone) || row.stone < 0) return `${b.id} level ${row.toLevel}: invalid stone.`;
      if (!Number.isFinite(row.seconds) || row.seconds < 0) return `${b.id} level ${row.toLevel}: invalid seconds.`;
    }
  }
  return null;
}

function renderChestTable(tableId, chests) {
  const tbody = document.querySelector(`#${tableId} tbody`);
  tbody.innerHTML = "";
  const list = chests?.length ? chests : [defaultChestRow()];
  list.forEach((c, index) => {
    const tr = document.createElement("tr");
    const num = document.createElement("td");
    num.textContent = String(index + 1);
    tr.appendChild(num);
    const ptsTd = document.createElement("td");
    ptsTd.appendChild(mkNumberInput(c.pointsRequired, "pointsRequired", 1));
    tr.appendChild(ptsTd);
    const sprTd = document.createElement("td");
    sprTd.appendChild(mkTextInput(c.chestSprite || "", "chestSprite", "Chest_Common"));
    tr.appendChild(sprTd);
    const rewTd = document.createElement("td");
    const rewIn = mkTextInput((c.rewardIds || []).join(", "), "rewardIds", "rew_a, rew_b");
    rewTd.appendChild(rewIn);
    tr.appendChild(rewTd);
    const rmTd = document.createElement("td");
    const rm = document.createElement("button");
    rm.type = "button";
    rm.className = "btn-danger btn-sm";
    rm.textContent = "Remove";
    rm.addEventListener("click", () => {
      if (tbody.querySelectorAll("tr").length <= 1) {
        showStatus("Need at least one chest.", true);
        return;
      }
      tr.remove();
      renumberChestTable(tableId);
      markUiDirty();
    });
    rmTd.appendChild(rm);
    tr.appendChild(rmTd);
    tbody.appendChild(tr);
  });
}

function renumberChestTable(tableId) {
  document.querySelectorAll(`#${tableId} tbody tr td:first-child`).forEach((td, i) => {
    td.textContent = String(i + 1);
  });
}

function collectChests(tableId) {
  return [...document.querySelectorAll(`#${tableId} tbody tr`)].map((tr) => {
    const n = (field) => {
      const el = tr.querySelector(`[data-field="${field}"]`);
      return el ? parseInt(el.value, 10) : 0;
    };
    const text = (field) => {
      const el = tr.querySelector(`[data-field="${field}"]`);
      return el ? el.value.trim() : "";
    };
    return {
      pointsRequired: n("pointsRequired") || 1,
      chestSprite: text("chestSprite"),
      rewardIds: text("rewardIds")
        .split(",")
        .map((s) => s.trim())
        .filter(Boolean),
    };
  });
}

function chestListValidationError(name, list) {
  if (list.length < 1 || list.length > MAX_CHESTS) {
    return `${name}: use 1–${MAX_CHESTS} chests.`;
  }
  let prev = 0;
  for (let i = 0; i < list.length; i++) {
    const c = list[i];
    if (c.pointsRequired <= prev) {
      return `${name} chest ${i + 1}: points must be higher than ${prev}.`;
    }
    if (!c.rewardIds || c.rewardIds.length === 0) {
      return `${name} chest ${i + 1}: list at least one reward id.`;
    }
    prev = c.pointsRequired;
  }
  return null;
}

function renderQuestBoards() {
  renderQuestBoardTable("daily-quests-table", blueprint?.dailyQuestIds);
  renderQuestBoardTable("weekly-quests-table", blueprint?.weeklyQuestIds);
  renderChestTable("daily-chests-table", blueprint?.dailyChests);
  renderChestTable("weekly-chests-table", blueprint?.weeklyChests);
}

function collectQuestCatalogRow(tr) {
  const getVal = (field) => {
    const el = tr.querySelector(`[data-field="${field}"]`);
    return el ? (el.tagName === "SELECT" ? el.value : el.value.trim()) : "";
  };
  const id =
    tr.dataset.newRow === "1" ? getVal("id") : (tr.dataset.id || "");
  const prev = (blueprint?.questCatalog || []).find((q) => q.id === id) || {};
  return {
    ...prev,
    id,
    name: getVal("name"),
    kind: getVal("kind"),
    goal: parseInt(getVal("goal"), 10) || 1,
    points: parseInt(getVal("points"), 10) || 1,
    iconImage: getVal("iconImage"),
    go: getVal("go") || "Campaign",
    colorHex: getVal("colorHex") || prev.colorHex || "808080",
  };
}

function collectQuestCatalog() {
  return [...document.querySelectorAll("#quest-catalog-table tbody tr")].map(collectQuestCatalogRow);
}

function rowPayload(tr) {
  const id = tr.dataset.id;
  const payload = {};
  tr.querySelectorAll("input[type=checkbox]").forEach((cb) => {
    payload[cb.dataset.field] = cb.checked;
  });
  tr.querySelectorAll("input[type=text]").forEach((inp) => {
    payload[inp.dataset.field] = inp.value.trim();
  });
  return { id, payload };
}

function collectAllHeroes() {
  const prev = Object.fromEntries((blueprint?.heroes || []).map((h) => [h.id, h]));
  return [...document.querySelectorAll("#heroes-table tbody tr")].map((tr) => {
    const { id, payload } = rowPayload(tr);
    const base = prev[id] || { id };
    return {
      ...base,
      id,
      ...payload,
      descriptionOverride: base.descriptionOverride ?? "",
      notes: base.notes ?? "",
      maxHealthOverride: base.maxHealthOverride ?? null,
    };
  });
}

function selectionLabel() {
  return `${currentEnvironment}/${currentVersion}`;
}

function collectAllSkills() {
  const prev = Object.fromEntries((blueprint?.skills || []).map((s) => [s.id, s]));
  return [...document.querySelectorAll("#skills-table tbody tr")].map((tr) => {
    const { id, payload } = rowPayload(tr);
    const base = prev[id] || { id };
    return {
      ...base,
      id,
      ...payload,
      descriptionOverride: base.descriptionOverride ?? "",
      notes: base.notes ?? "",
    };
  });
}

function formatSyncSummary(label, block) {
  if (!block) return "";
  const parts = [`${label}: ${block.count} rows`];
  if (block.added?.length) parts.push(`+${block.added.join(", ")}`);
  if (block.removed?.length) parts.push(`−${block.removed.join(", ")}`);
  return parts.join(" · ");
}

async function syncUnityCatalog({ heroes, skills }) {
  if (!currentVersion) {
    showStatus("Pick or create a version first.", true);
    return;
  }
  const bits = [];
  if (heroes) bits.push("hero list");
  if (skills) bits.push("skill list");
  if (
    !confirm(
      `Sync ${bits.join(" and ")} from Unity asset folders into the draft for ${selectionLabel()}?\n\n` +
        "New ids are added with default live flags. Ids removed from Unity are dropped from the blueprint.\n" +
        "Use Save Blueprint when ready."
    )
  ) {
    return;
  }
  try {
    const result = await api(
      "POST",
      `/workspaces/${encodeURIComponent(currentEnvironment)}/${encodeURIComponent(currentVersion)}/sync-unity-catalog`,
      { heroes: !!heroes, skills: !!skills }
    );
    const msg = [formatSyncSummary("Heroes", result.heroes), formatSyncSummary("Skills", result.skills)]
      .filter(Boolean)
      .join("  ");
    await refreshVersions();
    await loadBlueprint();
    showStatus(msg || result.message || "Catalog synced to draft.", false);
  } catch (e) {
    showStatus(e.message, true);
  }
}

document.getElementById("sync-heroes-catalog").addEventListener("click", () => syncUnityCatalog({ heroes: true }));
document.getElementById("sync-skills-catalog").addEventListener("click", () => syncUnityCatalog({ skills: true }));

document.getElementById("sync-town-buildings").addEventListener("click", async () => {
  if (!currentVersion) {
    showStatus("Pick or create a version first.", true);
    return;
  }
  if (
    !confirm(
      `Rescan Assets/Art/Buildings and rebuild upgrade tables for ${selectionLabel()}?\n\nLive flags and custom names are kept. Use Save Blueprint when ready.`
    )
  ) {
    return;
  }
  try {
    await api(
      "POST",
      `/workspaces/${encodeURIComponent(currentEnvironment)}/${encodeURIComponent(currentVersion)}/sync-town-buildings`,
      {}
    );
    await loadBlueprint();
    showStatus("Town buildings synced into draft.");
  } catch (e) {
    showStatus(e.message || "Sync failed", true);
  }
});

document.getElementById("add-quest-row").addEventListener("click", () => {
  appendQuestCatalogRow(defaultQuestRow());
  refreshQuestBoardDropdowns();
  markUiDirty();
});
document.getElementById("add-daily-row").addEventListener("click", () => {
  const ids = collectBoardIds("daily-quests-table");
  ids.push("");
  renderQuestBoardTable("daily-quests-table", ids);
  markUiDirty();
});
document.getElementById("add-weekly-row").addEventListener("click", () => {
  const ids = collectBoardIds("weekly-quests-table");
  ids.push("");
  renderQuestBoardTable("weekly-quests-table", ids);
  markUiDirty();
});
document.getElementById("add-reward-row").addEventListener("click", () => {
  appendRewardRow(defaultRewardRow());
  const existing = collectSignInDayIds();
  renderSignInCalendar(existing.length ? existing : undefined);
  markUiDirty();
});
document.getElementById("add-signin-day").addEventListener("click", () => {
  const ids = collectSignInDayIds();
  if (ids.length >= SIGN_IN_DAYS) {
    showStatus(`Calendar: max ${SIGN_IN_DAYS} days (one per date in a month).`, true);
    return;
  }
  const next = ids.length + 1;
  const suggested = `signin_d${String(next).padStart(2, "0")}`;
  const known = new Set(rewardCatalogIdOptions());
  ids.push(known.has(suggested) ? suggested : "");
  renderSignInCalendar(ids);
  markUiDirty();
});
document.getElementById("add-daily-chest").addEventListener("click", () => {
  const list = collectChests("daily-chests-table");
  if (list.length >= MAX_CHESTS) {
    showStatus(`Daily: max ${MAX_CHESTS} chests.`, true);
    return;
  }
  list.push(defaultChestRow());
  renderChestTable("daily-chests-table", list);
  markUiDirty();
});
document.getElementById("add-weekly-chest").addEventListener("click", () => {
  const list = collectChests("weekly-chests-table");
  if (list.length >= MAX_CHESTS) {
    showStatus(`Weekly: max ${MAX_CHESTS} chests.`, true);
    return;
  }
  list.push(defaultChestRow());
  renderChestTable("weekly-chests-table", list);
  markUiDirty();
});

document.getElementById("environment-select").addEventListener("change", async (e) => {
  if (!maybeConfirmDiscardUiEdits()) {
    e.target.value = currentEnvironment;
    return;
  }
  currentEnvironment = e.target.value;
  currentVersion = "";
  try {
    const live = await fetchVersionCatalog();
    liveMeta = live.live;
    activeProduction = live.activeProduction || "";
    await refreshVersions();
    await loadBlueprint();
  } catch (err) {
    showStatus(err.message, true);
  }
});

document.getElementById("version-select").addEventListener("change", async (e) => {
  if (!maybeConfirmDiscardUiEdits()) {
    e.target.value = currentVersion;
    return;
  }
  currentVersion = e.target.value;
  try {
    await loadBlueprint();
  } catch (err) {
    showStatus(err.message, true);
  }
});

document.getElementById("new-draft-btn").addEventListener("click", () => createVersionFromField());
document.getElementById("new-version-name").addEventListener("keydown", (e) => {
  if (e.key === "Enter") {
    e.preventDefault();
    createVersionFromField();
  }
});

async function createVersionFromField() {
  const input = document.getElementById("new-version-name");
  const trim = input.value.trim();
  if (!trim) {
    showStatus("Type a version name (e.g. dev_1.0 or prod_5.4), then Create version.", true);
    input.focus();
    return;
  }
  if (!/^[a-z0-9][a-z0-9._-]{0,63}$/i.test(trim)) {
    showStatus("Version name: letters, numbers, dot, underscore, hyphen; start with letter or digit.", true);
    return;
  }
  const cloneFrom =
    currentVersion
      ? { environment: currentEnvironment, name: currentVersion }
      : "live";
  try {
    await api("POST", "/workspaces", {
      environment: currentEnvironment,
      name: trim,
      author: "",
      cloneFrom,
    });
    currentVersion = trim;
    input.value = "";
    await refreshVersions();
    await loadBlueprint();
    showStatus(`Created ${currentEnvironment}/${trim}. Unity: Environment=${currentEnvironment}, Version=${trim}`, false);
  } catch (e) {
    showStatus(e.message, true);
  }
}

document.getElementById("save-blueprint-btn").addEventListener("click", async () => {
  if (!currentVersion) {
    showStatus("Pick or create a version first.", true);
    return;
  }
  const admin = collectDraftFromUI();
  const clientErr = validateDraftFromUI(admin);
  if (clientErr) {
    showStatus(clientErr, true);
    return;
  }

  let setActiveProduction = false;
  if (currentEnvironment === "Production") {
    setActiveProduction = confirm(
      `Save Blueprint for Production/${currentVersion}?\n\n` +
        "All open tabs (heroes, skills, quests, rewards, boards, flags) will be saved.\n\n" +
        "OK = save and set ACTIVE for players (Unity Production, no version).\n" +
        "Cancel = save this version only (keep current active)."
    );
  } else if (
    !confirm(
      `Save Blueprint for ${selectionLabel()}?\n\nAll tab edits will be written. Unity/builds will load this revision.`
    )
  ) {
    return;
  }

  try {
    const result = await api(
      "POST",
      `/workspaces/${encodeURIComponent(currentEnvironment)}/${encodeURIComponent(currentVersion)}/save-blueprint`,
      { setActiveProduction, admin }
    );
    activeProduction = result.activeProduction || activeProduction;
    showStatus(
      `Blueprint saved · revision ${result.version}` +
        (setActiveProduction ? " · active for Production players" : ""),
      false
    );
    await refreshVersions();
    await loadBlueprint();
  } catch (e) {
    showStatus(e.message, true);
  }
});

document.getElementById("activate-prod-btn").addEventListener("click", async () => {
  if (!confirm(`Set Production/${currentVersion} as active for players (Unity Production, no version)?`)) return;
  try {
    const result = await api(
      "POST",
      `/workspaces/Production/${encodeURIComponent(currentVersion)}/activate`,
      {}
    );
    activeProduction = result.activeProduction;
    showStatus(`Active Production version: ${activeProduction} (rev ${result.version})`, false);
    await refreshVersions();
  } catch (e) {
    showStatus(e.message, true);
  }
});

document.getElementById("discard-draft-btn").addEventListener("click", async () => {
  if (
    !confirm(
      `Reload ${selectionLabel()} from last Save Blueprint? Browser tab edits and any on-disk draft changes will be lost.`
    )
  ) {
    return;
  }
  try {
    await api(
      "POST",
      `/workspaces/${encodeURIComponent(currentEnvironment)}/${encodeURIComponent(currentVersion)}/discard-draft`,
      {}
    );
    showStatus("Draft discarded", false);
    await refreshVersions();
    await loadBlueprint();
  } catch (e) {
    showStatus(e.message, true);
  }
});

document.getElementById("delete-draft-btn").addEventListener("click", async () => {
  if (!confirm(`Delete ${selectionLabel()}?`)) return;
  try {
    await api("DELETE", `/workspaces/${encodeURIComponent(currentEnvironment)}/${encodeURIComponent(currentVersion)}`);
    currentVersion = "";
    await refreshVersions();
    await loadBlueprint();
    showStatus("Version deleted", false);
  } catch (e) {
    showStatus(e.message, true);
  }
});

document.querySelector("main").addEventListener("input", () => markUiDirty());
document.querySelector("main").addEventListener("change", () => markUiDirty());

function activateSubtab(name) {
  const root = document.getElementById("tab-hero-skills");
  if (!root) return;
  root.querySelectorAll(".subtab-btn").forEach((b) => b.classList.toggle("active", b.dataset.subtab === name));
  root.querySelectorAll(".subtab-panel").forEach((p) => p.classList.remove("active"));
  document.getElementById("subtab-" + name)?.classList.add("active");
}

function activateQuestSubtab(name) {
  const root = document.getElementById("tab-quests");
  if (!root) return;
  root.querySelectorAll("[data-quest-subtab]").forEach((b) => b.classList.toggle("active", b.dataset.questSubtab === name));
  root.querySelectorAll("#quest-subtab-definitions, #quest-subtab-daily, #quest-subtab-weekly").forEach((p) =>
    p.classList.remove("active")
  );
  document.getElementById("quest-subtab-" + name)?.classList.add("active");
}

function activateEventsSubtab(name) {
  const root = document.getElementById("tab-events");
  if (!root) return;
  root.querySelectorAll("[data-events-subtab]").forEach((b) => b.classList.toggle("active", b.dataset.eventsSubtab === name));
  root.querySelectorAll("#events-subtab-arena, #events-subtab-unranked, #events-subtab-ranked, #events-subtab-schedule").forEach((p) => p.classList.remove("active"));
  document.getElementById("events-subtab-" + name)?.classList.add("active");
}

function activateShopSubtab(name) {
  const root = document.getElementById("tab-shop");
  if (!root) return;
  root.querySelectorAll("[data-shop-subtab]").forEach((b) => b.classList.toggle("active", b.dataset.shopSubtab === name));
  root
    .querySelectorAll(
      "#shop-subtab-bundles, #shop-subtab-growth, #shop-subtab-monthly, #shop-subtab-hero-packs, #shop-subtab-skill-packs, #shop-subtab-gems, #shop-subtab-coins, #shop-subtab-resources"
    )
    .forEach((p) => p.classList.remove("active"));
  document.getElementById("shop-subtab-" + name)?.classList.add("active");
}

const EVENT_CHESTS = ["podium", "gold", "silver", "wood"];

function defaultEventsConfig() {
  return {
    arena: {
      live: true,
      townHallUnlock: 3,
      attacksPerDay: 5,
      rivalCount: 3,
      pointsPerFight: 5,
      rankWindow: 8,
      seasonDays: 7,
      runTownHallTutorial: true,
      featuredHeroId: "",
      allowExtraAttack: false,
      extraAttackGemCost: 50,
      rewardTiers: [
        { rankUpTo: 1, label: "#1", chest: "podium", rewardIds: [] },
        { rankUpTo: 3, label: "#2 – 3", chest: "gold", rewardIds: [] },
        { rankUpTo: 10, label: "#4 – 10", chest: "silver", rewardIds: [] },
        { rankUpTo: 25, label: "#11 – 25", chest: "wood", rewardIds: [] },
        { rankUpTo: 50, label: "#26 – 50", chest: "wood", rewardIds: [] },
      ],
    },
    pvpSeason: {
      useCalendarRosterWindows: true,
      current: { startDate: "", endDate: "", heroIds: [], skillIds: [] },
      next: { startDate: "", endDate: "", heroIds: [], skillIds: [] },
    },
    unranked: {
      live: true,
      townHallUnlock: 4,
      quickMatchEnabled: true,
      tournamentEnabled: true,
      heroXpPerWin: 25,
      heroXpPerLoss: 10,
      tournamentGemPrize: 15,
    },
    ranked: {
      live: true,
      townHallUnlock: 4,
      quickMatchEnabled: true,
      tournamentEnabled: true,
      ladderPlayers: 1000,
      eloWinMin: 5,
      eloWinMax: 10,
      eloLossMin: -7,
      eloLossMax: -1,
      coinsPerWin: 200,
      tournamentGemPrize: 40,
      rewardTiers: [
        { rankUpTo: 1, label: "#1", chest: "podium", rewardIds: [] },
        { rankUpTo: 3, label: "#2 – 3", chest: "gold", rewardIds: [] },
        { rankUpTo: 10, label: "#4 – 10", chest: "silver", rewardIds: [] },
        { rankUpTo: 50, label: "#11 – 50", chest: "wood", rewardIds: [] },
        { rankUpTo: 200, label: "#51 – 200", chest: "wood", rewardIds: [] },
        { rankUpTo: 1000, label: "#201+", chest: "wood", rewardIds: [] },
      ],
    },
  };
}

function mergeEventsClient(existing) {
  const d = defaultEventsConfig();
  if (!existing) return d;
  const out = {
    ...existing, // parts this page has no fields for (the event schedule)
    arena: { ...d.arena, ...(existing.arena || {}), rewardTiers: existing.arena?.rewardTiers?.length ? existing.arena.rewardTiers : d.arena.rewardTiers },
    pvpSeason: {
      ...d.pvpSeason,
      ...(existing.pvpSeason || {}),
      current: { ...d.pvpSeason.current, ...(existing.pvpSeason?.current || {}) },
      next: { ...d.pvpSeason.next, ...(existing.pvpSeason?.next || {}) },
    },
    unranked: { ...d.unranked, ...(existing.unranked || {}) },
    ranked: {
      ...d.ranked,
      ...(existing.ranked || {}),
      rewardTiers: existing.ranked?.rewardTiers?.length ? existing.ranked.rewardTiers : d.ranked.rewardTiers,
    },
  };
  return out;
}

function parseIdList(raw) {
  return (raw || "")
    .split(",")
    .map((s) => s.trim())
    .filter(Boolean);
}

function renderEventTierTable(tbodyId, tiers) {
  const body = document.getElementById(tbodyId);
  if (!body) return;
  body.innerHTML = "";
  tiers.forEach((t) => {
    const tr = document.createElement("tr");
    const rewardRaw = (t.rewardIds || []).join(", ");
    tr.innerHTML = `
      <td><input type="text" class="ev-tier-label" value="${t.label || ""}" /></td>
      <td><input type="number" class="ev-tier-rank" min="1" value="${t.rankUpTo ?? 1}" /></td>
      <td><select class="ev-tier-chest">${EVENT_CHESTS.map((c) => `<option value="${c}" ${t.chest === c ? "selected" : ""}>${c}</option>`).join("")}</select></td>
      <td><input type="text" class="ev-tier-rewards" spellcheck="false" value="${rewardRaw}" placeholder="arena_1_coins, arena_1_gems" /></td>
      <td><button type="button" class="btn-danger btn-sm ev-tier-del">×</button></td>`;
    tr.querySelector(".ev-tier-del").addEventListener("click", () => { tr.remove(); markUiDirty(); });
    tr.querySelectorAll("input,select").forEach((el) => el.addEventListener("change", () => markUiDirty()));
    body.appendChild(tr);
  });
}

function collectEventTiers(tbodyId) {
  const rows = document.querySelectorAll(`#${tbodyId} tr`);
  return [...rows].map((tr) => ({
    label: tr.querySelector(".ev-tier-label")?.value?.trim() || "",
    rankUpTo: parseInt(tr.querySelector(".ev-tier-rank")?.value, 10) || 1,
    chest: tr.querySelector(".ev-tier-chest")?.value || "wood",
    rewardIds: parseIdList(tr.querySelector(".ev-tier-rewards")?.value),
  }));
}

function renderPvpSeasonBlock(prefix, block) {
  return `
    <label>Start date <input type="date" id="${prefix}-start" value="${block.startDate || ""}" /></label>
    <label>End date <input type="date" id="${prefix}-end" value="${block.endDate || ""}" /></label>
    <label>Hero ids (comma-separated)<textarea id="${prefix}-heroes" rows="2" spellcheck="false" placeholder="Hanuman, Ganesha, …">${(block.heroIds || []).join(", ")}</textarea></label>
    <label>Skill ids (comma-separated)<textarea id="${prefix}-skills" rows="2" spellcheck="false" placeholder="20_WarCry, …">${(block.skillIds || []).join(", ")}</textarea></label>`;
}

function collectPvpSeasonBlock(prefix) {
  return {
    startDate: document.getElementById(`${prefix}-start`)?.value || "",
    endDate: document.getElementById(`${prefix}-end`)?.value || "",
    heroIds: parseIdList(document.getElementById(`${prefix}-heroes`)?.value),
    skillIds: parseIdList(document.getElementById(`${prefix}-skills`)?.value),
  };
}

/** A JSON box of the Schedule page as typed: { value } or { error }; undefined = the built-in numbers. */
function readEventJson(boxId, key, label) {
  const box = document.getElementById(boxId);
  if (!box) return { value: blueprint?.events?.[key] };
  try {
    return { value: box.value.trim() ? JSON.parse(box.value) : undefined };
  } catch (e) {
    return { error: `${label}: not valid JSON. ` + e.message };
  }
}
const readTokenShop = () => readEventJson("ev-tokenshop-json", "tokenShop", "Token shop");
const readQuiz = () => readEventJson("ev-quiz-json", "quiz", "Myth Quiz");
const readEventLevels = () => readEventJson("ev-levels-json", "levels", "Event levels");
const readNewPlayer = () => readEventJson("ev-newplayer-json", "newPlayer", "New player tasks");

/** The schedule as typed: { list } or { error }. The page not drawn yet: the saved one. */
function readEventSchedule() {
  const box = document.getElementById("ev-schedule-json");
  if (!box) return { list: blueprint?.events?.schedule || [] };
  let list;
  try {
    list = JSON.parse(box.value.trim() || "[]");
  } catch (e) {
    return { error: "Events schedule: not valid JSON. " + e.message };
  }
  return { list };
}

// The summon festivals of the schedule as a table. The JSON box stays the one place they are kept: a change here is written into it.
const FESTIVAL = "summonFestival";
const festivalName = (heroId) => `Festival of ${heroId.replace(/([a-z])([A-Z])/g, "$1 $2")}`;

function changeSchedule(change) {
  const { list, error } = readEventSchedule();
  if (error || !Array.isArray(list)) return;
  change(list);
  document.getElementById("ev-schedule-json").value = JSON.stringify(list, null, 2);
  markUiDirty();
  renderFestivals();
}

function renderFestivals() {
  const body = document.getElementById("ev-festivals");
  const { list, error } = readEventSchedule();
  const broken = !!error || !Array.isArray(list);
  document.getElementById("ev-festival-add").disabled = broken;
  body.innerHTML = broken ? `<tr><td colspan="7">The schedule below can't be read: fix its JSON first.</td></tr>` : "";
  if (broken) return;
  const live = new Set((blueprint?.heroes || []).filter((h) => h?.live !== false).map((h) => h.id));
  list.forEach((e, i) => {
    if (e?.type !== FESTIVAL) return;
    const tr = document.createElement("tr");
    const cell = (...els) => { const td = document.createElement("td"); td.append(...els); tr.appendChild(td); };
    const edit = (fn) => changeSchedule((l) => fn(l[i]));
    const config = (key, value) => edit((x) => { x.config = { ...x.config }; if (value > 0) x.config[key] = value; else delete x.config[key]; });
    const input = (type, value, label, onChange, attrs = {}) => {
      const el = Object.assign(document.createElement("input"), { type, value: value ?? "", ...attrs });
      el.setAttribute("aria-label", label);
      el.addEventListener("change", () => onChange(type === "number" ? Number(el.value) : el.value));
      return el;
    };
    cell(mkSearchableCatalogIdSelect(e.config?.hero || "", "heroId", blueprintHeroOptions().filter((o) => live.has(o.value)), "Shiva (built-in)", {
      allowEmpty: false,
      onPick: (hero) => edit((x) => {
        if (!x.name || x.name.startsWith("Festival of ")) x.name = festivalName(hero);
        x.config = { ...x.config, hero };
      }),
    }));
    cell(input("text", e.name, "Name", (v) => edit((x) => { x.name = v.trim(); })));
    const monthly = e.repeat === "monthly";
    const start = (e.startUtc || "").slice(0, 10);
    const once = (date, days) => ({ startUtc: `${date}T00:00:00Z`, endUtc: new Date(Date.parse(`${date}T00:00:00Z`) + days * 864e5).toISOString().replace(".000", "") });
    const days = e.repeat ? e.days : Math.round((Date.parse(e.endUtc) - Date.parse(e.startUtc)) / 8640000) / 10;
    const when = document.createElement("select");
    when.setAttribute("aria-label", "How often");
    when.innerHTML = `<option value="once">Once, on</option><option value="monthly">Every month, on day</option>`;
    when.value = monthly ? "monthly" : "once";
    when.addEventListener("change", () => edit((x) => {
      const today = new Date().toISOString().slice(0, 10);
      if (when.value === "monthly") { delete x.startUtc; delete x.endUtc; Object.assign(x, { repeat: "monthly", startDay: Math.min(28, Number(start.slice(8)) || 1), startTime: "00:00", days: days || 7 }); }
      else { for (const k of ["repeat", "startDay", "startTime", "days"]) delete x[k]; Object.assign(x, once(today, days || 7)); }
    }));
    if (e.repeat && !monthly) cell("Every week (change it in the JSON)");
    else cell(when, monthly
      ? input("number", e.startDay, "Day of the month", (v) => edit((x) => { x.startDay = v; }), { min: 1, max: 28 })
      : input("date", start, "Start date", (v) => v && edit((x) => Object.assign(x, once(v, days || 7)))));
    cell(input("number", days, "Days", (v) => v > 0 && edit((x) => (x.repeat ? (x.days = v) : Object.assign(x, once(start, v)))), { min: 1, max: 28 }));
    cell(input("number", e.config?.heroRate, "Chance of the hero in percent", (v) => config("heroRate", v), { min: 0, max: 100, step: "any", placeholder: "1" }));
    cell(input("number", e.config?.guarantee, "For sure with summon", (v) => config("guarantee", v), { min: 1, placeholder: "150" }));
    const del = Object.assign(document.createElement("button"), { type: "button", className: "btn-danger btn-sm", textContent: "×" });
    del.setAttribute("aria-label", "Remove this festival");
    del.addEventListener("click", () => changeSchedule((l) => l.splice(i, 1)));
    cell(del);
    body.appendChild(tr);
  });
}

function addFestival() {
  changeSchedule((list) => {
    let n = 1;
    while (list.some((e) => e.id === `summon_festival_${n}`)) n++;
    const now = new Date();
    const first = Date.UTC(now.getUTCFullYear(), now.getUTCMonth() + 1, 1);
    const iso = (t) => new Date(t).toISOString().replace(".000", "");
    list.push({ id: `summon_festival_${n}`, type: FESTIVAL, name: festivalName("Shiva"), startUtc: iso(first), endUtc: iso(first + 7 * 864e5), config: { hero: "Shiva" } });
  });
}

function renderEventsPanel() {
  const ev = mergeEventsClient(blueprint?.events);
  const scheduleMount = document.getElementById("events-subtab-schedule");
  if (scheduleMount) {
    scheduleMount.innerHTML = `
      <h2>Summon festival</h2>
      <p>The hero who comes more often at the Summon Shrine. Add a row for each month's hero, or let one repeat. Times are UTC, from midnight. If two
      overlap, the one that began first counts. Changing the hero of a running festival changes it for everyone at once. An empty chance or
      guarantee uses the built-in 1% and 150. Other chances and the rewards: <code>config</code> in the schedule below.</p>
      <div class="table-wrap"><table class="data-table"><thead><tr>
        <th>Hero</th><th>Name</th><th>Starts</th><th>Days</th><th>Chance %</th><th>For sure with summon</th><th></th>
      </tr></thead><tbody id="ev-festivals"></tbody></table></div>
      <button type="button" class="btn-secondary btn-sm" id="ev-festival-add">+ Festival</button>
      <h2>All events</h2>
      <p>When events run and their numbers. Times are UTC (Monday 00:00 UTC = 05:30 in India). An event repeats
      <code>"weekly"</code> (<code>startDay</code> "Mon" to "Sun") or <code>"monthly"</code> (<code>startDay</code> 1 to 28) for
      <code>days</code> days, or runs once from <code>startUtc</code> to <code>endUtc</code>. Its own points, chests and prizes are in
      <code>config</code>; a part you leave out uses the built-in numbers. Reward kinds: coins, gems, food, wood, stone, heroShards, skillShards, tokens.</p>
      <label for="ev-schedule-json">Schedule (JSON)</label>
      <textarea id="ev-schedule-json" rows="34" spellcheck="false" style="width:100%;font-family:monospace"></textarea>
      <p>The Town Hall level an event opens at; below it players see it as coming soon. By event type, for example
      <code>{ "powerSurge": 2, "mirrorBrawl": 4 }</code>; a type you leave out keeps its built-in level (1 to 5).</p>
      <label for="ev-levels-json">Event levels (JSON; empty = the built-in ones)</label>
      <textarea id="ev-levels-json" rows="8" spellcheck="false" style="width:100%;font-family:monospace"></textarea>
      <p>The token shop. <code>lists</code> holds one list of up to 8 items for each week, in turn; <code>stock</code> is how many one
      player can buy a week; <code>icon</code> "chest" shows a chest. Tokens left on Monday become <code>coinsPerToken</code> coins each.</p>
      <label for="ev-tokenshop-json">Token shop (JSON; empty = the built-in shop)</label>
      <textarea id="ev-tokenshop-json" rows="24" spellcheck="false" style="width:100%;font-family:monospace"></textarea>
      <p>The new player's first 7 days. The hero is in the last chest: change its <code>id</code>; <code>amount</code> is how many
      shards a player gets who already owns the hero. Campaign goals count levels: 13 = clear 2-3.</p>
      <label for="ev-newplayer-json">New player tasks (JSON; empty = the built-in ones)</label>
      <textarea id="ev-newplayer-json" rows="30" spellcheck="false" style="width:100%;font-family:monospace"></textarea>
      <p>The Myth Quiz: one question a day, in this order, then from the start again. <code>correct</code> counts from 0:
      0 = the first answer, 3 = the last. <code>right</code> and <code>wrong</code> are the rewards.</p>
      <label for="ev-quiz-json">Myth Quiz (JSON; empty = the built-in 60 questions)</label>
      <textarea id="ev-quiz-json" rows="30" spellcheck="false" style="width:100%;font-family:monospace"></textarea>`;
    document.getElementById("ev-levels-json").value = ev.levels ? JSON.stringify(ev.levels, null, 2) : "";
    document.getElementById("ev-quiz-json").value = ev.quiz ? JSON.stringify(ev.quiz, null, 2) : "";
    document.getElementById("ev-newplayer-json").value = ev.newPlayer ? JSON.stringify(ev.newPlayer, null, 2) : "";
    document.getElementById("ev-tokenshop-json").value = ev.tokenShop ? JSON.stringify(ev.tokenShop, null, 2) : "";
    document.getElementById("ev-schedule-json").value = JSON.stringify(ev.schedule || [], null, 2);
    document.getElementById("ev-schedule-json").addEventListener("change", renderFestivals);
    document.getElementById("ev-festival-add").addEventListener("click", addFestival);
    renderFestivals();
  }
  const arenaMount = document.getElementById("events-subtab-arena");
  const unrankedMount = document.getElementById("events-subtab-unranked");
  const rankedMount = document.getElementById("events-subtab-ranked");
  if (!arenaMount) return;
  const a = ev.arena;
  const u = ev.unranked;
  const r = ev.ranked;
  const ps = ev.pvpSeason;

  arenaMount.innerHTML = `
    <h2>Arena</h2>
    <div class="signin-settings">
      <label class="tutorial-toggle"><input type="checkbox" id="ev-arena-live" ${a.live !== false ? "checked" : ""} /> Live</label>
      <label>Town Hall unlock <input type="number" id="ev-arena-th" min="1" max="25" value="${a.townHallUnlock ?? 3}" /></label>
      <label>Fights per day <input type="number" id="ev-arena-fights" min="1" value="${a.attacksPerDay ?? 5}" /></label>
      <label>Opponents shown (fight now) <input type="number" id="ev-arena-rivals" min="1" max="8" value="${a.rivalCount ?? 3}" /></label>
      <label>Points per fight <input type="number" id="ev-arena-points" min="1" value="${a.pointsPerFight ?? 5}" /></label>
      <label>Rank match window <input type="number" id="ev-arena-window" min="1" value="${a.rankWindow ?? 8}" /></label>
      <label>Season length (days) <input type="number" id="ev-arena-season-days" min="1" value="${a.seasonDays ?? 7}" /></label>
      <label class="tutorial-toggle"><input type="checkbox" id="ev-arena-tutorial" ${a.runTownHallTutorial !== false ? "checked" : ""} /> Run TH3 Arena tutorial (Vishvakarma)</label>
      <label class="signin-hero-label">Hero of the week image <span id="ev-arena-hero-mount" class="signin-hero-mount"></span></label>
      <span class="hint">Leave empty for random live hero each week.</span>
      <label class="tutorial-toggle"><input type="checkbox" id="ev-arena-extra" ${a.allowExtraAttack ? "checked" : ""} /> Allow one extra fight / day (gems)</label>
      <label>Extra fight gem cost <input type="number" id="ev-arena-extra-gems" min="1" value="${a.extraAttackGemCost ?? 50}" /></label>
    </div>
    <h3>Weekly reward tiers</h3>
    <p class="hint">Reward ids from the <strong>Rewards</strong> tab (comma-separated, same as quest chests).</p>
    <div class="table-wrap table-wrap-tall"><table class="data-table"><thead><tr>
      <th>Label</th><th>Rank ≤</th><th>Chest</th><th>Reward ids</th><th></th>
    </tr></thead><tbody id="ev-arena-tiers"></tbody></table></div>
    <button type="button" class="btn-secondary btn-sm" id="ev-arena-tier-add">+ Tier</button>`;

  unrankedMount.innerHTML = `
    <h2>Unranked PvP</h2>
    <div class="signin-settings">
      <label class="tutorial-toggle"><input type="checkbox" id="ev-unranked-live" ${u.live !== false ? "checked" : ""} /> Live</label>
      <label>Town Hall unlock <input type="number" id="ev-unranked-th" min="1" max="25" value="${u.townHallUnlock ?? 4}" /></label>
      <label class="tutorial-toggle"><input type="checkbox" id="ev-unranked-quick" ${u.quickMatchEnabled !== false ? "checked" : ""} /> Quick match (1v1)</label>
      <label class="tutorial-toggle"><input type="checkbox" id="ev-unranked-tourney" ${u.tournamentEnabled !== false ? "checked" : ""} /> Tournament bracket</label>
      <label>Hero XP win <input type="number" id="ev-unranked-xp-win" min="0" value="${u.heroXpPerWin ?? 25}" /></label>
      <label>Hero XP loss <input type="number" id="ev-unranked-xp-loss" min="0" value="${u.heroXpPerLoss ?? 10}" /></label>
      <label>Tournament gem prize <input type="number" id="ev-unranked-tourney-gems" min="0" value="${u.tournamentGemPrize ?? 15}" /></label>
    </div>
    <h3>PvP season (shared with Ranked)</h3>
    <label class="tutorial-toggle"><input type="checkbox" id="ev-pvp-calendar" ${ps.useCalendarRosterWindows !== false ? "checked" : ""} />
      Use calendar roster windows when manual season is empty (days 1–10, 11–20, 21–end)</label>
    <h4>Current season</h4>
    <div class="signin-settings">${renderPvpSeasonBlock("ev-pvp-cur", ps.current)}</div>
    <h4>Next season (authoring)</h4>
    <div class="signin-settings">${renderPvpSeasonBlock("ev-pvp-next", ps.next)}</div>
    <p class="hint">When current season has hero ids and today is between start/end, those lists override the calendar roster.</p>`;

  rankedMount.innerHTML = `
    <h2>Ranked PvP</h2>
    <div class="signin-settings">
      <label class="tutorial-toggle"><input type="checkbox" id="ev-ranked-live" ${r.live !== false ? "checked" : ""} /> Live</label>
      <label>Town Hall unlock <input type="number" id="ev-ranked-th" min="1" max="25" value="${r.townHallUnlock ?? 4}" /></label>
      <label class="tutorial-toggle"><input type="checkbox" id="ev-ranked-quick" ${r.quickMatchEnabled !== false ? "checked" : ""} /> Quick match (1v1)</label>
      <label class="tutorial-toggle"><input type="checkbox" id="ev-ranked-tourney" ${r.tournamentEnabled !== false ? "checked" : ""} /> Tournament bracket</label>
      <label>Ladder size <input type="number" id="ev-ranked-ladder" min="50" value="${r.ladderPlayers ?? 1000}" /></label>
      <label>ELO win clamp min / max <input type="number" id="ev-ranked-win-min" value="${r.eloWinMin ?? 5}" /> <input type="number" id="ev-ranked-win-max" value="${r.eloWinMax ?? 10}" /></label>
      <label>ELO loss clamp min / max <input type="number" id="ev-ranked-loss-min" value="${r.eloLossMin ?? -7}" /> <input type="number" id="ev-ranked-loss-max" value="${r.eloLossMax ?? -1}" /></label>
      <label>Coins per ranked win <input type="number" id="ev-ranked-coins" min="0" value="${r.coinsPerWin ?? 200}" /></label>
      <label>Tournament gem prize <input type="number" id="ev-ranked-tourney-gems" min="0" value="${r.tournamentGemPrize ?? 40}" /></label>
    </div>
    <p class="hint">Season hero/skill lists: edit under the <strong>Unranked</strong> sub-tab.</p>
    <h3>Season reward tiers (mailed on the 1st)</h3>
    <p class="hint">Reward catalog ids — define payouts on the <strong>Rewards</strong> tab.</p>
    <div class="table-wrap table-wrap-tall"><table class="data-table"><thead><tr>
      <th>Label</th><th>Rank ≤</th><th>Chest</th><th>Reward ids</th><th></th>
    </tr></thead><tbody id="ev-ranked-tiers"></tbody></table></div>
    <button type="button" class="btn-secondary btn-sm" id="ev-ranked-tier-add">+ Tier</button>`;

  arenaMount.querySelectorAll("input").forEach((el) => el.addEventListener("change", () => markUiDirty()));
  unrankedMount.querySelectorAll("input,textarea").forEach((el) => el.addEventListener("change", () => markUiDirty()));
  rankedMount.querySelectorAll("input").forEach((el) => el.addEventListener("change", () => markUiDirty()));

  renderEventTierTable("ev-arena-tiers", a.rewardTiers);
  renderEventTierTable("ev-ranked-tiers", r.rewardTiers);
  remountHeroPicker("ev-arena-hero-mount", "featuredHeroId", a.featuredHeroId || "", "Random hero…", true);

  document.getElementById("ev-arena-tier-add")?.addEventListener("click", () => {
    renderEventTierTable("ev-arena-tiers", [...collectEventTiers("ev-arena-tiers"), { rankUpTo: 50, label: "#", chest: "wood", rewardIds: [] }]);
    markUiDirty();
  });
  document.getElementById("ev-ranked-tier-add")?.addEventListener("click", () => {
    renderEventTierTable("ev-ranked-tiers", [...collectEventTiers("ev-ranked-tiers"), { rankUpTo: 1000, label: "#", chest: "wood", rewardIds: [] }]);
    markUiDirty();
  });
}

function collectEventsFromUI() {
  if (!document.getElementById("ev-arena-live")) return mergeEventsClient(blueprint?.events);
  return {
    ...(blueprint?.events || {}), // keeps parts this page has no fields for
    schedule: readEventSchedule().list ?? blueprint?.events?.schedule ?? [], // a typing mistake is reported by validateEventsFromUI
    levels: readEventLevels().value,
    tokenShop: readTokenShop().value,
    newPlayer: readNewPlayer().value,
    quiz: readQuiz().value,
    arena: {
      live: document.getElementById("ev-arena-live")?.checked !== false,
      townHallUnlock: parseInt(document.getElementById("ev-arena-th")?.value, 10) || 3,
      attacksPerDay: parseInt(document.getElementById("ev-arena-fights")?.value, 10) || 5,
      rivalCount: parseInt(document.getElementById("ev-arena-rivals")?.value, 10) || 3,
      pointsPerFight: parseInt(document.getElementById("ev-arena-points")?.value, 10) || 5,
      rankWindow: parseInt(document.getElementById("ev-arena-window")?.value, 10) || 8,
      seasonDays: parseInt(document.getElementById("ev-arena-season-days")?.value, 10) || 7,
      runTownHallTutorial: document.getElementById("ev-arena-tutorial")?.checked !== false,
      featuredHeroId: mountComboboxValue("ev-arena-hero-mount"),
      allowExtraAttack: document.getElementById("ev-arena-extra")?.checked === true,
      extraAttackGemCost: parseInt(document.getElementById("ev-arena-extra-gems")?.value, 10) || 50,
      rewardTiers: collectEventTiers("ev-arena-tiers"),
    },
    pvpSeason: {
      useCalendarRosterWindows: document.getElementById("ev-pvp-calendar")?.checked !== false,
      current: collectPvpSeasonBlock("ev-pvp-cur"),
      next: collectPvpSeasonBlock("ev-pvp-next"),
    },
    unranked: {
      live: document.getElementById("ev-unranked-live")?.checked !== false,
      townHallUnlock: parseInt(document.getElementById("ev-unranked-th")?.value, 10) || 4,
      quickMatchEnabled: document.getElementById("ev-unranked-quick")?.checked !== false,
      tournamentEnabled: document.getElementById("ev-unranked-tourney")?.checked !== false,
      heroXpPerWin: parseInt(document.getElementById("ev-unranked-xp-win")?.value, 10) || 0,
      heroXpPerLoss: parseInt(document.getElementById("ev-unranked-xp-loss")?.value, 10) || 0,
      tournamentGemPrize: parseInt(document.getElementById("ev-unranked-tourney-gems")?.value, 10) || 0,
    },
    ranked: {
      live: document.getElementById("ev-ranked-live")?.checked !== false,
      townHallUnlock: parseInt(document.getElementById("ev-ranked-th")?.value, 10) || 4,
      quickMatchEnabled: document.getElementById("ev-ranked-quick")?.checked !== false,
      tournamentEnabled: document.getElementById("ev-ranked-tourney")?.checked !== false,
      ladderPlayers: parseInt(document.getElementById("ev-ranked-ladder")?.value, 10) || 1000,
      eloWinMin: parseInt(document.getElementById("ev-ranked-win-min")?.value, 10) || 5,
      eloWinMax: parseInt(document.getElementById("ev-ranked-win-max")?.value, 10) || 10,
      eloLossMin: parseInt(document.getElementById("ev-ranked-loss-min")?.value, 10) || -7,
      eloLossMax: parseInt(document.getElementById("ev-ranked-loss-max")?.value, 10) || -1,
      coinsPerWin: parseInt(document.getElementById("ev-ranked-coins")?.value, 10) || 0,
      tournamentGemPrize: parseInt(document.getElementById("ev-ranked-tourney-gems")?.value, 10) || 0,
      rewardTiers: collectEventTiers("ev-ranked-tiers"),
    },
  };
}

function validateEventsFromUI(events, heroes, skills, rewardCatalog) {
  const scheduleError = readEventSchedule().error;
  if (scheduleError) return scheduleError;
  const shopError = readEventLevels().error || readTokenShop().error || readNewPlayer().error || readQuiz().error;
  if (shopError) return shopError;
  if (!events?.arena?.rewardTiers?.length) return "Events: Arena needs at least one reward tier.";
  if (!events?.ranked?.rewardTiers?.length) return "Events: Ranked needs at least one reward tier.";
  const rewardIds = new Set((rewardCatalog || []).map((r) => r.id));
  const heroIds = new Set((heroes || []).map((h) => h.id));
  const skillIds = new Set((skills || []).map((s) => s.id));
  const checkTiers = (label, tiers) => {
    for (const t of tiers) {
      if (!t.rewardIds?.length) return `Events: ${label} tier "${t.label || t.rankUpTo}" needs at least one reward id.`;
      for (const id of t.rewardIds) {
        if (!rewardIds.has(id)) return `Events: ${label} tier references unknown reward "${id}".`;
      }
    }
    return null;
  };
  const arenaErr = checkTiers("Arena", events.arena.rewardTiers);
  if (arenaErr) return arenaErr;
  const rankedErr = checkTiers("Ranked", events.ranked.rewardTiers);
  if (rankedErr) return rankedErr;
  const fh = events.arena.featuredHeroId;
  if (fh && !heroIds.has(fh)) return `Events: Arena featured hero "${fh}" unknown.`;
  for (const block of [events.pvpSeason?.current, events.pvpSeason?.next]) {
    if (!block) continue;
    for (const id of block.heroIds || []) if (!heroIds.has(id)) return `Events: PvP season unknown hero "${id}".`;
    for (const id of block.skillIds || []) if (!skillIds.has(id)) return `Events: PvP season unknown skill "${id}".`;
  }
  if (events.ranked.eloWinMin > events.ranked.eloWinMax) return "Events: Ranked ELO win min cannot exceed max.";
  if (events.ranked.eloLossMin > events.ranked.eloLossMax) return "Events: Ranked ELO loss min cannot exceed max.";
  return null;
}

function slugSkuPart(id) {
  return String(id || "")
    .replace(/[^a-zA-Z0-9]+/g, "_")
    .replace(/^_|_$/g, "")
    .toLowerCase();
}

function defaultHeroPackSkuClient(heroId, baseSku) {
  const base = (baseSku || "com.gods.deals.pack.hero").replace(/\.$/, "");
  return `${base}.${slugSkuPart(heroId) || "unknown"}`;
}

function defaultSkillPackSkuClient(skillId, baseSku) {
  const base = (baseSku || "com.gods.deals.pack.skill").replace(/\.$/, "");
  return `${base}.${slugSkuPart(skillId) || "unknown"}`;
}

const SHOP_TABLE_HINT =
  "Toggle <strong>Live</strong> off to deactivate (dimmed row). <strong>×</strong> removes a pack; <strong>+</strong> adds one.";

function mergeShopClient(existing) {
  const raw = existing && typeof existing === "object" ? existing : blueprint?.shop;
  if (!raw || !Array.isArray(raw.bundles)) return null;
  const shop = { ...raw };
  shop.heroPackEntries = normalizeCatalogPackEntries("hero", shop, blueprint?.heroes);
  shop.skillPackEntries = normalizeCatalogPackEntries("skill", shop, blueprint?.skills);
  return shop;
}

function normalizeCatalogPackEntries(kind, shop, catalog) {
  const isHero = kind === "hero";
  const key = isHero ? "heroPackEntries" : "skillPackEntries";
  const skus = isHero ? shop.heroPackSkus : shop.skillPackSkus;
  const base = isHero ? shop.heroPacks?.defaultSkuId : shop.skillPacks?.defaultSkuId;
  if (Array.isArray(shop[key]) && shop[key].length > 0) return shop[key];
  const fromSkus = Object.entries(skus || {}).map(([id, skuId]) => ({
    id,
    skuId,
    live: true,
    priceLabel: "",
    valueLabel: "",
    rewardIds: [],
  }));
  if (fromSkus.length) return fromSkus;
  return (catalog || [])
    .filter((e) => e && e.id && e.inDeals !== false)
    .map((e) => ({
      id: e.id,
      skuId: isHero ? defaultHeroPackSkuClient(e.id, base) : defaultSkillPackSkuClient(e.id, base),
      live: true,
      priceLabel: "",
      valueLabel: "",
      rewardIds: [],
    }));
}

function shopMkText(value, className, placeholder) {
  const el = document.createElement("input");
  el.type = "text";
  el.className = className;
  el.value = value ?? "";
  if (placeholder) el.placeholder = placeholder;
  el.spellcheck = false;
  el.addEventListener("change", () => markUiDirty());
  return el;
}

function shopMkNum(value, className, min) {
  const el = document.createElement("input");
  el.type = "number";
  el.className = className;
  el.value = value ?? 0;
  if (min != null) el.min = String(min);
  el.addEventListener("change", () => markUiDirty());
  return el;
}

function shopMkCheck(checked, className) {
  const el = document.createElement("input");
  el.type = "checkbox";
  el.className = className;
  el.checked = checked !== false;
  el.addEventListener("change", () => markUiDirty());
  return el;
}

const SHOP_CATALOG_PACK_COLS = [
  { key: "live", label: "Live", type: "check" },
  { key: "id", label: "Catalog id", type: "text" },
  { key: "skuId", label: "SKU_ID", type: "text" },
  { key: "priceLabel", label: "Price override", type: "text" },
  { key: "valueLabel", label: "Value override", type: "text" },
  { key: "rewardIds", label: "Reward ids", type: "text", multi: true },
];

const SHOP_BUNDLE_COLS = [
  { key: "live", label: "Live", type: "check" },
  { key: "skuId", label: "SKU_ID", type: "text" },
  { key: "id", label: "Id", type: "text" },
  { key: "name", label: "Name", type: "text" },
  { key: "kicker", label: "Kicker", type: "text" },
  { key: "heroId", label: "Hero id", type: "text" },
  { key: "priceLabel", label: "Price", type: "text" },
  { key: "valueLabel", label: "Value", type: "text" },
  { key: "colorHex", label: "Color hex", type: "text" },
  { key: "edgeHex", label: "Edge hex", type: "text" },
  { key: "periodDays", label: "Period d", type: "number" },
  { key: "periodOffset", label: "Offset", type: "number" },
  { key: "limit", label: "Limit", type: "number" },
  { key: "rewardIds", label: "Reward ids", type: "text", multi: true },
];

const SHOP_GROWTH_COLS = [
  { key: "live", label: "Live", type: "check" },
  { key: "skuId", label: "SKU_ID", type: "text" },
  { key: "id", label: "Id", type: "text" },
  { key: "townHall", label: "TH", type: "number" },
  { key: "playerLevel", label: "Lv", type: "number" },
  { key: "priceLabel", label: "Price", type: "text" },
  { key: "valueLabel", label: "Value", type: "text" },
  { key: "rewardIds", label: "Reward ids", type: "text", multi: true },
];

const SHOP_MONTHLY_COLS = [
  { key: "live", label: "Live", type: "check" },
  { key: "skuId", label: "SKU_ID", type: "text" },
  { key: "id", label: "Id", type: "text" },
  { key: "size", label: "Size", type: "text" },
  { key: "name", label: "Name", type: "text" },
  { key: "heroId", label: "Hero id", type: "text" },
  { key: "priceLabel", label: "Price", type: "text" },
  { key: "colorHex", label: "Color", type: "text" },
  { key: "nowCoins", label: "Now coins", type: "number" },
  { key: "nowGems", label: "Now gems", type: "number" },
  { key: "dailyCoins", label: "Daily coins", type: "number" },
  { key: "dailyGems", label: "Daily gems", type: "number" },
  { key: "dailySkillShards", label: "Daily shards", type: "number" },
  { key: "weeklyGems", label: "Weekly gems", type: "number" },
  { key: "extraText", label: "Extra text", type: "text" },
];

const SHOP_GEM_COLS = [
  { key: "live", label: "Live", type: "check" },
  { key: "skuId", label: "SKU_ID", type: "text" },
  { key: "id", label: "Id", type: "text" },
  { key: "amount", label: "Gems", type: "number" },
  { key: "priceLabel", label: "Price", type: "text" },
  { key: "tag", label: "Tag", type: "text" },
  { key: "firstX2", label: "First x2", type: "check" },
  { key: "extraPercent", label: "Extra %", type: "number" },
  { key: "best", label: "Best", type: "check" },
  { key: "iconScale", label: "Icon scale", type: "number" },
];

const SHOP_COIN_COLS = [
  { key: "live", label: "Live", type: "check" },
  { key: "skuId", label: "SKU_ID", type: "text" },
  { key: "id", label: "Id", type: "text" },
  { key: "amount", label: "Coins", type: "number" },
  { key: "priceLabel", label: "Price", type: "text" },
  { key: "tag", label: "Tag", type: "text" },
  { key: "firstX2", label: "First x2", type: "check" },
  { key: "extraPercent", label: "Extra %", type: "number" },
  { key: "best", label: "Best", type: "check" },
  { key: "iconScale", label: "Icon scale", type: "number" },
];

const SHOP_RES_COLS = [
  { key: "live", label: "Live", type: "check" },
  { key: "skuId", label: "SKU_ID", type: "text" },
  { key: "id", label: "Id", type: "text" },
  { key: "builder", label: "Builder", type: "check" },
  { key: "icon", label: "Icon", type: "number" },
  { key: "label", label: "Label", type: "text" },
  { key: "food", label: "Food", type: "number" },
  { key: "wood", label: "Wood", type: "number" },
  { key: "stone", label: "Stone", type: "number" },
  { key: "amount", label: "Amount", type: "number" },
  { key: "priceLabel", label: "Price", type: "text" },
  { key: "giftCoins", label: "Gift coins", type: "number" },
  { key: "giftGems", label: "Gift gems", type: "number" },
  { key: "firstX2", label: "First x2", type: "check" },
  { key: "tag", label: "Tag", type: "text" },
];

function renderShopDataTable(tbodyId, cols, rows) {
  const body = document.getElementById(tbodyId);
  if (!body) return;
  body.innerHTML = "";
  const list = rows?.length ? rows : [];
  list.forEach((row) => {
    const tr = document.createElement("tr");
    cols.forEach((col) => {
      const td = document.createElement("td");
      const cls = `shop-col-${col.key}`;
      let v = row[col.key];
      if (col.multi) v = (row.rewardIds || []).join(", ");
      if (col.type === "check") td.appendChild(shopMkCheck(v, cls));
      else if (col.type === "number") td.appendChild(shopMkNum(v, cls, 0));
      else td.appendChild(shopMkText(v, cls));
      tr.appendChild(td);
    });
    const rm = document.createElement("td");
    const del = document.createElement("button");
    del.type = "button";
    del.className = "btn-danger btn-sm";
    del.textContent = "×";
    del.addEventListener("click", () => {
      tr.remove();
      markUiDirty();
    });
    rm.appendChild(del);
    tr.appendChild(rm);
    const liveEl = tr.querySelector(".shop-col-live");
    const syncLiveRow = () => tr.classList.toggle("shop-row-off", liveEl && !liveEl.checked);
    syncLiveRow();
    if (liveEl) liveEl.addEventListener("change", () => { syncLiveRow(); markUiDirty(); });
    body.appendChild(tr);
  });
}

function collectShopDataTable(tbodyId, cols) {
  const rows = [];
  document.querySelectorAll(`#${tbodyId} tr`).forEach((tr) => {
    const o = {};
    cols.forEach((col) => {
      const el = tr.querySelector(`.shop-col-${col.key}`);
      if (!el) return;
      if (col.type === "check") o[col.key] = el.checked;
      else if (col.type === "number") o[col.key] = parseFloat(el.value) || 0;
      else if (col.multi) o.rewardIds = parseIdList(el.value);
      else o[col.key] = el.value?.trim() ?? "";
    });
    rows.push(o);
  });
  return rows;
}

function renderShopOfferSection(mountId, title, hint, tbodyId, cols, rows, addLabel, newRow) {
  const mount = document.getElementById(mountId);
  if (!mount) return;
  const head = cols.map((c) => `<th>${c.label}</th>`).join("");
  const hintBlock = hint ? `<p class="hint">${hint}</p>` : `<p class="hint">${SHOP_TABLE_HINT}</p>`;
  mount.innerHTML = `
    <h2>${title}</h2>
    ${hintBlock}
    <div class="table-wrap table-wrap-tall"><table class="data-table"><thead><tr>${head}<th title="Remove pack">×</th></tr></thead>
    <tbody id="${tbodyId}"></tbody></table></div>
    <button type="button" class="btn-secondary btn-sm" id="${tbodyId}-add">${addLabel}</button>`;
  renderShopDataTable(tbodyId, cols, rows);
  document.getElementById(`${tbodyId}-add`)?.addEventListener("click", () => {
    renderShopDataTable(tbodyId, cols, [...collectShopDataTable(tbodyId, cols), newRow()]);
    markUiDirty();
  });
}

function renderShopCatalogPackSection(mountId, prefix, shop) {
  const isHero = prefix === "hero";
  const b = (isHero ? shop.heroPacks : shop.skillPacks) || {};
  const entries = isHero ? shop.heroPackEntries : shop.skillPackEntries;
  const tbodyId = `shop-${prefix}-packs-tbody`;
  const mount = document.getElementById(mountId);
  if (!mount) return;
  mount.innerHTML = `
    <h2>${isHero ? "Hero" : "Skill"} packs</h2>
    <p class="hint">Owned ${prefix}s only in-game. Defaults apply when price/value overrides are blank. Hero/Skills <strong>Deals</strong> flag is separate — use <strong>Live</strong> here to turn a pack off in the shop.</p>
    <div class="signin-settings">
      <label>Default SKU_ID base <input type="text" id="shop-${prefix}-default-sku" spellcheck="false" value="${b.defaultSkuId || ""}" /></label>
      <label>Default price <input type="text" id="shop-${prefix}-price" value="${b.priceLabel || ""}" /></label>
      <label>Default value ribbon <input type="text" id="shop-${prefix}-value" value="${b.valueLabel || ""}" /></label>
      <label>Default reward ids <input type="text" id="shop-${prefix}-rewards" spellcheck="false" value="${(b.rewardIds || []).join(", ")}" placeholder="optional — Rewards tab" /></label>
    </div>
    <div class="table-wrap table-wrap-tall"><table class="data-table"><thead><tr>
      ${SHOP_CATALOG_PACK_COLS.map((c) => `<th>${c.label}</th>`).join("")}
      <th title="Remove pack">×</th>
    </tr></thead><tbody id="${tbodyId}"></tbody></table></div>
  <div class="shop-pack-actions">
    <button type="button" class="btn-secondary btn-sm" id="${tbodyId}-add">+ ${isHero ? "Hero" : "Skill"} pack</button>
    <button type="button" class="btn-secondary btn-sm" id="${tbodyId}-sync">Sync “Deals” ${prefix}s from catalog</button>
  </div>`;
  mount.querySelectorAll("input").forEach((el) => el.addEventListener("change", () => markUiDirty()));
  renderShopDataTable(tbodyId, SHOP_CATALOG_PACK_COLS, entries || []);

  const baseSku = () =>
    document.getElementById(`shop-${prefix}-default-sku`)?.value?.trim() ||
    (isHero ? "com.gods.deals.pack.hero" : "com.gods.deals.pack.skill");

  document.getElementById(`${tbodyId}-add`)?.addEventListener("click", () => {
    const rows = collectShopDataTable(tbodyId, SHOP_CATALOG_PACK_COLS);
    const n = rows.length + 1;
    rows.push({
      live: true,
      id: "",
      skuId: isHero ? `com.gods.deals.pack.hero.pack_${n}` : `com.gods.deals.pack.skill.pack_${n}`,
      priceLabel: "",
      valueLabel: "",
      rewardIds: [],
    });
    renderShopDataTable(tbodyId, SHOP_CATALOG_PACK_COLS, rows);
    markUiDirty();
  });

  document.getElementById(`${tbodyId}-sync`)?.addEventListener("click", () => {
    const catalog = isHero ? blueprint?.heroes : blueprint?.skills;
    const rows = collectShopDataTable(tbodyId, SHOP_CATALOG_PACK_COLS);
    const have = new Set(rows.map((r) => r.id));
    const base = baseSku();
    for (const e of catalog || []) {
      if (!e?.id || e.inDeals === false || have.has(e.id)) continue;
      rows.push({
        live: true,
        id: e.id,
        skuId: isHero ? defaultHeroPackSkuClient(e.id, base) : defaultSkillPackSkuClient(e.id, base),
        priceLabel: "",
        valueLabel: "",
        rewardIds: [],
      });
      have.add(e.id);
    }
    renderShopDataTable(tbodyId, SHOP_CATALOG_PACK_COLS, rows);
    markUiDirty();
  });
}

function renderShopPanel() {
  const shop = mergeShopClient(blueprint?.shop);
  if (!shop) {
    [
      "bundles",
      "growth",
      "monthly",
      "hero-packs",
      "skill-packs",
      "gems",
      "coins",
      "resources",
    ].forEach((id) => {
      const el = document.getElementById("shop-subtab-" + id);
      if (el) {
        el.innerHTML =
          "<p class='hint'>No <code>shop</code> section yet. Run <code>npm run ensure-shop</code> while a version is selected, then reload.</p>";
      }
    });
    return;
  }

  renderShopOfferSection(
    "shop-subtab-bundles",
    "Limited bundles",
    "Matches Deals &gt; Bundles. Payout rows can point at the Rewards catalog.",
    "shop-bundles-tbody",
    SHOP_BUNDLE_COLS,
    shop.bundles,
    "+ Bundle",
    () => ({
      skuId: "com.gods.deals.bundle.new",
      id: "new_bundle",
      live: true,
      name: "New bundle",
      kicker: "",
      heroId: "",
      priceLabel: "$0.99",
      valueLabel: "300% value",
      colorHex: "C2672C",
      edgeHex: "FFE3A8",
      periodDays: 7,
      periodOffset: 0,
      limit: 1,
      rewardIds: [],
    })
  );

  renderShopOfferSection(
    "shop-subtab-growth",
    "Growth packs",
    "Bought once when TH / player level unlocks.",
    "shop-growth-tbody",
    SHOP_GROWTH_COLS,
    shop.growth,
    "+ Growth pack",
    () => ({
      skuId: "com.gods.deals.growth.new",
      id: "new_growth",
      live: true,
      townHall: 0,
      playerLevel: 0,
      priceLabel: "$0.99",
      valueLabel: "500%",
      rewardIds: [],
    })
  );

  renderShopOfferSection(
    "shop-subtab-monthly",
    "Monthly cards",
    "30-day daily collect; instant grant fields are numeric (not reward ids).",
    "shop-monthly-tbody",
    SHOP_MONTHLY_COLS,
    shop.monthlyCards,
    "+ Monthly card",
    () => ({
      skuId: "com.gods.deals.card.new",
      id: "new_card",
      live: true,
      size: "Small",
      name: "Blessing",
      heroId: "",
      priceLabel: "$0.99",
      colorHex: "B4592A",
      nowCoins: 0,
      nowGems: 0,
      dailyCoins: 100,
      dailyGems: 0,
      dailySkillShards: 0,
      weeklyGems: 0,
      extraText: "",
    })
  );

  renderShopCatalogPackSection("shop-subtab-hero-packs", "hero", shop);
  renderShopCatalogPackSection("shop-subtab-skill-packs", "skill", shop);

  renderShopOfferSection(
    "shop-subtab-gems",
    "Gem packs (Store)",
    "Town HUD gem store — not the Deals daily gift.",
    "shop-gems-tbody",
    SHOP_GEM_COLS,
    shop.gemPacks,
    "+ Gem pack",
    () => ({
      skuId: "com.gods.store.gems.new",
      id: "g_new",
      live: true,
      amount: 60,
      priceLabel: "$0.99",
      tag: "",
      firstX2: true,
      extraPercent: 0,
      best: false,
      iconScale: 1,
    })
  );

  renderShopOfferSection(
    "shop-subtab-coins",
    "Coin packs (Store)",
    "",
    "shop-coins-tbody",
    SHOP_COIN_COLS,
    shop.coinPacks,
    "+ Coin pack",
    () => ({
      skuId: "com.gods.store.coins.new",
      id: "c_new",
      live: true,
      amount: 1000,
      priceLabel: "$0.99",
      tag: "",
      firstX2: true,
      extraPercent: 0,
      best: false,
      iconScale: 1,
    })
  );

  renderShopOfferSection(
    "shop-subtab-resources",
    "Resource packs (Deals Resources tab)",
    "",
    "shop-resources-tbody",
    SHOP_RES_COLS,
    shop.resourcePacks,
    "+ Resource pack",
    () => ({
      skuId: "com.gods.store.res.new",
      id: "r_new",
      live: true,
      builder: false,
      icon: 0,
      label: "Small",
      food: 0,
      wood: 0,
      stone: 0,
      amount: 0,
      priceLabel: "$0.99",
      giftCoins: 0,
      giftGems: 0,
      firstX2: false,
      tag: "",
    })
  );
}

function collectShopFromUI() {
  if (!document.getElementById("shop-bundles-tbody")) return mergeShopClient(blueprint?.shop);
  const heroPacks = {
    defaultSkuId: document.getElementById("shop-hero-default-sku")?.value?.trim() || "com.gods.deals.pack.hero",
    priceLabel: document.getElementById("shop-hero-price")?.value?.trim() || "$4.99",
    valueLabel: document.getElementById("shop-hero-value")?.value?.trim() || "400% value",
    rewardIds: parseIdList(document.getElementById("shop-hero-rewards")?.value),
  };
  const skillPacks = {
    defaultSkuId: document.getElementById("shop-skill-default-sku")?.value?.trim() || "com.gods.deals.pack.skill",
    priceLabel: document.getElementById("shop-skill-price")?.value?.trim() || "$2.99",
    valueLabel: document.getElementById("shop-skill-value")?.value?.trim() || "350% value",
    rewardIds: parseIdList(document.getElementById("shop-skill-rewards")?.value),
  };
  return {
    bundles: collectShopDataTable("shop-bundles-tbody", SHOP_BUNDLE_COLS),
    growth: collectShopDataTable("shop-growth-tbody", SHOP_GROWTH_COLS),
    monthlyCards: collectShopDataTable("shop-monthly-tbody", SHOP_MONTHLY_COLS),
    heroPacks,
    skillPacks,
    heroPackEntries: collectShopDataTable("shop-hero-packs-tbody", SHOP_CATALOG_PACK_COLS),
    skillPackEntries: collectShopDataTable("shop-skill-packs-tbody", SHOP_CATALOG_PACK_COLS),
    gemPacks: collectShopDataTable("shop-gems-tbody", SHOP_GEM_COLS),
    coinPacks: collectShopDataTable("shop-coins-tbody", SHOP_COIN_COLS),
    resourcePacks: collectShopDataTable("shop-resources-tbody", SHOP_RES_COLS),
  };
}

function validateShopFromUI(shop, heroes, skills, rewardCatalog) {
  if (!shop || !Array.isArray(shop.bundles)) return "Shop: run npm run ensure-shop (missing shop section).";
  const rewardIds = new Set((rewardCatalog || []).map((r) => r.id));
  const heroIds = new Set((heroes || []).map((h) => h.id));
  const skillIds = new Set((skills || []).map((s) => s.id));
  const checkList = (label, list, needsRewards) => {
    const seen = new Set();
    for (const o of list || []) {
      if (!o.skuId?.trim()) return `Shop: ${label} '${o.id || "?"}' needs SKU_ID.`;
      if (!o.id?.trim()) return `Shop: ${label} row missing id.`;
      if (seen.has(o.id)) return `Shop: ${label} duplicate id '${o.id}'.`;
      seen.add(o.id);
      if (needsRewards && o.rewardIds?.length) {
        for (const rid of o.rewardIds) {
          if (!rewardIds.has(rid)) return `Shop: ${label} '${o.id}' unknown reward '${rid}'.`;
        }
      }
    }
    return null;
  };
  let err =
    checkList("Bundles", shop.bundles, true) ||
    checkList("Growth", shop.growth, true) ||
    checkList("Monthly cards", shop.monthlyCards, false) ||
    checkList("Gem packs", shop.gemPacks, false) ||
    checkList("Coin packs", shop.coinPacks, false) ||
    checkList("Resource packs", shop.resourcePacks, false) ||
    checkList("Hero packs", shop.heroPackEntries, true) ||
    checkList("Skill packs", shop.skillPackEntries, true);
  if (err) return err;
  for (const b of shop.bundles) {
    if (b.heroId && !heroIds.has(b.heroId)) return `Shop: bundle '${b.id}' unknown hero '${b.heroId}'.`;
  }
  for (const c of shop.monthlyCards) {
    if (c.heroId && !heroIds.has(c.heroId)) return `Shop: monthly card '${c.id}' unknown hero '${c.heroId}'.`;
  }
  if (!shop.heroPacks?.defaultSkuId?.trim()) return "Shop: Hero packs need default SKU_ID base.";
  if (!shop.skillPacks?.defaultSkuId?.trim()) return "Shop: Skill packs need default SKU_ID base.";
  for (const rid of shop.heroPacks.rewardIds || []) {
    if (!rewardIds.has(rid)) return `Shop: hero pack unknown reward '${rid}'.`;
  }
  for (const rid of shop.skillPacks.rewardIds || []) {
    if (!rewardIds.has(rid)) return `Shop: skill pack unknown reward '${rid}'.`;
  }
  for (const e of shop.heroPackEntries || []) {
    if (!heroIds.has(e.id)) return `Shop: hero pack unknown hero id '${e.id}'.`;
  }
  for (const e of shop.skillPackEntries || []) {
    if (!skillIds.has(e.id)) return `Shop: skill pack unknown skill id '${e.id}'.`;
  }
  return null;
}

document.querySelectorAll("#tab-hero-skills .subtab-btn").forEach((btn) => {
  btn.addEventListener("click", () => activateSubtab(btn.dataset.subtab));
});

document.querySelectorAll("#tab-quests [data-quest-subtab]").forEach((btn) => {
  btn.addEventListener("click", () => activateQuestSubtab(btn.dataset.questSubtab));
});

document.querySelectorAll("#tab-events [data-events-subtab]").forEach((btn) => {
  btn.addEventListener("click", () => activateEventsSubtab(btn.dataset.eventsSubtab));
});

document.querySelectorAll("#tab-shop [data-shop-subtab]").forEach((btn) => {
  btn.addEventListener("click", () => activateShopSubtab(btn.dataset.shopSubtab));
});

document.querySelectorAll(".tab-btn").forEach((btn) => {
  btn.addEventListener("click", () => {
    document.querySelectorAll(".tab-btn").forEach((b) => b.classList.remove("active"));
    document.querySelectorAll(".tab-panel").forEach((p) => p.classList.remove("active"));
    btn.classList.add("active");
    document.getElementById("tab-" + btn.dataset.tab).classList.add("active");
    if (btn.dataset.tab === "calendar") {
      const existing = collectSignInDayIds();
      renderSignInCalendar(existing.length ? existing : undefined);
    }
    if (btn.dataset.tab === "tutorial") renderOnboardingPanel();
    if (btn.dataset.tab === "events") renderEventsPanel();
    if (btn.dataset.tab === "shop") renderShopPanel();
    if (btn.dataset.tab === "liveops") renderLiveOpsPanel();
    if (btn.dataset.tab === "admin-users") renderAdminUsersPanel();
  });
});

const logoutBtn = document.getElementById("logout-btn");
if (logoutBtn) {
  logoutBtn.addEventListener("click", async () => {
    try {
      await api("POST", "/auth/logout");
    } catch {
      /* still redirect */
    }
    window.location.href = "/login.html";
  });
}

document.querySelectorAll("#tab-liveops [data-liveops-subtab]").forEach((btn) => {
  btn.addEventListener("click", () => activateLiveOpsSubtab(btn.dataset.liveopsSubtab));
});

(async function init() {
  try {
    await ensureAuthenticated();
    const data = await fetchVersionCatalog();
    liveMeta = data.live;
    activeProduction = data.activeProduction || "";
    await refreshVersions();
    await loadBlueprint();
    if (versionsList.length === 0) {
      showStatus(
        `No versions in ${currentEnvironment} yet. Type a name (e.g. dev_1.0 or prod_5.4) and click Create version.`,
        false
      );
    }
  } catch (e) {
    showStatus(e.message, true);
  }
})();