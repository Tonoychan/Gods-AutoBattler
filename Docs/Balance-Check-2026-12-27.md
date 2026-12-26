# Balance check, 2026-12-27

Read-only check of the live numbers (repo `server/blueprint.json` v7, the world server's C# rules, the Unity
`Progression.cs`), against the targets in `Docs/TownResources.md`, `Docs/Roster.md`, `Docs/ServerRewards.md` and the
memory notes. Nothing was changed. Fights were simulated with a copy of `battle-sim` in a scratch folder (not the
servers' data).

"Coins-worth" below uses the game's own rate: **1 gem = 500 coins** (`server/blueprint.json:6617`,
`world-server/Town.cs:501-504`).

## Verdicts

| Area | Verdict | In one line |
|---|---|---|
| Exploits (repeatable rewards) | **CRITICAL** | PvP tournaments pay gems with no daily limit; campaign replays and ranked wins pay coins with no limit |
| Faucets vs sinks (coins, gems, Store) | **CRITICAL** | Gems are worth so many coins that every coin pack is 30x worse than a gem pack; coins have only one real use (summons) |
| Combat | **CONCERNS** | Shiva wins nearly every matchup; at max level most fights hit the round limit; magic gets much stronger than physical late |
| Progression curves | **CONCERNS** | Hero XP is far more than the level curve needs; building timers are smooth and on target |
| Gacha | **CONCERNS** | Rates add up and are fair, but there is no pity on the normal banner and skills take 4x longer to max than heroes |
| Bots and PvP | **CONCERNS** | Bots never break the "a player could own this" rule, but the Arena/PvP bot pools are fixed and easy to farm later |
| Events, World Map, alliance rewards | **NOT ASSESSED** | 19 events with their own hard-coded prize tables, token shops, beasts, rallies: too many sources for this pass |
| Player XP (account level) | **NOT ASSESSED** | Still placeholder amounts (memory note progression); nothing to measure against |

---

## 1. Exploits: CRITICAL

| Value | Where (file:line) | Target | Gap | Suggested change |
|---|---|---|---|---|
| Ranked tournament win = **40 gems**, unranked = **15 gems**, no daily limit | `server/blueprint.json:5617`, `:5604`; paid at `world-server/PvpService.cs:503`; opening one has no count check `PvpService.cs:456-470` | Gems should be rare (premium currency) | 40 gems = 20,000 coins-worth, every ~3 fights, as often as you like | Limit tournaments (e.g. 1-3 prizes a day) or pay gems only once a day |
| Ranked quick match win = **200 coins**, 25 XP per hero, no limit | `blueprint.json:5616`, `:5602`; `PvpService.cs:351-353`, `Quick` at `:437-453` | Not farmable (skill check) | Unlimited | A daily cap on paid wins (e.g. first 10 a day) |
| Campaign replay = **50% coins + full XP**, no energy or daily limit | `world-server/CampaignFights.cs:50-52`, `:119-123` | Memory progression: "every replay 50%" (rate is right) | No limit at all; level 10-10 replay = 1,288 coins + 1,525 XP per hero each fight | Add stamina/energy, or a daily replay limit, or a "sweep" with a cap |
| Alliance boss damage, expedition wins, war stars, castle power come from the phone | `Docs/HANDOFF.md` (START HERE, "Still trusted from the device") | Server decides rewards (memory server-rewards) | A modified phone can claim more | Already known: move them to the server before launch |
| Growth packs by player level trust the phone's level | `world-server/StoreService.cs:136-138` (`shortcut:` comment) | Server decides | Small (paid packs) | Move when the server keeps the player level |

**In plain words:** a player who beats the PvP tournament bots can keep opening tournaments and collect 40 gems each
time. Because one gem buys 500 coins, that is about 100 summons per tournament, forever. Campaign replays are the same
problem for coins and XP, just smaller. Players will feel the "right" way to play is to grind one mode for hours, and
everything else in the game (daily chests, mines, sign-in) will feel worthless next to it.

## 2. Faucets vs sinks: CRITICAL

