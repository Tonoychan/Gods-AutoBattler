# Server authority: the server never trusts the game

Goal (user, 2026-12-22): **don't trust the client in any way.** The device shows things and asks for actions; the
server decides every number that matters (what you own, levels, timers, fight results, rewards). A modified game can
only ask, never tell.

The game keeps working offline (local services, as today). When signed in and the server is reachable, the server's
state wins: offline progress does not carry over to an account the server already knows.

## Where the device is trusted today (2026-12-22)

| What | Endpoint(s) | Today | Phase |
|---|---|---|---|
| Building levels, build timers, builders | `/progress/push`, `/progress/bootstrap` (buildings JSON) | device sends its save, server copies it | **1** |
| Academy research levels and timer | `/progress/push`, `/progress/bootstrap` (research JSON) | copied; server fights and gem discounts read it | **1** |
| Alliance help counts → build/research time | device cuts its own timer from the help count; request's max helps sent by the game | device | **1** |
| Coins, gems, Food/Wood/Stone income | `/wallet/grant` (any reason), `/wallet/bootstrap` | device grants itself | 2 |
| Producers (Coin Mine, Farm, Lumber Mill, Quarry) collection | wallet grant after a local collect | device | 2 |
| Kubera Market, Gurukul, Tirtha Hall; Yagna's Harvest / Fortune / Teacher output | device only (wallet grants / spends) | device | 2 |
| Campaign fights: result, stars, rewards, hero XP | client battle, then `/wallet/grant`, `/heroes/add-xp`, `/progress/push` (stars, highest cleared) | device | 3 |
| Hero / skill ownership, shards, star-ups | `/heroes/grant`, `/heroes/grant-shards`, `/skills/grant(-shards)`, `*/bootstrap` | device grants (gacha is already server) | 2 |
| Quests (daily / weekly), sign-in, mail rewards | `/progress/push` (quests JSON), wallet grants | device | 4 |
| Alliance boss, expedition, war, temple fights | `/alliance/*/report`, `/alliance/win` (campaign wins) | device reports result | 3 |
| Arena / PvP fights and points | device-only (bots) | device | 3 (when online) |
| Account XP (Player level) | device | device | 4 |
| Store / deals / builder pack purchases | mock, device | device | when billing is real (receipt check) |
| Summon price | `/gacha/summon` takes `coinCost` and `shrineLevel` from the game | device | 2 (price from the server's Summon Shrine level) |

## Phases

1. **Town on the server (this step).** The server owns buildings (levels, ruins, timers, builders) and Academy
   research (levels, the one slot, timers). Actions: upgrade, rebuild, research start, gem speed-ups, alliance help.
   Costs come out of the server wallet, times from the server's own data (Workshop, Builder / Scholar research,
   alliance Swift Hands). `/progress/push` and `/progress/bootstrap` no longer touch buildings or research (a new
   account starts as a new game: Town Hall I, every other building in ruins). Alliance help cuts the timer on the
   server; the request's max helps come from the server's Alliance Tower. Combat research in server fights and the
   research gem discounts now read server-owned levels. The device predicts (same rules, instant UI) and then takes
   the server's answer.
   Yagna blessings are the server's too since the same day (`/town/bless`, kept in the buildings JSON): Builder and
   Scholar cut its timers; what Harvest, Fortune and Teacher add is still counted by the device.
   Known gaps until phase 2: the builder pack is still a mock purchase; producers' stores (since / banked)
   stay on the device.
   **Status (2026-12-22): built.** Server: `world-server/Town.cs` (rules, `/town/upgrade`, `/town/rebuild`,
   `/town/speedup`, `/town/add-builder`, `/research/start`, Development `/debug/town`), `GameDatabase.SpendBundle`,
   `ResearchBonus` (Academy + alliance research + held buildings in server fights, `battle-sim/Core/ResearchCombat.cs`).
   Game: `SaveSync.Town.cs` (`Predict`, `SendTown` in order, `RefreshTownAsync`), `PlayerBuildings` / `PlayerResearch`
   send each action and merge the answer. Tests: `tools/server-tests/test_town_authority.py` (+ help, research
   discount, bot alliance tests updated; harness `Player.town()` writes a Town straight into the test DB).
   Not yet checked in Play mode against the new server.
2. **Economy.** No more self-grants: `/wallet/grant`, `/heroes/grant*`, `/skills/grant*` become Development-only.
   The server runs producers (collect = server computes what's stored), Yagna, Market, Gurukul, Tirtha, shard
   combining and star-ups, sign-in rewards, mail claims (the server keeps the mailbox).
3. **Fights.** The server runs (or re-runs from a seed and the lineup) every fight that gives something: campaign
   levels, alliance boss / expedition / war / temple, Arena / PvP. The device sends "fight level N with this lineup";
   the server simulates with BattleSim, saves stars / highest cleared and grants rewards and XP. The device replays the
   same seed to show it. Needs BattleSim parity for every skill used in those fights (the golden fixtures).
4. **The rest.** Quests (progress counted from server events), account XP, achievements; purchases checked with store
   receipts when billing is real.

Each phase: server first (with a `tools/server-tests` test), then the game switches to it, then the old
endpoint is closed or made Development-only.
