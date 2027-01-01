"use strict";

const { validateTownBuildings } = require("./townBuildings");

// Server Driven Data blueprint validation (extend as new sections are added).

/** Everyone who can fight: heroes, campaign enemies and beasts (the export the world server uses). */
function fighterIds() {
  const file = require("path").join(__dirname, "..", "hero-combat.json");
  const data = JSON.parse(require("fs").readFileSync(file, "utf8").replace(/^\uFEFF/, ""));
  return new Set((data.heroes || data).map((h) => h.id));
}

const EVENT_DAYS = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
const EVENT_REWARDS = ["coins", "gems", "food", "wood", "stone", "heroShards", "skillShards", "tokens", "chest", "frame", "heroChoice"];

const NEW_PLAYER_KINDS = ["campaign", "townHall", "heroTop", "inAlliance", "rebuilt", "daysDone", "mapWin", "build", "research", "summon", "heroLevel", "heroStar", "skillUpgrade", "beastKill",
  "pointWin", "buildingWin", "castleWin", "defenceWin", "rallyJoin", "help", "coinsSpent", "campaignWin", "trainHours", "pilgrimage", "collect", "scout", "arenaFight"];

/** events.quiz: the rules of world-server/MythQuiz.cs. */
function checkQuiz(c, require) {
  if (c == null) return;
  require(typeof c === "object" && !Array.isArray(c), "events.quiz: object");
  if (c.questions != null) {
    require(Array.isArray(c.questions) && c.questions.length > 0, "events.quiz: questions is a list");
    const fighters = fighterIds();
    for (const q of Array.isArray(c.questions) ? c.questions : []) {
      const at = `events.quiz '${q?.text}'`;
      const a = Array.isArray(q?.answers) ? q.answers : [];
      require(typeof q?.text === "string" && q.text.trim() && q.text.length <= 120, `${at}: a question of up to 120 letters`);
      require(a.length === 4 && a.every((x) => typeof x === "string" && x.trim()) && new Set(a).size === 4, `${at}: four different answers`);
      require(Number.isInteger(q?.correct) && q.correct >= 0 && q.correct <= 3, `${at}: correct is 0 to 3 (0 = the first answer)`);
      require(fighters.has(q?.heroId), `${at}: unknown hero '${q?.heroId}'`);
      require(typeof q?.fact === "string" && q.fact.trim() && q.fact.length <= 260, `${at}: a fact of up to 260 letters`);
    }
  }
  for (const r of [...(c.right || []), ...(c.wrong || [])]) {
    require(EVENT_REWARDS.includes(r?.kind) && Number.isInteger(r.amount) && r.amount > 0, `events.quiz: a reward is one of ${EVENT_REWARDS.join(", ")} with an amount`);
  }
}

/** events.newPlayer: the rules of world-server/NewPlayer.cs, and the screen's room (7 days, 5 tasks a day, 5 chests). */
function checkNewPlayer(c, heroIds, require) {
  if (c == null) return;
  require(typeof c === "object" && !Array.isArray(c), "events.newPlayer: object");
  const whole = (n) => Number.isInteger(n) && n > 0;
  let total = 0;
  if (c.days != null) {
    require(Array.isArray(c.days) && c.days.length === 7, "events.newPlayer: days has 7 days");
    for (const d of Array.isArray(c.days) ? c.days : []) {
      const tasks = Array.isArray(d?.tasks) ? d.tasks : [];
      require(typeof d?.name === "string" && d.name.trim() && tasks.length >= 1 && tasks.length <= 5, "events.newPlayer: a day has a name and 1 to 5 tasks");
      const seen = new Set();
      for (const t of tasks) {
        const at = `events.newPlayer '${d.name}', task '${t?.text}'`;
        require(NEW_PLAYER_KINDS.includes(t?.kind), `${at}: kind is one of ${NEW_PLAYER_KINDS.join(", ")}`);
        require(whole(t?.goal) && whole(t?.points) && typeof t?.text === "string" && t.text.trim(), `${at}: needs a text, and goal and points above 0`);
        require(!seen.has(`${t?.kind}:${t?.goal}`), `${at}: the same task twice in one day`);
        seen.add(`${t?.kind}:${t?.goal}`);
        total += t?.points || 0;
      }
    }
  }
  if (c.chests != null) {
    require(Array.isArray(c.chests) && c.chests.length >= 1 && c.chests.length <= 5, "events.newPlayer: 1 to 5 chests");
    for (const ch of Array.isArray(c.chests) ? c.chests : []) {
      require(whole(ch?.points), "events.newPlayer: a chest needs its points");
      if (c.days != null) require(ch?.points <= total, `events.newPlayer: the ${ch?.points} chest can't be reached, all tasks give ${total}`);
      const rewards = Array.isArray(ch?.rewards) ? ch.rewards : [];
      require(rewards.length > 0, `events.newPlayer: the ${ch?.points} chest is empty`);
      for (const r of rewards) {
        require(whole(r?.amount) && (r.kind === "hero" ? heroIds.has(r.id) : EVENT_REWARDS.includes(r?.kind)), `events.newPlayer: the ${ch?.points} chest: a reward is ${EVENT_REWARDS.join(", ")} with an amount, or hero with a hero's id (amount = shards if already owned)`);
      }
    }
  }
}

