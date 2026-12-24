# Gods AutoBattler: events build spec

Dec 22, 2026 · @Tonoy Games

## Scope and decisions

Build 22 events on top of one shared event foundation, in the phase order below. Six more events are planned for a later phase. Everything else from the ideas doc is dropped. Numbers in this spec are first drafts: put each one in blueprint data so it can be tuned from the admin without a game update.

**The 22 events to build**

| # | Event | Kind | Effort |
| --- | --- | --- | --- |
| 24 | Event token shop | Foundation | S |
| 23 | Power Surge | Progression | S |
| 32 | New player 7-day tasks | New player | M |
| 21 | Lift Govardhan | Server goal | S |
| 34 | Myth Quiz | Daily | S |
| 25 | Divine Path battle pass | Progression | M |
| 3 | Asura Boss Rush | Solo PvE | S |
| 6 | Shiva’s Tandava speed trial | Solo PvE | S |
| 1 | Trial of the Trimurti tower | Solo PvE | M |
| 17 | Battle Honors | World Map | S |
| 15 | Asura Invasion | World Map | M |
| 16 | Kubera’s Treasure Hunt | World Map | M |
| 20 | Alliance Duel | Alliance | M |
| 33 | Moksha Patam board | Light | M |
| 10 | Mirror Brawl | PvP | M |
| 9 | Kurukshetra Draft | PvP | L |
| 8 | Relic Labyrinth | Solo PvE | L |
| 19 | Samudra Manthan battleground | Alliance war | L |
| 36 | Kingdom vs Kingdom, monthly | Kingdom war | L |
| 38 | Barbarian Siege | Alliance defence | M |
| 39 | Dragon Feast | World Map | M |
| 40 | Kingdom Knockout | PvP | L |

The event numbers match the ideas doc, so either doc can be used to look an event up.

**Later phase:** Pantheon Days (2), Ravana’s Ten Heads (4), Cosmic Omens (12), Rate-up summon festival (26), Festival heroes return (27), Kubera’s Wheel (31).

**Dropped:** 5, 7, 11, 13, 14, 18, 22, 28, 29, 30, 35, and the separate Alliance Battleground (37), whose design now lives in Samudra Manthan (19).

**Decisions made (2026-12-22)**

- Samudra Manthan (19) is the alliance-vs-alliance battleground: 1 day of registration, then a 1-hour fight on a separate map with buildings, Point Depots and the Amrit pot, scored by points.
- The monthly KvK (36) uses the same battle scene with a bigger map.
- Team sizes for both wars are blueprint settings, not fixed numbers.
- KvK has an elected King: alliance leaders of the kingdom vote.
- The 6 Maybe events are a later phase, described briefly at the end.

## Rules for Claude Code

Follow the project’s existing rules first; this list repeats the ones that matter most for event work.

1. Read `AGENTS.md` and the START HERE section of `Docs/HANDOFF.md` before starting. Branches, commit rules and what never to commit are there.
2. Build one event (or one foundation part) at a time. Show it in Play mode, let the user look, fix, then move on. Commit after every verified change.
3. Back up the PlayerPrefs save before any test that changes progress, and restore it after (registry key in `HANDOFF.md`).
4. **The server decides.** Every reward, roll, score, fight result and leaderboard entry is computed on the world server (`world-server/`, .NET), with fights run by `battle-sim`. The device only shows results. Online purchases paid on the server must report quests themselves (see the `Quests.Spend` note in `HANDOFF.md`).
5. **Data, not code.** Event schedules, rewards, point values, odds and team sizes live in the blueprint (`server/`, edited in the admin) and are read through `ServerDriven/` classes like `BlueprintEvents` and `BlueprintLiveOps`.
6. **UI:** every new screen is a parchment prefab built by an editor builder in `Assets/Editor/UI/HyperCasualKit.*.cs`, with a View script in `Assets/Scripts/UI/Views` that only binds data. Follow the design boards; animate changes (bars fill, rewards fly and count up); rows that refresh every second are reused, never destroyed and recreated.
7. **No blocking server calls** on the main thread. Use the existing async `WorldServer` patterns.
8. Show odds wherever a reward is random and can be paid for (Moksha Patam dice, any chest bought with gems).
9. Add a debug menu entry (`Town/DebugMenu.cs`) for every event: start it now, end it now, add points, add tokens. Testing week-long events needs this.
10. Update `Docs/HANDOFF.md` when an event is done, as the project already does.

## Shared foundation

Build these six parts before any single event. Almost every event is a schedule entry plus counters, tiers and tokens, so most events become small once these exist.

### F1. Event schedule

- A blueprint list `events.schedule[]`: `{ id, type, startUtc, endUtc, config }`. `type` names the event (`powerSurge`, `bossRush`, `tower`...). `config` holds that event’s own numbers.
- Repeating events use a rule instead of fixed dates, e.g. `repeat: weekly, startDay: Mon, startTime: 00:00`, `repeat: monthly`.
- The world server answers `GET /events/active` with the events running now and the next 7 days, plus the player’s progress in each.
- Time is server time (UTC). The client shows countdowns in local time.

### F2. Event tokens and the token shop (event 24)

- A new currency `eventTokens` in `PlayerInventory` and the server wallet, granted and spent only through the server, like coins.
- Every event in this spec pays tokens. Amounts live in each event’s config.
- Token shop: a new tab in the Store (or Events) screen, built on `BlueprintShop` and the existing shop cards. Items have a stock limit per week. The shop list rotates weekly from the blueprint.
- At the weekly reset (Monday 00:00 UTC), unspent tokens convert to coins at a blueprint rate (default 10 tokens = 100 coins), then reset to 0. Show a warning on Sunday.
- Shop contents (draft): hero shards, skill shards, Food / Wood / Stone packs, build and research speed-ups, summon tickets, one avatar frame a week.

### F3. Activity counters

