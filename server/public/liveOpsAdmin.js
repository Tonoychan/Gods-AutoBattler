"use strict";

function mergeLiveOpsClient(bp) {
  if (!bp?.gacha) return null;
  return {
    gacha: bp.gacha,
    campaign: bp.campaign,
    townFeatures: bp.townFeatures,
    townSystems: bp.townSystems,
    gameRules: bp.gameRules,
    progression: bp.progression,
    mail: bp.mail,
    strings: bp.strings,
  };
}

/** Live ops > Game rules: [key, title, note, fields]; a field is [name, label, value built into the server and the game]. true / false = a switch. */
const GAME_RULES = [
  ["purchases", "Store purchases", "No real money yet: in the game a purchase goes through the store's test mode (or is simply given where there is no store) and the server pays it. On for testers; turn it off before the public launch (Docs/ServerRewards.md).", [
    ["mock", "Mock purchases allowed", true],
  ]],
  ["campaign", "Campaign XP", "XP each hero in the team gets for a campaign win, the same on every stage. A loss gives half. (Level 10 takes 1,350 XP.)", [
    ["winXp", "XP per hero for a win", 60],
  ]],
  ["mainQuest", "Next goal", "The goal under the player's face in the Town. A player may finish the current one at once for gems: this price for a whole goal, less for the part already done (at least 5).", [
    ["skipGems", "Gems to finish a whole goal", 50],
  ]],
  ["ads", "Rewarded ads", "Store > Free: a player watches a short video for coins, gems or 3 shards of a random live hero, a few times a day each (days by the player's clock). Test mode: no ad network keys yet, so the game shows a pretend video. Off: the Free tab says paused and the server pays nothing.", [
    ["rewarded", "Free videos on", true],
    ["coins", "Coins per video", 1000],
    ["coinsPerDay", "Coin videos a day", 5],
    ["gems", "Gems per video", 10],
    ["gemsPerDay", "Gem videos a day", 3],
    ["shards", "Hero shards per video", 3],
    ["shardsPerDay", "Shard videos a day", 3],
  ]],
  ["depots", "Depot raids", "Coin, Food, Wood and Stone Points count together, only a win uses one. Days start at 00:00 UTC. Beasts have no limit.", [
    ["limitOn", "Daily limit on", true],
    ["raidsPerDay", "Won raids a day", 9],
  ]],
  ["caravans", "Caravans", "After a won depot raid a caravan brings part of the loot once more. Others can raid it, a squad can guard it. Off: no new ones set off, those on their way still arrive.", [
    ["live", "On", true],
    ["loadPercent", "Load, % of the loot", 30],
    ["minMinutes", "Shortest walk, minutes", 5],
    ["maxMinutes", "Longest walk, minutes", 15],
    ["honorUnguarded", "Honor for one without a guard", 5],
    ["honorGuarded", "Honor for beating a guard (+1 for each 1,000 of its power)", 10],
    ["bots", "Bots take part (development server only)", true],
    ["botCaravans", "Bot caravans on the map", 4],
    ["botRaidPercent", "Chance that a bot raids a player's caravan, %", 35],
  ]],
  ["allianceResearch", "Alliance research", "Paid with coins. Level 3 costs three times the coins per level.", [
    ["limitOn", "Daily limit on", true],
    ["coinsPerDay", "Coins a player can give a day", 20000],
    ["coinsPerLevel", "Coins per level", 20000],
    ["coinsPerAllianceCoin", "Coins for one alliance coin back", 100],
  ]],
  ["analytics", "Analytics", "What is logged (Docs/Analytics.md): the server event log (admin Analytics page) and the game's Firebase events. All on by default; switch a category off to stop it at once.", [
    ["on", "Analytics on (all categories)", true],
    ["currency", "Coins and gems earned / spent", true],
    ["resources", "Food, wood and stone earned / spent", true],
    ["shards", "Hero and skill shards", true],
    ["unlocks", "New heroes and skills", true],
    ["activity", "Activities (builds, research, summons, Arena...)", true],
    ["world", "World Map (fights, rallies, scouting)", true],
    ["rewards", "Event rewards and reward popups", true],
    ["achievements", "Quests, goals, chapters, feature claims", true],
    ["lineup", "Lineup changes", true],
    ["levels", "Campaign levels (start / end)", true],
    ["screens", "Screens and scenes opened (game only)", true],
    ["purchases", "Store purchases", true],
    ["ads", "Rewarded ads", true],
  ]],
  ["battleCountdown", "Countdown before a fight", "3, 2, 1, Fight! A tap skips it.", [
    ["live", "On", true],
    ["secondsPerNumber", "Seconds per number", 0.8],
  ]],
];

