const { WorkspaceError } = require("./workspaces");

function assertSameIdSet(label, prevList, nextList) {
  const prevIds = new Set((prevList || []).map((x) => x?.id));
  const nextIds = new Set((nextList || []).map((x) => x?.id));
  if (prevIds.size !== nextIds.size || [...prevIds].some((id) => !nextIds.has(id))) {
    throw new WorkspaceError(
      400,
      `${label} must keep the same ids (edit rows in place; add/remove in Unity catalog first).`
    );
  }
}

/**
 * Apply admin UI payload onto a draft config (same rules as per-section PUT routes).
 * @param {object} config mutable draft
 * @param {object} edits partial or full admin sections
 */
function applyAdminEdits(config, edits) {
  if (!edits || typeof edits !== "object") return;

  if (edits.heroes !== undefined) {
    assertSameIdSet("Hero list", config.heroes, edits.heroes);
    config.heroes = edits.heroes;
  }
  if (edits.skills !== undefined) {
    assertSameIdSet("Skill list", config.skills, edits.skills);
    config.skills = edits.skills;
  }
  if (edits.featureFlags !== undefined) {
    config.featureFlags = { ...edits.featureFlags };
  }
  if (edits.questCatalog !== undefined) {
    config.questCatalog = edits.questCatalog;
  }
  if (edits.rewardCatalog !== undefined) {
    config.rewardCatalog = edits.rewardCatalog;
  }
  if (edits.dailyQuestIds !== undefined) {
    config.dailyQuestIds = edits.dailyQuestIds;
  }
  if (edits.weeklyQuestIds !== undefined) {
    config.weeklyQuestIds = edits.weeklyQuestIds;
  }
  if (edits.dailyChests !== undefined) {
    config.dailyChests = edits.dailyChests;
  }
  if (edits.weeklyChests !== undefined) {
    config.weeklyChests = edits.weeklyChests;
  }
  if (edits.signIn !== undefined) {
    config.signIn = edits.signIn;
  }
  if (edits.onboarding !== undefined) {
    config.onboarding = edits.onboarding;
  }
  if (edits.events !== undefined) {
    config.events = edits.events;
  }
  if (edits.shop !== undefined) {
    config.shop = edits.shop;
  }
  if (edits.gacha !== undefined) config.gacha = edits.gacha;
  if (edits.campaign !== undefined) config.campaign = edits.campaign;
  if (edits.townFeatures !== undefined) config.townFeatures = edits.townFeatures;
  if (edits.townSystems !== undefined) config.townSystems = edits.townSystems;
  if (edits.gameRules !== undefined) config.gameRules = edits.gameRules;
  if (edits.progression !== undefined) config.progression = edits.progression;
  if (edits.mail !== undefined) config.mail = edits.mail;
  if (edits.strings !== undefined) config.strings = edits.strings;
  if (edits.townBuildings !== undefined) {
    const prevIds = new Set((config.townBuildings?.buildings || []).map((b) => b?.id));
    const nextIds = new Set((edits.townBuildings.buildings || []).map((b) => b?.id));
    if (prevIds.size !== nextIds.size || [...prevIds].some((id) => !nextIds.has(id))) {
      throw new WorkspaceError(
        400,
        "Town building list must keep the same ids (use Sync town buildings from Unity to refresh art/tables)."
      );
    }
    config.townBuildings = edits.townBuildings;
  }

  const questIds = new Set((config.questCatalog || []).map((q) => q && q.id).filter(Boolean));
  config.dailyQuestIds = (config.dailyQuestIds || []).filter((id) => questIds.has(id));
  config.weeklyQuestIds = (config.weeklyQuestIds || []).filter((id) => questIds.has(id));

  const rewardIds = new Set((config.rewardCatalog || []).map((r) => r && r.id).filter(Boolean));
  const stripChestRewards = (list) =>
    (list || []).map((c) => ({
      ...c,
      rewardIds: (c.rewardIds || []).filter((id) => rewardIds.has(id)),
    }));
  config.dailyChests = stripChestRewards(config.dailyChests);
  config.weeklyChests = stripChestRewards(config.weeklyChests);
}

module.exports = { applyAdminEdits };