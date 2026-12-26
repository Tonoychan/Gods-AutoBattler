# Events: build plan

Spec (rules, numbers, "done when"): https://claude.ai/artifact/BTmGAcqLumKHEKbip7kSYP (user, 2026-12-22). This file is the order of
work, what the code already has, and where the spec and the code don't meet. Status is kept here.

**How we work:** one step at a time. Each step: server + test in `tools/server-tests`, then the game, then a quick look in Play mode,
commit, the user checks, next step. All numbers go in the blueprint (`events.*`), all times are UTC, the server decides.

## What the code has today
| Spec part | Already there | Missing |
|---|---|---|
| F1 schedule | `events` in the blueprint (Arena, PvP only), `world-server/Blueprint.cs` reads the file live | `events.schedule`, `/events/active` |
| F2 tokens | wallet columns coins, gems, food, wood, stone (`GameDatabase`, `SaveSync.Currency`) | `eventTokens`, the shop, the weekly conversion |
| F3 counters | quest kinds counted on the DEVICE (`Quests.Report`) | a server stream |
| F4 boards, tiers | `TierRewards` popup, Arena / PvP rows; notices reach Mail as text only | score tables, claims, Mail with rewards from the server |
| F5 modifiers | nothing shared | both sims + golden fixtures |
| F6 hub | Events screen with 4 tabs (Calendar, Arena, Unranked, Ranked) | a Live tab, Town banner |

**The user reviews all events together at the end (2026-12-22): keep building, don't wait for a look after each one.
A design board still comes first for every screen, and is approved before the screen is built (user, 2026-12-22).**

## Where the spec and the code don't meet
1. **Some counted actions still happen on the device** (campaign wins, hero levels, Gurukul, Tirtha, Arena / PvP wins: phase 2-4 of
   `ServerAuthority.md`). The server counts by itself everything it does (summons, building and research starts, skill upgrades, star-ups,
   map fights, rallies, castles). For the rest the game reports, and the server caps each kind per day. Close them as fights move over.
2. **Summon tickets, avatar frames and speed-up items don't exist.** Shop and prizes start with what exists (shards, resources, gems,
   coins); each new item is its own small step.
3. **There is one kingdom** (`DefaultShardId`). Kingdom boards and Lift Govardhan work with it. KvK (36) needs several: its own step first.
4. **Few real players:** boards list real players only; bots stand in where the spec says so (Duel, Draft, Samudra Manthan).
5. Daily quests reset at LOCAL midnight, events at 00:00 UTC. Left as it is; the hub shows event countdowns.

## Steps
Sizes: S = small, M = medium, L = large.

**Phase 1: foundation and the first week**
- [x] 1.1 (S) F1 schedule: `events.schedule[]` with fixed dates or weekly / monthly repeats, `GET /events/active`, `/debug/event` start / end /
      reset. `world-server/EventSchedule.cs` (format in its comment; `EventRun.Key` marks what is stored for one run), `test_events.py`. No
      entries in the blueprint yet: each event adds its own. Edited in the admin: Events > Schedule (JSON, checked when saved).