function renderLoGameRules(rules) {
  const el = document.getElementById("liveops-subtab-rules");
  el.innerHTML = `
    <h2>Game rules</h2>
    <p class="hint">Switches and numbers of single features. 0 or empty uses the built-in number: use the switch to turn something off. The world server follows a saved version at once, the game when it loads it. Events (Kubera's Wheel, Treasure Hunt...) are on Events &gt; Schedule.</p>
    <div class="signin-settings">${GAME_RULES.map(([key, title, note, fields]) => `
      <details open><summary>${title}</summary>
        <p class="hint">${note}</p>
        ${fields.map(([name, label, builtIn]) => {
          const id = `lo-rule-${key}-${name}`, v = rules?.[key]?.[name] ?? builtIn;
          return typeof builtIn === "boolean"
            ? `<label class="tutorial-toggle" style="display:flex;gap:0.5rem;align-items:center"><input type="checkbox" style="width:auto" id="${id}" ${v ? "checked" : ""} /> ${label}</label>`
            : `<label>${label} <input type="number" step="any" min="0" id="${id}" value="${Number(v)}" /></label>`;
        }).join("")}
      </details>`).join("")}
    </div>`;
  el.querySelectorAll("input").forEach((i) => i.addEventListener("change", () => markUiDirty()));
}

function collectLoGameRules() {
  const out = { ...(blueprint?.gameRules || {}) };   // keeps what the form doesn't show
  for (const [key, , , fields] of GAME_RULES) {
    out[key] = { ...(out[key] || {}) };
    for (const [name, , builtIn] of fields) {
      const id = `lo-rule-${key}-${name}`;
      out[key][name] = typeof builtIn === "boolean" ? loCheck(id, builtIn) : loNum(id, 0) || builtIn;
    }
  }
  return out;
}

function loNum(id, fallback) {
  const el = document.getElementById(id);
  if (!el) return fallback;
  const n = parseFloat(el.value);
  return Number.isFinite(n) ? n : fallback;
}

function loCheck(id, fallback = true) {
  const el = document.getElementById(id);
  return el ? el.checked : fallback;
}

function loText(id, fallback = "") {
  const el = document.getElementById(id);
  return el ? el.value.trim() : fallback;
}

