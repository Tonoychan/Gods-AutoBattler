# World Map server

The authoritative server for the shared World Map (Docs/WorldMap.md). Default dev is this PC (`Sqlite`); **step 5.2**
adds **PostgreSQL**, Docker, and a configurable Unity API URL for HTTPS hosting.

## Local dev panel (Windows)

Double-click **`tools/StartWorldServerPanel.bat`** for start/stop plus a scrollable log of every HTTP request/response.
See `tools/WorldServerDevPanel/README.md` for a local test playbook (offline server, reconnect, cheat checks).

## Run
Needs the .NET 10 SDK (`winget install Microsoft.DotNet.SDK.10`).

    cd world-server
    dotnet run

It listens on http://localhost:5080 (`appsettings.json`). For full HTTP trace logs, use `ASPNETCORE_ENVIRONMENT=Development` (or the dev panel).

## Sign-in
Every endpoint except `/health` needs the player's UGS access token (`Authorization: Bearer <token>`). The server
checks it against Unity's public keys (JWKS), the issuer and the audience `upid:<project id>`, and reads the player
id from `sub`. In the game, `WorldServer.Me()` (Assets/Scripts/Account/WorldServer.cs) makes that call.

## Database
**SQLite (default):** file `data/game.db` (created on first run; git-ignored). `Database:Provider` = `Sqlite` in `appsettings.json`.

**PostgreSQL (hosted / Docker):** set `Database:Provider` = `Postgres` and `ConnectionStrings:Game` (see `appsettings.Postgres.json`).

Copy an existing local save into Postgres (creates schema on the target if needed):

```powershell
cd world-server
$env:ASPNETCORE_ENVIRONMENT="Postgres"   # or pass ConnectionStrings__Game=...
dotnet run -- migrate-sqlite-to-postgres
```

### Docker Compose (Postgres + API on :5080)
From repo root:

```powershell
docker compose -f world-server/docker-compose.yml up --build
```

Then in Unity set **Resources → WorldServerSettings** `baseUrl` to `http://localhost:5080` (or your public `https://…` URL behind a reverse proxy). `/health` reports `"database": "postgres"` when wired correctly.

Tables: step-4 player save (`players`, heroes/skills/progress) plus `world_player_castle` (shard castle row per player; filled from 5.3+).

## Endpoints
- `GET /health`: is it up.
- `GET /me`: the player id the server read from your token.
- `GET /wallet`: coins, gems, `seeded` (404 if this player has never bootstrapped).
- `POST /wallet/bootstrap` body `{ "coins", "gems" }`: one-time seed from the device save.
- `POST /wallet/spend` body `{ "kind": "coins"|"gems", "amount", "reason" }`: refuses if not enough.
- `POST /wallet/grant` body `{ "kind", "amount", "reason" }`: temporary until rewards are server-computed.

Unity routes coin/gem changes through `SaveSync` → these endpoints when signed in and the server is up; otherwise it queues and replays on the next sync.

### Heroes (step 4 slice 2)
- `GET /heroes`: owned ids, shard counts, per-hero `level` / `xp` / `rarity` (404 until bootstrapped).
- `POST /heroes/bootstrap` body `{ owned, shards: [{id,count}], progress: [{hero,level,xp,rarity}] }`: one-time device copy (requires wallet seeded).
- `POST /heroes/grant` `{ heroId }`, `POST /heroes/grant-shards` `{ heroId, count }`, `POST /heroes/spend-shards`, `POST /heroes/combine`, `POST /heroes/add-xp` `{ heroId, amount }`, `POST /heroes/star-up` `{ heroId }`.

Unity: `PlayerInventory` hero/shard APIs and `PlayerHeroes` XP / star-up → `SaveSync` (queue `saveSync.heroQueue`).

### Gacha (step 4 slice 3)
- Pool ids load from `Gacha:BlueprintPath` (default `../server/blueprint.json`, same `inSummonPool` flags as Unity).
- `POST /gacha/summon` body `{ pulls, coinCost, shrineLevel, forcedHero?, forcedHeroShards?, forcedSkillShards? }`: server checks coin cost vs shrine level, spends wallet, rolls with server RNG, applies hero + skill grants. Response: wallet, heroes, skills, `results[]`.
- `GET /skills` / `POST /skills/bootstrap` for owned equip skills and skill shards.