- Phase 1 design board (hub, token shop, Power Surge, new player tasks, Lift Govardhan, quiz, Town pieces): https://claude.ai/artifact/EULyRNtSkgQgf6N1m3G8Mt
  Approved (2026-12-22): Myth Quiz, new player tasks, Power Surge. Placeholders that will likely change: Live tab, Lift Govardhan. Token shop approved. Not
  answered yet: Town pieces (the Town's left side already holds Builders / Research / Marches: find another place). Art to make: the token icon, Krishna lifting the hill.
- [x] 1.2 (S) F6 hub: Live tab. `LiveEvents` (list from the server, its clock), `EventLook` (an event's text, hero, colour, `open`: a new event
      sets `open` there), `LiveEventsPage` + `LiveEventsView`, built by `HyperCasualKit.LiveEvents.cs` (Rebuild Events Screen). Cards have a bar
      and a badge, hidden until an event fills them. Sample schedule (Power Surge, Myth Quiz, Lift Govardhan) in the Development blueprint
      only (`server/data`, not in git); none in `server/blueprint.json`. The Town banner is 1.10.
- [x] 1.3 (S) F3 counters: `world-server/Activity.cs`: every action calls `Activity.Report`; a new event adds its `Count` there. The game reports
      only campaign wins, Gurukul hours and pilgrimages (`WorldServer.ReportActivity`, capped a day, lost when offline).
- [x] 1.4 (M) F4: `EventBoards.cs` + `GameDatabase.Events.cs`: scores, chests, ranks for any event. `Settle` pays ended boards once (unopened chests
      too) when anyone asks `/events/active`; that reply also brings the Mail. Rewards are in the account before the letter comes.
- [x] 1.5 (M) F2 + event 24: `TokenShop.cs`: tokens (`players.event_tokens`, only the server gives them: reward kind `tokens`), eight items with a
      weekly stock, leftovers become coins the first time the player is seen after Monday 00:00 UTC, with a letter. `events.tokenShop` in the
      blueprint (admin: Events > Schedule), several lists take turns by week. Game: `TokenShopScreen` + `HyperCasualKit.TokenShop.cs`, from the
      token pill on the Live tab. Test: `test_token_shop.py`. Debug menu: +500 event tokens. `EventToken.png` is a stand-in.
- [x] 1.6 (S) Power Surge (23): `PowerSurge.cs` (built-in numbers, overridden by the entry's `config`), `PowerSurgeScreen` + `HyperCasualKit.PowerSurge.cs`
      (Rebuild Power Surge). Test: `test_power_surge.py`. Debug menu: start now, back to schedule, +500 points.
      Building points count when an upgrade starts. To check: point the Dev profile of `GameEnvironment` at a server on a copy of `game.db`.
- [x] 1.7 (M) New player 7-day tasks (32): `NewPlayer.cs` (built-in tasks, or `events.newPlayer` from the admin; the hero is in the last chest).
      Starts from `Onboarding.Step` reaching Done (`NewPlayerScreen.TellServer`, kept until the server answers); refused above Town Hall II. Task
      kinds are `Activity` kinds, counted from day 1, or states read from the account (campaign, townHall, heroTop, inAlliance, rebuilt, daysDone).
      Reward kind `hero`: its `amount` = shards for an owner. Not on the schedule: `/events/active` adds it per player. `NewPlayerScreen` +
      `HyperCasualKit.NewPlayer.cs`. Test: `test_new_player.py`. Debug menu: start again, next day, finish open days, end. Town Hall III takes
      minutes, so days 4-6 are reachable. Not checked: a brand new account through the whole tutorial in the running game.
- [x] 1.8 (S) Lift Govardhan (21): `LiftGovardhan.cs`. One meter for the whole server; the target (players whose account changed in the last 7 days
      x `pointsPerActivePlayer`) and the gifts are fixed in `kingdom_goal` when the run starts. Each gift is paid with its letter when the player next asks
      `/events/active`, up to 7 days after the end. `LiftGovardhanScreen` + `HyperCasualKit.LiftGovardhan.cs`. Test: `test_govardhan.py`. Debug menu: start
      now, +200 points. Krishna holds the hill on his finger and rises with it (`Assets/Art/Events`). The entry's `config`: weights, pointsPerActivePlayer, tiers (percent), helperPoints, helper.
- [x] 1.9 (S) Myth Quiz (34): `MythQuiz.cs`, 60 questions in `server/myth-quiz.json` (readable list: `Docs/MythQuiz.md`), or `events.quiz` from the
      admin. One question a day by UTC date, one try; the answer and the fact leave the server only after the try. `MythQuizScreen` +
      `HyperCasualKit.MythQuiz.cs`. Test: `test_myth_quiz.py`. Debug menu: answer again.
- [x] 1.10 (S) Town banner (user, 2026-12-22: top centre): `EventBannerView` in the Town HUD, under the coins. Turns every 6 s through the running events
      with `EventLook.headline` (Power Surge, Lift Govardhan) and carries their bar, so Govardhan's meter needs no second piece. A burning town takes
      its place; short messages move under it.

**Phase 2: solo fights and the pass**
- Phase 2 design board (Boss Rush, Tandava, tower, Divine Path, buying the Divine row): https://claude.ai/artifact/Vc8AVDzLet4FK1GCpT5A8A
  Approved (2026-12-22), with: one more enemy on Brahma's floors, a choice of three heroes, gems and shards for summon tickets, 399 rupees.
- [x] 2.1 (M) F5 battle modifiers. In the blueprint: `{ target: all | front | back | <hero id>, stat, value }` in percent (`battle-sim/Core/BattleModifier.cs` lists
      the stats); an event picks the side. `BattleModifier.Apply(team, modifiers)` on the server puts stat changes in the unit's numbers and damage dealt /
      taken / healing in `FightUnit.Rules` (`FightRules.cs`, shared with Unity), which travel in the match record, so the game replays the same fight.
      12 fights with rules recorded in Unity match hit for hit (Tools > Gods > Export Battle Parity Fixtures (event rules)). Not there: a target by role
      (`hero-combat.json` has no roles), summons don't get their side's rules.
- [x] 2.2 Boss Rush (3) and 2.3 Tandava (6): `EventFights.cs` (shared: the player's checked team, villain teams, the fight; then `BossRush`, `Tandava`).
      The game sends the campaign lineup, the server fights and answers with the match record, which the Battle scene plays (`Replays.Watch` with a
      headline) and then opens the event again (`EventFightScreen.Reopen`). A new event of this kind: a class with State / Fight / Claim, one
      `MapFightEvent` line, an `EventLook`. Test: `test_event_fights.py`. Debug menu: start now. `EventFightScreen` + `HyperCasualKit.EventFight.cs`.
      Not in any schedule yet: add `bossRush` and `tandava` entries in the admin.
- [x] 2.4 Trimurti tower (1): `TrimurtiTower.cs`, always open from Town Hall III (not on the schedule: `/events/active` adds it per player). A floor's team comes
      from its number; past level 60 the villains grow by their numbers. Built-in numbers or `events.tower`. Teams without skills or research stop at about
      floor 30 (level 30), 50 (level 45), 70 (level 60 Mythic). `TrimurtiTowerScreen` + `HyperCasualKit.TrimurtiTower.cs`. Test: `test_tower.py`. Debug
      menu: +10 floors.
- [x] 2.5 Divine Path pass (25): `DivinePath.cs`, a schedule entry of type `divinePath` (monthly, startDay 1, days 28). A level is an `EventBoards` chest at level x 100
      points, one board per row, so unclaimed levels come by Mail. Points: quests claimed (the game reports them, 8 daily and 8 weekly a day at most) and
      event chests. `DivinePathScreen` + `HyperCasualKit.DivinePath.cs`. Test: `test_divine_path.py`. Debug menu: start now, +500 points.
      **The purchase is a mock**: `/events/divinePath/buy` only works on a development server until billing is real. Claiming a quest sends stars into a
      pass pill on the Quests header. Not built: buying levels with gems (off in the spec).
- **Testing events (development server):** debug menu (Space x3), tabs DATE, EVENTS and EACH EVENT: start all, end all (prizes by Mail), clear all, 20 rivals on the boards, reset
      mine, the game date +1 / +7 days / back to today. `world-server/EventCheats.cs`; `EventClock.Now` is the events' time (never `DateTime.UtcNow` in event code).
      The date moves the whole game: the server tells how many days it is ahead, Unity's `GameClock` follows (quests, sign-in, deals, Arena, PvP, Market, pilgrimages; the alliance's
      days and weeks on the server). Anything that starts over by day, week or month uses `GameClock.Now`; timers (building, training, marches, wars) stay on the real time.
      A new event joins `EventCheats` ("fill", "rivals"). Test: `test_event_cheats.py`. The Development blueprint schedules every event built so far.
- Reward kinds added: `chest` (id common / rare / epic / divine, opens at once), `frame`, `heroChoice`. "Your team" strip: `TeamStripView`. The rupee sign
      comes from `Assets/UI/Fonts/Rupee SDF.asset`, the fallback in TMP Settings.

**Phase 3: map and alliance**
- Phase 3 design board (Battle Honors, Asura Invasion + its map view, Treasure Hunt, Alliance Duel, Moksha Patam): https://claude.ai/artifact/EQaoJbJ64a7jaiRd4XyJga
  Approved (2026-12-22), dice for gems too (30 each). Real alliance members can join rallies now (bots in Development only), so 3.2 can start.
  Moksha Patam (user, 2026-12-22): a Monopoly-style loop instead of the spec's 100 squares with snakes and ladders: 30 squares, virtues move forward, vices back.
  No buying or upgrading of squares for now (user: maybe later).
- [x] 3.0 One alliance per player (user, 2026-12-22): the first alliance a player takes part with keeps their part in that activity until it ends; in another
      alliance they can't go on with it, back in the first one they can. `alliance_tie` + `TieAlliance` / `AllianceTie` (GameDatabase.AllianceEconomy.cs). Covers
      weekly quests, boss, expedition and war; **every alliance event must use it, with the run's key as the activity**. Test: `test_alliance_tie.py`.
- [x] 3.1 Battle Honors (17): `BattleHonors.cs`, a schedule entry of type `battleHonors`. Won map fights report through `Activity.ReportWin` (target, strength), which adds
      "+10 Battle Honors points" to the fight's report; a castle under 70% of the player's power gives a quarter. Two boards: players, and alliances
      (`EventBoards.AllianceBoard`, owner = the alliance; `SettleAlliances` pays everybody tied to it, wherever they are now). `BattleHonorsScreen` +
      `HyperCasualKit.BattleHonors.cs`. Test: `test_battle_honors.py`. Debug menu: +200 points. Scheduled Tue-Thu in the Development blueprint only.
- [x] 3.2 Asura Invasion (15): `AsuraInvasion.cs`, one schedule entry of type `asuraInvasion` per event day (Wed and Sat, 1 day each). Nothing runs by itself: `Upkeep` moves an
      alliance's invasion on whenever one of its players asks (`invasion`, `invasion_camp` tables). Camp ids start with `i`. Small camps: `InvasionFightService`; big ones and
      the Demon Lord are rallies (`WorldRallyFightService`, the camp stands in for a boss row). Strength = the real members' average best squad: an average squad beats most small camps,
      a big one takes about 3 squads, the Demon Lord about 10. Points of a week belong to one alliance (`asura_week@...`). The map gets it in `/world/tick` (`invasion`):
      `Invasion` (game, never saved), `WorldMapController.Invasion.cs`, `InvasionBannerView` on the HUD. Screen: `AsuraInvasionScreen` + `HyperCasualKit.AsuraInvasion.cs`.
      Test: `test_asura_invasion.py`. Debug menu: start now, Demon Lord, end, choose again (an event day must run: START ALL EVENTS).
- [x] 3.3 Treasure Hunt (16): `TreasureHunt.cs`, a schedule entry of type `treasureHunt` (3 days). 30 dig sites for the whole server, 10 more each event day (`dig_site`; ids start
      with `d`). What a site is (poor, rich, guarded) leaves the server only once that player's Hamsa is there (`dig_scout`). A dig is a march that stays 30 minutes; the digger's own
      tick rolls and pays it. Five digs a day; a lost guard fight uses none. Guards have the strength of the player's best five (measured: a best squad wins nearly always, weaker squads
      not). Game: `TreasureHunt` (never saved, asked every 10 s on the map), `WorldMapController.Treasure.cs`, `HuntBannerView` + `HyperCasualKit.TreasureHunt.cs` (part of the World
      Map HUD). No screen of its own: its card opens the map. Test: `test_treasure_hunt.py`. Debug menu: scout every site, finish digging, dig again.
      Scheduled Fri-Sun in the Development blueprint only.
- [x] 3.4 Alliance Duel (20): `AllianceDuel.cs`, a schedule entry of type `allianceDuel` (Mon, 7 days). The first to ask in a week pairs all alliances with real players by their top 20
      members' best squads (`alliance_duel`, a row a side); one left over, or founded later, gets a made-up rival (`bot:`) whose points follow its members and their strength. Themes:
      `PowerSurge.Themes`. 5,000 points a day a player at most; who joined today scores from tomorrow; one alliance a week (`TieAlliance`). Days and the week are boards ending with
      `#duel`: `EventBoards.Settle` hands them to `AllianceDuel.Settle` (a day pays who scored on it, the week who scored in it; as many days each: more points). `AllianceDuelScreen` +
      `HyperCasualKit.AllianceDuel.cs`. Test: `test_alliance_duel.py`. Debug menu: +500 points. END ALL EVENTS counts the days that didn't come as the made-up rival's: use NEXT DAY to
      see a real week. Scheduled in the Development blueprint only.
- [x] 3.5 Moksha Patam (33): `MokshaPatam.cs`, a schedule entry of type `mokshaPatam`. The 30 squares are in the config (`MokshaPatam.Good` checks a changed board). A square pays; a virtue
      goes on to a square that pays; a vice goes back and gives the small gift only. Passing Start pays the lap chest. Dice (`moksha` table, a row a run and player): daily quests claimed
      (3 a day, the game reports them), every event chest opened by hand, 40 tokens or 30 gems (`gemPrice` -1 = off). What is left becomes 20 tokens each with a letter (`PayDue`).
      Dice for tokens are bought on the board itself, not in the token shop. `MokshaPatamScreen` + `HyperCasualKit.MokshaPatam.cs`; `HoldButton` tells a tap from a hold. Test:
      `test_moksha_patam.py`. Debug menu: +10 dice. Scheduled from the 18th, 10 days, in the Development blueprint only.

**Phase 4: PvP**
- Phase 4 design board (Mirror Brawl, my brawl team): https://claude.ai/artifact/UgsVC8cuFpATnePQUY3wtY . Approved (2026-12-22), with: a skill on one hero only; being attacked moves
      the defender's rating too; three opponents and a reroll, also in the Arena. Kurukshetra Draft: five screens on the same board, approved (2026-12-22), with:
      bots pay the full rewards; after a win the player picks which hero gets the skill or star, or leaves for the new one; 6 wins pay an epic chest (the spec's skill shard chest).
- [x] 4.1 Mirror Brawl (10): `MirrorBrawl.cs`, a schedule entry of type `mirrorBrawl` (Mon, 7 days). Five heroes, ten skills, level and star from the config, else the built-in weeks
      (`HeroWeeks`, `SkillWeeks`). `brawl` table: each player's team (also their defence), the three on offer, defences held and lost. The first look at the screen puts a player on the
      ladder with a ready team. The winner's rating rises by 20, the loser's falls by 20, away or not; opponents are picked among the 12 nearest ratings; bots (`bot:`) fill in where there
      are too few players and never stand on the board. `MirrorBrawlScreen` + `HyperCasualKit.MirrorBrawl.cs` (both pages); `DragHandle`. Test: `test_mirror_brawl.py`. Debug menu: BOSS
      RUSH + QUIZ: TRY AGAIN also gives the five fights back. Scheduled in the Development blueprint only.
- Arena reroll: `Arena.Reroll` (free): three others within the rank window; without one the nearest are offered as before.
- [x] 4.2 Kurukshetra Draft (9): `KurukshetraDraft.cs`, a schedule entry of type `kurukshetraDraft`. Level, star, price, runs a day and prizes from the config, else the built-in ones (level 30,
      3 stars; one free run a day, then 100 tokens, three a day at most). `draft_run`: the one run a player has, with everything offered in it before they see it; its `stage` (pick, run, shop,
      over) says which page shows. `draft_team`: teams as they fought at each record, for others to meet; a bot drafted by the same rules where there is none. A run the event ends first is
      paid by Mail (`PayDue`). `KurukshetraDraftScreen` + `HyperCasualKit.KurukshetraDraft.cs`; `FormationBoard` = the 4x4 grid with dragging, shared with Mirror Brawl. Test:
      `test_kurukshetra_draft.py`. Debug menu: win / lose the next; BOSS RUSH + QUIZ: TRY AGAIN gives the runs back. Scheduled weekly (Mon, 7 days) in the Development blueprint only: the
      spec names no days.

**Phase 5: big modes**
- Phase 5 design board (Relic Labyrinth, six screens): https://claude.ai/artifact/BvkrxnwTQS1oW8XCHunAed . Approved (2026-12-23), with: enemies follow the strength of the player's own
      heroes; after a lost fight the player tries again with who is left and the enemies keep their wounds; an unfinished run waits for the player until the week's map changes. Changed after the build (user, 2026-12-23): more fights, at least 21 rooms a floor in a map that scrolls
      sideways, a tab for each floor. Then two lines instead of three. The board shows it.
      User's comment (2026-12-23): show the team's own power beside the enemies', counted with the health left (a hero at 47% counts for 47%); on the board now.
- [x] 5.1 Relic Labyrinth (8): `RelicLabyrinth.cs`, a schedule entry of type `relicLabyrinth` (Mon, 7 days). Rooms, enemy strengths, gold, prices, floor rewards and the 30 relics from the
      config, else the built-in ones. Each floor: `rooms`, up to ten steps of up to three rooms (now ten of two: two lines, user 2026-12-23), then its boss: 21 rooms, 5 to 9 fights
      on the way (steps 1, 3, 5 and 7 are fights only). **Every room is cleared (user, 2026-12-26):** the team walks the paths both ways (`Open`: the joined rooms of the steps either side, no line inside a step; cleared rooms are only walked through; the boss opens when all 20 rooms of its floor are cleared, no way back past a boss). `path` = every room gone to, as step * 2 + room (`Id`). The map marker is the campaign's `MapMarkerView` (the first hero), not a YOU tag; it stands, doesn't walk yet. A "start" step comes first (the team's spot, its first hero's face; `path` begins [0]); runs without it are over. Two rooms a step at most (`MaxLanes`). Fights 0.5/0.8/1.15 and elites 0.65/0.95/1.4 of the player's power (were 0.65/1/1.45, 0.8/1.15/1.7): about 12 fights a floor now; not measured yet. The week's key shuffles each step; a run keeps its map (`steps`), so a config change is for new runs. `labyrinth_run` (same shape and methods as `draft_run`): the run with its `stage` (map, fight, relic, shop, over).
      Health is kept as a share, for heroes and enemies. Enemies follow `Strength`: the account's best five, less without good heroes behind them, never the ones sent in. Relics are
      `BattleModifier`s. **New fight rules (`FightRules`, both sides, kept in replays): `wounds`, `roundHeal`, `firstSweep`**: any event can use them. Measured: 281 of 281 run fights end the same in
      Unity; a simple automatic player without equipped skills clears one floor or two, a maxed account mostly three, with 10 to 14 fights a run. `RelicLabyrinthScreen` + `HyperCasualKit.RelicLabyrinth.cs`. Relic pictures are
      stand-ins (`icon` names one of eleven). Test: `test_relic_labyrinth.py`. Debug menu: win this fight, heal everyone, clear all floors. Development blueprint only.
- Samudra Manthan's design board: six screens under the Labyrinth's on the phase 5 canvas (link above). Approved (2026-12-23) with: Saturday and Sunday, an hour each; the leader sets the time, the
      members vote on it, most votes win when none is set; 12:30, 18:30 or 22:30 in India; 3 players are enough, bots fill up to 10 a side; the rewards of `Pays` in `SamudraManthan.cs`; the server first.
- [x] 5.2 battle scene + Samudra Manthan (19).
      `Battleground.cs`: one battle on a map of its own, for this and later the KvK: played out second by second up to now whenever somebody asks, knows no database, every number in `FieldRules`.
      `SamudraManthan.cs`: a schedule entry of type `samudraManthan` (Thu 00:00 UTC, 4 days: sign-up closes after `signupHours` 48, the battles are on the days after). The first to ask after that pairs
      alliances of the same time by strength; one left over meets a made-up alliance, for smaller rewards as the spec says (rare chest, 200, 200 for a win; common, 80, 60 for a loss: not on the board). Gems for the best three count
      real players only. A reward not taken comes by Mail 6 hours after the battle. `ManthanInfo` keeps a battle's rules and rewards as they were when it was made. New reward kind `allianceCoins`.
      `/events/samudraManthan` + `/join /leave /vote /time /reward`, `/field` + `/send /recall` (poll it each 1-2 s: 7 ms, 43 KB with 30 a side). Side 1 sees its base on the right: mirror x in the game.
      Tables `war_*`. Test: `test_samudra_manthan.py`. Cheats: `/debug/manthan` start, skip (5 minutes), points, finish. An hour nobody watched with 30 a side is played out in 4.5 s.
      Game: `SamudraManthanScreen` + `HyperCasualKit.SamudraManthan.cs` (Rebuild Samudra Manthan): one prefab with the sign-up, call, result and battlefield pages. The battlefield is a UI page, not a
      Unity scene (the spec said a scene): the map is 2400 x 1080, scaled to cover the screen, and drags when it is wider. The World Map's saved squads fight; tapping a squad's face opens the Lineup, and
      `EventFightScreen.Reopen` brings the player back. Opening the event goes straight to a battle that is on or starts within 10 minutes, or to a waiting reward. Coming that early counts as being here.
      Debug menu: battle now, 5 minutes on, +500 points, end. Development blueprint: weekly from Thu. Checked in Play mode at 2800x1272 and 1920x1080, from both sides. Not checked: a phone, two real
      games in one battle, a battle with real players on both sides in Unity. Not built: a pop-up in the Town when a battle starts (only the event's card says so); watching the fights.
- [x] 5.2b Samudra Manthan's battlefield again (user, 2026-12-23): this replaces what 5.2 says about the battle. Boards 1 to 13 of the event on the phase 5 canvas. Sign-up, votes, pairing, bots, rewards and the result stay. Decided:
      a map like the World Map, 120 x 120. Everybody who takes part is teleported for free, castle and all, into their side's zone. Temples in columns 3-2-1-2-3: six small, four medium, one big.
      From the start: small temples and small drops; after 5 minutes the medium ones; after 10 minutes the big temple and large drops. 24 drops of each size at a time: 20-60, 100-300, 500-2,000 points, for
      the player and the alliance; a collected one comes back somewhere else. Nothing is guarded: the first squad to arrive has a temple or a drop at once. Free teleports, 60 seconds between two. No safe place, no shields: anyone may attack any
      castle. The winner takes a share of the points its owner has from drops, no coins or resources; after three hits it burns and goes back to its own zone; heroes are out for 90 seconds. The real castle on
      the World Map stays where it is. That share is 25%. Temples pay 600, 1,500 and 5,000 a minute with all five slots taken (user, 2026-12-23).
      The fight is 30 minutes (was an hour), points double in the last 5; 1,000 points for the full reward. No teleport button: a tap on an empty field opens the World Map's own card (send troops, teleport, share). Share asks why in a text field (80 letters, may stay empty) and posts it to the fight chat with the coordinates as a link that moves the map there. The squads show in the World Map's Marches panel (X calls one back, a beaten one rests in red), the fight chat as the strip at the bottom left: a tap makes it grow in place for reading and typing, an arrow makes it small again. A leaderboard with everybody's points, so players can pick a target: one panel at the right that scrolls through both sides (no larger one), shown and hidden by a tab on its left edge; a tap on a name moves the map to that castle, whose card says what beating it gives. It and the news hide while a castle's, temple's or drop's card is open, and come back unless the player had hidden the panel. A temple that is still closed stands under a shield with its opening time on it. The drops ARE the Amrit pots, small, medium and large: no single pot worth 3,000, nothing is carried. Players may enter 5 minutes before the
      start to plan, with a chat of their own for those in the fight. The chat is for the own side only. Before the start: teleports inside the own zone only, no marches.
      Temples work as the World Map's Neutral-Buildings (`WorldBuildingFightService`): 5 slots, a march fights one squad and takes its slot, at most 2 wins a player in each temple. A player holds one temple
      only; another squad may still throw an enemy out of a second one, then it walks home. Seats: first come, first served among those who joined; once the most (30) are in, nobody else gets in, no
      substitutes list. No shield after a temple is won. A squad may leave a temple at any time, so a strong player opens slots
      for weaker members and goes on to the next temple. The points a minute are shared by the squads inside, both sides can earn in one temple. NO BOTS in this event (user, 2026-12-23): empty seats stay empty.
      Each of the five slots pays a fifth of the points a minute, empty ones nothing. NO points for taking a temple. An alliance without an opponent gets the losers' reward by Mail. Bots only on a
      Development server (`ManthanBots`, for tests alone).
      **Server and game: done (2026-12-23).** `Battleground.cs` was rewritten: castles, pots, temple slots,
      camps on empty fields, teleports, a chat for each side, all numbers in `FieldRules` (blueprint: `config.field`). `/field` + `/enter` (takes a seat, `loadouts` = the lineups that defend), `/squads` (new lineups),
      `/send` (a temple, `pot:7`, `castle:id`, `t:x,y`), `/recall`, `/teleport`, `/chat` (x, y = a shared place). Side 1's corner is the right one: swap x and y in the game to mirror. Time runs from -300. Tests:
      `test_samudra_manthan.py` (no bots), `test_manthan_bots.py`. Cheats: lobby (starts in 5 minutes), start, skip, points, finish. Measured with 20 bots: at 60 / 150 / 500 a minute temples gave only 4% of all
      points; at 600 / 1,500 / 5,000 it is 43% (pots 54%). The two sides are even over 48 fights. A fight nobody watched is played out in 1.5 s; a poll is 27 KB.
      Game: the battlefield page of `SamudraManthanScreen`: `ManthanMapView` (drag, pinch, wheel, taps), `ManthanGround` (grass and zones), `ManthanSiteView` (castle, temple, pot), all UI, 75 x 37.5 units for half
      a tile. A tap on the own castle shows the squads at home and changes their heroes (the World Map's squads, in the Lineup). Checked in Play mode at 2800x1272 and 1920x1080, from both sides: entering early, chat,
      sharing, teleports, pots, a castle attack, the cards, the Lineup and back, the result. Not checked: a phone (pinching only by code), two real games in one battle, frame rate with 60 players. Not built: a
      pop-up in the Town when a battle opens (the event's card says it), watching a fight.
- [x] 5.3 several kingdoms. Decided (user, 2026-12-23): new players join the newest kingdom, the next one opens when it is full; 200 players a kingdom; nobody moves between kingdoms, quiet ones
      are merged instead. Checked: the map has room for about 1,800 castles, at 200 half of it is still free, at 1,000 only 13%; 790 beasts and points are 4 each for 200 players.
      Server: `Kingdom.Id` = the kingdom of the request's player, set once a request in Program.cs; `GameDatabase.DefaultShardId` is the same. **Shared code never asks for the player's kingdom: it is already in it.** Ids: `dev-1`
      (Kingdom 1), `k2`, `k3`; table `kingdom`. `EventRun.Key` ends with `~k2~` after the first kingdom, so boards, sieges, tournaments and dig sites are apart by themselves; a new key that is not a run's needs `Kingdom.KeyPart`, a
      query over all rows of a run table `Kingdom.Owns(column)`. Who asks first pays their own kingdom's boards. A newcomer has a kingdom with their first request; places are counted from castles on the map plus whoever was here in the
      last day. Setting `KingdomSize`. Bot alliances only in Kingdom 1. Test: `test_kingdoms.py`. Cheats (tab DATE): new kingdom with me, back to Kingdom 1. Shown on the World Map's pill and in Profile > Settings.
- [ ] 5.3b merging quiet kingdoms: not built, no kingdom needs it before launch. To decide first: when one counts as quiet, how long before players are told, what happens to held buildings and equal alliance tags.
- [x] 5.4 monthly KvK (36), "Kingdom War". Decided (user, 2026-12-23): one week. Days 1 to 6 are scored by an event each, day 7 is an all-out Samudra Manthan battle (40 a side), all scores together make the winner; alliance
      leaders elect the King, a vote counts the members active in the last 7 days; it only runs once two kingdoms are at least 30 days old; the alliance Samudra Manthan pauses in that week. Design board: six screens "Kingdom War" on the
      phase 5 canvas, approved. Server: `KingdomWar.cs`, a schedule entry of type `kingdomWar` (monthly, 7 days); tables `kingdom_war`, `kingdom_vote`, `kingdom_pick`, sign-ups, hour and battle in Samudra Manthan's `war_*`. Things the
      two kingdoms share use `EventRun.SharedKey`; each kingdom's day is a board `<shared key>#war<day>` + `Kingdom.KeyPartOf`. `EventSchedule.Runs` = the blueprint's runs (`Scheduled`) after `KingdomWar.Change`: it adds each day's event
      where the schedule has none, takes the alliances' battle out, and hides the war from a kingdom without a rival. The six events call `KingdomWar.Count`. A day is worth 100 war points, the battle 300, shared by the two scores; the best
      50 players of a kingdom count. The hour is set by the King of the kingdom that leads after day 5; places the King leaves empty go to the strongest who signed up; substitutes get in from minute 5. The King wears the frame `king`.
      The winners' blessing (5% production in the game, `LiveEvents.Blessing`; 5% march speed on the server) lasts until the next war. Rewards on the result page, after 6 hours by Mail. Test: `test_kingdom_war.py` (a whole week).
      Game: `KingdomWarScreen` + View, `WarSignView`, `HyperCasualKit.KingdomWar.cs`; the battle is `SamudraManthanScreen.OpenWar`. Cheats (EACH EVENT): start now (a made-up Kingdom 99), points, I am the King, battle now / in 5 minutes
      (day 7), end, forget; DATE +1 day goes on. Checked in Play mode at 2800x1272: every page, the battle, the end. Not checked: a phone, two real kingdoms in the running game, Postgres, 80 players' frame rate.

**Phase 6: before KvK (user, 2026-12-23)**
- [x] 6.1 Rate-up summon festival (26). Design board: three screens at the bottom of the phase 5 canvas, approved (user, 2026-12-23), one week a month, Shiva first. 7 days, a second banner at the Shrine for the Shrine's coin price; the
      festival's hero 1% (usually 0.025%), other heroes 0.5%, skills 4%, hero shards 45% (every second one the hero's), skill shards 49.5%; the hero for sure with the 150th summon, the count is kept for the
      next festival; rewards at 10, 30, 60, 100, 200 summons. Mean without luck counted: about 78 summons, 15,600 coins at Shrine level 1.
      Server: `SummonFestival.cs`, the rolls in `GachaService.Festival`, `festival_count` = summons since the hero last came. Config: hero, heroRate, otherRate, skillRate, heroShardRate, ownShards,
      guarantee, tiers; a part left out is the built-in one. Test: `test_summon_festival.py`. **The hero is set in the admin: Events > Schedule > Summon festival**, a row for each month (or one that repeats with the same hero), with
      start, days, chance and guarantee; only live heroes. The count to the hero goes over to the next festival.
      Game: `SummonFestivalPage` + `SummonFestivalView` on the Summon screen (`HyperCasualKit.SummonFestival.cs`, part of the Summon prefab); `GachaScreen` plays the summon. Not shown during the tutorial.
      Cheats: hero with the next summon, +100 summons. Checked in Play mode at 2800x1272 and 1920x1080: x1, x10, a new and an owned hero, a claim, the normal banner beside it, the end while it is open.
      Not checked: a phone.
- 6.2 to 6.4: user, 2026-12-23: these three next, for the one kingdom there is, then 5.3. Rules: the spec. Design board: under the festival on the phase 5 canvas, APPROVED (user, 2026-12-23).
      Days and hours are set later by the user (blueprint); any will do until then.
- [x] 6.2 Barbarian Siege (38). Server: `BarbarianSiege.cs`, tables `siege` (keeps its config from when the time was chosen) and `siege_member`. Nothing runs by itself: whoever asks next has the due waves fought
      (`Upkeep`; also before boards are paid and before a new Castle Defence is saved, so old waves meet the old defence). Members fight side by side with fixed seeds: 100 members x 60 waves in about 5 s.
      Waves: power 800 for the first to 1.5 x the kingdom's strongest squad (at least 4,000) for the last, set by the day's first siege and the same for all; 2 villains at first, 5 from wave 10. No defence set
      = the five highest heroes. Score = wave, then health left. Test: `test_barbarian_siege.py`. Cheats: camp now, 10 waves on, all waves, choose again.
      Game: `BarbarianSiegeScreen` + View (prefab BarbarianSiege), on the map `Siege`, `WorldMapController.Siege.cs`, `SiegeBannerView` (part of the map HUD). Development schedule: Saturday.
      Checked in Play mode at 2800x1272 and 1920x1080 with eight made-up allies. Not checked: a phone, two real games. Not built: the titles and frames for the top three (there are no titles yet; the
      Dragon Feast and the Knockout need them too: one step of its own), bots of Development alliances don't take part.
- [x] 6.3 Dragon Feast (39). Server: `DragonFeast.cs`, no table: an attack is a claim `go<n>` when the march sets off and `hit<n>:<hero>:<damage>` when it is fought, the dragon's place a claim of `*dragon`.
      Target id `wdragon`; `WorldMarchService` asks `SetOff` (uses up an attack, 20 x as fast, home too: 2026-12-26, it stood at the dragon before) and `Arrive`. The run of the schedule IS the event (and the Kingdom War's Dragon day is the whole day): a day since 2026-12-26 (user; Sat 00:00 UTC, `days` 1, was 0.0416667 = 1 hour); 10 minutes before, everybody gets a Mail.
      The dragons take turns by week: Vritra, Jormungandr, Orochi (config `dragons`). Level 40, 3 stars, 20 rounds. Measured without skills: beginner ~700, mid ~2,000, maxed squad ~4,500 damage; chests at any
      attack, 1,000, 2,500, 5,000, 10,000. All paid by Mail at the end. Test: `test_dragon_feast.py`. Cheats: start all events, five attacks again.
      Game: `DragonFeastScreen` + View, `DragonResultView` (after an attack; who did how much comes from fighting the replay again on the device), on the map `DragonFeast`, `WorldMapController.Dragon.cs`,
      `DragonBannerView`. Development schedule: Sunday 14:30 UTC. Checked in Play mode at 2800x1272 and 1920x1080. Not checked: a phone, two real games.
- [x] 6.4 Kingdom Knockout (40). Changed by the user: until 16 players are left a player sees only their own next opponent, the bracket and the betting open with the last 16; one fight decides a match; all
      rounds on one day, an hour apart; teams and bets lock 10 minutes before a round. Bets are made with **laurels**, a coin only for the knockout, with its own shop, kept when the event is over (board approved 2026-12-23).
      **Laurels must never be sold, directly or through gems or coins, nor buy anything with a money value**: India's Online Gaming Act 2025 counts virtual coins bought with money as stakes, and Google Play bans simulated
      gambling. `KingdomKnockout.Fair` refuses shop items with gems, coins or chests, whatever the admin enters. Have both rules checked by somebody who knows them before release; `betting: false` in the entry's config turns bets off.
      Server: `KingdomKnockout.cs`, tables `knockout*`, `players.laurels`, reward kind `laurels`. `Round` counts down: 4 = the last 16, 1 = the final and the match for the third place, 0 = over. The final is always seven rounds after
      sign-up closes (`signupHours` 37), smaller fields start later; at most 256 fight. Nothing runs by itself (`Upkeep`, also before a team or a bet is taken). A tournament keeps its config from the first sign-up. Bets: 10 to 100 on a
      match, more but never back, not on the own match; the pool goes to the winner's side by share, the kingdom adds 100 on each side; no fight = all paid back. 100 laurels for everyone at Town Hall III when the bracket opens, 100 more
      for who signed up. All places are paid by Mail after the final, the best prophets in laurels. No bots outside the cheats. Test: `test_kingdom_knockout.py`.
      Game: `KingdomKnockoutScreen` + View, `KnockoutRowView`, `HyperCasualKit.KingdomKnockout.cs` (Rebuild Kingdom Knockout): sign-up, next opponent, bracket, match, my bets, laurel shop (also from the Token Shop, always open).
      `AvatarFrames`: five frames now, the avatar wears the rarest. Cheats: rivals join, next round, rivals bet, all rounds, +500 laurels, start again. Development schedule: Tuesday 00:00 UTC, 3 days. Checked in Play mode at 2800x1272 and
      1920x1080. Not checked: a phone, two real games, Postgres. Not built: the Champion and Prophet titles (one step of its own, with those of the siege and the dragon), a choice between frames. Stand-in: `Laurel.png`.
- [x] **Town Hall levels (user, 2026-12-23):** events open step by step, `world-server/EventLevels.cs` (built in; the blueprint's `events.levels` changes one, admin: Events > Schedule). 1: Myth Quiz, Summon
      Festival; 2: Power Surge, Lift Govardhan, Divine Path, Moksha Patam; 3: tower, Boss Rush, Tandava, Battle Honors, Treasure Hunt, Alliance Duel, Asura Invasion; 4: Mirror Brawl, Kurukshetra Draft,
      Barbarian Siege, Dragon Feast; 5: Relic Labyrinth, Samudra Manthan, Kingdom Knockout (was 3), Kingdom War. Below it: a "Coming soon" card in the Live tab (`LiveEvent.Locked`, not hidden: user's wish), no banner,
      routes refused (Program.cs), no points, no letters, nothing on the map. **A new event adds its level there** (left out = level 1). Tests: `test_event_levels.py`; the other tests run with the levels off (harness, `EVENT_LEVELS`).
- [x] **The event plan (user, 2026-12-23; board `PlanMonth` on the phase 5 canvas): two kinds of weeks take turns**, four weeks a round. In `events.schedule` a weekly entry with `weeks: [1, 3]` runs only in those weeks
      (`EventSchedule.Round`: a week 1 began on Monday 2026-12-28; such an entry may be up to 28 days long). Weeks 1 and 3: Alliance Duel, Knockout, Samudra Manthan, Power Surge, Boss Rush, Kurukshetra Draft, Tandava.
      Weeks 2 and 4: Battle Honors, Treasure Hunt, Mirror Brawl, Relic Labyrinth, Lift Govardhan, Moksha Patam (7 days now), Kubera's Wheel. Every week: Barbarian Siege Thu, Asura Invasion Fri (once a week now), Dragon
      Feast Sat 00:00 UTC for a day, the days they score on in the Kingdom War. Once a round: Summon Festival (3), Kingdom War (4). Always: Myth Quiz, tower, Divine Path (a season = the round's 28 days).
      The same schedule is in the Development blueprint and in `server/blueprint.json` (live). Test: `test_events.py` (nine weeks).
- [x] **Kubera's Wheel (31).** `KuberasWheel.cs`, type `kuberasWheel`, Town Hall 2. A free spin a day, 10 more for 30 tokens each (one or five at once), eight prizes with their chances shown (config `prizes`: exactly eight, together
      100 percent), chests at 3, 7, 15, 30, 50 spins (a board of `EventBoards`, unit "spins"; by Mail at the end). **Never for gems or money** (gambling, as with the laurels). `KuberasWheelScreen` + View +
      `HyperCasualKit.KuberasWheel.cs` (Rebuild Kubera's Wheel; it bakes `Wheel_Disc` and `Wheel_Pointer`). The jackpot uses the usual rewards popup instead of a window of its own. Test: `test_kuberas_wheel.py`.
      Cheats: +10 spins, today again. Checked in Play mode at 2800x1272 and 1920x1080. Not checked: a phone.
- Closed (2026-12-23): `/gacha/summon` takes the Shrine's level from the server, and forced heroes and shards only from an account in the tutorial (at most two heroes, first 7 days not started).

Not planned yet: 2, 4, 12, 27.

## Decisions (user, 2026-12-22)
- Weekly reset Monday 00:00 UTC; unspent tokens become coins then, 10 tokens = 100 coins, with a warning on Sunday.
- **Design board first:** every event screen gets a design page the user approves before it is built.
- **Event 32 is the new player 7-day tasks**, not a login event (the Calendar and the Deals streak already do that): days 1-7 open one by one,
  1,100 points of tasks, chests on the way, one fixed hero at 1,000 (shards if owned). New accounts only, starts after the tutorial, closes when
  day 7 ends, a card in the Live tab. The hero is set in the admin (Durga is a placeholder).
- Summon tickets, avatar frames and speed-up items come later, one by one; the token shop starts with what exists.
- Divine Path price: 399 rupees a season (user, 2026-12-22).
- Still open, ask before building the part (spec, "Open questions"): dice for gems (33), schedules of 19 and 36, vote weight.