| Value | Where (file:line) | Target | Gap | Suggested change |
|---|---|---|---|---|
| **1 gem = 500 coins** (refill) | `blueprint.json:6617`; `Town.cs:501-504`; `Assets/Scripts/Gacha/Gems.cs:10` | TownResources.md: "still open: gem pack sizes vs 1 gem = 500 coins" | $0.99 of gems (60) = 30,000 coins; $0.99 coin pack = 1,000 coins: **coin packs are 30x worse, at every size** | Lower to about 15-20 coins a gem, or make coin packs ~30x bigger, or remove coin packs |
| Coin packs 1,000 / 5,500 / 12,000 / 26,000 / 70,000 / 150,000 | `blueprint.json:6206-6259`; real values `StoreService.cs:33` | Store memory: gem AND coin packs | See above | (same) |
| Campaign gems total **775** (5 a level, bosses 10 + 5 x area) | `blueprint.json:6432-6434`; `CampaignFights.cs:55-60` | - | 775 gems = 387,500 coins-worth, about 3x all the campaign's first-clear coins (133,750) | Follows the gem rate fix |
| Coin Mine **120 + 108 a level** = 1,092/h at X, **2,712/h at XXV** (65,088 a day) | `blueprint.json:6555-6556`; `Town.cs:229-230` | Memory buildings: 120 -> 1,200 at XI. TownResources.md: "Coin Mine ... now too generous. Retune after the first playtest" | Stretched to XXV it gives 2.3x the old top rate | Cut `ratePerLevel` (e.g. to ~45 so XXV is ~1,200/h), or add coin sinks |
| Coin sinks: summons (200 -> 140), skill levels (100 x level, 5,500 for 1 -> 11), renames | `world-server/SummonCost.cs:13`; `Assets/Scripts/Progression/Progression.cs:79` | TownResources.md: buildings and research no longer cost coins | Summons are the only big sink | Give coins another use (e.g. part of research, Gurukul, Tirtha costs) |
| Monthly cards: small $0.99 = 157 gems-worth (158 a dollar), medium $4.99 = 594 (119 a dollar), big $9.99 = 1,062 (106 a dollar) | `blueprint.json:6069-6110`; real values `StoreService.cs:61-63` | Bigger offers should be at least as good per dollar | The cheapest card is the best deal; the big one the worst | Raise the big card's daily gems or lower the small card's 5 gems a day |
| Daily quest points: 8 quests add up to exactly 100, the top chest needs 100 | `blueprint.json:1342-1500` (points), `:1524-1563` (chests) | - | A player without an alliance (d_help, 10 pts) can never open the top daily chest (3,000 coins + 5 hero shards) or the top weekly one | Lower the last chest to 90, or add a 9th quest |

Coins a day for an active free player (mine collected in time, all daily/weekly chests, sign-in), before PvP/replays:

| Coin Mine level | Coins a day | Summons a day |
|---|---|---|
| I | ~15,500 | ~78 |
| X | ~38,900 | ~218 |
| XXV | ~77,700 | ~555 |

**In plain words:** gems are priced as if they were gold bars. Anyone who buys a coin pack loses out badly the
moment they notice a gem pack gives 30 times more. Coins themselves pile up: since buildings stopped costing coins,
there is almost nothing to spend them on except summons. The cheapest monthly card is also better value than the
expensive one, which feels backwards to a paying player.

## 3. Combat: CONCERNS

