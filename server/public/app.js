"use strict";

let blueprint = null;
let currentEnvironment = "Development";
let currentVersion = "";
let versionsList = [];
let liveMeta = { version: 0, schemaVersion: 0 };
let activeProduction = "";
let uiDirty = false;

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
    headers: body ? { "Content-Type": "application/json" } : undefined,
    body: body ? JSON.stringify(body) : undefined,
  });
  const data = await res.json().catch(() => ({}));
  if (!res.ok) {
    const detail = Array.isArray(data.details) ? ": " + data.details.join("; ") : "";
    throw new Error((data.error || `HTTP ${res.status}`) + detail);
  }
  return data;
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
    thirdHeroId: "Agni",
    level0Coins: 500,
    level0XpPerHero: 100,
    level0MaxRounds: 50,
    level0EnemyPower: 0.5,
    level0EnemyHpHalf: true,
    level0EnemyIds: ["Kubera", "Kamadeva"],
  };
}

function renderOnboardingPanel() {
  const ob = { ...defaultOnboardingConfig(), ...(blueprint?.onboarding || {}) };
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
}

function collectOnboardingFromUI() {
  const enemyRaw = document.getElementById("onboarding-level0-enemies").value;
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
  for (const id of ob.level0EnemyIds) {
    if (!heroIds.has(id)) return `Tutorial: Level 0 enemy "${id}" is not in the hero roster.`;
  }
  if (ob.level0MaxRounds < 1) return "Tutorial: Level 0 max rounds must be >= 1.";
  if (ob.level0EnemyPower <= 0) return "Tutorial: Level 0 enemy power must be > 0.";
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
    monthHeroStartId: "Parvati",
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
  });
});

(async function init() {
  try {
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