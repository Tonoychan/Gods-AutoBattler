# Analytics

Built 2027-01-02 (overnight list, item 1). Two streams, one set of switches.

- **Server event log** (table `player_event`): the truth for the economy. Every change to a player's coins, gems,
  food, wood, stone, hero / skill shards, heroes and skills is logged where the database makes it, tagged with the
  game request that caused it. Admin: **Analytics** page (economy sources and sinks, events by kind) and **Retention**
  page (D1/D3/D7).
- **Firebase** (the game, `Tracking.Event`): behaviour on the device, with Google's standard game events where one
  exists (GA4 names), so Firebase's own reports understand them. Nothing is sent before the player allows it
  (consent popup / Settings > Share usage data); nothing is sent from the editor (set `Tracking.LogInEditor` to see
  them in the console).

## The switches (admin tool: Live ops > Game rules > Analytics)

| Switch | Server log | Firebase |
|---|---|---|
| `on` | everything below | everything below |
| `currency` | `earn` / `spend` of coins and gems | `earn_virtual_currency` / `spend_virtual_currency` (coins, gems) |
| `resources` | `earn` / `spend` of food, wood, stone | the same two events for food, wood, stone |
| `shards` | `earn` / `spend` of hero and skill shards (star-ups, skill levels) | - |
| `unlocks` | `unlock` hero / skill (summon, reward, combine) | - |
| `activity` | `activity` (build, research, summon, hero level / star, skill upgrade, help, coins spent, campaign win, training, pilgrimage, collect, Arena fight, quests) | `summon` |
| `world` | `world` (beast kill, resource point, building, castle, defence, rally join / win, scout) | `march_send` |
| `rewards` | `reward` (event rewards: chests, tiers, ranks) | `reward_received` (every rewards popup), `idle_claim` |
| `achievements` | `achievement` (daily / weekly / story quests, main goals, Town Hall feature claims) | `unlock_achievement` (quests, main goals, chapters), `main_goal`, `login_reward` |
| `lineup` | - | `lineup_change` |
| `levels` | `stage_win` / `stage_lose` (always on: the stage funnel) | `level_start`, `level_end` {success, rounds}, `fight_end` |
| `screens` | - | `screen_view` (scenes), `event_open` |
| `purchases` | `purchase` (Store, item 2 of the list) | `store_open`, `purchase` |
| `ads` | `ad_reward` (item 2) | `ad_offer`, `ad_reward`, `ad_impression` |

Always on, whatever the switches (needed for retention and support): `player_day` (days seen), `stage_win` /
`stage_lose`, `summon`, `gems_spent`, `reward` from the claim ledger, `idle_claim`, `civ_changed`, tutorial steps.

## Server event format

`kind` = earn / spend / unlock / activity / world / reward / achievement / ... ; `data` = what, then ` @` and the
request path. Examples:

- `earn` `coins:+500 @/quests/main/claim`
- `spend` `gems:-50 @/town/speedup`
- `spend` `hero_shards:Zeus:-25:star_up_to_1 @/heroes/star-up`
- `unlock` `hero:Lakshmi @/campaign/fight`
- `world` `beastKill:1:beast-12 @/world/tick`
- `achievement` `main_goal:7:campaign:6 @/quests/main/claim`

Background jobs (event closing, mail) have no request: the Analytics page shows them as `(background)`.

Code: `world-server/Analytics.cs` (`GameDatabase.Track`, the `Source` middleware in Program.cs), hooks in
`GameDatabase.cs` (Grant / Spend / SpendBundle), `GameDatabase.Heroes.cs`, `GameDatabase.Skills.cs`, `Activity.cs`,
`EventBoards.Give`, `MainQuest`, `QuestRewards`, `ServerRewards` (Town Hall claims). Admin: `GET /admin/analytics`
(AdminKey), page `server/public/analytics.html`. Test: `tools/server-tests/test_analytics.py`.

## Firebase events (the game)

| Event | Parameters | Where |
|---|---|---|
| `earn_virtual_currency` / `spend_virtual_currency` | virtual_currency_name, value, source (the local reason, or "server") | SaveSync (local wallet ops; server wallet differences) |
| `level_start` / `level_end` | level_name, success, rounds | LevelBattleController (campaign) |
| `fight_end` | kind, stage, won, rounds | every battle |
| `unlock_achievement` | achievement_id (`daily:d_win`, `main_goal_3`, `chapter_2`) | Quests, MainQuestClient, chapter rewards |
| `reward_received` | source (the popup's title), items (first five) | RewardsPopup |
| `lineup_change` | heroes | PlayerLineup.Save |
| `screen_view` | screen_name (scene) | SceneTransition |
| `event_open` | tab | TownController.OpenEvents |
| `march_send` | target (kind), squad | WorldServer.StartMarchAsync |
| `summon`, `idle_claim`, `login_reward`, `main_goal`, `civ_chosen`, `civ_changed`, `tutorial_step`, `tutorial_done`, `defeat_tip_shown`, `defeat_tip_go`, `notifications_permission` | | (built earlier) |

User properties: `stage` (Dev / Staging / Production); user id = the server's player id.

## Adding an event

1. Server: `db.Track(playerId, Analytics.<Category>, "<kind>", "<data>")` (the request path is added for you).
2. Game: `Tracking.Event("<name>", ("key", value)...)`; add the name to `Tracking.Category` so its switch applies.
3. Add it to the tables above.
