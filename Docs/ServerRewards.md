# Server-decided rewards (before a public launch)

**Why (review 2026-12-24):** the game works out most rewards on the device and then tells the server
`/wallet/grant`, `/heroes/grant`, `/heroes/grant-shards`, `/heroes/add-xp`, `/skills/grant`, `/skills/grant-shards`
with a reason of just "coins" or "gems". A modified game can give itself anything. `/gacha/summon` also honours any
`forcedHero`. Fine for trusted testers, not for strangers.

**The rule after this work:** the device asks, the server decides. Every reward comes from a server endpoint that knows
why it is due (it saw the fight, it holds the mail, it knows the date), pays it once (a claim ledger), and answers with
the new wallet / heroes, which the device shows. The grant endpoints then go away; spending stays as it is (the server
already checks a spend can be afforded).

## The mechanism (built once, used by every source)

- Table `reward_claim (player_id, source, claim_key, created_utc)`, unique on all three: a reward is paid once.
- `POST /rewards/claim { source, key }`: the server finds the source's validator, works the reward out from the
  blueprint and its own state, pays it in one transaction, returns `{ rewards, wallet, heroes }`.
- Device: `BlueprintRewards` / `RewardItem` keep showing rewards, but apply the server's reply (`SaveSync` already
  applies server state) instead of adding locally. Offline = the reward waits (a queued claim), it is not given early.

## The 25 sources and what each needs

| Source (game file) | Who can know it's due | Work |
|---|---|---|
| Campaign win, stars, first clear (`CampaignStars`, `LevelRewards`, `LevelBattleController`) | only a fight the server ran | **campaign fights on the server** (battle-sim, as World Map fights) |
| PvP / Arena / Tower prizes (`Pvp`) | only a fight the server ran | PvP fights on the server |
| Daily / weekly / story quests and chests (`Quests`, `BlueprintRewards`) | counters of things the server saw | quest counters on the server (needs the fights above) |
| Sign-in calendar (`SignIn`) | server date + its own record | validator: day N, once |
| Mail rewards (`PlayerMail`) | mail the server sent | server-side mail with ids; claim by id |
| Tutorial gifts, Level 0, first summons (`Onboarding`, `TownController`) | once per account | validator: once each, fixed amounts |
| Gacha `forcedHero` (`GachaBanner`) | tutorial only | allow only the tutorial's heroes, once |
| Store gem / coin packs (`PlayerStore`, `Gems.GrantFromPurchase`) | a store receipt | Google Play receipt check; refuse the mock in Production |
| Deals (`PlayerDeals`) | a receipt, or a free deal's schedule | as the store, or a schedule validator |
| Town: mines and producers, Tirtha, Gurukul XP, Kubera market, feature-unlock gems (`PlayerBuildings`, `Tirtha`, `Gurukul`, `KuberaMarket`, `TownFeatures`) | the Town state the server already holds (`Town.cs`) | move each collect / trade to `/town/*` (the server already runs builds and research) |
| World Map loot, Honor Shop (`LocalWorldService.*`) | already server-side online | remove the device path when online (offline map only) |
| Alliance gifts, activities (`LocalAllianceService.*`) | already server-side online (`OnlineAllianceService`) | same: offline prototype only |
| Coins for a gem shortfall (`Gems.CoinsForShortfall`) | a spend of gems | one server call: spend gems, get coins |

## Order (each step: build, test, Play mode, then the next)

0. **Done 2026-12-24 (test_reward_tripwire.py).** **Tripwire now (small):** `forcedHero` only for the tutorial's heroes and once; mock store purchases refused in
   Production; a per-day cap and a log line on every remaining grant, so cheating is limited and visible meanwhile.
   Built: forced pulls only with the blueprint's tutorial ids (`GachaService.TutorialIds`); purchases send
   `mock_purchase:<id>` (`Gems.Purchase`) and the admin switch Live ops > Game rules > Store purchases (`GameRules.MockPurchases`,
   on) refuses them when off; every `/wallet/grant` is logged ("Grant <player> +n kind (reason)"). No daily cap: any number
   would be a guess, and the log shows who to look at. Hero / skill shard grants carry no reason yet (step 1).