/** events.tokenShop: the rules of world-server/TokenShop.cs. */
function checkTokenShop(shop, require) {
  if (shop == null) return;
  require(shop && typeof shop === "object" && !Array.isArray(shop), "events.tokenShop: object");
  require(shop.coinsPerToken == null || (Number.isInteger(shop.coinsPerToken) && shop.coinsPerToken > 0), "events.tokenShop: coinsPerToken is a whole number above 0");
  require(shop.lists == null || (Array.isArray(shop.lists) && shop.lists.every(Array.isArray)), "events.tokenShop: lists is a list of item lists, one a week");
  for (const list of Array.isArray(shop.lists) ? shop.lists.filter(Array.isArray) : []) {
    require(list.length >= 1 && list.length <= 8, "events.tokenShop: a list has 1 to 8 items");
    const ids = new Set();
    for (const i of list) {
      const at = `events.tokenShop '${i?.id}'`;
      require(typeof i?.id === "string" && i.id.trim() && !ids.has(i.id), `${at}: every item needs its own id`);
      ids.add(i?.id);
      require(typeof i?.name === "string" && i.name.trim(), `${at}: name`);
      require(Number.isInteger(i?.price) && i.price > 0 && Number.isInteger(i?.stock) && i.stock > 0, `${at}: price and stock are whole numbers above 0`);
      const rewards = Array.isArray(i?.rewards) ? i.rewards : [];
      require(rewards.length > 0 && rewards.every((r) => EVENT_REWARDS.includes(r?.kind) && r.kind !== "tokens" && Number.isInteger(r.amount) && r.amount > 0), `${at}: rewards are ${EVENT_REWARDS.filter((k) => k !== "tokens").join(", ")} with an amount`);
    }
  }
}

/** events.schedule: the rules of world-server/EventSchedule.cs, which leaves out an entry it can't read. */
function checkEventSchedule(schedule, heroes, require) {
  if (schedule == null) return;
  require(Array.isArray(schedule), "events.schedule: array");
  const ids = new Set();
  for (const e of schedule) {
    require(e && typeof e === "object" && typeof e.id === "string" && e.id.trim() && typeof e.type === "string" && e.type.trim(), "events.schedule: every event needs an id and a type");
    const at = `events.schedule '${e.id}'`;
    require(!ids.has(e.id), `${at}: id used twice`);
    ids.add(e.id);
    if (e.repeat) {
      require(e.repeat === "weekly" || e.repeat === "monthly", `${at}: repeat is "weekly" or "monthly"`);
      const weekly = e.repeat === "weekly";
      require(weekly ? EVENT_DAYS.includes(e.startDay) : Number.isInteger(e.startDay) && e.startDay >= 1 && e.startDay <= 28, `${at}: startDay is ${weekly ? "Mon to Sun" : "1 to 28"}`);
      require(typeof e.days === "number" && e.days > 0 && e.days <= (weekly && !e.weeks ? 7 : 28), `${at}: days is 1 to ${weekly && !e.weeks ? 7 : 28}`);
      require(e.weeks == null || (weekly && Array.isArray(e.weeks) && e.weeks.length > 0 && e.weeks.every((n) => Number.isInteger(n) && n >= 1 && n <= 4)), `${at}: weeks is a list of 1 to 4, for a weekly event`);
      require(e.startTime == null || /^([01]\d|2[0-3]):[0-5]\d$/.test(e.startTime), `${at}: startTime looks like "05:30"`);
    } else {
      require(Date.parse(e.endUtc) > Date.parse(e.startUtc), `${at}: needs startUtc and a later endUtc, or repeat`);
    }
    const c = e.config || {};
    if (e.type === "liftGovardhan") {
      for (const n of [c.pointsPerActivePlayer, c.helperPoints, ...Object.values(c.weights || {})]) require(n == null || (Number.isInteger(n) && n > 0), `${at}: points are whole numbers above 0`);
      require((c.tiers || []).length <= 4 && (c.tiers || []).every((t) => t.points > 0 && t.points <= 100), `${at}: up to 4 tiers, their points are percent (1 to 100)`);
    }
    if (e.type === "kuberasWheel" && c.prizes != null) {
      require(c.prizes.length === 8 && c.prizes.every((p) => p.name && p.chance > 0 && p.rewards?.length), `${at}: eight prizes, each with a name, a chance and rewards`);
      require(Math.abs(c.prizes.reduce((a, p) => a + p.chance, 0) - 100) < 0.01, `${at}: the chances are 100 percent together`);
    }
    if (e.type === "summonFestival") {
      // the rules of world-server/SummonFestival.cs: what is left out is 1, 0.5, 4 and 45 percent, half of the shards, 150 summons
      require(c.hero == null || heroes.some((h) => h.id === c.hero && h.live !== false), `${at}: '${c.hero}' isn't a live hero`);
      const rates = [c.heroRate ?? 1, c.otherRate ?? 0.5, c.skillRate ?? 4, c.heroShardRate ?? 45];
      require(rates.every((r) => typeof r === "number" && r > 0) && rates.reduce((a, b) => a + b, 0) <= 100, `${at}: chances are above 0 and together at most 100 percent`);
      require(c.ownShards == null || (c.ownShards > 0 && c.ownShards <= 100), `${at}: ownShards is a percent`);
      require(c.guarantee == null || (Number.isInteger(c.guarantee) && c.guarantee > 0), `${at}: guarantee is a whole number of summons`);
      require((c.tiers || []).length <= 5, `${at}: up to 5 rewards`);
    }
    for (const part of [...(c.dailyTiers || []), ...(c.dailyRanks || []), ...(c.totalRanks || []), ...(c.tiers || []), { rewards: c.helper }]) {
      for (const r of part.rewards || []) {
        require(EVENT_REWARDS.includes(r.kind) && Number.isInteger(r.amount) && r.amount > 0, `${at}: a reward is one of ${EVENT_REWARDS.join(", ")} with an amount`);
      }
    }
  }
}