function renderLiveOpsPanel() {
  const lo = mergeLiveOpsClient(blueprint);
  const mounts = ["gacha", "campaign", "features", "systems", "rules", "progression", "mail", "strings"];
  if (!lo) {
    mounts.forEach((id) => {
      const el = document.getElementById("liveops-subtab-" + id);
      if (el) el.innerHTML = "<p class='hint'>Run <code>npm run ensure-liveops</code> then reload.</p>";
    });
    return;
  }

  const g = lo.gacha;
  document.getElementById("liveops-subtab-gacha").innerHTML = `
    <h2>Gacha / Summon</h2>
    <p class="hint">Pool membership still follows hero/skill <strong>inSummonPool</strong>. <strong>Allow summon</strong> is on Feature flags.</p>
    <div class="signin-settings">
      <label class="tutorial-toggle"><input type="checkbox" id="lo-gacha-live" ${g.live !== false ? "checked" : ""} /> Live</label>
      <label>Display name <input type="text" id="lo-gacha-name" value="${g.displayName || ""}" /></label>
      <label>Hero weight <input type="number" id="lo-gacha-hw" min="0" step="0.1" value="${g.heroWeight ?? 1}" /></label>
      <label>Skill weight <input type="number" id="lo-gacha-sw" min="0" step="0.1" value="${g.skillWeight ?? 4}" /></label>
      <label>Hero shard weight <input type="number" id="lo-gacha-hsw" min="0" step="0.1" value="${g.heroShardWeight ?? 45}" /></label>
      <label>Skill shard weight <input type="number" id="lo-gacha-ssw" min="0" step="0.1" value="${g.skillShardWeight ?? 50}" /></label>
      <label>Shards min / max <input type="number" id="lo-gacha-smin" min="1" value="${g.shardsMin ?? 1}" />
        <input type="number" id="lo-gacha-smax" min="1" value="${g.shardsMax ?? 3}" /></label>
      <label>Summon cost (Shrine L1) <input type="number" id="lo-gacha-cost1" min="1" value="${g.summonCostAtShrineLevel1 ?? 200}" /></label>
      <label>Cost drop per 2 shrine levels <input type="number" id="lo-gacha-costdrop" min="0" value="${g.summonCostDropPerTwoShrineLevels ?? 5}" /></label>
    </div>`;

  const c = lo.campaign;
  document.getElementById("liveops-subtab-campaign").innerHTML = `
    <h2>Campaign</h2>
    <p class="hint">Enemy layouts stay in Unity Level Editor; overrides add optional reward catalog ids per level id.</p>
    <div class="signin-settings">
      <label class="tutorial-toggle"><input type="checkbox" id="lo-camp-live" ${c.live !== false ? "checked" : ""} /> Live</label>
      <label>Levels per area <input type="number" id="lo-camp-lpa" min="1" value="${c.levelsPerArea ?? 10}" /></label>
      <label>Gems first clear (normal) <input type="number" id="lo-camp-g1" min="0" value="${c.levelFirstClearGems ?? 5}" /></label>
      <label>Boss gems base / per area <input type="number" id="lo-camp-gb" min="0" value="${c.chapterBossGemBase ?? 10}" />
        <input type="number" id="lo-camp-gba" min="0" value="${c.chapterBossGemPerArea ?? 5}" /></label>
    </div>
    <h3>Level reward overrides</h3>
    <div class="table-wrap"><table class="data-table"><thead><tr><th>Level id</th><th>Live</th><th>Reward ids</th><th></th></tr></thead>
    <tbody id="lo-camp-overrides"></tbody></table></div>
    <button type="button" class="btn-secondary btn-sm" id="lo-camp-add">+ Override</button>`;

  renderLoCampOverrides(c.levelOverrides || []);
  document.getElementById("lo-camp-add")?.addEventListener("click", () => {
    renderLoCampOverrides([...collectLoCampOverrides(), { levelId: "", live: true, rewardIds: [] }]);
    markUiDirty();
  });

  const tf = lo.townFeatures?.features || [];
  document.getElementById("liveops-subtab-features").innerHTML = `
    <h2>Town feature gates</h2>
    <p class="hint">Town Hall level to unlock each feature, or Stage = campaign levels cleared (10 = 1-10, 11 = 2-1; 0 = use Town Hall). Arena/PvP TH also mirrored on Events tab for client wiring.</p>
    <div class="table-wrap table-wrap-tall"><table class="data-table"><thead><tr>
      <th>Live</th><th>Id</th><th>Display name</th><th>TH</th><th>Stage</th><th>Built</th><th>Description</th>
    </tr></thead><tbody id="lo-tf-body"></tbody></table></div>`;
  const tfBody = document.getElementById("lo-tf-body");
  tfBody.innerHTML = "";
  tf.forEach((f) => {
    const tr = document.createElement("tr");
    tr.innerHTML = `
      <td><input type="checkbox" class="lo-tf-live" ${f.live !== false ? "checked" : ""} /></td>
      <td class="lo-tf-id">${f.id}</td>
      <td><input type="text" class="lo-tf-name" value="${f.displayName || ""}" /></td>
      <td><input type="number" class="lo-tf-th" min="1" value="${f.townHall ?? 1}" /></td>
      <td><input type="number" class="lo-tf-stage" min="0" value="${f.stage ?? 0}" /></td>
      <td><input type="checkbox" class="lo-tf-built" ${f.built !== false ? "checked" : ""} /></td>
      <td><input type="text" class="lo-tf-desc" value="${f.description || ""}" /></td>`;
    tr.querySelectorAll("input").forEach((el) => el.addEventListener("change", () => markUiDirty()));
    tfBody.appendChild(tr);
  });

  const ts = lo.townSystems;
  document.getElementById("liveops-subtab-systems").innerHTML = `
    <h2>Town systems</h2>
    <p class="hint">0 or empty uses the built-in number. Bonuses are shares: 0.15 = 15%. Opening a building is on Town features.</p>
    <div class="signin-settings" id="lo-systems-mount"></div>`;
  const sm = document.getElementById("lo-systems-mount");
  const blocks = [
    ["coinMine", "Coin Mine", [
      ["rateBasePerHour", "number", ts.coinMine?.rateBasePerHour],
      ["ratePerLevel", "number", ts.coinMine?.ratePerLevel],
    ]],
    ["gurukul", "Gurukul", [
      ["foodPerHour", "number", ts.gurukul?.foodPerHour],
      ["xpPerHour", "number", ts.gurukul?.xpPerHour],
      ["maxSlots", "number", ts.gurukul?.maxSlots],
      ["bonusPercentPerLevel", "number", ts.gurukul?.bonusPercentPerLevel],
    ]],
    ["kuberaMarket", "Kubera Market", [
      ["tradeBackPercentAtLevel1", "number", ts.kuberaMarket?.tradeBackPercentAtLevel1],
      ["tradeBackPercentAtMaxLevel", "number", ts.kuberaMarket?.tradeBackPercentAtMaxLevel],
      ["dailyLimitAtLevel1", "number", ts.kuberaMarket?.dailyLimitAtLevel1],
      ["dailyLimitAtMaxLevel", "number", ts.kuberaMarket?.dailyLimitAtMaxLevel],
    ]],
    ["yagna", "Yagna Altar", [
      ["baseDurationMinutes", "number", ts.yagna?.baseDurationMinutes],
      ["durationMinutesPerLevel", "number", ts.yagna?.durationMinutesPerLevel],
      ["foodWoodCostPerLevel", "number", ts.yagna?.foodWoodCostPerLevel],
      ["stoneCostFactor", "number", ts.yagna?.stoneCostFactor],
      ["strengthPercentPerLevel", "number", ts.yagna?.strengthPercentPerLevel],
      ["builderReduction", "number", ts.yagna?.builderReduction],
      ["scholarReduction", "number", ts.yagna?.scholarReduction],
      ["harvestBonus", "number", ts.yagna?.harvestBonus],
      ["fortuneBonus", "number", ts.yagna?.fortuneBonus],
      ["teacherBonus", "number", ts.yagna?.teacherBonus],
    ]],
    ["tirtha", "Tirtha Hall", [
      ["offersPerDayAtLevel1", "number", ts.tirtha?.offersPerDayAtLevel1],
    ]],
  ];
  sm.innerHTML = blocks
    .map(
      ([key, title, fields]) => `
    <details open><summary>${title}</summary>
      ${fields
        .map(([fname, typ, val]) => {
          const id = `lo-sys-${key}-${fname}`;
          if (typ === "checkbox") {
            return `<label class="tutorial-toggle"><input type="checkbox" id="${id}" ${val !== false ? "checked" : ""} /> ${fname}</label>`;
          }
          return `<label>${fname} <input type="number" step="any" min="0" id="${id}" value="${val ?? 0}" /></label>`;
        })
        .join("")}
    </details>`
    )
    .join("");
  sm.querySelectorAll("input").forEach((el) => el.addEventListener("change", () => markUiDirty()));

  renderLoGameRules(lo.gameRules);

  const p = lo.progression;
  document.getElementById("liveops-subtab-progression").innerHTML = `
    <h2>Progression</h2>
    <div class="signin-settings">
      <label>Shards to unlock hero/skill <input type="number" id="lo-prog-shards" min="1" value="${p.shardsPerUnit ?? 10}" /></label>
      <label>Coins per gem (refill) <input type="number" id="lo-prog-cpg" min="1" value="${p.coinsPerGem ?? 500}" /></label>
    </div>`;

  document.getElementById("liveops-subtab-mail").innerHTML = `
    <h2>Mail templates</h2>
    <p class="hint">Attach rewards via catalog ids. Client wiring for each template id is incremental.</p>
    <div class="table-wrap"><table class="data-table"><thead><tr>
      <th>Live</th><th>Id</th><th>Title</th><th>Body</th><th>Reward ids</th><th></th>
    </tr></thead><tbody id="lo-mail-body"></tbody></table></div>
    <button type="button" class="btn-secondary btn-sm" id="lo-mail-add">+ Template</button>`;
  renderLoMail(lo.mail?.templates || []);
  document.getElementById("lo-mail-add")?.addEventListener("click", () => {
    renderLoMail([...collectLoMail(), { id: "new_mail", live: true, title: "", body: "", rewardIds: [] }]);
    markUiDirty();
  });

  document.getElementById("liveops-subtab-strings").innerHTML = `
    <h2>UI strings</h2>
    <div class="table-wrap"><table class="data-table"><thead><tr><th>Key</th><th>Value</th><th></th></tr></thead>
    <tbody id="lo-strings-body"></tbody></table></div>
    <button type="button" class="btn-secondary btn-sm" id="lo-strings-add">+ String</button>`;
  renderLoStrings(lo.strings?.entries || []);
  document.getElementById("lo-strings-add")?.addEventListener("click", () => {
    renderLoStrings([...collectLoStrings(), { key: "", value: "" }]);
    markUiDirty();
  });

  document.querySelectorAll("#tab-liveops input, #tab-liveops textarea").forEach((el) => {
    if (!el.onchange) el.addEventListener("change", () => markUiDirty());
  });
}