- One server-side function `Activity.Report(player, kind, amount)` that every action already calls or should call: `buildPower`, `researchPower`, `summon`, `heroLevel`, `heroStar`, `skillUpgrade`, `campaignWin`, `pveWin`, `pvpWin`, `mapFight`, `beastKill`, `rallyJoin`, `castleWin`, `defenceWin`, `gurukulHours`, `tirthaDone`, `coinsSpent`, `gemsSpent`.
- Start from the quest counters (`Quests`) that already track most of these, and send them to the server.
- Events subscribe to kinds: Power Surge, Alliance Duel, Battle Honors, Lift Govardhan, the battle pass and KvK preparation all read from this one stream. No event counts actions on its own.

### F4. Leaderboards and reward tiers

- Generic server tables: `event_score (eventId, scope, ownerId, score, updatedAt)` where scope is `player`, `alliance` or `kingdom`.
- Generic tier rewards: `tiers[] { points, rewards[] }`, claimed from the event screen (server checks, Rewards popup shows).
- Leaderboard rewards by rank band, sent by Mail when the event ends (`PlayerMail`).
- A shared leaderboard UI row (reuse the PvP / Arena row style) and a shared tier track (reuse `TierRewards` / `TierRewardsView`).

### F5. Battle modifiers

- A list of modifiers the battle-sim reads at the start of a fight: `{ target: side|role|hero|all, stat|rule, value }`, e.g. `enemy magical damage taken +30%`, `all healing x0.5`, `front row speed +2`.
- Needed by the tower (section twists), Boss Rush (weakness), the Labyrinth (relics), Mirror Brawl (fixed levels) and the later Cosmic Omens.
- It must work identically in Unity’s `QuickBattle` / `BattleManager` and in `battle-sim`, with golden fixtures in `battle-sim-tests` for at least 3 modifiers.

### F6. Event hub UI

- A new **Live** tab on the Events screen (`EventsTab`): one card per active event with its name, timer, the player’s progress and a red dot when something can be claimed.
- Each card opens that event’s own screen.
- A small banner rotator on the Town HUD for the 1-2 headline events of the week.

## Build order

Five phases, each ending with something players can use. Within a phase, build in the order listed.

1. **Phase 1, foundation and first week:** F1 schedule, F2 tokens and shop (24), F3 activity counters, F4 leaderboards and tiers, F6 event hub. Then Power Surge (23), New player 7-day tasks (32), Lift Govardhan (21), Myth Quiz (34). With these alone, a full week of events can run.
2. **Phase 2, solo PvE and the pass:** F5 battle modifiers, then Asura Boss Rush (3), Shiva’s Tandava (6), Trimurti tower (1), Divine Path battle pass (25).
3. **Phase 3, map and alliance:** Battle Honors (17), Asura Invasion (15), Kubera’s Treasure Hunt (16), Alliance Duel (20), Moksha Patam (33), Barbarian Siege (38), Dragon Feast (39).
4. **Phase 4, new PvP modes:** Mirror Brawl (10), then Kurukshetra Draft (9), then Kingdom Knockout (40). Mirror Brawl builds the fixed-level hero and async ladder parts that the Draft reuses.
5. **Phase 5, big modes:** Relic Labyrinth (8), then the battle scene with Samudra Manthan (19), then the monthly KvK (36) on the same scene.

The later-phase events come after phase 5, or earlier where they are cheap: Cosmic Omens (12) is mostly F5 data, and Rate-up summons (26) is mostly a banner setting.

## Solo PvE

Each event below lists its rules, its blueprint config, the server work, the client work and when it counts as done.

### 3. Asura Boss Rush (S, phase 2)

**Goal:** a daily villain boss; players deal as much damage as they can.

**Rules**

- Each day one boss from a blueprint rotation (Mahishasura, Kumbhakarna, Surtr, Sekhmet, Narakasura, Hiranyakashipu, Ravana). The boss has HP that can’t run out.
- 3 tries a day (reset at the daily reset). Best single-try damage counts for the day.
- Each boss has one weakness, applied as an F5 modifier, e.g. Kumbhakarna takes +30% magical damage. The boss screen shows it before the fight.
- A fight ends when the player’s team falls or after 20 rounds (two 10-round cycles).

**Config:** `rotation[]`, `triesPerDay`, `weakness` per boss, `dailyTiers[]` (damage thresholds Bronze to Divine), `weeklyRankRewards[]`, tokens per tier.

**Server:** run the fight in `battle-sim` (start from the alliance boss: `WorldAllianceService.Activities`, `LocalAllianceService.Boss`), store the best damage per day, add the weekly total to F4.

**Client:** a boss screen (reuse the alliance boss layout): boss art, weakness, tries left, today’s best, the tier track, the weekly board.

**Done when:** a try is simulated on the server, the damage matches the fight shown on the device, tiers can be claimed once a day, and the weekly rewards arrive by Mail.

### 6. Shiva’s Tandava speed trial (S, phase 2)

**Goal:** win one fixed fight in as few rounds as possible.

**Rules**

- One fixed enemy team a week (villains, at a level from the blueprint).
- Unlimited tries. The result is the round count of the win; ties are broken by total HP left on the player’s side.
- Reward bands: win at all, win in 10 rounds, 7, 5 and 3. Each band is claimed once a week.
- A weekly leaderboard of the best results.

**Config:** `enemyTeam`, `level`, `bands[]`, `rankRewards[]`.

**Server:** run the fight, read the round count from the battle log, keep the best per player.

**Client:** a single screen: enemy team, the player’s best, the bands, the board, and a Fight button.

**Done when:** the server records the right round count and the bands and board work.

### 1. Trial of the Trimurti tower (M, phase 2)

**Goal:** an endless climb of villain fights.

**Rules**

- 3 sections of 30 floors: Brahma (1-30), Vishnu (31-60), Shiva (61-90). More sections can be added later.
- Each floor is one fight against a fixed villain team, generated from data. Every 5th floor is a boss floor with a lead villain.
- Unlimited free retries. Progress is kept forever.
- Section twists (F5 modifiers on the enemy side): Brahma floors give the enemy +1 summon, Vishnu floors +50% enemy healing, Shiva floors +20% enemy damage.
- Weekly chests for floors climbed this week (e.g. 3, 10, 20 floors).
- Opens at Town Hall III (add to `TownFeatures`).