Unity uses server summon when signed in and `SaveSync.ServerReachable`; otherwise local `GachaBanner` rolls (offline).

### Progress (step 4 slice 4)
- `GET /progress`: campaign `highestCleared` / `selectedLevel`, plus JSON blobs for stars, buildings, research, quests.
- `POST /progress/bootstrap` / `POST /progress/push`: one-time device copy, then full snapshot pushes (`highestCleared` never decreases on server).

Unity: `SaveSync.SyncProgressAsync` after skills; local saves call `ScheduleProgressPush` / `FlushProgressPush`.

### Battle sim (step 1b.4+)
Run golden tests: `dotnet test battle-sim-tests/BattleSim.Tests.csproj` (from repo root).
- `POST /battle/simulate` body `{ seed, maxRounds, decideByHealth, targeting, keepLog, left[], right[] }` per unit: either raw `attack`…`luck`, `hp`, optional reactions — or **`heroId`**, **`level`**, **`rarity`** (stats from `../server/hero-combat.json`, same growth as Unity `Progression`); optional **`useUnique`**, **`uniqueSkillId`**, **`equippedSkillIds`** (skills from `../server/skill-combat.json`, export via Unity **Tools → Gods → Export Skill Combat Blueprint**).
- Shared formulas: `battle-sim/` (see Docs/BattleSim.md).

### World (step 5.1+)
- `GET /world/shard`: shard time + per-player castle row from `world_player_castle` (`online: true` when using this server).
- **Marches (5.3):** `POST /world/march/start` `{ squad, targetId, fromX, fromY, toX, toY, townHallLevel, rally, heroes[], heroesLoadout? }` (`heroesLoadout` = `{ "entries": [{ "hero", "equipped": [slot0, slot1, ...] }] }` from squad lineup); `POST /world/tick` or `GET /world/marches` returns `{ serverTime, marches[], events[] }` (`arrived` / `returned`). Travel time uses server UTC (same `SecondsPerTile` as `WorldRules`).
- Unity: when signed in and save sync succeeded, `OnlineWorldService` sends marches to the server.
- **Castle attacks (5.4):** `POST /world/castles/sync` uploads bot castles; on march arrive at `c*` targets the server runs `QuickBattleSim`, grants coins/honor/hero XP, returns `castle_fight` on tick.
- **Beast / coin PvE (5.5):** `POST /world/sites/sync` for `m*` / `p*` sites; on arrive the server sims, grants coins (and gems/shards/XP for beasts), sets respawn; returns `pveFights[]` on tick.
- **Neutral buildings (5.6):** `POST /world/buildings/sync` for `b*` sites; one lineup per march arrive, 2 h lock, max 2 beats per player per lock; capture grants coins/gems; returns `buildingFights[]` on tick.
- **Rally bosses (5.7):** `POST /world/bosses/sync` for `r*` bosses; rally marches send `joinedJson`; on arrive squads fight in power order with boss HP carrying via sim `rightHp`; returns `rallyFights[]` on tick.
- **Shard chat (5.8):** `GET /world/chat?channel=global|alliance`, `POST /world/chat/send` (280 chars); alliance channel keyed by tag.
- **Unity online policy (5.9):** `WorldServerSettings.useOnlineWorld` + `connectivityMode`; map stays local, fights/marches use this server when reachable (`World.AuthoritativeWorld`).

## Multi-player tests (local only)
`python -I tools/server-tests/test_<name>.py` from the repo root. Each test starts its own server on port 5081 with a
fresh SQLite file in a temp folder (your `data/game.db` is never touched) and plays as several fake players. That
works through `DevAuth`: only in the Development environment with `--DevAuth=true`, the header `X-Dev-Player: <name>`
signs a request in as player `dev-<name>` without a UGS token. Never set DevAuth on a hosted server.
