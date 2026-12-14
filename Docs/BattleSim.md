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
- **1b.7:** `server/skill-combat.json` + **SkillCombatCatalog**; simulate units support `equippedSkillIds`, hero `uniqueSkillId`; **Tools → Gods → Export Skill Combat Blueprint**
- **1b.8:** Full **status effect** port (`HeroStatusEffects`, effect `components` in JSON + export); round-end DoT/HoT; stun/bind/silence/disarm/confuse in turn loop
- **1b.9:** **Summons** in `SimBattleRunner` (lifetime, catalog stats by prefab/hero id, one-at-a-time); death clears summon slots and auras
- **1b.10:** Online marches send **squad skill loadouts** (`heroesLoadout` on `/world/march/start`); server `BuildAttackers` applies equipped skills in map fights
- **1b.11 Unity parity (2026-12-14):** 24 fights recorded in Unity replay hit for hit on the server (see *Unity parity*).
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
| **1b.7** | ~~Equip / unique skills on sim units~~ **done** (`server/skill-combat.json`, `SkillCombatCatalog`, `equippedSkillIds` on simulate) |
| **1b.8** | ~~Status ticks + components~~ **done** (linked Unity effect components, `TickRoundEnd`, blueprint export) |
| **1b.9** | ~~Summons~~ **done** (basic lifetime + `hero-combat.json` stats by summon prefab id) |
| **1b.10** | ~~March loadouts online~~ **done** (`heroesLoadout`, `SquadLoadout` in march meta) |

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

## Unity parity
`battle-sim-tests/Fixtures/Parity/*.json` are real Unity fights: **Tools → Gods → Export Battle Parity Fixtures** (run it
in **Play mode**: heroes need Awake; back up the save first) plays 24 fixed matchups through `QuickBattle.Run` (duels,
3v3, 5v5, equipped skills at level 1 and 5, random 4x4 cells) and writes teams + Unity's outcome, rounds, survivors,
HP and log. `UnityParityTests` replays them on `SimBattleRunner` and checks the results plus the **HP trail** (every
`(hp/max HP` in the log, in order; the two logs are worded differently). 24/24 match.
```bash
dotnet test battle-sim-tests --filter Category=Parity
PARITY_DUMP=<dir> dotnet test battle-sim-tests --filter Category=Parity   # writes both logs per fight for diffing
```
After changing battle rules or skill/hero data in Unity: re-export **Hero Combat** + **Skill Combat** JSON, re-record the
parity fixtures, and run the tests. A failure names the first hit that differs.

What the parity work fixed on the server (2026-12-14): `hero-combat.json` had no unique skills (now exported, with
`attackStyle`/`rangedShot` and summon heroes like Hamsa); skill levels (`SkillCombatCatalog.AtLevel`, same scaling as
`SkillScaler`; `FightUnit.EquippedSkillLevels`); Mirror / With Attack skills land on the attack; the defender's "when
attacked" answers; a replaced attack counts for "every Nth attack"; confusion as Unity; "ally would die" saves
(`HeroHealth.LethalDamageInterceptor`); damaging skills consume on-attack buffs; passives applied once; end of round
order; summons placed and actually summoned (prefab id was dropped); grid positions (nearest picks, chain order of
travelling bolts, `vfxStyle` exported); effect flags `countsTurns` / `endsWhenCasterFalls` exported; fall triggers
(Bloodlust) queued; summons not counted in `RightHp`; stat growth in explicit double maths in **both** Unity and the
server (Mono computes float in double, IL2CPP/.NET don't: 10 x 3.15 rounded to 32 in the editor, 31 elsewhere).

Not covered by the fixtures: Unity's other attack modes (fights use melee + front line), research bonuses (server
has none yet), skills a matchup never rolled. Add matchups to `BattleParityExport` when new skills land.