**Config:** a floor formula (villain pool per section, team size, a level multiplier that starts near campaign 3-1 and rises per floor), boss floor list, first-clear rewards per floor, `weeklyChests[]`.

**Server:** generate a floor from its number and a fixed seed (the same floor is always the same team), run the fight, store the top floor.

**Client:** a tower screen with the current floor, the next 5 floors with their enemy previews, the section twist, first-clear rewards and the weekly chest track. Reuse `LevelDefinition` / `LevelBattleController` for the fight.

**Done when:** floors 1-90 generate the same on device and server, beating a floor moves the player up, and the weekly chests reset on Monday.

### 8. Relic Labyrinth (L, phase 5)

**Goal:** a branching run of fights where HP carries over and relics stack up.

**Rules**

- One run a day, on a map of about 15 nodes over 3 floors. The map changes each week (seeded).
- Node types: fight, elite fight, healing shrine (heal all 30%), relic shrine (pick 1 of 3 relics), merchant (spend run gold on relics or heals), floor boss.
- The player picks up to 10 heroes at the start. 5 fight at a time; the lineup can change between nodes.
- HP carries over between fights. A fallen hero is out for the rest of the run.
- Relics are F5 modifiers on the player’s side, e.g. Trishula: +15% damage for the front row; Kamandalu: heal 5% each round; Sudarshan: the first attack each fight hits all enemies.
- The run ends after the last boss or when all 10 heroes have fallen.

**Config:** node weights per floor, enemy pools, 30 relics with rarity, run gold rewards, chest per floor, tokens.

**Server:** generate the map from the week’s seed, store the run state (node, hero HP, relics, gold) per player, run every fight with the HP and relics applied, and check every pick is one the server offered.

**Client:** a map screen (nodes and paths), node screens (fight, shrine, merchant, relic pick), a relic bar, and the run summary.

**Done when:** a full run can be played, quitting and coming back resumes the run, and relic effects match between device and server.

## PvP modes

Both modes put every hero at the same level so the player’s roster and spending don’t matter. Build Mirror Brawl first: its fixed-level heroes and async ladder are reused by the Draft.

### 10. Mirror Brawl (M, phase 4)

**Goal:** everyone fights with the same 5 heroes this week; only formation and skills decide.

**Rules**

- Each Monday the blueprint sets 5 heroes and a pool of 10 skills. Every player gets them at the same level and star (e.g. level 30, 3 stars), owned or not.
- The player places the 5 on the 4x4 grid and equips 2 skills per hero from the pool. This is their brawl defence too.
- Async ladder: fight stored brawl defences of other players near your rating. 5 free fights a day.
- Win milestones at 3, 10 and 25 wins a week. A weekly rating board.

**Config:** `heroes[5]`, `skillPool[10]`, `level`, `star`, `fightsPerDay`, `milestones[]`, `rankRewards[]`.

**Server:** build fighters from `HeroCombatCatalog` at the fixed level (not the player’s own heroes), store each player’s brawl lineup, match by rating, run fights in `battle-sim`, simple rating (+/- 20, Elo later).

**Client:** a brawl screen (the week’s heroes, a lineup editor limited to them and the skill pool, opponents, milestones, board). Reuse the Unranked page layout (`PvpPageView`) and the lineup grid.

**Done when:** two test accounts with different rosters fight with identical heroes, and the result is the same on device and server.

### 9. Kurukshetra Draft (L, phase 4)

**Goal:** a run where you draft a team from random offers and fight other drafted teams until 7 wins or 3 losses.

**Rules**

1. **Entry:** one free ticket a day, or 100 tokens. Max 1 run at a time.
2. **Draft:** 5 rounds; each round the server offers 3 heroes from all 40, and the player picks 1. Offers weigh roles so a team can always get a tank and a healer. All heroes are a fixed level and star (from the blueprint).
3. **Fight:** place the team and fight a stored snapshot of another player’s drafted team with the same win-loss record (async).
4. **Shop after each win:** pick 1 of 3 offers: swap a hero for a new one, add a skill to a hero, or give one hero +1 star for this run.
5. **End:** at 7 wins or 3 losses. Rewards depend on wins.
6. If no real snapshot exists at that record, use a bot team drafted by the same rules.

**Rewards (draft):**

| Wins | Reward |
| --- | --- |
| 0-1 | 50 tokens |
| 2-3 | 150 tokens, coins |
| 4-5 | 300 tokens, a hero shard chest |
| 6 | 500 tokens, a skill shard chest |
| 7 | 800 tokens, a chest with a hero choice |

**Config:** offer weights, fixed level and star, shop offer table, entry cost, rewards by wins, max runs per day.

**Server:** run state per player (`draft_run`: picks, offers, wins, losses, shop picks); every offer generated and stored by the server before the player sees it, and every pick checked against it; snapshots saved after each fight and indexed by record; matching by record; fights in `battle-sim`.

**Client:** a draft screen (3 hero cards, role badges, pick), a run screen (team, record as 7 win pips and 3 loss pips, Fight button), the shop pick, the lineup editor limited to the run’s heroes, and an end screen.

**Done when:** a full run can be played and resumed after closing the game, every pick is checked by the server, and a run with no real opponents finishes against bots.

## World Map events

All three run on the existing kingdom map and its server (`LocalWorldService.*` / `OnlineWorldService`, world-server marches, beasts, rallies). Fights use `battle-sim` as map fights already do.

### 17. Battle Honors (S, phase 3)

**Goal:** a 3-day points race for fighting on the map.

**Rules**

- Points per map fight won (draft): beast 10, rally boss joined 50, castle attack won 100, castle defence won 80, Neutral-Building fight won 40.
- Attacking a castle whose squad power is under 70% of yours gives only 25% of the points.
- Personal tiers, a personal board and an alliance board (the sum of members’ points).

**Config:** `points{}`, `weakTargetRatio`, `weakTargetFactor`, `tiers[]`, `rankRewards[]`, `allianceRankRewards[]`.

