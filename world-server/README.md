# World Map server

The authoritative server for the shared World Map (Docs/WorldMap.md, step 3+). Runs on this PC for now; hosting is
picked at step 5.

## Run
Needs the .NET 10 SDK (`winget install Microsoft.DotNet.SDK.10`).

    cd world-server
    dotnet run

It listens on http://localhost:5080 (`appsettings.json`).

## Sign-in
Every endpoint except `/health` needs the player's UGS access token (`Authorization: Bearer <token>`). The server
checks it against Unity's public keys (JWKS), the issuer and the audience `upid:<project id>`, and reads the player
id from `sub`. In the game, `WorldServer.Me()` (Assets/Scripts/Account/WorldServer.cs) makes that call.

## Database
SQLite file `data/game.db` (created on first run; git-ignored). Step 4 stores server-owned wallet rows per UGS player id.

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

### Battle sim (step 1b.1–1b.2, melee + hit reactions)
- `POST /battle/simulate` body `{ seed, maxRounds, decideByHealth, targeting, keepLog, left[], right[] }` units: stats, hp, optional `shield`, `reflectPercent`, `lifestealPercent`, `counterChancePercent`, `counterPower`, `shareDamagePercent`.
- Shared formulas: `battle-sim/` (see Docs/BattleSim.md).

### World (step 5.1 stub)
- `GET /world/shard`: placeholder JSON until authoritative map sync lands.