Simulated with battle-sim (the server's own fight code). Test: a fixed team (Ganesha, Heimdall, Durga, Guanyin) plus
hero X, against the same team plus every other hero, 25 seeds each (39,000 fights a level). 50% = average.

| Value | Where (file:line) | Target | Gap | Suggested change |
|---|---|---|---|---|
| **Shiva** team wins **92.5%** at level 1, **96.5%** at 60 Mythic | Tandava, `server/hero-combat.json:1715` (Roster.md:44: every 4th attack 200% to all) | Roster.md: attackers roughly equal | Next best is Zeus 84-90%, the average attacker ~50% | Cut Tandava to ~120-140% or every 5th attack, then re-simulate |
| Zeus 84-90%, Amaterasu 85-88% | `hero-combat.json:2076`, `:24` | Same | Clearly above other attackers | Watch after the Shiva change |
| At **60 Mythic, 83% of fights reach the 50-round limit** (0% at level 1); PvP stops at 30 rounds | sim; PvP limit `PvpService.cs:335` | Fights should end by knock-out | Late-game fights are decided by "who has more HP left" | Let damage grow faster than defence late (see next row), or add a growing damage boost after round ~20 |
| Defence and armour both cut physical damage; only defence cuts magic. At 60 Mythic a tank takes 40% of physical but 63% of magic | `battle-sim/Core/CombatFormulas.cs:33-38`, `:83`; stat growth `Progression.cs:28-33` (x5.88 at 60 Mythic) | Physical and magic attackers both viable | Physical attackers fall to the bottom late: Kali 21%, Anubis 21%, Ares 30%, Artemis 30% | Let armour count less as it grows, or give physical attackers some armour piercing |
| Weakest supports: Loki 16-24%, Hermes 16-29%, Odin 27-30%, Aphrodite 28-31% | `hero-combat.json:1107`, `:784`, `:1278`, `:119` | Roster.md: support role | Low | Look again after Shiva; their skills buff allies the test team may not use well |
| Base stats by role (total budget) | `hero-combat.json` (per hero) vs `Docs/Roster.md:9-48` | Tanks > attackers > supports > healers | Even: tanks 52.5-55, attackers 48.5-53, supports 48-51.5, healers 44-47. No stat outlier | None |

Not covered: the 60 equip skills (no matchups run), tanks in this test sit in a middle slot (so tank scores here are
not fair to tanks), research bonuses.

**In plain words:** Shiva is a "must have": a team with Shiva wins almost every fight. At the top end, fights mostly
run out the clock because heroes get tougher faster than they hit harder, and physical attackers like Kali or Ares
become weak because armour only stops them, not the mages.

## 4. Progression curves: CONCERNS

| Value | Where (file:line) | Target | Gap | Suggested change |
|---|---|---|---|---|
| XP to next level = 50 + 25 x (level - 1): 45,725 XP for 1 -> 60 | `world-server/HeroProgression.cs:12`; `Progression.cs:22` | Memory progression: placeholder numbers | - | - |
| Campaign win XP = 40 + 15 x level index (1,525 at 10-10), every hero in the team | `CampaignFights.cs:52`; `Progression.cs:65` | Memory: win full, loss 25% (matches) | One clear of the campaign gives 78,250 XP a hero, 1.7x a full 1 -> 60. 30 replays of 10-10 take a hero to 60 | XP never limits heroes; only the level cap does. Lower XP or raise the curve if levels should take effort |
| Gurukul 250 XP/h for 900 Food/h | `blueprint.json:6561-6562` | TownResources.md: "10% of a level per hour" placeholder | 8 h = 2,000 XP, the same as ~1.3 replays of 10-10 | Fine early; worthless late. Scale XP with the hero's level |
| Level caps 10/20/30/40/50/60 by rarity, star-ups 10/20/30/40/50 shards | `HeroProgression.cs:10`, `:14`; `Progression.cs:19`, `:25` | Memory progression: exactly this | None | - |
| Skill levels 1 -> 11: 5,500 coins but **550 skill shards** (10 x level) | `Progression.cs:79`, `:85` | Memory: "level 1-11 with coins" | The coins are trivial; the shards are the real cost (see Gacha) | Decide which one should gate skills |
| Building build time 60 s x 1.507^(level - 2): 1 min, 26 min at X, 1 d 2 h at XX, 8 d 16 h at XXV; even 1.5x steps | `world-server/Town.cs:86-87` | TownResources.md: all 14 buildings to XXV in ~180 days with 2 builders | 180.5 days. On target, no uneven jumps | None |
| Building cost 500 x 1.33^(level - 2), Town Hall x1.5, Stone from V | `Town.cs:80-82` | TownResources.md "Costs" table | Matches (Town Hall II = 750 / 750, `blueprint.json:2377-2378`) | None |
| The admin page's per-level building table and the shop's `rewardIds` are **not read by the server** | `blueprint.json:2374+` (upgradeTable), `:5944-6125` (empty rewardIds); real values hard-coded in `Town.cs:80-87`, `StoreService.cs:30-64`; Gurukul hours `Town.cs:514` | One place to tune (memory buildings) | Editing those numbers in the admin page changes nothing | Make the server read them, or hide them in the admin page |
| Campaign difficulty (simulated, a Hanuman/Athena/Thor/Ra/Guanyin team at the lowest rarity for its level) | `server/campaign-levels.json`, `CampaignFights.cs:65-85` | Steady climb, rarity walls | 1-10 needs Lv 8, 2-10 Lv 12, 4-10 Lv 23 (Rare), 5-10 Lv 31 (Epic), 7-10 Lv 41 (Legendary), 9-10 Lv 51, 10-10 Lv 53 (Mythic) | Healthy curve |

**In plain words:** heroes level up so fast that levels don't matter. Their level cap (set by star-ups) is the only
real wall. Buildings are on target: quick at first, then hours, then days, with no sudden jumps.

## 5. Gacha: CONCERNS

| Value | Where (file:line) | Target | Gap | Suggested change |
|---|---|---|---|---|
| Hero 1%, skill 4%, hero shards 45%, skill shards 50%; 1-3 shards a drop | `blueprint.json:6420-6425`; `world-server/GachaService.cs:167-190` | Memory gacha-system: 1/4/45/50, 1-3 | Adds to 100%. Matches | None |
| No pity on the normal banner (the festival has one at 150 summons) | `GachaService.cs:84-90`; festival `SummonFestival.cs:26` | Memory: none planned | A whole hero in a 10x: 9.6%; one wanted hero: 0.25% | Optional: a pity counter (e.g. a hero every 100 summons) |
| Generic "hero shards" rewards (sign-in, chests, events) go to a random hero of all 40 | `world-server/EventBoards.cs:45`, `:167` | - | 5 shards from the top daily chest land on 5 random heroes, often unowned ones | Give them to an owned hero, or let the player choose |
| Summons to max **one chosen hero** to Mythic (160 shards): ~6,400; **one chosen skill** to 11 (560 shards): ~24,000 | computed from the rates above and `HeroProgression.cs:14`, `Progression.cs:85` | - | Skills take 3.75x the summons of heroes | Cheaper skill shard costs, or more skill shard sources |
| Free player time to max **all 40 heroes**: ~82 days (Mine I), ~29 days (Mine X), ~12 days (Mine XXV); **all 60 skills**: 309 / 110 / 43 days | computed from section 2's coins a day | 180-day building plan (TownResources.md) | Heroes run out long before buildings do | Retune together with the coin fix |

**In plain words:** the summon rates are what was decided and are honest. But a player can't aim at the hero they
want, generic shard gifts are spread thin over 40 heroes, and skills need four times more summons than heroes.

## 6. Bots and PvP: CONCERNS

| Value | Where (file:line) | Target | Gap | Suggested change |
|---|---|---|---|---|
| Bot teams use only legal level + rarity pairs (lowest rarity for the level), capped at five 60 Mythic heroes | `world-server/BotTeamGenerator.cs:24-35`, `:62-65` | Memory bot-power-limits | None | - |
| World Map bot castle = 0.7-1.3x the player's best five, capped | `WorldCastleRules.cs:24`, `WorldCastleFightService.cs:71` | Follows the player's progress | None | - |
| Hero bots fight **without signature skills** (villains keep theirs) | `BotTeamGenerator.cs:48` | - | A bot "at 130% power" is weaker than it looks | Fine; worth saying in the scouting report |
| Arena bots: fixed pool, Lv 1-25, up to Legendary, skill level up to 7 | `world-server/ArenaService.cs:114-117` | Legal | Fixed: a strong player outgrows them and wins every week | Scale the pool to the kingdom's players |
| Ranked/unranked bots: fixed pool, Lv 1-21, up to Legendary | `PvpService.cs:116` | Legal | Fixed and beatable, which feeds the tournament exploit (section 1) | Same |
| Arena #1-#10 prize includes a **whole featured hero** weekly | `blueprint.json:1971-2034`, tiers `:5526-5571` | - | On the testers' server (no bots, few players) almost everyone is top 10 | Fine for testers; check with real numbers of players |

**In plain words:** no bot is ever impossible to reach, as the rule asks. But the Arena and PvP bots never get
stronger, so after a few weeks a good player beats them all, every time, and collects the prizes.

## Not assessed

- **Events (19), event token shops, World Map beasts/rallies/resource points, alliance economy:** prize tables are
  hard-coded in each `world-server/*.cs` (e.g. `AllianceDuel.cs:35`, `AsuraInvasion.cs:36`, `BattleHonors.cs:30-33`,
  `DivinePath.cs:20-21`, `EventFights.cs:113-115`, `EventBoards.cs:69-71`). Too many to add up in this pass.
- **Player XP / account level:** placeholder amounts.
- **Research costs and Academy rows XII-XXV:** TownResources.md says still being redesigned.
- **Equip skills in combat:** not simulated.

## Suggested order (ask before changing any value)

1. Cap the paid PvP tournaments and ranked wins, and add a campaign replay limit (stops the endless faucets).
2. Fix the gem-to-coin rate (or the coin packs) so the Store makes sense.
3. Tone down Shiva's Tandava and re-run this simulation.
4. Retune the Coin Mine and give coins a second use.
5. Decide whether hero levels should take effort (XP vs curve) and whether skills should need 550 shards.
