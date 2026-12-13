# BattleSim (step 1b) and online world slices (step 5)

## Step 1b goal
The .NET world server must run the **same** fights as Unity `QuickBattle` / `BattleManager.RunInstant()` (seeded,
logged, skill-complete). Unity keeps visuals; rules live in **shared or ported** C#.

## Current state
- **1b.1:** `battle-sim/` class library (net10): **CombatFormulas**, **HeroStats**, **SimRng**, **MeleeSimulator**
- **1b.2:** **SimHealth** (shield/heal), **SimHitEffects**, **CombatHit** (lifesteal/thorns/counter/share damage), **CombatHit.Tick** (DoT shape)
- **1b.3:** POCO **HeroCombatant** / **SkillContext**; Unity **SkillActions.cs** compiles in `battle-sim`; **Combat** + **SkillExecutor** + **SimInstantBattle**
- **1b.4:** **SimBattleRunner** sync turn loop (rounds, 10-round cycles, FrontLine targeting, extra attacks, on-turn / after-attack skills); **QuickBattleSim**; `/battle/simulate` uses it
- **1b.5:** `battle-sim-tests/` xUnit golden fixtures (`Fixtures/*.json`); `dotnet test`; Unity **Tools → Gods → Export Battle Golden Fixture**
- **1b.6:** `server/hero-combat.json` + **HeroCombatCatalog** / **Progression** in `battle-sim`; `/battle/simulate` units may use `heroId`, `level`, `rarity`; Unity **Tools → Gods → Export Hero Combat Blueprint**
- **Melee-only**: no equip skills, status stacks, summons, skill cycles — not parity with full `QuickBattle` yet
- `POST /battle/simulate` on world-server (auth): dev endpoint for melee sim JSON
- **5.1:** Unity `OnlineWorldService` wraps `LocalWorldService`; `GET /world/shard` returns stub metadata (coords −1 until server map)

## 1b roadmap (commit in order)
| Slice | Work |
|-------|------|
| **1b.1** | `battle-sim` + formulas + melee sim + `/battle/simulate` (this commit) |
| **1b.2** | ~~Port health/shields, `Combat.Hit` reactions~~ **done** (`Combat/CombatHit.cs`, `CombatPipelineCheck`) |
| **1b.3** | ~~POCO combatants + compile `SkillActions`~~ **done** (`battle-sim/Ported`, linked `SkillActions.cs`, `SkillExecutor`) |
| **1b.4** | ~~`BattleManager` turn loop~~ **done** (`SimBattleRunner`, `QuickBattleSim`; reactions/round-start skills stubbed) |
| **1b.5** | ~~Golden tests~~ **done** (`battle-sim-tests`, `GoldenFixture`; re-record with `RECORD_GOLDEN=1`) |
| **1b.6** | ~~Hero data from blueprint JSON~~ **done** (`server/hero-combat.json`, `HeroCombatCatalog`, `heroId` on simulate) |

**Do not** replace `QuickBattle` in Unity until 1b.5 passes on representative fights (tutorial, world map, PvP).

## Step 5 slices (after 1b is far enough for map fights)
| Slice | Work |
|-------|------|
| **5.1** | `OnlineWorldService` client stub + `GET /world/shard` (shard id, server time, player castle summary) |
| **5.2** | ~~Postgres + deploy + client URL~~ **done** (dual DB, Docker, `WorldServerSettings`, `world_player_castle`, migrate CLI) |
| **5.3** | ~~Authoritative **marches**~~ **done** (`world_march`, `/world/march/start`, `/world/tick`; client fights on arrive until 5.4/5.5) |
| **5.4** | ~~**Castle attack** on server~~ **done** (`world_map_castle`, `QuickBattleSim`, coins/honor/xp on server) |
| **5.5** | ~~Beasts / coin points PvE~~ **done** (`world_map_site`, `QuickBattleSim`, coins/gems/shards/XP on server) |
| **5.6** | ~~Neutral buildings + locks~~ **done** (`world_map_building`, lock/2-beat cap, capture shield, server grants) |
| **5.7** | ~~Rallies + boss HP carry~~ **done** (`world_map_boss`, chained sim `rightHp`, `joinedJson`, `rallyFights`) |
| **5.8** | ~~Shard chat~~ **done** (`shard_chat`, `GET/POST /world/chat`, global + alliance hook) |
| **5.9** | ~~Online world policy~~ **done** (`WorldServerSettings` connectivity mode, no double local/server fights) |

Default dev stays **SQLite**; use **Postgres** via `appsettings.Postgres.json`, Docker Compose, or hosted deploy. Slices **5.3+** use the same schema on Postgres.

## Golden tests (1b.5)
```bash
dotnet test battle-sim-tests/BattleSim.Tests.csproj
```
Re-record server baselines after intentional sim changes:
```powershell
$env:RECORD_GOLDEN="1"; dotnet test battle-sim-tests/BattleSim.Tests.csproj --filter Record_all
```
Unity: **Tools → Gods → Export Battle Golden Fixture** writes QuickBattle log + metadata; fill `left`/`right` stats from a report (see `Fixtures/fast-vs-slow.json`).

## Unity parity (ongoing)
1. `QuickBattle.SelfCheck(request, seed)` — same seed twice in Unity.
2. When server matches Unity, fixture `expected.log` can be copied from export; until then golden tests lock **server** behavior.