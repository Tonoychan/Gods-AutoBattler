# World Map: design and build plan

Agreed with the user 2026-12-13. This is the top-priority feature, ahead of the VFX review (which restarts later
because the characters are getting an art upgrade). The user leaves ALL server work to the agent: design, code,
hosting and setup. When something needs the user personally (accounts, payment, store consoles), give exact
numbered steps.

Design canvas (look only, not final art): https://claude.ai/artifact/RHSARS4f8wpaRfpGFeXUbN

## The idea
A 4X-lite shared world like Rise of Kingdoms, but with heroes only: no food, wood, stone, iron, troops or extra
buildings. Every player has a Player-Castle on a land-only map, sends squads of 5 heroes around in real time, fights
beasts, raids coin points, rallies on giant bosses and captures Neutral-Buildings with their alliance.

## Terms
- **Player-Castle**: a player's own castle on the map. It is the Town: tapping it opens the current Town scene, and
  the Town scene gets a World Map button.
- **Neutral-Building**: a camp or building on the map, held by bots at first and captured by alliances after.
- **Squad**: exactly the existing Lineup (4x4 grid, 5 heroes, equipped skills). Every fight uses the existing
  auto-battle.
- **Squad power**: the existing Lineup power shown in Unranked/Ranked PvP (`Pvp.LineupPower`). The server computes
  it itself.
- Alliance ranks: the existing Leader / Officer / Member.

## Servers
- Real time: players see each other's squads move.
- 100 players per server; a new server opens when one is full. Servers will be merged later.
- Platforms: Android and iOS first, Steam later.
- Login: Unity Gaming Services Authentication (Guest, Google, Apple ID).
- Chat: Global (per server) and Alliance.

## Squads and heroes
- March slots unlock with Town Hall level.
- A hero is in one squad at a time and can't be in the castle defence and a march at once.
- A hero that loses a fight is **down for 15 minutes** (same for every hero), skippable with gems.
- March speed differs per player and is raised by research.
- No interception for now: fights happen only at fixed points (castles, beasts, coin points, buildings). Marches are
  stored as "from A to B, start time, speed" so interception can be added later. The user has a coin-point idea
  that depends on it.

## Player-Castle attacks
- Anyone can attack anyone.
- The winner gets a slice of the defender's coins, a large amount of hero XP and Honor Points. Defenders earn
  points for defensive wins. The loser's heroes are down for 15 minutes.
- If the defender's heroes are down, the castle fights with whatever is left of the defence lineup (possibly empty).
- If a castle is hit 3-4 times within an hour, it is auto-teleported to a random empty spot and gets an 8 h shield.
  (The user wants to support paying players.)
- Shields can also be earned or bought. Attacking breaks your own shield.
- Manual teleport exists too.

## PvE
- **Beasts**: each has a lineup and a level, and they respawn. Rise of Kingdoms rules: beat a level to unlock the
  next (assumed, not confirmed).
- **Coin points**: one fight, coins paid at once.
- PvE pays coins, gems, XP and shards.
- **Rally beasts** (Rise of Kingdoms style), a single-hero boss like the current alliance boss:
  - Any member can start a rally. Everyone gathers at the leader's Player-Castle and marches at the leader's speed.
  - At the boss, squads fight 1v1 one after another, strongest squad power first. The boss's HP carries over
    between them.
  - Rally wins: nobody gets the down penalty, and everyone gets equal rewards.
  - Rally fails: every squad gets the down penalty.
  - The boss's HP stays damaged until its despawn timer, so weaker alliances can chip at it. Several alliances can
    hit the same boss, and kill steals are allowed.

## Neutral-Buildings (alliance events, alliance members only)
- Per server: 10 small, 6 medium, 4 big and 1 Throne (21 in all). With 5 alliances of 20, each can hold at least
  one. 21 x 5 lineups = 105 > 100 players, so the map can never all be defended at once.
- The Throne works like the Rise of Kingdoms King: titles and buffs.
- All open on day 1. Keep this a setting (staged opening may come later).
- **First capture**: beat the 5-squad bot garrison.
- **On capture**: the building gets a 1-day shield. Players who beat at least one defending lineup get the exclusive
  capture rewards. Every alliance member gets small rewards plus the building's buffs and coin income.