**Server:** subscribe to the F3 kinds `beastKill`, `rallyJoin`, `castleWin`, `defenceWin`, `mapFight` while the event runs; apply the weak-target rule using the power the server already computes.

**Client:** an event screen from the shared tier and board parts; a “+points” pop on the map after each win.

**Done when:** each fight type adds the right points on the server, and attacks on much weaker castles add the reduced amount.

### 15. Asura Invasion (M, phase 3)

**Goal:** for 2 hours at a time the alliance leader chooses, demon camps spawn around the alliance’s area and members race to clear them.

**Rules**

1. Twice a week. The leader or an officer picks a start time from the event screen at least 1 hour ahead. One start per alliance per event day.
2. At start, the server spawns camps in a radius around the alliance’s members’ castles: 20 small camps (solo), 5 big camps (rally only). Camp teams are villains at a level based on the alliance’s average squad power.
3. Clearing a camp gives personal points and alliance points.
4. If the alliance clears 15 camps in the first 90 minutes, a Demon Lord (rally boss, e.g. Ravana or Hiranyakashipu) appears for the last 30 minutes.
5. Camps left at the end disappear. The 15-minute down rule applies as on the normal map.

**Config:** schedule days, length, camp counts, radius, villain pools, level formula, Demon Lord threshold and stats, points, tiers, alliance rank rewards.

**Server:** a timed spawn of temporary beast and rally-boss entries (reuse `BeastTypes` and the rally code in `.Rallies.cs`) owned by the event and visible to that alliance only; clean-up at the end.

**Client:** a start-time picker for leaders, a countdown banner on the map for members, camp markers, an alliance progress bar, and Mail and chat notices when it starts.

**Done when:** a leader schedules it, camps appear at the time for members only, rallies work on big camps, the Demon Lord appears when earned and everything is cleaned up after.

### 16. Kubera’s Treasure Hunt (M, phase 3)

**Goal:** dig sites appear on the map for 3 days; scout them to find the rich ones, then send a squad to dig.

**Rules**

- 30 dig sites spawn at random free spots at the start, and 10 more each day.
- A Hamsa scout on a site reveals a hint: rich, poor or guarded.
- Digging: send a squad; it digs for 30 minutes at the site. Guarded sites start with a villain fight; losing sends the squad home.
- Each player can dig 5 times a day. A site is used up after one dig.
- Rewards roll on the server when digging ends: coins, Food, Wood, Stone, gems, or a rare shard chest (rich sites roll better).

**Config:** site counts, dig time, digs per day, hint odds, guard teams, reward tables per hint.

**Server:** a new map entry type `digSite` with a hint, a guard flag and a timer; scout reports reuse `StartScout`; the dig is a march that waits at the site, like gathering.

**Client:** dig-site markers and a site card (reuse `SiteCardView`) with the hint once scouted, a Dig button, a dig timer on the march tracker, and a rewards popup when done.

**Done when:** sites spawn and refill, scouting shows the hint, the daily limit works and rewards come from the server.

## Alliance and kingdom events

The Alliance Duel and Lift Govardhan run on the F3 activity stream. Samudra Manthan and KvK share one new battle scene and one server battleground instance; build that once, in phase 5.

### 20. Alliance Duel (M, phase 3)

**Goal:** each week your alliance is paired with another; each day scores a different activity.

**Rules**

1. Monday 00:00 UTC: the server pairs alliances by the total squad power of their top 20 members, from any kingdom. An unpaired alliance gets a bot alliance whose score follows a curve based on its power.
2. Daily themes (the same as Power Surge, so the two never pull against each other): Mon building and research, Tue summons and hero upgrades, Wed Gurukul and Tirtha, Thu PvE wins, Fri skill upgrades, Sat World Map fights, Sun results.
3. Members’ F3 points for that day’s theme add to the alliance’s score. Each player’s points a day are capped (blueprint) so one big spender can’t win a day alone.
4. The alliance with more points wins the day. The alliance that wins more days (of 6) wins the week.
5. Personal chests at 3 point levels each day, whether the alliance wins or not.
6. Players who join an alliance mid-week score from the next day.

**Config:** pairing rule, themes and point values per action, `dailyCapPerPlayer`, personal tiers, rewards for a day won and the week won, bot curve.

**Server:** pairing job, per-day scores per alliance (F4 with scope `alliance`), results at day end, rewards by Mail.

**Client:** a duel screen: both alliances’ names and emblems, today’s theme with what scores, both scores as bars, days won, the player’s own points and chests, and yesterday’s result.

**Done when:** two test alliances are paired, points add per theme, the daily cap works, and day and week results pay out.

### 21. Lift Govardhan (S, phase 1)

**Goal:** the whole kingdom fills one meter together; each tier unlocks a reward for everyone.

**Rules**

- Runs for one week. Points come from F3 kinds (fights won, summons, buildings upgraded), weighted in the blueprint.
- The target is set at the start from the kingdom’s active players in the last 7 days x a points-per-player value, so small kingdoms can finish too.
- At 25%, 50%, 75% and 100% every player in the kingdom gets a Mail reward. Players who added at least a set number of points get a small extra.

**Config:** weights, `pointsPerActivePlayer`, tier rewards, contributor bonus and threshold.

**Server:** one counter per kingdom, tier checks on each update, Mail to all players at each tier.

**Client:** a meter on the Town HUD (Krishna lifting the hill rises as it fills), its event card and a popup showing tiers and the player’s own share.

**Done when:** the meter is shared across accounts in a kingdom and each tier sends Mail once.

### Shared battle scene (for 19 and 36)

One new Unity scene and one server battleground type, used by both wars with different settings.

