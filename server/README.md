# Gods Auto Battler — blueprint server (Server Driven Data)

Local Node/Express server for **Live** game blueprint JSON, **draft workspaces**, and a small browser admin UI (same idea as Pinata Pop's `server/`).

**Local development only for now** — no authentication. Do not expose on the public internet until login and HTTPS are added.

## Requirements

- Node.js 20+ and npm (you have these)
- From this folder: `npm install`

## Run

```bash
cd server
npm install
npm run dev
```

Open **http://localhost:3000** for the admin UI.

## Named dev versions (dev1.1, dev2.2, …)

Each **version** is a full blueprint copy stored under `data/workspaces/<name>.json`. Names can use dots (`dev1.1`).

- **Live** = what production builds use when Unity **Blueprint Version** is empty.
- **+ New version** clones from the version you are viewing (or from Live).
- **Publish to Live** promotes one version to `blueprint.json`.

API: `GET /blueprint?version=dev1.1` (alias: `?workspace=`).

## Unity

Asset: `Assets/Resources/ServerBlueprintSettings.asset`

- **Base URL:** `http://localhost:3000`
- **Blueprint Version:** e.g. `dev1.1` — must **exactly** match admin. Empty = Live.
- Town fetches on Play; Profile → Settings shows `Blueprint dev1.1 vN`.

Workflow:

1. Admin: **+ New version** → `dev1.1`, `dev2.1`, `dev2.2` — configure each, **Save all heroes**.
2. Unity: set **Blueprint Version** to `dev1.1`, Play, test roster.
3. Change to `dev2.1`, Play again — no server publish needed between tests.
4. **Publish to Live** only when ready for real players; clear Blueprint Version in release builds.

## Workspaces

- **Live** = `blueprint.json` in this folder
- **Drafts** = copies under `data/workspaces/` (gitignored)
- **Publish** promotes a draft to Live (409 if Live changed unless `force: true`)

## API

| Method | Path | Purpose |
|--------|------|---------|
| GET | `/health` | Liveness |
| GET | `/blueprint` | Full blueprint (`?workspace=name` for draft) |
| PUT | `/blueprint/featureFlags` | Update flags |
| PUT | `/blueprint/heroes` | Replace all hero rows `{ heroes: [...] }` (admin **Save all heroes**, draft only) |
| PUT | `/blueprint/skills` | Replace all equip skill rows `{ skills: [...] }` (admin **Save all skills**, draft only) |
| PUT | `/blueprint/heroes/:id` | Update one hero (API only) |
| GET | `/workspaces` | List drafts + Live version |
| POST | `/workspaces` | Create draft `{ name, author?, cloneFrom? }` |
| DELETE | `/workspaces/:name` | Delete draft |
| POST | `/workspaces/:name/publish` | Publish draft to Live |

## Files

- `server.js` — Express app
- `blueprint.json` — Live data (committed)
- `lib/validate.js` — validation before save
- `lib/workspaces.js` — draft storage
- `public/` — admin UI

## Next expansions

Quests, events, shop/IAP, popups — new blueprint sections + admin tabs, same publish/workspace model.