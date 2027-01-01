# Retention plan: daily returns, 15-minute sessions, D1, the first 2-5 hours

Started 2027-01-01 from a design review (chat). Goals and targets:

| Goal | Target | How we'll know |
|---|---|---|
| Players finish the tutorial | 85%+ | analytics funnel (step 1) |
| Players come back the next day (D1) | 40%+ | analytics |
| Time in game per day | 15+ minutes, in 2-3 sessions | analytics |
| First 2-5 hours stay fun | a new thing every 20-30 min, no dead ends | playtests + stage funnel |

What the game already has: daily / weekly quests and chests, a monthly sign-in calendar with a month hero, tutorial
gifts, 19 events (one at a time), alliance, arena, PvP, World Map, gacha, mail, store and deals.

What it doesn't have (checked 2027-01-01): analytics, phone notifications, idle / offline rewards, a beginner login
event, a main quest line, defeat advice. Five features unlock together at Town Hall III (Research, Alliances, Arena,
World Map, Gurukul); none before it but Daily Quests, Storehouse and Workshop.

**Rules for all of it:** every new reward is decided and paid by the world server (Docs/ServerRewards.md: a claim
validator + the `reward_claim` ledger; the device asks, shows the server's answer). Numbers live in the blueprint
(admin-editable). UI follows the usual builder + View rule. Each step: build, test (server test + Play mode), update
HANDOFF, then the next.

Status: ☐ not started · ◐ in progress · ☑ done

---

## Step 1 ◐ Analytics: measure before we tune

**Decided (user, 2027-01-01): Firebase (Analytics + Crashlytics) on the device + a server event log.** Built so far:
- Server: tables `player_day` (days each player used the game: D1/D3/D7, daily actives; marked once a day by the
  auth middleware) and `player_event` (`stage_win` / `stage_lose`, `summon`, `gems_spent`, every `reward` through the
  claim ledger); `GET /admin/retention` (AdminKey); admin tool page `server/public/retention.html` (Retention link).
  Test: tools/server-tests/test_retention.py.
- Device: Firebase Unity SDK 14.3.0 (App, Analytics, Crashlytics) + External Dependency Manager 1.2.190 as local
  packages in `GooglePackages/` (55 MB, git-ignored; the Android build downloads them). `Assets/google-services.json`
  is git-ignored (public repo); the build writes it from the `GOOGLE_SERVICES_JSON` secret. Gradle templates on
  (Assets/Plugins/Android; the build switches them on in ProjectSettings). `Tracking` (Assets/Scripts/Account):
  `tutorial_step` / `tutorial_done`, `fight_end {kind, stage, won, rounds}`, `summon {count}`; user property `stage`,
  user id = server player id. Firebase adds sessions, first_open, engagement time itself. Nothing sent from the editor.
- Consent: one-time prompt at the first Town start (`ConsentPopup`, prefab Consent built with the server error popup;
  Allow / No thanks); nothing is sent before the answer, events wait and are sent or dropped with it; Settings row
  "Share usage data" (`Tracking.Consent`). Firebase console: Google Analytics linked; the Crashlytics page wakes up by
  itself with the first report. GitHub secret GOOGLE_SERVICES_JSON added (user, 2027-01-01).
- Still to do: first Android build to confirm events and a test crash arrive (a debug "test crash" button); before the
  public EU release, manifest flags so Firebase collects nothing at all until consent (see the shortcut in Tracking.cs).


- Package `com.unity.services.analytics` (UGS; Authentication is already in). Consent screen if required in the
  region (GDPR): a one-time "allow analytics" toggle, also in Settings.
- Events (small, fixed names): `tutorial_step {step}`, `tutorial_done`, `stage_start / stage_win / stage_lose
  {stage, power, rounds}`, `feature_unlocked {id}`, `summon {banner, count}`, `session_start / session_end {seconds}`,
  `daily_chest {tier}`, `login_reward {calendar, day}`, `idle_claim {hours}`, `defeat_tip_shown {tip}`,
  `store_open`, `purchase {pack}`.
- Dashboards in the UGS console: tutorial funnel, stage funnel (where people stop), D1/D7, session length, sessions/day.
- Done when: a test account's events show up in the console, Dev and Staging builds report to their own environment.

## Step 2 ◐ Idle chest ("while you were away")

**Server done (2027-01-01):** `IdleChest.cs` (table `idle_chest`: when the chest started filling), `GET /idle`
(hours, capHours, full, rewards) and `POST /idle/claim` (pays through the reward ledger, key = fill start, restarts the
clock; `too_soon` under a minute); game clock `EventClock.Now` (the debug +1 day fills it). Defaults in the blueprint
`idle` section (tunable in the admin tool): cap 8 h; per hour coins 60 + 8/stage, food/wood/stone 30 + 4/stage each,
gems 0.5. Test: tools/server-tests/test_idle_chest.py. Hosted Dev redeployed with it (2027-01-01).
**Game side done (2027-01-01, uncommitted):** `IdleChestClient` (server state refreshed every 2 min, fill estimated in
between; claim applies the server wallet), Town HUD chest under the tracker (HyperCasualKit.TownHud: Chest_Divine,
fill bar, "2h 15m" / FULL, gold glow when full; hidden without a server game), tap -> RewardsPopup; `idle_claim` event.
Still to check: a real claim on the hosted Dev server from a phone build.

- Campaign-driven loot that fills while offline: coins, hero XP, a little gems; rate grows with the highest stage
  cleared. Fills for up to **8 hours** (cap), so players come back 2-3 times a day.
- Server: `GET /idle` (how full, what's inside) and `POST /idle/claim` (pays, restarts the clock); reward from the
  blueprint (`idle.ratePerHourByStage`, `idle.capHours`); validator in the claim ledger (key = claim time).
- Device: a chest on the Town (or campaign) screen, filling animation, "full" glow; claim flies the rewards (UIMotion).
- Optional later: "quick loot" (2 h of loot now) for gems, once or twice a day.
- Done when: server test for fill, cap, and double-claim; Play mode shows the chest filling after time passes.

## Step 3 ◐ Phone notifications

**Built (2027-01-01, uncommitted):** package com.unity.mobile.notifications 2.5.0; `PhoneNotifications`
(Assets/Scripts/Account): scheduled on pause/quit, cancelled on return; idle chest full, the first building upgrade
done, daily reward ~22 h later; 22:00-08:00 moved to 08:00; Android permission asked once after the tutorial (and after
the consent question); Settings row "Notifications" (Profile rows now 118 tall, five fit). Android compile checked.
Still to check on a phone: each kind arrives once and opens the game. Later: free summon / arena tickets when they exist
as timers; per-kind switches if players ask.

- Package `com.unity.mobile.notifications` (Android first). Ask permission after the first session, not at launch.
- Local notifications, scheduled when the game goes to the background, cancelled when it comes back:
  - idle chest full (8 h after the last claim)
  - a building upgrade / research done
  - free summon ready, arena tickets full
  - "your daily login reward is waiting" next day at the player's usual play time (once a day, max)
- Settings: one toggle per kind (Profile + Settings screen). At most 2-3 a day; never at night (22:00-08:00 local).
- Done when: on an Android build, each kind arrives once at the right time and taps open the game.

## Step 4 ◐ Beginner login (7 days)

**Server done (2027-01-01, uncommitted):** `BeginnerLogin` (ServerRewards.cs), `GET/POST /rewards/beginner` (claim
reply = the summon shape the game already applies); blueprint `beginnerLogin.dayRewardIds` -> reward catalog
`beginner_d1..d7`: 2000 coins, a whole random hero, 10 skill shards, 100 gems, 5000 coins, 20 skill shards, a whole
hero (Zeus, placeholder). One claim per local day, a missed day loses nothing, over after 7. Test:
tools/server-tests/test_beginner_login.py. User (2027-01-01): keep day 2 random / day 7 Zeus, editable in the admin
tool's reward catalog (validator allows `idle` and `beginnerLogin`).
**Game side done (2027-01-01, uncommitted):** Welcome Gifts popup (`BeginnerLoginScreen` + `BeginnerLoginView`, built by
Rebuild Events Screen, reuses the calendar's day cards), opens from the Town while today's gift waits (after the
tutorial); the server sends each day's catalog entry with the state (shown even if the game's catalog copy lacks it);
one tile per day; random rewards named as random in "Come back tomorrow for: ...". Checked in Play mode with a sample
state. Still to check: a real claim on the hosted Dev server (needs deploy + the hosted blueprint entries).

- Separate from the monthly calendar, shown for the first 7 days of an account, then gone.
- Day 1 small, **Day 2 exciting** (an Epic hero or a 10-summon: the reason to come back tomorrow), days 3-6 useful,
  **Day 7 a Legendary hero** shown from day 1 with a countdown.
- Home screen: "Tomorrow: [reward]" before the player leaves.
- Server: validator "account day N, once", rewards in the blueprint (`beginnerLogin.days[]`).
- Done when: server test walks days 1-7 with a fake clock (no skipping ahead, no double claim).

## Step 5 ☑ Pace the first 5 hours (hosted servers not yet)

### 5a Unlocks by campaign progress
**Built (2027-01-01, uncommitted; user picked the proposed order):** blueprint `townFeatures.features[].stage` = campaign
levels cleared that open a feature instead of the Town Hall (10 = 1-10; 0 = Town Hall), admin Live ops column "Stage".
Daily Quests 5 (1-5), Arena 10, World Map 11 (2-1), Alliances 15 (moved to 5 = 1-5 in step 8), Events 15 (2-5, new feature row: the Events button and
banner; the Daily Sign-in stays with the tutorial). Research, buildings and PvP stay on the Town Hall. Game:
`TownFeatures.RequiredStage / Requirement ("stage 1-10" or "Town Hall 3") / NextByStage`; every "opens at" text uses it;
Town Hall list shows stage badges (its 10-gem claims still work); campaign map pill "Next unlock: Arena at 1-10"
(Rebuild Campaign). Server: `Town.RequiredStage`, `FeatureOpenFor` (Arena, gem claims) checks the stage. The old Town Hall
III tutorial is now the Arena intro (fires when the Arena opens; Academy/Alliance Tower lines dropped). Tests:
test_townhall_gems (stage gates), harness `town(cleared=)`, test_arena + test_no_bots given 1-10. Unlock intros (2027-01-01):
`TownController.UnlockIntros` gives Alliances, World Map and Events a two-step intro (say + point, the tap opens it),
once each, saved in the profile (`tutorial.unlocks`); every tutorial now waits for the consent and Welcome Gifts popups.
- A feature unlocks at a campaign stage *or* a Town Hall level, whichever the blueprint says. Proposed order (about
  one every 20-30 minutes): Daily Quests at stage 1-5, Arena 1-10, Alliance 2-5 (the 15th stage), Research Town Hall III,
  World Map 2-1, Events 2-5, PvP Town Hall IV. Tune with the stage funnel from step 1.
- The campaign map shows "Next unlock: Arena at stage 1-10".
- Each unlock gets a short guided intro (the onboarding system already does this for the first features).

### 5b Main quest line (story goals)
**Built (2027-01-01, uncommitted):** server `MainQuest.cs`: 30 goals in order (default list in code, blueprint
`mainQuest.goals` overrides; admin validator checks it when present), progress read like the new player's tasks
(`NewPlayer.StateOf` now shared) plus lifetime counters (`main#<kind>`, counted in `Activity.Report`, from when this
shipped); `POST /quests/main` (current goal) and `/quests/main/claim {index}` (pays through the event claim ledger, once
per goal). Rewards total ~245 gems, coins, resources, shards over the 30. Game: `MainQuestClient` (asked every minute and
on entering the Town), Town HUD "NEXT GOAL" pill right of the idle chest (bar + "2 / 5", gold rim + CLAIM! when reached;
tap = claim, or go where it's done). Test: tools/server-tests/test_main_quest.py. Not yet: hosted servers.
- 30-40 goals covering the first 5 hours, one always shown as "Next goal" with its reward (clear 1-8, level a hero to
  10, equip 2 skills, join an alliance, first arena win, first star-up...). Uses the quest system and counters that
  exist; rewards through the server like the daily quests.

### 5c Timers and milestones
**Built (2027-01-01, uncommitted):** timers already fit (build levels 2-5: 1-3.5 min, 6-9: 5-18 min, level 10 ~27 min
comes with Town Hall progress around hour 2; research starts at 10 min), so no change. Milestone gifts are main quest
rewards: 1-10 = a hero the player doesn't have (reward `hero` with no id), "hero level 10" = 25 shards for the best hero (one first star-up; was 10 before the 2.5x shard costs)
(`heroShards` id `best`), 2-8 = a free 10-summon (new reward kind `summon`: real gacha rolls, nothing spent; new skills
come back as kind `skill`). Test: test_main_quest (milestones part).
- Building and research timers: seconds in hour 1, minutes after, the first real wait (~30 min) only after hour 2;
  every wait comes with something else to do.
- Milestone gifts: a new hero at stage 1-10 (hour 1), first star-up materials (hour 2), a 10-summon (hour 3).
- Done when: a fresh account played for 2 hours never has "nothing to do" (playtest log), and the stage funnel shows
  no cliff in the first chapter.

## Step 6 ◐ Defeat advice

**Built (2027-01-01, uncommitted):** `DefeatAdvice` (Assets/Scripts/Battle) reads the two teams of a lost campaign fight:
a power gap (enemy > 115% of the team's power; campaign enemies have set stats, so power, not levels), the enemy's main
trick without its counter in the team (revive -> Soul Seal, execute -> Death Ward, taunt/guard/summon -> Keen Sight,
crits -> Stalwart, extra attacks -> Chilling Wind, damage reduction/immunity -> Piercing Will, passives -> Suppress;
"equip" if owned, else "summon for"), a healer in the front row, a star-up or skill upgrade ready. The result screen
(Rebuild Level End) shows the first two under HOW TO WIN with a GO (Heroes / Skills / Summon via
`TownController.GoOnArrival`, Lineup scene); not in the tutorial or replays. Events `defeat_tip_shown` / `defeat_tip_go`.
Checked on saved server fights in Play mode. Not done: teaching stages (needs level design), Arena/event defeats.

- The defeat screen says **why** and **what to do**, picked from the fight the player just lost:
  - level gap ("your heroes are level 8, this stage wants 12: level up in Heroes")
  - a counter they're missing ("the enemy revives allies: try Soul Seal"; reviver / taunt / crits / executes /
    damage reduction / passives / extra attacks -> the 7 counter skills)
  - lineup ("your healer stood in the front row")
  - upgrades waiting (unspent skill shards, a star-up ready)
- Each tip has a Go button to the right screen. The server fight log (or the Unity log) gives the reasons.
- Teaching stages in chapters 2-3: one stage per counter, so build-crafting feels clever.

## Step 7 ◐ The 15-minute daily loop

**Built (2027-01-01, uncommitted; user: the last chest gets a free 10-summon):** new quest kinds counted by the server
`idle` (idle chest opened), `arena` (Arena fight), `map` (World Map win); GO target `Home` (the Town). Daily list (100
points): open the idle chest 10, Coin Mine 10, start an upgrade 10, summon 2x 10, win 3 campaign battles 15, level a
hero 10, 3 Arena fights 15, win a World Map fight 10, help an ally 10 (d_battle, d_spend left the list; 65 points
reachable before Arena/World Map/alliance open, so the 60-point chest is). Last chest: coins + 5 hero shards + catalog
reward `daily_c4_summon` (new type `summon`: the server rolls 10 free pulls when the chest opens; the game previews it as
"Free summons"). Divine Path gets 20 more points a day (9 daily quests). Tests: test_daily_routine, test_quests and
test_divine_path updated. Not done: the timed playtest (12-18 minutes on a mid account).

- Daily quests sized to about 15 minutes in total and covering the whole routine: collect (sign-in, idle chest,
  mines, mail) · start upgrades · free summon · a few campaign pushes · 5 arena fights · today's event task ·
  World Map and alliance help.
- The last daily chest worth reaching (gems or a summon ticket).
- Caps at about 8 hours (idle chest, mine storage, arena tickets) so there are 2-3 check-ins a day.
- Done when: the quest set is completable in 12-18 minutes on a mid account (timed playtest), and analytics show
  sessions/day and minutes/day moving towards the targets.

## Step 8 ◐ First-session "wow" and alliance

**Built (2027-01-01, uncommitted; user: Alliances open at 1-5):** Alliances moved from stage 2-5 to 1-5 (game, server,
admin defaults, blueprint); main quest "Join an alliance" + "Help alliance members 3 times" moved up to right after
"Clear campaign 1-6". The Alliances unlock intro now opens the join list and points at the first open alliance's JOIN
(`AllianceScreen.StarterJoin`); after joining, if allies wait for help, it points at the Town's Help all
(`TownHudView.HelpAllReady`). Pointing step checked in Play mode (not joined). The "wow" summon: heroes have no base
rarity here (everyone stars up), so the tutorial's scripted summons (Hanuman, Ganesha, Vishnu) already are it.

- A guaranteed Epic+ summon in the first 10 minutes, then a fight that shows its skill.
- Join a starter alliance in the first session (the bot alliance prototype offline; a recruiting alliance online),
  with one help request to answer: social ties are the strongest D1/D7 driver.

---

## After this plan

Build size (user, 2027-01-01): **only after every step here is done**, items 1-3 of Docs/BuildSizePlan.md.

## Order and why

1 (measure) -> 2 + 3 (reasons to come back) -> 4 (D1 hook) -> 5 (first hours) -> 6 (defeats) -> 7 (daily loop) -> 8.
Steps 2-4 give the quickest D1 win; step 1 must come first so we can see it.

## Open decisions (ask the user when we reach them)

- Step 1: analytics consent wording and whether to show it to all regions.
- Step 2: idle chest contents and whether "quick loot" costs gems.
- Step 4: which Epic (day 2) and Legendary (day 7) heroes.
- Step 5a: final unlock order (after the stage funnel).
- Step 7: the daily chest's top reward.