1. The claim mechanism + the sources the server can already decide: sign-in, tutorial gifts, Town collects, gem-to-coins.
   **Built 2026-12-24:** the claim ledger (`GameDatabase.Rewards.cs`, `reward_claim`), the catalog payer
   (`ServerRewards.Pay`: the blueprint's live heroes / skills, as the game's catalog) and **sign-in**
   (`SignInRewards`, `GET`/`POST /rewards/signin`, the device's UTC offset clamped to 14 h; `PlayerSignIn.ClaimAsync`,
   the calendar syncs its claimed days from the server). Test `test_signin.py` (SQLite + Postgres, six claims at once pay
   once). Checked in Play mode: the server paid day 24's 5,000 coins, a second claim refused. Note: days claimed on the
   device before this aren't on the server, so each can be claimed once more (one time).
   **Tutorial gifts (2026-12-24):** `TutorialRewards`, `POST /rewards/tutorial` (start_coins, summon_coins, topup per step
   while in the tutorial, level0 = third hero + coins + XP for owned team heroes, finish_gift), each once an account;
   `TutorialGifts.Claim` on the device (no account = given locally as before). `SaveSync.ApplyGachaSummon` now also takes
   Food / Wood / Stone. Test `test_tutorial_rewards.py`; the path checked in Play mode. Not played: a whole new tutorial.
   **Producers (2026-12-24):** `POST /town/collect` (`Town.Collect`): the server works out what a Coin Mine / Farm / Lumber
   Mill / Quarry made (the game's rates: blueprint coin mine, Span for the others, Development research, the alliance's
   Golden Veins, the kingdom war blessing, the Yagna Fortune / Harvest, the Storehouse's hours), pays it and resets the
   store; a level-up banks what was made at the old rate, as on the device. Device: `PlayerBuildings.Collect` predicts
   and sends `/town/collect` (no grant). Test `test_town_collect.py`; checked in Play mode (1,440 coins, no grant sent).
   **Town Hall gems, Market, top-up (2026-12-24):** `POST /rewards/townhall` (`TownHallRewards`: 10 gems a feature once
   its Town Hall level is reached; the server now knows all 15 features' levels), `/town/market-trade` (the Market's rate
   and the day's limit kept on the server, the player's day), `/town/market-buy` (packs less the Kubera research),
   `/town/gems-to-coins` (the blueprint's coins a gem, less the Exchange research). Device: Predict + SendTown;
   `DrainAsync` now waits for queued Town actions. Tests `test_townhall_gems.py`, `test_market.py`; Play mode checked.
   **Gurukul and Tirtha Hall (2026-12-24):** their state lives in the server's Town (`BuildingsState.gurukul` /
   `.tirtha`, saved with the buildings); `/town/gurukul-start` (Food now, XP fixed now: the Gurukul bonus, the Yagna
   Teacher), `/town/gurukul-claim`, `/town/tirtha-list` (the day's list made on the server, the player's day),
   `/town/tirtha-send`, `/town/tirtha-claim`; a hero can't be in both. Device: `SaveSync.ApplyServerTown` copies both
   from every Town answer, `PlayerTirtha` asks the server for the day's list instead of making it, actions predict
   (`SaveSync.Predict` / `PredictHeroes`) and send. Test `test_gurukul_tirtha.py` (SQLite + Postgres); in Play mode the
   server refused a training at a ruined Gurukul and the device took its state back. One time: trainings / pilgrimages
   running on a device before this are dropped (the server has none). **Step 1 is done.**
2. Campaign fights on the server, then stars, first-clear and level rewards from them.
   **Design (2026-12-24):** fights are deterministic (a `MatchRecord` = both teams + seed; the device re-runs a record to
   show it and checks it ends the same), so this follows the Tower (`TrimurtiTower.Fight`): the device sends the level and
   its lineup, the server builds both teams, runs the fight, pays and answers with the record, which the Battle scene
   plays. Parts:
   - **2a (done 2026-12-24)** Export the levels (`LevelDatabase`: per level chapter, number, maxRounds, enemies = hero, cell, useUnique,
     equipped + skillLevel, customStats + stats + maxHealth) to `server/campaign-levels.json`, like
     `HeroCombatBlueprintExport` does `hero-combat.json`. Built: Tools > Gods > Export Campaign Levels
     (`Assets/Editor/Battle/CampaignLevelsExport.cs`); 100 levels. Re-export after editing levels.
   - **2b (done 2026-12-24)** `POST /campaign/fight {level, heroesLoadout}`: only up to the server's highestCleared + 1; the player's team
     via `EventFights.Mine` (owned heroes, server levels and skills) less heroes training / on a pilgrimage (the server's
     Gurukul and Tirtha now), **plus the alliance's borrowed heroes** (`SpawnBorrowed`: not in EventFights yet); enemies as
     `LevelBattleController` spawns them (the hero's own stats unless customStats; unique on/off; equips scaled by
     skillLevel); maxRounds, DecideByHealth, FrontLine targeting. Pays as `LevelRewards.Grant` (FirstClearCoins, replay
     x ReplayCoinFactor, ChapterFirstClearGems on a first clear, LevelXp to owned team heroes, x LossXpFactor on a loss),
     `PlayerXp.Fight`, stars as `CampaignStars.Record` (win, nobody fell, round <= QuickRounds) and its star chests; the
     server owns highestCleared and the stars from then on (`/progress/push` must stop taking them from the device).
   - **2c (done 2026-12-24)** `LevelBattleController`: ask the server, play its record (Replays.Watch-like, but with the campaign's result
     screen, stars and Next / Levels), show the server's rewards; Level 0 (the tutorial fight) the same way.
   Built: `CampaignFights.cs` (enemies from the export; the borrowed hero kept on the server at `Borrow`,
   `WorldAllianceService.TakeBorrowed`; busy heroes from the server's Town), `/campaign/fight` (answers with the record,
   the pay, the new wallet and heroes), `/campaign/chest`; `/progress/push` no longer writes highestCleared or the stars.
   Device: `LevelBattleController.ServerFight` asks, spawns both teams from the record, plays it with its seed, and takes
   the server's outcome, pay, wallet, heroes and stars; `CampaignStars.OpenChest` asks the server. Test
   `test_campaign.py` (SQLite + Postgres). Play mode: level 1-2 fought on the server (a loss, 14 XP) played the same on the
   device (round 23, no "plays differently"). Left: Level 0 (the tutorial fight) still runs on the device, capped once
   by `TutorialRewards`; without the server a campaign level isn't fought (it goes home).
3. PvP fights on the server, then their prizes. **Found 2026-12-24:** Unranked / Ranked PvP (`Pvp.cs`: 49 bots, ELO
   ladder, the 10 heroes / 30 skills roster, tournaments) and the Arena (`Arena.cs`: 50 fighters, 7-day week, 5 attacks
   a day, ranks, chests) are whole seasons simulated on the device. **Decided (user): build them on the server** (real
   seasons: ladders, ELO, real players' teams plus bots, tournaments, Arena ranks and chests, fights on the server).
   Order: 3a Arena, 3b Unranked / Ranked + tournaments. The Tower, Mirror Brawl and Kingdom Knockout already fight on
   the server.
   **3a Arena design (user, 2026-12-24):** one ladder per kingdom each week (`events.arena.seasonDays`), every player who
   has opened the Arena (Town Hall `townHallUnlock`) on it with their Arena defence (kept on the server), topped up with
   bots to 50 only when fewer play; a lost defence loses the points while offline (async, a mail with the replay, like
   castle raids). Rules as `Arena.cs`: `attacksPerDay` (+1 for gems if `allowExtraAttack`, less the Arena research),
   `rivalCount` rivals within `rankWindow` ranks, each once a day, reroll, `pointsPerFight` from the loser to the
   winner, an empty defence loses, leaving a fight loses; bots fight each other once a day; the week's chest by final
   rank from `rewardTiers` (rankUpTo), once (ranks past the last tier: none; the admin can add a tier). Fights on the
   server like the Tower (`EventFights`), the device plays the record.
   **Server done 2026-12-24:** `ArenaService.cs` + `GameDatabase.Arena.cs` (`arena_state`: one JSON per kingdom
   season and per player), routes `GET /arena`, `/arena/lineup`, `/arena/reroll`, `/arena/extra-attack`, `/arena/fight`,
   `/arena/chest`; `ServerRewards.Pay` pays `arenaFeaturedHero`. Test `test_arena.py` (SQLite + Postgres).
   **Device done 2026-12-24:** `Arena.ServerMode` (signed in): every read (`Ranked`, `Rivals`, `AttacksLeft`, points, log,
   featured, countdown, badge) answers from the server's last `/arena` reply (refreshed every 15 s, `Arena.Changed`
   redraws `ArenaBoard`); `SaveTeam` also sends the lineup (a device-only one is sent once); `ArenaBoard.ServerFight`
   fights on the server (an extra attack first when out) and plays the record like the Tower; `ClaimServerChest`
   claims a finished week's chest. Offline the device's own Arena runs as before. Play mode: the server's ladder (50,
   rank 46), a fight on bot-1 played the same on the device (defeat, round 16, -5 points). **3a is done.**
   **3b server done 2026-12-24** (one ladder per kingdom, as the Arena): `PvpService.cs` (rules of Unity Pvp.cs: the
   month's roster of 10 heroes / 30 skills a 10-day window or the blueprint's `pvpSeason.current`, 49 bots and the
   players, quick matches by ELO (ranked) or power (unranked), ELO by Win/LossAmount within the blueprint's limits, 200
   coins a ranked win, hero XP, 8-person tournaments with the others pre-decided by power, 15 minutes, gems for a won
   final, forfeit, bots 8 fights a day, real players' lineups defend with a notice and the replay, the month's chest by
   rank from `ranked.rewardTiers`). Routes `GET /pvp`, `/pvp/lineup`, `/pvp/fight`, `/pvp/tournament/open|fight|forfeit`,
   `/pvp/chest`. Test `test_pvp.py` (SQLite + Postgres).
   **3b device done 2026-12-24:** `Pvp.ServerMode` (signed in): `Pvp.TakeServer` copies the server's answer into the
   device state (roster, ELO, logs, the ladder's fighters, the bracket with the player's id as "you"), so every read
   works as before and the local season logic is skipped; `Board()` / `LadderPlayers` are the server's; `SaveTeam`
   also sends the lineup (device-only ones once); `PvpBoard.ServerQueue` (quick match / open a tournament),
   `PvpBracket.ServerFight` / `ServerGiveUp`, `PvpUi.Watch` plays a server fight; the ranked board claims a month's
   chest. Play mode: the server's roster and ladder (50), a ranked match played the same on the device (defeat, round
   11), a tournament's bracket from the server, a forfeit. **Step 3 is done.**