function renderLoCampOverrides(rows) {
  const body = document.getElementById("lo-camp-overrides");
  if (!body) return;
  body.innerHTML = "";
  rows.forEach((row) => {
    const tr = document.createElement("tr");
    tr.innerHTML = `
      <td><input type="text" class="lo-camp-id" value="${row.levelId || ""}" placeholder="ch1_01" /></td>
      <td><input type="checkbox" class="lo-camp-live" ${row.live !== false ? "checked" : ""} /></td>
      <td><input type="text" class="lo-camp-rewards" value="${(row.rewardIds || []).join(", ")}" /></td>
      <td><button type="button" class="btn-danger btn-sm lo-camp-del">×</button></td>`;
    tr.querySelector(".lo-camp-del").addEventListener("click", () => { tr.remove(); markUiDirty(); });
    tr.querySelectorAll("input").forEach((el) => el.addEventListener("change", () => markUiDirty()));
    body.appendChild(tr);
  });
}

function collectLoCampOverrides() {
  const rows = [];
  document.querySelectorAll("#lo-camp-overrides tr").forEach((tr) => {
    rows.push({
      levelId: tr.querySelector(".lo-camp-id")?.value?.trim() || "",
      live: tr.querySelector(".lo-camp-live")?.checked !== false,
      rewardIds: parseIdList(tr.querySelector(".lo-camp-rewards")?.value),
    });
  });
  return rows.filter((r) => r.levelId);
}