- **Server:** a battleground instance on the world server with its own small map, squads, marches and scores, kept apart from the kingdom map, created at the battle’s start and closed after it. Each fight runs in `battle-sim`. Updates reach players every 1-2 seconds (faster polling than `WorldPoller`, or a live connection).
- **Map objects:** 2 bases (spawn points), buildings, Point Depots, one central temple, Asura guardians on every building at the start, and the Amrit pot.
- **Squads:** each player brings their own squads (their March slots) with their heroes and skill loadouts (`heroesLoadout`). A squad that loses goes back to its base and can march again after a respawn time. Battleground losses never cause the 15-minute down rule; heroes are full HP afterwards.
- **Scene UI:** a map reusing the World Map camera, `MarchSquadView` and `SiteCardView`; a scoreboard; a 60-minute timer; a minimap; a live feed of captures and kills; an end-of-battle results screen with personal points and MVPs.
- **Phases:** minutes 0-5 no player-vs-player fights (clear guardians, take depots); minutes 5-45 the main fight; minutes 45-60 the central temple opens and all points double.
- **Points (draft, blueprint):**

| Action | Points |
| --- | --- |
| Capture a building | 100, then 10 a minute while held |
| Capture the central temple | 300, then 30 a minute while held |
| Empty a Point Depot (2 min gather) | 40 |
| Deliver the Amrit pot to your base | 500 |
| Defeat an enemy squad | 20 |
| Win a defence inside a building | 15 |
| Defeat a guardian | 30 |
| Last 15 minutes | all x2 |

- **Point Depots:** a one-time payout per gather; a depot refills 5 minutes after it is emptied.
- **The Amrit pot:** appears at the central temple at minute 30. A squad that picks it up marches at half speed and can be attacked; if it loses, the pot drops where it was. Delivered to your base, it scores and a new pot appears 10 minutes later.
- **Result:** the highest score wins. Ties: more buildings held, then whoever reached the score first.
- **Disconnects:** a disconnected player’s squads stay where they are and defend, but don’t move until the player returns. Substitutes may take a missing player’s place in the first 10 minutes.

### 19. Samudra Manthan battleground (L, phase 5)

**Goal:** two alliances fight for 1 hour on the battle scene.

**Rules**

1. **Registration (24 hours, e.g. Thursday):** a leader or officer opens sign-ups and picks one of 3 battle times. Members join with one tap.
2. **Team size (blueprint settings):** `minPlayers` (default 10), `maxPlayers` (default 30), `substitutes` (default 5). Below the minimum, the alliance can’t enter.
3. **Pairing (when registration closes):** by the total squad power of the registered players, the same kingdom first, then other kingdoms. No match: a bot alliance for smaller rewards.
4. **Battle (1 hour):** everyone registered gets a call to join and is taken to the battle scene at the chosen time.
5. **Map size (default):** 6 buildings, 8 Point Depots, 1 central temple. Respawn 90 seconds.

**Rewards:** a winners’ chest and a smaller losers’ chest, both scaled by personal points, plus alliance coins and alliance XP. MVP rewards for the top 3 of each side. Players under 100 personal points get only a small “took part” reward.

**Config:** schedule, registration length, time slots, team size settings, map layout, points table, respawn, rewards.

**Done when:** two test alliances (with bots filling seats) register, get paired, play a full hour with captures, depots and the pot, and the right side wins and is paid.

### 36. Kingdom vs Kingdom, monthly (L, phase 5)

**Goal:** two kingdoms are paired each month; a week of preparation decides who gets an edge, then their fighters meet on a large battle map for 1 hour.

**Monthly timeline**

| Day | Phase | What happens |
| --- | --- | --- |
| Day 0 | Pairing | Kingdoms paired by the total power of their top 50 players; kingdoms under 30 days old sit out |
| Days 1-3 | King election | Alliance leaders vote for a King (see below), running alongside preparation |
| Days 1-5 | Preparation | Daily themes from F3; the kingdom that wins more prep days becomes the Attacker |
| Day 6 | Registration | 24 hours; players at Town Hall V+ register; the King confirms fighters and substitutes and picks one of 3 battle times |
| Day 7 | Battle | 1 hour on the large battle map, then results and rewards |

**King election**

- Candidates: the leaders of the kingdom’s top 5 alliances by power.
- Voters: every alliance leader in the kingdom, one vote each, weighted by the number of members active in the last 7 days.
- Voting runs days 1-3. The most weighted votes wins; a tie goes to the stronger alliance. If nobody votes, the top alliance’s leader is King.
- The King holds the title until the next election. Powers: confirm KvK fighters and substitutes, and pick the battle time. If the King hasn’t confirmed by the end of registration, the top registered players by power are confirmed automatically.

**Battle rules:** the shared battle scene with KvK settings: `maxPlayers` (default 60), `substitutes` (default 10), a larger layout (default 8 buildings, 12 Point Depots, the central Svarga Gate temple). The Attacker gets a 60-second respawn instead of 90 and the spawn nearer the temple.

**Rewards:** for the winning kingdom, a month-long kingdom blessing for every player (default +5% production and +5% march speed, applied through `WorldBonus`), a King title and frame, and a Mail chest for every player in the kingdom. Fighters get chests by personal points; the top 10 of each side get MVP rewards. The losing kingdom gets a smaller chest for everyone.

**Server:** kingdom pairing, prep scores per kingdom (F4 with scope `kingdom`), the election (candidates, votes, result), registration, the battleground instance with KvK settings, results and the blessing.

**Client:** a KvK screen with the month’s timeline, the paired kingdom, prep day scores, the election page (candidates, vote button for leaders, live count), registration, and the battle scene. A shared KvK chat channel for both kingdoms during battle day.

**Done when:** two test kingdoms are paired, a King is elected, prep days decide the Attacker, the battle runs with the King’s confirmed fighters, and the blessing applies to the winner for the month.

## Progression and daily events

Power Surge and the battle pass run for everyone; the new player tasks run once per account. All three are mostly F3 counters, F4 tiers and reward lists, so they come early.

### 23. Power Surge (S, phase 1)

**Goal:** a 6-day points event; each day scores a different activity.

**Rules**

- Monday to Saturday with the same daily themes as the Alliance Duel (building and research, summons and heroes, Gurukul and Tirtha, PvE wins, skill upgrades, map fights). Sunday shows results.
- Each day has 5 personal tiers and a daily kingdom board. The 6-day total has a final board.
- The event screen shows tomorrow’s theme, so players can save for it.

**Config:** themes, point values per F3 kind, `dailyTiers[]`, daily and final rank rewards.

