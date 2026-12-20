"use strict";

/** Back-compat: older blueprints omit allowTutorial (treat as on). */
const EXT_DEFAULTS = {
  allowTutorial: true,
  allowWorldMap: true,
  allowAlliances: true,
  allowArena: true,
  allowUnrankedPvp: true,
  allowRankedPvp: true,
  allowChat: true,
  allowRealMoneyIap: true,
};

function normalizeFeatureFlags(config) {
  if (!config?.featureFlags) return config;
  for (const [k, v] of Object.entries(EXT_DEFAULTS)) {
    if (config.featureFlags[k] === undefined) config.featureFlags[k] = v;
  }
  return config;
}

module.exports = { normalizeFeatureFlags };