function renderLoMail(templates) {
  const body = document.getElementById("lo-mail-body");
  if (!body) return;
  body.innerHTML = "";
  templates.forEach((t) => {
    const tr = document.createElement("tr");
    tr.innerHTML = `
      <td><input type="checkbox" class="lo-mail-live" ${t.live !== false ? "checked" : ""} /></td>
      <td><input type="text" class="lo-mail-id" value="${t.id || ""}" /></td>
      <td><input type="text" class="lo-mail-title" value="${t.title || ""}" /></td>
      <td><input type="text" class="lo-mail-body-t" value="${t.body || ""}" /></td>
      <td><input type="text" class="lo-mail-rewards" value="${(t.rewardIds || []).join(", ")}" /></td>
      <td><button type="button" class="btn-danger btn-sm lo-mail-del">×</button></td>`;
    tr.querySelector(".lo-mail-del").addEventListener("click", () => { tr.remove(); markUiDirty(); });
    tr.querySelectorAll("input").forEach((el) => el.addEventListener("change", () => markUiDirty()));
    body.appendChild(tr);
  });
}

function collectLoMail() {
  const rows = [];
  document.querySelectorAll("#lo-mail-body tr").forEach((tr) => {
    const id = tr.querySelector(".lo-mail-id")?.value?.trim();
    if (!id) return;
    rows.push({
      live: tr.querySelector(".lo-mail-live")?.checked !== false,
      id,
      title: tr.querySelector(".lo-mail-title")?.value?.trim() || "",
      body: tr.querySelector(".lo-mail-body-t")?.value?.trim() || "",
      rewardIds: parseIdList(tr.querySelector(".lo-mail-rewards")?.value),
    });
  });
  return rows;
}

