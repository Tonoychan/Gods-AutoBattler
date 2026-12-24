const path = require("path");

/** Where the admin tool keeps everything it writes. GODS_DATA_DIR on the hosted server (outside the git checkout,
 * so a git pull never meets a changed file); server/data on a dev PC. */
const DATA_DIR = process.env.GODS_DATA_DIR ? path.resolve(process.env.GODS_DATA_DIR) : path.join(__dirname, "..", "data");

/** The active Production blueprint the world server reads (its Gacha__BlueprintPath): beside the data when
 * GODS_DATA_DIR is set, else the tracked server/blueprint.json as before. */
const BLUEPRINT_PATH = process.env.GODS_DATA_DIR ? path.join(DATA_DIR, "blueprint.json") : path.join(__dirname, "..", "blueprint.json");

module.exports = { DATA_DIR, BLUEPRINT_PATH };