- **Defence**: up to 5 lineups, each from a different member, as saved snapshots (like the current Alliance Wars
  defence), so those heroes stay free to do anything.
  - Any member can set a lineup; only the Leader/Officers can remove one.
  - A member can hold only ONE building defence lineup across all buildings.
  - An unfilled slot stays empty (no bot fill).
- **Attack**: attackable 24/7 except during the 1-day shield after an owner change.
  - The first attack on any lineup locks all 5 for 2 h: defenders can't change them.
  - During the lock, attackers can attack any number of times, but one player beats at most 2 lineups per lock
    (anti-whale cap, confirmed), so a capture needs 3+ players. Beaten lineups stay beaten.
  - All 5 beaten: the building changes hands, with a new 1-day shield.
  - If the 2 h lock ends first, defender health and lineups reset.
  - Losing attackers get the 15-minute down penalty.
  - Outside a lock, defenders can set or change lineups any time.
- Honor Points are spent in an Honor shop.

## Still open (ask the user)
- Beast level unlock: confirm the Rise of Kingdoms rule.
- All numbers (coin slice %, XP, Honor, shield prices, gem skip cost, march speeds, spawn rates) are tuning values
  and belong in one place (the server blueprint).

## Technical findings (2026-12-13)
Combat can't run on a server yet:
- `Battle/BattleManager.cs` (MonoBehaviour, about 1,300 lines) mixes rules with coroutines that wait on
  `WaitForSeconds` and on visuals.
- `Battle/HeroCombatant.cs` lands hits through animation callbacks.
- About 24 rolls use the unseeded `UnityEngine.Random`.

Skills, status effects and damage math are mostly plain logic, and hero/skill data already comes from the server
blueprint.

## Build plan
1. **Seeded, instant battles**. Split in two:
   - **1a: DONE 2026-12-13.**
     - Every battle-rule roll goes through `BattleRandom` (seeded per fight; visuals keep `UnityEngine.Random`).
     - `BattleManager` has `Seed` / `LastSeed`, `Recorded` (log lines as a list) and `RunInstant()`: the same
       coroutines run in one frame with no waits, animations, sounds or effects (`BattleVisuals.Quiet`).
     - `QuickBattle.Run(request, seed)` spawns the teams hidden (shared `BattleSetup`, also used by
       `LevelBattleController`), fights and cleans up (~50 ms a fight). `CustomBattle.Request.seed` replays a fight
       in the Battle scene.
     - Checked in Play mode: same seed twice gives an identical log (5 seeds); the animated Battle scene with the
       same seed gives the same log as the instant fight, line for line (2 matchups, 195 and 221 lines).
       Self-check: `QuickBattle.SelfCheck(request, seed)`.
     - Not covered yet: `QuickBattle` puts the player's team on the left; bot-vs-bot (units on both sides) gets
       added in step 2 when it is needed.
   - **1b: before step 5.** Port the rules to pure C# (no UnityEngine) so the .NET server runs the same fights.
     Done late on purpose: it touches about 5,000 lines (every skill, trigger and effect works on `HeroCombatant`
     MonoBehaviours), and the skills are about to change with the hero art upgrade.
2. **Offline World Map**, behind an `IWorldService` with a local bot implementation (same pattern as
   `IAllianceService` / `LocalAllianceService`): map scene, Player-Castles, marches, beasts, coin points,
   Neutral-Buildings with bot garrisons and bot alliances, rallies, shields and teleports, down timers, Honor shop.
   Tune it before any server cost. **Done 2026-12-13** (slices 2.1-2.6; see Docs/HANDOFF.md for where each part lives).
3. **Accounts**: UGS Authentication in the client. Server project skeleton plus deploy. **Done 2026-12-13** as guest sign-in
   plus a local server (`world-server/`); deploy waits for step 5 hosting; Google / Apple sign-in waits for the user's store accounts.
4. **Server-owned save**: everything that can be moved (heroes, currencies, gacha rolls, progress), so edited saves
   can't enter the shared world.
5. **Online world**: an authoritative world server that runs marches, timers, battles (shares the BattleSim source,
   so it is .NET) and chat.
6. **Alliances online** (replace `LocalAllianceService`). Then server merges, then Steam.