function renderLoStrings(entries) {
  const body = document.getElementById("lo-strings-body");
  if (!body) return;
  body.innerHTML = "";
  entries.forEach((e) => {
    const tr = document.createElement("tr");
    tr.innerHTML = `
      <td><input type="text" class="lo-str-key" value="${e.key || ""}" /></td>
      <td><input type="text" class="lo-str-val" value="${e.value || ""}" /></td>
      <td><button type="button" class="btn-danger btn-sm lo-str-del">×</button></td>`;
    tr.querySelector(".lo-str-del").addEventListener("click", () => { tr.remove(); markUiDirty(); });
    tr.querySelectorAll("input").forEach((el) => el.addEventListener("change", () => markUiDirty()));
    body.appendChild(tr);
  });
}

function collectLoStrings() {
  const rows = [];
  document.querySelectorAll("#lo-strings-body tr").forEach((tr) => {
    const key = tr.querySelector(".lo-str-key")?.value?.trim();
    if (!key) return;
    rows.push({ key, value: tr.querySelector(".lo-str-val")?.value ?? "" });
  });
  return rows;
}

function collectLoTownSystems() {
  const readBlock = (key, fields) => {
    const o = { ...(blueprint?.townSystems?.[key] || {}) };   // keeps what the form doesn't show
    fields.forEach((fname) => {
      const id = `lo-sys-${key}-${fname}`;
      const el = document.getElementById(id);
      if (!el) return;
      o[fname] = parseFloat(el.value) || 0;
    });
    return o;
  };
  return {
    coinMine: readBlock("coinMine", ["rateBasePerHour", "ratePerLevel"]),
    gurukul: readBlock("gurukul", ["foodPerHour", "xpPerHour", "maxSlots", "bonusPercentPerLevel"]),
    kuberaMarket: readBlock("kuberaMarket", [
      "tradeBackPercentAtLevel1",
      "tradeBackPercentAtMaxLevel",
      "dailyLimitAtLevel1",
      "dailyLimitAtMaxLevel",
    ]),
    yagna: readBlock("yagna", [
      "baseDurationMinutes",
      "durationMinutesPerLevel",
      "foodWoodCostPerLevel",
      "stoneCostFactor",
      "strengthPercentPerLevel",
      "builderReduction",
      "scholarReduction",
      "harvestBonus",
      "fortuneBonus",
      "teacherBonus",
    ]),
    tirtha: readBlock("tirtha", ["offersPerDayAtLevel1"]),
  };
}

