"use strict";

/** Step ids match Onboarding.cs (0–44). Empty message = client uses built-in copy. */
function defaultSteps() {
  const steps = [];
  for (let id = 0; id <= 44; id++) {
    steps.push({ stepId: id, message: "", targetId: "", tapAnywhere: false });
  }
  const set = (id, message, targetId = "", tapAnywhere = false) => {
    const row = steps.find((s) => s.stepId === id);
    if (row) {
      row.message = message;
      row.targetId = targetId;
      row.tapAnywhere = tapAnywhere;
    }
  };
  set(0, "", "shrine.map");
  set(1, "", "shrine.map");
  set(2, "", "gacha.summon1");
  set(4, "", "gacha.back");
  set(5, "", "hud.heroes");
  set(8, "", "gacha.summon10");
  set(9, "", "gacha.summon10");
  set(10, "", "gacha.back");
  set(11, "", "hud.skills");
  set(14, "", "hud.backpack");
  set(15, "", "backpack.heroTab");
  set(18, "", "hud.lineup");
  set(23, "", "lineup.grid", true);
  set(26, "", "lineup.skill0", true);
  set(27, "", "lineup.skill1", true);
  set(30, "", "lineup.skillPicker");
  set(35, "", "hud.fight");
  set(36, "", "", true);
  set(37, "", "", true);
  set(38, "", "", true);
  set(40, "", "battle.block");
  set(44, "", "", true);
  return steps;
}

function defaultOnboardingExtended(base) {
  return {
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
    },
    skipRules: {
      skipIfShrineAlreadyBuilt: true,
      shrineBuiltStep: 99,
    },
    gachaPulls: [
      { stepId: 2, pulls: 1, mode: "forcedHero", forcedId: base.firstHeroId || "Hanuman" },
      { stepId: 8, pulls: 10, mode: "forcedHeroShards", forcedId: base.secondHeroId || "Ganesha" },
      { stepId: 9, pulls: 10, mode: "forcedSkillShards", forcedId: base.firstSkillId || "20_WarCry" },
    ],
    lineupHints: {
      hero1CellX: 0,
      hero1CellY: 1,
      hero2CellX: 0,
      hero2CellY: 2,
      moveHero2CellX: 1,
      moveHero2CellY: 2,
      equipSlotIndex: 0,
      equipSkillId: base.firstSkillId || "20_WarCry",
    },
    steps: defaultSteps(),
  };
}

function mergeOnboarding(existing, baseFields) {
  const base = { ...baseFields, ...(existing || {}) };
  const ext = defaultOnboardingExtended(base);
  if (!existing) return ext;

  const out = { ...ext, ...existing };
  out.unlocks = { ...ext.unlocks, ...(existing.unlocks || {}) };
  out.skipRules = { ...ext.skipRules, ...(existing.skipRules || {}) };
  out.lineupHints = { ...ext.lineupHints, ...(existing.lineupHints || {}) };

  if (Array.isArray(existing.steps) && existing.steps.length === 45) {
    out.steps = existing.steps.map((s, i) => ({ ...ext.steps[i], ...s, stepId: i }));
  } else {
    out.steps = ext.steps;
  }

  if (Array.isArray(existing.gachaPulls) && existing.gachaPulls.length > 0) {
    out.gachaPulls = existing.gachaPulls;
  } else {
    out.gachaPulls = ext.gachaPulls;
  }

  return out;
}

module.exports = { defaultOnboardingExtended, mergeOnboarding, defaultSteps };