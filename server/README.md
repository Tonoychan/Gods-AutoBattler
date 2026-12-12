# Gods Auto Battler — blueprint server (Server Driven Data)

Local Node/Express server for blueprint JSON, **Production / Staging / Development** versions, draft editing, and a browser admin UI.

**Local development only** — no authentication. Do not expose on the public internet until login and HTTPS are added.

## Requirements

- Node.js 20+ and npm
- From this folder: `npm install`

## Run

```bash
cd server
npm install
npm run dev
```

Open **http://localhost:3000** for the admin UI.

## Environments and versions

| Environment   | Unity `ServerBlueprintSettings` | Blueprint URL |
|---------------|----------------------------------|---------------|
| **Production** | `environment = Production`, version **empty** = active prod snapshot | `GET /blueprint?environment=Production` |
| **Staging**    | `environment = Staging`, **version required** (e.g. `staging_1.0`) | `?environment=Staging&version=...` |
| **Development**| `environment = Development`, **version required** (e.g. `dev_1.0`) | `?environment=Development&version=...` |

- **Saved** JSON (`<version>.json`) is what Unity and builds load.
- **Draft** JSON (`<version>.draft.json`) is what the admin edits until **Save Blueprint**.
- Admin loads draft with `?draft=1`; clients never use draft.

**Create version** clones the version you are viewing (or Production live data if none).

**Save Blueprint** validates, commits draft → saved, bumps `version` rev.

**Production only:** Save can also set **active for players** (mirrors to committed `blueprint.json` for legacy tools).

Storage: `data/workspaces/<Environment>/<name>.json` (gitignored except seed/migration).

## Unity

Asset: `Assets/Resources/ServerBlueprintSettings.asset`

- **Base URL:** `http://localhost:3000`
- **Environment** + **Blueprint version** must match admin for Staging/Development.
- **Fetch on Play** — Town shows a short loading bar while fetching; use `TownController > Skip Blueprint Fetch` or turn off fetch on the asset for offline play.

Profile shows loaded blueprint label when fetch succeeded.

## Admin tabs

| Tab | Purpose |
|-----|---------|
| Heroes / Skills | Live flags, summon/deals/roster; **Sync list from Unity** adds new asset ids / removes deleted ones (draft). |
| Quest data | Catalog rows (add/remove); Daily/Weekly boards reference catalog ids. |
| Rewards | Reward catalog (chests + sign-in days reference ids). |
| Daily / Weekly | Quest order + activity chests (1–5, increasing points). |
| Calendar | Sign-in: 1–31 days, add/remove rows, month hero + reward ids. |
| Feature flags | Maintenance, summon, shop. |

All tabs save together via **Save Blueprint**.

## CLI maintenance (repo root relative paths)

```bash
npm run ensure-heroes   # merge Assets/Heroes/Definitions into all blueprint files
npm run ensure-skills   # merge Assets/Heroes/Skills/Equip
npm run ensure-quests   # seed quest catalog + chest reward ids
npm run ensure-signin   # seed sign-in rewards + day list (max 31)
```

## API (summary)

| Method | Path | Purpose |
|--------|------|---------|
| GET | `/health` | Liveness |
| GET | `/unity-catalog` | Hero + skill id lists scanned from `Assets/` |
| GET | `/blueprint` | Saved blueprint (`environment`, `version`, optional `draft=1`) |
| GET | `/workspaces` | List versions (`?environment=Development`) |
| POST | `/workspaces` | Create version `{ environment, name, cloneFrom }` |
| POST | `.../save-blueprint` | Validate + save draft `{ admin, setActiveProduction? }` |
| POST | `.../sync-unity-catalog` | Draft sync `{ heroes?: true, skills?: true }` |
| POST | `.../discard-draft` | Reload draft from last save |
| DELETE | `.../:environment/:name` | Delete version |
| POST | `/workspaces/Production/:name/activate` | Set active Production without re-saving |

Per-section `PUT /blueprint/*` routes still exist for API clients; the admin UI uses **Save Blueprint** only.

## Files

- `server.js` — Express app
- `blueprint.json` — Legacy Production mirror (updated when active prod saves)
- `lib/validate.js`, `lib/workspaces.js`, `lib/unityCatalog.js`, `lib/applyAdminEdits.js`
- `public/` — Admin UI
- `scripts/ensure-*.js` — Batch blueprint maintenance

## Planned expansions

Deals packs, gacha banners, store SKUs, story-quest overrides — new blueprint sections + tabs, same version model.