**Server:** F3 subscription per day’s theme, F4 daily and total scores.

**Client:** event screen: today’s theme and what scores, the tier track, today’s board, the total board, tomorrow’s theme.

**Done when:** each day only its own theme scores, and daily and final rewards pay out.

### 25. Divine Path battle pass (M, phase 2)

**Goal:** a 28-day track of rewards filled by daily play, with a free row and a paid row.

**Rules**

- 40 levels; 100 pass points a level. Points come from daily quests (e.g. 20 each), weekly quests (e.g. 100 each) and events (blueprint).
- The free row: coins, resources, shards, tokens.
- The paid row (one purchase per season, price in the blueprint; draft INR 399 / USD 4.99): gems, summon tickets, a hero choice at level 30 and a frame at level 40. Buying later unlocks all past paid rewards.
- After level 40, a repeating chest every 100 points.
- Optional: buy levels with gems (blueprint switch, off by default).
- Must not overlap the monthly card in Deals: the pass pays for play, the card pays for logging in.

**Config:** season dates, levels and rewards per row, points per source, price product id.

**Server:** pass points and claimed levels per player per season; the purchase goes through the existing Deals / Store purchase flow and is verified like other purchases.

**Client:** a pass screen with two reward rows over a level bar, a buy button, and claim-all. Points fly into the bar when quests are claimed.

**Done when:** quest claims add pass points, levels claim on both rows after buying, and a new season resets the pass.

### 32. New player 7-day tasks (M, phase 1)

**Goal:** a new player’s first week: tasks from day 1 to day 7 give points, points open chests, and 1,000 points unlock a hero.

**Rules**

- Once per account, for new accounts only. Day 1 starts when the tutorial is finished.
- A new set of tasks opens each day, day 1 to day 7. Tasks from earlier days stay open until the end.
- Everything closes when day 7 ends (7 x 24 hours after the start). Tasks finished but not claimed by then are claimed automatically, and earned chests arrive by Mail.
- The tasks add up to 1,100 points and the last chest needs 1,000, so a player can miss up to 100 points and still get the hero.
- Progress counts from the start of day 1, also for tasks whose day hasn’t opened yet. Nobody has to do the same thing twice.
- The last chest holds one fixed hero, set in the blueprint. A player who already owns the hero gets shards of that hero instead.
- Shown as a card in the Live tab while it runs, with a red dot when something can be claimed. The card opens its own screen.

**Point chests (draft)**

| Points | Chest |
| --- | --- |
| 150 | 2,000 coins, 50 tokens |
| 350 | 5,000 Food, 5,000 Wood, 5 hero shards |
| 600 | 100 gems, 5 skill shards |
| 800 | 5,000 coins, 10 hero shards, 100 tokens |
| 1,000 | The hero (draft: Durga), or 20 Durga shards if already owned |

**Tasks (draft, 1,100 points)**

| Day | Tasks | Points |
| --- | --- | --- |
| 1. First steps | Clear campaign 1-3 (30), summon 2 times (30), gain 3 hero levels (30), start 2 building upgrades (30), collect from producers 3 times (30) | 150 |
| 2. Build your town | Reach Town Hall II (40), rebuild the Workshop or Storehouse (30), clear campaign 1-6 (40), summon 5 times (40) | 150 |
| 3. Grow stronger | Reach Town Hall III (50), clear campaign 1-10 (40), upgrade skills 3 times (30), spend 5,000 coins (30) | 150 |
| 4. Join others | Join an alliance (50), help members 5 times (40), start a research (30), clear campaign 2-3 (40) | 160 |
| 5. Into the world | Beat 3 beasts (50), win 2 resource points (40), scout a castle (30), get a hero to level 10 (40) | 160 |
| 6. Prove yourself | Fight 5 Arena battles (50), train heroes at the Gurukul 2 times (40), star up a hero (40), clear campaign 2-5 (30) | 160 |
| 7. Rise to glory | Summon 20 times (50), win 8 World Map fights (50), clear campaign 2-8 (40), clear all tasks of days 1 to 3 (30) | 170 |

**Config:** days\[\] with tasks { kind, goal, points, go }, chests\[\] { points, rewards\[\] }, the final hero, the shard amount for owners, length in days.

**Server:** one record per player (start time, progress per F3 kind, claimed tasks and chests). The game reports that the tutorial is finished; the server accepts it once per account. Accounts from before this event are marked as not eligible. Goals reached rather than counted (Town Hall level, campaign level, hero level, in an alliance) are read from the player’s current state.

**Client:** a screen with 7 day tabs (locked ones show when they open), the day’s tasks with a bar and a Go or Claim button, and the chest track on top with the hero at the end. Points fly into the track when a task is claimed.

**Debug:** start it on this account, open the next day, add points, end it.

**Done when:** a new account starts at day 1 after the tutorial, days open on time, tasks and chests can each be claimed once, 1,000 points give the hero (or shards), and it closes after day 7 with unclaimed chests sent by Mail.

## Light events

Two short daily activities with no fighting, for casual players and the mythology theme.

### 33. Moksha Patam board (M, phase 3)

**Goal:** roll dice earned from play and move around a Snakes and Ladders board of rewards.

**Rules**

- A 100-square board (10 x 10). Many squares hold a reward; the rest are empty.
- Ladders are named for virtues (generosity, devotion, truth...) and move the player up; snakes are named for vices (anger, greed, pride...) and move them down but give a small consolation reward.
- Dice come from daily quests (e.g. 3 a day), events and the token shop. Dice can also be bought with gems (blueprint switch).
- A roll is 1-6, rolled by the server. Landing on a reward square grants it.
- Reaching 100 pays a lap chest and starts a new lap; lap chests get better each lap (up to a cap).
- The event runs for 1-2 weeks; leftover dice turn into tokens at the end.
- Because dice can be bought, the board shows every reward and the dice odds (each face 1/6) before the player rolls.

**Config:** board layout (rewards per square, ladders, snakes), dice sources, gem price, lap chests, event length.

**Server:** board position, dice count and lap per player; the server rolls, moves the player and grants rewards.

