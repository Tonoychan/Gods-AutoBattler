"use strict";

// Server Driven Data blueprint validation (extend as new sections are added).

function validateBlueprint(data) {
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
    "onboarding",
  ];

  const REWARD_TYPES = new Set([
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
  ]);
  const SIGN_IN_MAX_DAYS = 31;
  const topAllowed = new Set([...topRequired, "notes"]);
  const QUEST_GO = new Set([
    "Campaign",
    "Summon",
    "Heroes",
    "CoinMine",
    "Buildings",
    "Academy",
    "Alliance",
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
  for (const f of ["maintenanceMode", "allowSummon", "allowShop"]) {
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
    require(typeof eid === "string" && ids.has(eid), `onboarding.level0EnemyIds: unknown hero '${eid}'`);
  }

  return errors;
}

module.exports = { validateBlueprint };