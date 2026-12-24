"use strict";

// Makes the Development version "Dev_Default" (user, 2026-12-24): the blueprint committed in the repo
// (server/blueprint.json), which the ensure-* scripts keep filled with every section's built-in defaults.
// A clean start to clone from. Never changes another version; an existing Dev_Default is left as it is.
// Run: node scripts/make-dev-default.js   (honours GODS_DATA_DIR like the server)

const fs = require("fs");
const path = require("path");
const workspaces = require("../lib/workspaces");
const { validateBlueprint } = require("../lib/validate");

const NAME = "Dev_Default";

async function main() {
  const config = JSON.parse(fs.readFileSync(path.join(__dirname, "..", "blueprint.json"), "utf8").replace(/^\uFEFF/, ""));
  const errors = validateBlueprint(config);
  if (errors.length) throw new Error("The repo blueprint doesn't pass validation:\n  " + errors.join("\n  "));
  try {
    await workspaces.createWorkspace({
      environment: "Development",
      name: NAME,
      author: "defaults",
      sourceConfig: config,
      basedOnVersion: config.version,
      clonedFrom: "server/blueprint.json (defaults)",
    });
    console.log(`Created Development/${NAME} from server/blueprint.json (version ${config.version}, ${config.heroes.length} heroes).`);
  } catch (err) {
    if (err.status !== 409) throw err;
    console.log(`Development/${NAME} already exists: left as it is.`);
  }
}

main().catch((err) => {
  console.error(err.message || err);
  process.exit(1);
});