**Client:** a board screen with a token piece that hops square by square, climbs ladders and slides down snakes; a dice roll animation; the rewards popup. Snake and ladder art with virtue and vice names.

**Done when:** rolls come from the server, every landing pays the right reward, laps reset the board, and leftover dice convert at the end.

### 34. Myth Quiz (S, phase 1)

**Goal:** one mythology question a day about the game’s heroes.

**Rules**

- One question a day with 4 answers. One try.
- A right answer pays more; a wrong answer still pays a little.
- After answering, show a short fact card about the hero in the question.
- Questions come from a blueprint list (start with at least 60, about 1 per hero and villain), in a set order so everyone in a kingdom gets the same question each day.
- Keep to well-known stories and a respectful tone.

**Config:** `questions[] { text, answers[4], correct, heroId, fact }`, rewards.

**Server:** today’s question by date; check the answer; one answer per player per day.

**Client:** a small popup from the event hub (and a red dot on the hub when today’s quiz is open), then the fact card with the hero’s art.

**Done when:** one answer a day is accepted, rewards differ for right and wrong, and the fact card shows.

## Kingdom-wide events (38-40)

Three events added on 2026-12-23. All three end with the same reward shape: something for everyone who took part, more for the top 10, and exclusive rewards (a title, frame or skin no one else can get) for the top 3. Fights run in `battle-sim`; scores use F4.

### 38. Barbarian Siege (M, phase 3)

**Goal:** a barbarian camp appears near the alliance and sends waves at every member’s castle at once; whoever’s defence holds goes on to the next wave.

This is separate from Asura Invasion (15): in 15 players go out and attack camps; here the barbarians come to them and players only defend.

**Rules**

1. Once a week. The alliance leader or an officer picks a start time at least 1 hour ahead (like Asura Invasion).
2. 10 minutes before the start, a barbarian camp appears on the map near the alliance’s castles, with a countdown. All members get a Mail and a chat notice.
3. **60 waves, 1 a minute.** Wave n is a level n barbarian army. At each wave, one barbarian march hits every member who is still in, all at the same moment.
4. Every member takes part automatically, online or not, with their Castle Defence lineup. Players can change that lineup between waves.
5. **Win the fight and you stay in for the next wave. Lose and you are out** for the rest of the siege. Heroes start each wave at full HP.
6. Siege fights don’t take loot, don’t cause the 15-minute down rule, and don’t count as castle hits for the teleport or shield rules.
7. The siege ends after wave 60 or when no member is left in. A player’s result is the last wave they won.
8. Barbarian armies are villain teams (from the campaign enemy roster) whose power rises each wave: wave 1 about as strong as campaign 1-1, wave 60 stronger than the kingdom’s strongest defence. The curve is a blueprint formula.

**Rewards**

- **Everyone who took part:** a chest by the last wave won (tiers at waves 5, 10, 20, 30, 40, 50, 60).
- **Alliance:** alliance coins by the total waves won by all members.
- **Top 10** on the kingdom board (highest wave, ties broken by the earlier finish, then remaining HP): extra chests.
- **Top 3:** exclusive rewards (a Siege title and frame for the week).

**Config:** waves, seconds between waves, the power curve, villain pools by wave range, wave tiers, alliance rewards, rank rewards, scope of the board.

**Server:** a siege job per alliance: at each wave tick, run one fight per member still in (stagger them inside the minute if needed: 100 members x 60 waves is up to 6,000 fights), mark who is out, store each player’s last wave, and add it to the kingdom board.

**Client:** a siege banner on the map and Town with the wave number and a countdown to the next wave; the barbarian camp and marches drawn on the map; a live alliance list showing who is still standing; a result popup after each wave (“Held wave 23” / “Fell at wave 24”); the board at the end.

**Done when:** an alliance of test accounts and bots runs all 60 waves at 1 a minute, losers drop out and stay out, offline players defend automatically, and every reward tier pays.

### 39. Dragon Feast (M, phase 3)

**Goal:** a dragon appears on the kingdom map; every player attacks it with super-fast marches, and a leaderboard ranks the biggest single hit.

**Rules**

1. Once a week at a set time (blueprint), for 1 hour. The dragon spawns at the centre of the map (or a free spot near it) with a 10-minute warning to the whole kingdom.
2. The dragon is a single-unit world boss with HP that can’t run out and a fixed set of skills shown on its card. Default: Vritra, the drought serpent already in the enemy roster, with boosted stats; other dragons (Jormungandr, Yamata no Orochi) can rotate in by blueprint.
3. **Marches to and from the dragon are 20x normal speed** (blueprint), so travel takes seconds.
4. **5 attacks per player per event.** Each attack is one squad fight against the dragon, up to 20 rounds.
5. **Only the player’s best single attack counts** on the board. Players can change squads and skills between attacks to find their best team.
6. Losing an attack doesn’t cause the 15-minute down rule.
7. When the hour ends, the dragon flies away and rewards go out by Mail.

**Rewards**

- **Everyone who attacked at least once:** a Feast chest; better chests at damage tiers.
- **Top 10** on the kingdom board: extra chests.
- **Top 3:** exclusive rewards (a Dragonslayer title and frame for the week).

**Config:** schedule, length, the dragon (hero id, stat multipliers, skills), march speed factor, attacks per player, round limit, damage tiers, rank rewards.

**Server:** a temporary world entity for the dragon (reuse the rally boss and beast code, but with no HP loss and no kill), an attack counter per player, the fight in `battle-sim`, the best damage kept in F4, the march speed factor applied only to marches whose target is the dragon.

**Client:** the dragon on the map (big sprite, glow), a site card with its skills, attacks left and the player’s best hit, an Attack button; a live top-10 board and the player’s own rank; a damage pop after each attack.

**Done when:** the dragon appears for the whole kingdom at the set time, marches are fast, the 6th attack is refused by the server, only the best hit counts, and all three reward groups pay.

### 40. Kingdom Knockout (L, phase 4)

**Goal:** a kingdom-wide 1v1 knockout tournament; the bracket and seeds are public, and anyone can bet coins on who wins each match.

**Rules**