function collectLiveOpsFromUI() {
  if (!document.getElementById("lo-gacha-live")) return mergeLiveOpsClient(blueprint);
  const features = [];
  document.querySelectorAll("#lo-tf-body tr").forEach((tr) => {
    features.push({
      id: tr.querySelector(".lo-tf-id")?.textContent?.trim(),
      live: tr.querySelector(".lo-tf-live")?.checked !== false,
      displayName: tr.querySelector(".lo-tf-name")?.value?.trim() || "",
      townHall: parseInt(tr.querySelector(".lo-tf-th")?.value, 10) || 1,
      stage: parseInt(tr.querySelector(".lo-tf-stage")?.value, 10) || 0,
      built: tr.querySelector(".lo-tf-built")?.checked !== false,
      description: tr.querySelector(".lo-tf-desc")?.value?.trim() || "",
    });
  });
  return {
    gacha: {
      live: loCheck("lo-gacha-live"),
      displayName: loText("lo-gacha-name", "Divine Summon"),
      heroWeight: loNum("lo-gacha-hw", 1),
      skillWeight: loNum("lo-gacha-sw", 4),
      heroShardWeight: loNum("lo-gacha-hsw", 45),
      skillShardWeight: loNum("lo-gacha-ssw", 50),
      shardsMin: loNum("lo-gacha-smin", 1),
      shardsMax: loNum("lo-gacha-smax", 3),
      summonCostAtShrineLevel1: loNum("lo-gacha-cost1", 200),
      summonCostDropPerTwoShrineLevels: loNum("lo-gacha-costdrop", 5),
    },
    campaign: {
      live: loCheck("lo-camp-live"),
      levelsPerArea: loNum("lo-camp-lpa", 10),
      levelFirstClearGems: loNum("lo-camp-g1", 5),
      chapterBossGemBase: loNum("lo-camp-gb", 10),
      chapterBossGemPerArea: loNum("lo-camp-gba", 5),
      levelOverrides: collectLoCampOverrides(),
    },
    townFeatures: { features },
    townSystems: collectLoTownSystems(),
    gameRules: collectLoGameRules(),
    progression: {
      shardsPerUnit: loNum("lo-prog-shards", 10),
      coinsPerGem: loNum("lo-prog-cpg", 500),
      starUpUsesRarityTable: true,
    },
    mail: { templates: collectLoMail() },
    strings: { entries: collectLoStrings() },
  };
}

function validateLiveOpsFromUI(lo, rewardCatalog) {
  if (!lo?.gacha) return "Live ops: run npm run ensure-liveops.";
  const walk = lo.gameRules?.caravans;
  if (walk && walk.minMinutes > walk.maxMinutes) return "Caravans: the shortest walk cannot be longer than the longest.";
  const rewardIds = new Set((rewardCatalog || []).map((r) => r.id));
  if (lo.gacha.shardsMin > lo.gacha.shardsMax) return "Gacha: shards min cannot exceed max.";
  for (const row of lo.campaign.levelOverrides || []) {
    for (const rid of row.rewardIds || []) {
      if (!rewardIds.has(rid)) return `Campaign override '${row.levelId}': unknown reward '${rid}'.`;
    }
  }
  for (const t of lo.mail.templates || []) {
    for (const rid of t.rewardIds || []) {
      if (!rewardIds.has(rid)) return `Mail '${t.id}': unknown reward '${rid}'.`;
    }
  }
  const skeys = new Set();
  for (const e of lo.strings.entries || []) {
    if (skeys.has(e.key)) return `Strings: duplicate key '${e.key}'.`;
    skeys.add(e.key);
  }
  return null;
}

function activateLiveOpsSubtab(name) {
  const root = document.getElementById("tab-liveops");
  if (!root) return;
  root.querySelectorAll("[data-liveops-subtab]").forEach((b) =>
    b.classList.toggle("active", b.dataset.liveopsSubtab === name)
  );
  root
    .querySelectorAll(
      "#liveops-subtab-gacha, #liveops-subtab-campaign, #liveops-subtab-features, #liveops-subtab-systems, #liveops-subtab-rules, #liveops-subtab-progression, #liveops-subtab-mail, #liveops-subtab-strings"
    )
    .forEach((p) => p.classList.remove("active"));
  document.getElementById("liveops-subtab-" + name)?.classList.add("active");
}