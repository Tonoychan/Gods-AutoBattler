"use strict";

// The launch roster in every blueprint file: the 40 heroes of server/hero-combat.json (playable) are live, the rest are
// switched off (seasonal heroes for later), and nothing offers a switched-off hero. Run again after the roster changes:
//   node server/scripts/launch-40-heroes.js
const fs = require("fs");
const path = require("path");

const SERVER = path.join(__dirname, "..");
const read = (p) => JSON.parse(fs.readFileSync(p, "utf8").replace(/^\uFEFF/, ""));
const combat = read(path.join(SERVER, "hero-combat.json")).heroes;
const live = combat.filter((h) => h.playable).map((h) => h.id);
const isLive = new Set(live);
const REPLACE = { Kartik: "Ares", Saraswati: "Thoth", Agni: "Ganesha", Parvati: "Athena", Kubera: "DraugrFoe", Kamadeva: "RakshasaFoe" };
const swap = (id) => (isLive.has(id) || !REPLACE[id] ? id : REPLACE[id]);

function update(c) {
  c.heroes = c.heroes || [];
  for (const h of c.heroes) {
    const on = isLive.has(h.id);
    h.live = h.inSummonPool = h.inDeals = h.showInRoster = on;
    if (!on) h.notes = h.notes || "Seasonal hero: off at launch";
  }
  for (const id of live)
    if (!c.heroes.some((h) => h.id === id))
      c.heroes.push({ id, live: true, inSummonPool: true, inDeals: true, showInRoster: true, displayNameOverride: "", descriptionOverride: "", signatureSkillId: "", maxHealthOverride: null, notes: "" });
  if (c.signIn) c.signIn.monthHeroStartId = swap(c.signIn.monthHeroStartId);
  if (c.onboarding) {
    c.onboarding.thirdHeroId = swap(c.onboarding.thirdHeroId);
    if (Array.isArray(c.onboarding.level0EnemyIds)) c.onboarding.level0EnemyIds = c.onboarding.level0EnemyIds.map(swap);
  }
  const shop = c.shop || {};
  for (const b of shop.bundles || []) if (b && b.heroId) b.heroId = swap(b.heroId);
  if (Array.isArray(shop.heroPackEntries) && shop.heroPackEntries.length > 0) {
    const shape = shop.heroPackEntries[0];
    shop.heroPackEntries = shop.heroPackEntries.filter((e) => isLive.has(e.id));
    for (const id of live) if (!shop.heroPackEntries.some((e) => e.id === id)) shop.heroPackEntries.push({ ...shape, id, skuId: "com.gods.deals.pack.hero." + id.toLowerCase() });
  }
}

const dir = path.join(SERVER, "data", "workspaces");
const files = [path.join(SERVER, "blueprint.json")];
if (fs.existsSync(dir))
  for (const w of fs.readdirSync(dir)) for (const f of fs.readdirSync(path.join(dir, w))) if (f.endsWith(".json")) files.push(path.join(dir, w, f));
for (const f of files) {
  const c = read(f);
  update(c);
  fs.writeFileSync(f, JSON.stringify(c, null, 2) + "\n");
  console.log(path.relative(SERVER, f), c.heroes.filter((h) => h.live).length, "live of", c.heroes.length);
}