1. **Registration (Monday, 24 hours):** any player at Town Hall III+ signs up and sets a tournament lineup (5 heroes and skills).
2. **Seeding (when registration closes):** players are seeded by squad power, strongest = seed 1. The bracket is the next power of two (64 or 128); the top seeds get byes into round 2 when there are fewer players. Standard seeding: 1 plays the lowest seed, and seeds 1 and 2 can only meet in the final.
3. **The bracket is public:** every player in the kingdom can open it and see each seat’s name, seed, power and lineup preview, entered or not.
4. **Rounds:** one round a day from Tuesday (7 rounds for 128 players, 6 for 64; with 64 the final is on Sunday and Saturday has the semifinals). Each match is best of 3 fights, simulated by the server at the round’s set time. Players can change their lineup until 1 hour before their round.
5. A **3rd-place match** between the two semifinal losers decides the top 3.
6. Every fight has a replay anyone can watch (reuse `Replays`).

**Betting (coins)**

1. Each match opens for bets when its two players are known, and closes 1 hour before the round.
2. Anyone in the kingdom can bet coins on either player, including players who are out or never entered.
3. **Pool betting:** all coins bet on a match form a pool. When the match ends, the bettors on the winner share the pool in proportion to their bets, minus a 5% kingdom cut (blueprint). The bet screen shows the current pool split as live odds, e.g. “Seed 4 pays 1.6x, seed 13 pays 3.2x”.
4. Limits (blueprint): at most 10,000 coins per match per player, and at most 50,000 coins a day.
5. **Players can’t bet on their own matches,** so nobody can profit by losing on purpose.
6. If a match can’t be played (a player is banned or deleted), all bets on it are refunded.

**Rewards**

- **Everyone who entered:** a chest by the round reached.
- **Top 10** (the 8 quarterfinalists plus the 2 highest-seeded round-of-16 losers): extra chests.
- **Top 3:** exclusive rewards: a Champion title, frame and skin for 1st; titles and frames for 2nd and 3rd.
- **Bettors:** their winnings, plus a Prophet title for the best betting profit of the week.

**Config:** schedule, Town Hall requirement, bracket size rule, best-of count, lineup lock time, bet limits, kingdom cut, rewards by round, rank rewards.

**Server:** start from the existing tournament bracket (`PvpBracket`, the bracket time limit and bracket power in `HANDOFF.md`); registration, seeding, byes, scheduled round jobs, best-of-3 fights in `battle-sim`, the bet pools per match (`bets: matchId, playerId, side, coins`), payouts on match end, refunds. Coins are taken and paid only by the server.

**Client:** a bracket screen with seeds and a zoomable tree (reuse `BracketView` / `BracketSeatView`); a match card (both lineups, power, replay, the bet pool and live odds, a bet slider); a “My bets” list; result popups and Mail for winnings.

**Done when:** 128 test entries (players and bots) are seeded correctly with byes, rounds run by themselves each day, bets close on time, winners are paid the right share of the pool, own-match bets are refused, and the top 3 get their exclusive rewards.

**Watch out:** coins can be bought with real money in the Store, so betting coins can count as gambling in some countries and under app store rules. Keep a blueprint switch that turns betting off per country, never let winnings turn back into gems or anything with real-money value, and check the store and age-rating rules before release.

## Later phase

Don’t build these now. They are listed so the foundation leaves room for them; each needs a full spec before it starts.

| # | Event | In short | Builds on |
| --- | --- | --- | --- |
| 2 | Pantheon Days | Each day a 5-stage challenge where only one pantheon’s heroes may fight | A pantheon tag on heroes, a lineup filter, F1 |
| 4 | Ravana’s Ten Heads | A 10-phase boss over the week; HP carries over, each head uses a different villain skill, heroes rest a day after use | Boss Rush, F5, boss phase swaps |
| 12 | Cosmic Omens | One battle rule changes for a whole week across chosen modes | F5 modifiers only, plus a Town banner |
| 26 | Rate-up summon festival | One hero at a higher rate on a special banner with pity and summon milestones | `GachaBanner`, `LotusPortal`, F4 tiers |
| 27 | Festival heroes return | Seasonal heroes switched on by date for Indian festivals, with banner, shop and Town decorations | The `seasonal` switch in `GameCatalog`, moved to server data; event 26 |
| 31 | Kubera’s Wheel | A daily spin wheel with weighted prizes and spin milestones | F1, F4, server-rolled odds shown to players |

Foundation needs for these: F5 must support whole-mode modifiers (for 12), and F1 must be able to switch heroes and banners on by date (for 26 and 27).

## Open questions

Claude Code should use the default in each row and ask the user before building the part it affects.

| Question | Default until answered | Affects |
| --- | --- | --- |
| Weekly reset time | Monday 00:00 UTC (05:30 IST) | All weekly events, token conversion |
| Do tokens convert to coins at the reset, or just expire? | Convert at 10 tokens = 100 coins | F2 |
| Battle pass price and whether levels can be bought with gems | INR 399 / USD 4.99; gem buying off | 25 |
| Can Moksha Patam dice be bought with gems? | Yes, with odds shown | 33 |
| Samudra Manthan schedule | Registration Thursday, battle Friday, 3 time slots | 19 |
| KvK battle time and time zone | Chosen by the King from 3 slots in the evening IST | 36 |
| KvK kingdom blessing strength | +5% production, +5% march speed for a month | 36 |
| Election vote weighting | Weighted by each alliance’s members active in 7 days | 36 |
| Opening Town Hall level for each event | Tower TH III, KvK registration TH V, others open to all | All |
| Bot opponents where real players are missing (Duel, Draft, Samudra Manthan) | Yes, with smaller rewards | 9, 19, 20 |
| Siege and Dragon Feast boards: kingdom-wide or per alliance? | Kingdom-wide top 10 and top 3 | 38, 39 |
| Knockout 1v1: player against player with full 5-hero lineups, or one hero each? | Player against player, full lineups | 40 |
| Betting with buyable coins: allowed in the target countries and app stores? | Coins, with a per-country off switch; check before release | 40 |