4. Quest counters on the server, then quest and chest rewards.
   **Built 2026-12-24 (uncommitted; Play mode checked: counts, a claim, a chest, a story claim):** `QuestRewards.cs` + `GameDatabase.Quests.cs` (`quest_count` per
   player, period ("d20261224" / "w20261221", Monday) and kind; `players.tz_minutes` = the device's last offset, so the
   day turns at the player's midnight also for counts the server makes alone). Counted where the server sees it:
   `Activity.Report` (summon, heroLevel, build = upgrade, research, help, coins spent), `EventFights.Fight` + campaign
   (battle, win: every server fight, so a Dragon / Draft win counts as a win too), `Town` (collect = mine, Gurukul start,
   pilgrimage, blessing). Routes `GET /quests`, `POST /quests/claim` (daily / weekly: points, and Divine Path's
   questDaily / questWeekly now from here, dropped from `/activity/report`; story: 200 + 50 x level coins once cleared),
   `POST /quests/chest` (the blueprint's dailyChests / weeklyChests rewards). Claims in `reward_claim` (source quest).
   Test `test_quests.py` (SQLite + Postgres); `test_divine_path.py` now claims real quests.
   Device: signed in, `PlayerQuests` keeps the server's state (`RefreshFromServer` on the screen's Open, after every
   `Quests.Report`, a period's end, the progress pull); `Claim` shows at once and the server's answer replaces it;
   `OpenChestAsync` pays from the server. Offline the device's own quests run as before. Note: progress counted on
   the device before this isn't on the server (today's and this week's restart once).
5. Mail on the server; store and deals with real receipts.
   **Mail done 2026-12-25 (Play mode checked).** Found: signed in, only the Welcome letter carries rewards the device
   hands out (the Arena / Ranked season mails are offline-only now: their chests are claimed from the server; event
   mail arrives already paid). So: `TutorialRewards` pays two more once-an-account gifts, `welcome_mail` (1,000 coins,
   Food, Wood) and `start_resources` (5,000 Food and Wood, + 2,000 Stone past the tutorial: Unity
   `GrantStartingResources`). Device: `MailItem.claimKey` = the server gift that pays a mail; `PlayerMail.ClaimAsync` /
   `ClaimAllAsync` (signed in: the server pays; "already claimed" marks it claimed with nothing; unreachable: it waits).
   Test `test_tutorial_rewards.py`. Note: Welcome letters saved before this have no key and are still given on the
   device once. **Store and deals with real receipts: waits for a Google Play Console account** (the mock store stays).
6. Remove the grant endpoints (the server refuses them in Production from here).
   **First part done 2026-12-25 (Play mode checked): the Store and Deals sell and pay on the server.** `StoreService.cs`
   + `GameDatabase.Store.cs` (`store_state`, one JSON a player with Unity PlayerDeals' field names): the same offers and
   numbers as Unity `PlayerStore` / `PlayerDeals` (keep the two in step), routes `GET /store`, `POST /store/buy` (kind
   store / bundle / growth / pack / card), `/store/collect` (a monthly card's day), `/store/gift` (the free 7-day streak),
   `/store/gift-hero`. Purchases follow `GameRules.MockPurchases` (as does the old `/town/add-builder`) and are logged
   "Purchase (mock)"; the builder pack adds the builder on the server. Growth packs' player-level gate trusts the
   device's level (account XP isn't on the server). Test `test_store.py` (SQLite + Postgres). Device: signed in, every
   Store / Deals action goes through `PlayerDeals.ServerAsync` and takes the server's state (`DealsScreen.Open`
   refreshes it); offline as before. Play mode: gift, gem pack (x2 first), bundle, card + its day, builder: the server's
   wallet and the device's agree, no grant was sent. Note: the device's streak and bought counts from before start over
   on the server once. **Left for step 6:** the debug menu's grants (Development only), offline queued grants, then
   refuse the grant routes outside Development; store receipts once a Play Console account exists.
   **Done 2026-12-25: the grant routes are refused outside Development** (`/wallet/grant`, `/heroes/grant`,
   `/heroes/grant-shards`, `/heroes/add-xp`, `/skills/grant`, `/skills/grant-shards` answer 400 "grants_off"; setting
   `Rewards:Grants` overrides). The hosted stack runs Production (deploy/docker-compose.yml), so grants are off there;
   the debug menu's cheats work on the Development server only. A refused queued grant makes the game drop its queue
   and reload the server's data (SaveSync.Rejected). Test `test_grants_off.py`. Play mode against a server with grants
   off: collects, spending, the daily gift, a coin pack, quest claims: no grant sent, none refused. **Step 6 is done;
   left of the whole plan: store receipts (needs a Play Console account; the mock store stays on for testers until then).**

## Decided (user, 2026-12-24)

- **Campaign, PvP and Tower fights run on the server**; the phone plays back the server's result. No connection = no
  campaign level (as events already need the server).
- **The mock store stays on for testers**, also on the hosted server, and is turned off before the public launch
  (setting `MockPurchases`, step 0).