/** In-place: legacy arena tier rows used type hero with empty heroId. */
function normalizeRewardCatalog(data) {
  if (!data || !Array.isArray(data.rewardCatalog)) return;
  for (const r of data.rewardCatalog) {
    if (!r || typeof r !== "object") continue;
    if (
      String(r.type || "").trim() === "hero" &&
      !String(r.heroId || "").trim() &&
      /_featured_hero$/i.test(String(r.id || ""))
    ) {
      r.type = "arenaFeaturedHero";
    }
  }
}

function validateBlueprint(data) {
  normalizeRewardCatalog(data);
  const errors = [];
  const require = (cond, msg) => {
    if (!cond) errors.push(msg);
  };

  const topRequired = [
    "schemaVersion",
    "version",
    "featureFlags",
    "heroes",
    "skills",
    "questCatalog",
    "dailyQuestIds",
    "weeklyQuestIds",
    "dailyChests",
    "weeklyChests",
    "rewardCatalog",
    "signIn",
    "idle",
    "beginnerLogin",
    "onboarding",
    "townBuildings",
  ];

  const REWARD_TYPES = new Set([
    "summon",   // free summons (the daily chest, RetentionPlan step 7): amount = pulls
    "coins",
    "gems",
    "allianceCoins",
    "heroShards",
    "skillShards",
    "hero",
    "skill",
    "monthHero",
    "monthHeroShards",
    "xpScroll",
    "upgradeStone",
    "arenaFeaturedHero",
  ]);
  const SIGN_IN_MAX_DAYS = 31;
  const topAllowed = new Set([
    ...topRequired,
    "notes",
    "events",
    "shop",
    "gacha",
    "campaign",
    "townFeatures",
    "townSystems",
    "gameRules",
    "progression",
    "mail",
    "strings",
  ]);
  const QUEST_GO = new Set([
    "Campaign",
    "Summon",
    "Heroes",
    "CoinMine",
    "Buildings",
    "Academy",
    "Alliance",
    "Gurukul",
    "Yagna",
    "Tirtha",
    "Skills",
    "World",
    "Arena",
    "Home",
  ]);
  for (const k of topRequired) {
    require(data && data[k] !== undefined, `top-level: missing required field '${k}'`);
  }
  if (data && typeof data === "object") {
    for (const k of Object.keys(data)) {
      require(topAllowed.has(k), `top-level: unexpected field '${k}'`);
    }
  }

  require(Number.isInteger(data?.schemaVersion) && data.schemaVersion >= 1, "schemaVersion must be an integer >= 1");
  require(Number.isInteger(data?.version) && data.version >= 1, "version must be an integer >= 1");

  const flags = data?.featureFlags || {};
  for (const f of [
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
  ]) {
    require(flags[f] !== undefined, `featureFlags: missing '${f}'`);
    require(typeof flags[f] === "boolean", `featureFlags.${f}: must be a boolean`);
  }

  const heroes = Array.isArray(data?.heroes) ? data.heroes : [];
  require(heroes.length > 0, "heroes: need at least one entry");

  const ids = new Set();
  for (const h of heroes) {
    require(typeof h.id === "string" && h.id.length > 0, "heroes[]: id is required");
    require(!ids.has(h.id), `heroes[]: duplicate id '${h.id}'`);
    ids.add(h.id);

    for (const b of ["live", "inSummonPool", "inDeals", "showInRoster"]) {
      require(typeof h[b] === "boolean", `hero '${h.id}': ${b} must be a boolean`);
    }

    if (h.displayNameOverride != null && h.displayNameOverride !== "") {
      require(typeof h.displayNameOverride === "string", `hero '${h.id}': displayNameOverride must be a string`);
    }
    if (h.descriptionOverride != null && h.descriptionOverride !== "") {
      require(typeof h.descriptionOverride === "string", `hero '${h.id}': descriptionOverride must be a string`);
    }
    if (h.signatureSkillId != null && h.signatureSkillId !== "") {
      require(typeof h.signatureSkillId === "string", `hero '${h.id}': signatureSkillId must be a string (asset name)`);
    }
    if (h.maxHealthOverride != null) {
      require(Number.isInteger(h.maxHealthOverride) && h.maxHealthOverride >= 1, `hero '${h.id}': maxHealthOverride must be int >= 1 or null`);
    }
  }

  const skills = Array.isArray(data?.skills) ? data.skills : [];
  require(skills.length > 0, "skills: need at least one entry");

  const skillIds = new Set();
  for (const s of skills) {
    require(typeof s.id === "string" && s.id.length > 0, "skills[]: id is required");
    require(!skillIds.has(s.id), `skills[]: duplicate id '${s.id}'`);
    skillIds.add(s.id);

    for (const b of ["live", "inSummonPool", "inDeals", "showInSkills"]) {
      require(typeof s[b] === "boolean", `skill '${s.id}': ${b} must be a boolean`);
    }

    if (s.displayNameOverride != null && s.displayNameOverride !== "") {
      require(typeof s.displayNameOverride === "string", `skill '${s.id}': displayNameOverride must be a string`);
    }
    if (s.descriptionOverride != null && s.descriptionOverride !== "") {
      require(typeof s.descriptionOverride === "string", `skill '${s.id}': descriptionOverride must be a string`);
    }
  }

  const QUEST_ID_RE = /^[a-z0-9][a-z0-9._-]{0,63}$/i;
  const catalog = Array.isArray(data?.questCatalog) ? data.questCatalog : [];
  require(catalog.length > 0, "questCatalog: need at least one entry");
  const questIds = new Set();
  for (const q of catalog) {
    require(typeof q.id === "string" && q.id.length > 0, "questCatalog[]: id is required");
    require(QUEST_ID_RE.test(q.id), `quest '${q.id}': id must be 1-64 chars (letters, digits, dot, underscore, hyphen)`);
    require(!questIds.has(q.id), `questCatalog[]: duplicate id '${q.id}'`);
    questIds.add(q.id);
    require(typeof q.name === "string" && q.name.length > 0, `quest '${q.id}': name is required`);
    require(typeof q.kind === "string" && q.kind.length > 0, `quest '${q.id}': kind is required`);
    require(Number.isInteger(q.goal) && q.goal >= 1, `quest '${q.id}': goal must be int >= 1`);
    require(Number.isInteger(q.points) && q.points >= 1, `quest '${q.id}': points must be int >= 1`);
    require(typeof q.iconImage === "string", `quest '${q.id}': iconImage must be a string (can be empty)`);
    require(typeof q.go === "string" && QUEST_GO.has(q.go), `quest '${q.id}': go must be one of ${[...QUEST_GO].join(", ")}`);
    if (q.colorHex != null && q.colorHex !== "") {
      require(typeof q.colorHex === "string" && /^[0-9A-Fa-f]{6}$/.test(q.colorHex), `quest '${q.id}': colorHex must be 6 hex digits or empty`);
    }
  }

  const dailyIds = Array.isArray(data?.dailyQuestIds) ? data.dailyQuestIds : [];
  const weeklyIds = Array.isArray(data?.weeklyQuestIds) ? data.weeklyQuestIds : [];
  require(dailyIds.length > 0, "dailyQuestIds: need at least one quest id");
  require(weeklyIds.length > 0, "weeklyQuestIds: need at least one quest id");

  for (const id of dailyIds) {
    require(typeof id === "string" && questIds.has(id), `dailyQuestIds: unknown quest id '${id}'`);
  }
  for (const id of weeklyIds) {
    require(typeof id === "string" && questIds.has(id), `weeklyQuestIds: unknown quest id '${id}'`);
  }

  const rewardIds = new Set();
  const rewardCatalog = Array.isArray(data?.rewardCatalog) ? data.rewardCatalog : [];
  require(rewardCatalog.length > 0, "rewardCatalog: need at least one entry");
  const REWARD_ID_RE = /^[a-z0-9][a-z0-9._-]{0,63}$/i;
  for (const r of rewardCatalog) {
    require(typeof r.id === "string" && r.id.length > 0, "rewardCatalog[]: id is required");
    require(REWARD_ID_RE.test(r.id), `reward '${r.id}': invalid id`);
    require(!rewardIds.has(r.id), `rewardCatalog[]: duplicate id '${r.id}'`);
    rewardIds.add(r.id);
    const type = String(r.type || "").trim();
    require(REWARD_TYPES.has(type), `reward '${r.id}': type must be one of ${[...REWARD_TYPES].join(", ")}`);
    require(typeof r.heroId === "string", `reward '${r.id}': heroId must be a string (can be empty)`);
    require(typeof r.skillId === "string", `reward '${r.id}': skillId must be a string (can be empty)`);
    if (
      type === "coins" ||
      type === "gems" ||
      type === "allianceCoins" ||
      type === "heroShards" ||
      type === "skillShards" ||
      type === "monthHero" ||
      type === "monthHeroShards" ||
      type === "xpScroll" ||
      type === "upgradeStone"
    ) {
      require(Number.isInteger(r.amount) && r.amount >= 1, `reward '${r.id}': amount must be int >= 1`);
    }
    if (type === "hero") require(r.heroId.length > 0, `reward '${r.id}': heroId required for type hero`);
    if (type === "skill") require(r.skillId.length > 0, `reward '${r.id}': skillId required for type skill`);
    if (type === "arenaFeaturedHero") {
      require(
        Number.isInteger(r.amount) && r.amount >= 1,
        `reward '${r.id}': amount must be int >= 1`
      );
    }
  }

  const signIn = data?.signIn;
  require(signIn && typeof signIn === "object", "signIn: required object");
  require(Number.isInteger(signIn.makeUpCost) && signIn.makeUpCost >= 0, "signIn.makeUpCost: int >= 0");
  require(Number.isInteger(signIn.ownedHeroShards) && signIn.ownedHeroShards >= 1, "signIn.ownedHeroShards: int >= 1");
  require(typeof signIn.monthHeroStartId === "string" && signIn.monthHeroStartId.length > 0, "signIn.monthHeroStartId: required");
  require(
    Number.isInteger(signIn.monthHeroAnchorYear) && signIn.monthHeroAnchorYear >= 2000,
    "signIn.monthHeroAnchorYear: int >= 2000"
  );
  require(
    Number.isInteger(signIn.monthHeroAnchorMonth) && signIn.monthHeroAnchorMonth >= 1 && signIn.monthHeroAnchorMonth <= 12,
    "signIn.monthHeroAnchorMonth: 1–12"
  );
  const dayIds = Array.isArray(signIn.dayRewardIds) ? signIn.dayRewardIds : [];
  require(
    dayIds.length >= 1 && dayIds.length <= SIGN_IN_MAX_DAYS,
    `signIn.dayRewardIds: need 1–${SIGN_IN_MAX_DAYS} entries (one per calendar date)`
  );
  for (let i = 0; i < dayIds.length; i++) {
    const rid = dayIds[i];
    require(typeof rid === "string" && rid.length > 0, `signIn.dayRewardIds[${i}]: reward id required`);
    require(rewardIds.has(rid), `signIn.dayRewardIds[${i}]: unknown reward id '${rid}'`);
  }

  // the idle chest (RetentionPlan step 2): optional; numbers >= 0, capHours >= 1
  if (data.idle !== undefined) {
    require(data.idle && typeof data.idle === "object", "idle: object");
    for (const [k, v] of Object.entries(data.idle)) {
      if (k === "notes") continue;
      require(typeof v === "number" && v >= 0, `idle.${k}: number >= 0`);
    }
    if (data.idle.capHours !== undefined) require(data.idle.capHours >= 1, "idle.capHours: at least 1");
  }

  // the 7-day beginner login (RetentionPlan step 4): optional; reward ids from the catalog
  if (data.beginnerLogin !== undefined) {
    const b = data.beginnerLogin;
    require(b && typeof b === "object", "beginnerLogin: object");
    const ids = Array.isArray(b.dayRewardIds) ? b.dayRewardIds : [];
    require(ids.length >= 1 && ids.length <= 14, "beginnerLogin.dayRewardIds: 1-14 reward ids");
    ids.forEach((rid, i) => require(typeof rid === "string" && rewardIds.has(rid), `beginnerLogin.dayRewardIds[${i}]: unknown reward id '${rid}'`));
  }

  // the main quest line (RetentionPlan 5b): optional; goals = world-server MainGoal {kind, goal, text, rewards}
  if (data.mainQuest !== undefined) {
    const goals = data.mainQuest?.goals;
    require(Array.isArray(goals) && goals.length >= 1, "mainQuest.goals: a list of goals");
    (goals || []).forEach((g, i) => {
      const at = `mainQuest.goals[${i}]`;
      require(NEW_PLAYER_KINDS.includes(g?.kind) && g.kind !== "daysDone", `${at}: kind is one of the new player's task kinds`);
      require(Number.isInteger(g?.goal) && g.goal >= 1 && typeof g?.text === "string" && g.text.trim(), `${at}: needs a text and a goal above 0`);
      require(Array.isArray(g?.rewards) && g.rewards.length >= 1 && g.rewards.every((r) => typeof r?.kind === "string" && Number.isInteger(r?.amount) && r.amount > 0),
        `${at}: rewards are {kind, amount}`);
    });
  }

  function validateChestList(name, list) {
    require(Array.isArray(list) && list.length >= 1 && list.length <= 5, `${name}: need 1–5 chests (matches in-game UI)`);
    let prevPts = 0;
    for (let i = 0; i < list.length; i++) {
      const c = list[i];
      const label = `${name}[${i}]`;
      require(Number.isInteger(c?.pointsRequired) && c.pointsRequired >= 1, `${label}: pointsRequired must be int >= 1`);
      require(c.pointsRequired > prevPts, `${label}: pointsRequired must increase (${prevPts} → ${c.pointsRequired})`);
      prevPts = c.pointsRequired;
      require(typeof c.chestSprite === "string", `${label}: chestSprite must be a string (can be empty for default)`);
      const ids = Array.isArray(c.rewardIds) ? c.rewardIds : [];
      require(ids.length >= 1, `${label}: rewardIds must list at least one reward catalog id`);
      for (const rid of ids) {
        require(typeof rid === "string" && rewardIds.has(rid), `${label}: unknown reward id '${rid}'`);
      }
    }
  }

  validateChestList("dailyChests", data?.dailyChests);
  validateChestList("weeklyChests", data?.weeklyChests);

  const ob = data?.onboarding;
  require(ob && typeof ob === "object", "onboarding: required object");
  require(typeof ob.enabled === "boolean", "onboarding.enabled: must be boolean");
  require(typeof ob.guideHeroId === "string" && ob.guideHeroId.length > 0, "onboarding.guideHeroId: required");
  require(typeof ob.guideDisplayName === "string", "onboarding.guideDisplayName: must be a string");
  require(typeof ob.stepDelaySeconds === "number" && ob.stepDelaySeconds >= 0, "onboarding.stepDelaySeconds: number >= 0");
  require(Number.isInteger(ob.startCoins) && ob.startCoins >= 0, "onboarding.startCoins: int >= 0");
  require(Number.isInteger(ob.level0Coins) && ob.level0Coins >= 0, "onboarding.level0Coins: int >= 0");
  require(Number.isInteger(ob.level0XpPerHero) && ob.level0XpPerHero >= 0, "onboarding.level0XpPerHero: int >= 0");
  require(Number.isInteger(ob.level0MaxRounds) && ob.level0MaxRounds >= 1, "onboarding.level0MaxRounds: int >= 1");
  require(typeof ob.level0EnemyPower === "number" && ob.level0EnemyPower > 0, "onboarding.level0EnemyPower: number > 0");
  require(typeof ob.level0EnemyHpHalf === "boolean", "onboarding.level0EnemyHpHalf: must be boolean");

  function requireHero(field, id) {
    require(typeof id === "string" && id.length > 0, `onboarding.${field}: required`);
    require(ids.has(id), `onboarding.${field}: unknown hero '${id}'`);
  }
  function requireSkill(field, id) {
    require(typeof id === "string" && id.length > 0, `onboarding.${field}: required`);
    require(skillIds.has(id), `onboarding.${field}: unknown skill '${id}'`);
  }
  requireHero("guideHeroId", ob.guideHeroId);
  requireHero("firstHeroId", ob.firstHeroId);
  requireHero("secondHeroId", ob.secondHeroId);
  requireHero("thirdHeroId", ob.thirdHeroId);
  requireSkill("firstSkillId", ob.firstSkillId);
  const enemies = Array.isArray(ob.level0EnemyIds) ? ob.level0EnemyIds : [];
  require(enemies.length >= 1 && enemies.length <= 5, "onboarding.level0EnemyIds: need 1–5 enemy hero ids");
  for (const eid of enemies) {
    require(typeof eid === "string" && (ids.has(eid) || fighterIds().has(eid)), `onboarding.level0EnemyIds: unknown hero '${eid}'`);
  }

  const GACHA_MODES = new Set([
    "forcedHero",
    "forcedHeroShards",
    "forcedSkillShards",
    "weightedHero",
    "weightedHeroShards",
    "weightedSkillShards",
  ]);
  if (ob.unlocks != null) {
    require(typeof ob.unlocks === "object", "onboarding.unlocks: must be an object");
    for (const k of [
      "events",
      "deals",
      "mail",
      "sidePanelExtras",
      "heroes",
      "skills",
      "backpack",
      "lineup",
      "campaignLevel0",
      "openSummon",
    ]) {
      if (ob.unlocks[k] !== undefined)
        require(Number.isInteger(ob.unlocks[k]) && ob.unlocks[k] >= 0, `onboarding.unlocks.${k}: int >= 0`);
    }
  }
  if (ob.skipRules != null) {
    require(typeof ob.skipRules === "object", "onboarding.skipRules: must be an object");
    if (ob.skipRules.skipIfShrineAlreadyBuilt !== undefined)
      require(typeof ob.skipRules.skipIfShrineAlreadyBuilt === "boolean", "onboarding.skipRules.skipIfShrineAlreadyBuilt: boolean");
    if (ob.skipRules.shrineBuiltStep !== undefined)
      require(Number.isInteger(ob.skipRules.shrineBuiltStep), "onboarding.skipRules.shrineBuiltStep: int");
  }
  if (ob.gachaPulls != null) {
    require(Array.isArray(ob.gachaPulls), "onboarding.gachaPulls: array");
    for (const p of ob.gachaPulls) {
      require(p && typeof p === "object", "onboarding.gachaPulls: each entry object");
      require(Number.isInteger(p.stepId) && p.stepId >= 0 && p.stepId <= 44, "onboarding.gachaPulls.stepId: 0–44");
      require(Number.isInteger(p.pulls) && p.pulls >= 1, "onboarding.gachaPulls.pulls: int >= 1");
      require(typeof p.mode === "string" && GACHA_MODES.has(p.mode), `onboarding.gachaPulls.mode: ${p.mode}`);
      if (p.mode.startsWith("forced")) {
        if (p.mode.includes("Skill")) requireSkill("gachaPulls.forcedId", p.forcedId || "");
        else requireHero("gachaPulls.forcedId", p.forcedId || "");
      }
      if (p.mode.startsWith("weighted")) {
        require(Array.isArray(p.weights) && p.weights.length >= 1, "onboarding.gachaPulls.weights: required for weighted modes");
        for (const w of p.weights) {
          require(w && typeof w === "object", "onboarding.gachaPulls.weights: object");
          require(typeof w.weight === "number" && w.weight > 0, "onboarding.gachaPulls.weights.weight > 0");
          if (p.mode.includes("Skill")) requireSkill("gachaPulls.weights.id", w.id);
          else requireHero("gachaPulls.weights.id", w.id);
        }
      }
    }
  }
  if (ob.lineupHints != null) require(typeof ob.lineupHints === "object", "onboarding.lineupHints: object");
  if (ob.steps != null) {
    require(Array.isArray(ob.steps), "onboarding.steps: array");
    require(ob.steps.length === 45, "onboarding.steps: need 45 rows (step ids 0–44)");
    for (const s of ob.steps) {
      require(s && typeof s === "object", "onboarding.steps: row object");
      require(Number.isInteger(s.stepId) && s.stepId >= 0 && s.stepId <= 44, "onboarding.steps.stepId: 0–44");
      if (s.message !== undefined) require(typeof s.message === "string", "onboarding.steps.message: string");
      if (s.targetId !== undefined) require(typeof s.targetId === "string", "onboarding.steps.targetId: string");
      if (s.tapAnywhere !== undefined) require(typeof s.tapAnywhere === "boolean", "onboarding.steps.tapAnywhere: boolean");
    }
  }

  const ev = data?.events;
  if (ev != null) {
    require(ev && typeof ev === "object", "events: object");
    checkEventSchedule(ev.schedule, data.heroes || [], require);
    if (ev.levels != null) require(typeof ev.levels === "object" && !Array.isArray(ev.levels) && Object.values(ev.levels).every((n) => Number.isInteger(n) && n >= 1 && n <= 25), "events.levels: a Town Hall level (1 to 25) by event type");
    checkTokenShop(ev.tokenShop, require);
    checkQuiz(ev.quiz, require);
    checkNewPlayer(ev.newPlayer, new Set((data.heroes || []).map((h) => h.id)), require);
    function checkEventTiers(label, tiers) {
      if (!tiers) return;
      require(Array.isArray(tiers), `events.${label}.rewardTiers: array`);
      for (const t of tiers) {
        const ids = Array.isArray(t.rewardIds) ? t.rewardIds : [];
        require(ids.length >= 1, `events.${label}: tier "${t.label}" needs rewardIds`);
        for (const rid of ids) require(typeof rid === "string" && rewardIds.has(rid), `events.${label}: unknown reward id '${rid}'`);
      }
    }
    checkEventTiers("arena", ev.arena?.rewardTiers);
    checkEventTiers("ranked", ev.ranked?.rewardTiers);
    if (ev.arena?.featuredHeroId)
      requireHero("events.arena.featuredHeroId", ev.arena.featuredHeroId);
    for (const block of [ev.pvpSeason?.current, ev.pvpSeason?.next]) {
      if (!block) continue;
      for (const id of block.heroIds || []) requireHero("events.pvpSeason.heroIds", id);
      for (const id of block.skillIds || []) requireSkill("events.pvpSeason.skillIds", id);
    }
  }

  validateTownBuildings(data?.townBuildings, errors, require);

  const shop = data?.shop;
  if (shop != null) {
    require(shop && typeof shop === "object", "shop: object");
    function checkOfferList(label, list) {
      if (!list) return;
      require(Array.isArray(list), `shop.${label}: array`);
      const ids = new Set();
      for (const o of list) {
        require(o && typeof o === "object", `shop.${label}: row object`);
        require(typeof o.id === "string" && o.id.length > 0, `shop.${label}: id required`);
        require(!ids.has(o.id), `shop.${label}: duplicate id '${o.id}'`);
        ids.add(o.id);
        require(typeof o.skuId === "string" && o.skuId.trim().length > 0, `shop.${label} '${o.id}': skuId required`);
        if (o.live !== undefined) require(typeof o.live === "boolean", `shop.${label} '${o.id}': live boolean`);
        if (o.rewardIds) {
          require(Array.isArray(o.rewardIds), `shop.${label} '${o.id}': rewardIds array`);
          for (const rid of o.rewardIds) {
            require(typeof rid === "string" && rewardIds.has(rid), `shop.${label} '${o.id}': unknown reward '${rid}'`);
          }
        }
      }
    }
    checkOfferList("bundles", shop.bundles);
    checkOfferList("growth", shop.growth);
    checkOfferList("monthlyCards", shop.monthlyCards);
    checkOfferList("gemPacks", shop.gemPacks);
    checkOfferList("coinPacks", shop.coinPacks);
    checkOfferList("resourcePacks", shop.resourcePacks);
    checkOfferList("heroPackEntries", shop.heroPackEntries);
    checkOfferList("skillPackEntries", shop.skillPackEntries);
    for (const key of ["heroPacks", "skillPacks"]) {
      const block = shop[key];
      if (!block) continue;
      require(typeof block === "object", `shop.${key}: object`);
      if (block.defaultSkuId !== undefined) {
        require(typeof block.defaultSkuId === "string" && block.defaultSkuId.trim().length > 0, `shop.${key}.defaultSkuId required`);
      }
      if (block.rewardIds) {
        for (const rid of block.rewardIds) {
          require(typeof rid === "string" && rewardIds.has(rid), `shop.${key}: unknown reward '${rid}'`);
        }
      }
    }
    if (shop.heroPackEntries) {
      for (const e of shop.heroPackEntries) requireHero("shop.heroPackEntries.id", e.id);
    }
    if (shop.skillPackEntries) {
      for (const e of shop.skillPackEntries) requireSkill("shop.skillPackEntries.id", e.id);
    }
    if (shop.bundles) {
      for (const b of shop.bundles) {
        if (b.heroId) requireHero("shop.bundles.heroId", b.heroId);
      }
    }
    if (shop.monthlyCards) {
      for (const c of shop.monthlyCards) {
        if (c.heroId) requireHero("shop.monthlyCards.heroId", c.heroId);
      }
    }
  }

  function checkMailTemplates(templates) {
    if (!templates) return;
    require(Array.isArray(templates), "mail.templates: array");
    const ids = new Set();
    for (const t of templates) {
      require(typeof t.id === "string" && t.id.length > 0, "mail.templates: id required");
      require(!ids.has(t.id), `mail.templates: duplicate id '${t.id}'`);
      ids.add(t.id);
      if (t.rewardIds) {
        for (const rid of t.rewardIds) {
          require(typeof rid === "string" && rewardIds.has(rid), `mail '${t.id}': unknown reward '${rid}'`);
        }
      }
    }
  }

  if (data?.gacha != null) {
    const g = data.gacha;
    require(typeof g.live === "boolean", "gacha.live: boolean");
    require(g.heroWeight >= 0 && g.skillWeight >= 0, "gacha: weights >= 0");
    require(g.shardsMin >= 1 && g.shardsMax >= g.shardsMin, "gacha: shard range");
  }
  if (data?.campaign != null) {
    const c = data.campaign;
    require(typeof c.live === "boolean", "campaign.live: boolean");
    require(Number.isInteger(c.levelsPerArea) && c.levelsPerArea >= 1, "campaign.levelsPerArea");
    if (c.levelOverrides) {
      require(Array.isArray(c.levelOverrides), "campaign.levelOverrides: array");
      for (const row of c.levelOverrides) {
        require(typeof row.levelId === "string", "campaign.levelOverrides.levelId");
        if (row.rewardIds) {
          for (const rid of row.rewardIds) {
            require(rewardIds.has(rid), `campaign override '${row.levelId}': unknown reward '${rid}'`);
          }
        }
      }
    }
  }
  if (data?.townFeatures?.features) {
    require(Array.isArray(data.townFeatures.features), "townFeatures.features: array");
    for (const f of data.townFeatures.features) {
      require(typeof f.id === "string", "townFeatures: id");
      require(Number.isInteger(f.townHall) && f.townHall >= 1, `townFeatures '${f.id}': townHall`);
      require(f.stage == null || (Number.isInteger(f.stage) && f.stage >= 0), `townFeatures '${f.id}': stage`);
    }
  }
  if (data?.townSystems != null) require(typeof data.townSystems === "object", "townSystems: object");
  if (data?.gameRules != null) {
    require(typeof data.gameRules === "object" && !Array.isArray(data.gameRules), "gameRules: object");
    for (const [key, rule] of Object.entries(data.gameRules)) {
      require(rule && typeof rule === "object", `gameRules.${key}: object`);
      for (const [name, v] of Object.entries(rule || {}))
        require(typeof v === "boolean" || (typeof v === "number" && Number.isFinite(v) && v >= 0), `gameRules.${key}.${name}: a switch or a number >= 0`);
    }
  }
  if (data?.progression != null) {
    const p = data.progression;
    require(p.shardsPerUnit >= 1, "progression.shardsPerUnit");
    require(p.coinsPerGem >= 1, "progression.coinsPerGem");
  }
  if (data?.mail != null) checkMailTemplates(data.mail.templates);
  if (data?.strings?.entries != null) {
    require(Array.isArray(data.strings.entries), "strings.entries: array");
    const keys = new Set();
    for (const e of data.strings.entries) {
      require(typeof e.key === "string" && e.key.length > 0, "strings: key required");
      require(!keys.has(e.key), `strings: duplicate key '${e.key}'`);
      keys.add(e.key);
    }
  }

  return errors;
}

module.exports = { validateBlueprint, normalizeRewardCatalog };