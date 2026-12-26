---
name: balance-check
description: Check the game's economy and progression numbers for outliers and exploits - gacha rates and pity, shard and star-up costs, coin/gem faucets and sinks, XP and level curves, building timers, hero stats and time-to-kill, bot power vs players. Use when the user asks for a balance or economy check, or before changing rewards. Read-only until the user agrees to changes. Adapted from donchitos/claude-code-game-studios /balance-check.
---

# Balance check

Compare the numbers to their intended targets. Never guess a number: if a source is missing, that area is NOT ASSESSED.

## Sources (read the live values, not memory)
- Server blueprint: server/blueprint.json (rewards, costs, timers, campaign, arena, store bundles) and server/hero-combat.json, skill-combat.json, campaign-levels.json.
- World server rules: world-server/*.cs (rallies, beasts, events, bot teams, BotTeamGenerator.cs).
- Client: Assets/Scripts/Gacha, Progression (Progression.cs, PlayerXp.cs, LevelRewards.cs), Store, Deals.
- Targets: Docs/Roster.md (hero stats), Docs/ServerRewards.md, Docs/TownResources.md, Docs/Events.md, Docs/WorldMap.md, memory notes
  gacha-system, progression, buildings, bot-power-limits, store-deals-mail.
- Combat: battle-sim/ (Docs/BattleSim.md) to simulate fights instead of estimating.

## Checks
- **Gacha:** rates sum to 100%; expected pulls and cost (gems/coins) to each rarity and to a full hero (shards to combine, star-ups);
  pity math if any; free-to-play time to a Legendary/Mythic.
- **Faucets vs sinks:** coins and gems earned per day (campaign, replays, mines, events, mail, deals) vs spent (upgrades, summons, shop).
  Flag a currency that piles up with nothing to buy, or a sink nobody can afford.
- **Progression curves:** XP per level vs XP earned; level caps per rarity; skill levels 1-11; building levels I-XI and Town Hall cap;
  timers that jump unevenly between levels.
- **Combat:** hero stats vs role (Attacker/Support/Tank) on Roster.md; outliers in damage per round or time-to-kill;
  skills with trigger chance x effect far above the others; simulate suspicious ones with battle-sim.
- **Bots and PvP:** no bot stronger than a player could be at that stage (memory bot-power-limits); arena/PvP rewards not farmable.
- **Exploits:** rewards that can be repeated, replayed or claimed twice; offline/online mismatches (server must decide rewards).

## Report
Write Docs/Balance-Check-<yyyy-mm-dd>.md: per area a table Value | Where (file:line) | Target | Gap | Suggested change,
worst first. Verdict per area: HEALTHY / CONCERNS / CRITICAL / NOT ASSESSED; NOT ASSESSED outranks HEALTHY.
Explain each finding in plain words (the user is not a numbers person). Ask before changing any value.
