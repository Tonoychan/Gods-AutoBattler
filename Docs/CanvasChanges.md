# UI canvas changes to build in Unity

The user comments on the design canvas (https://claude.ai/artifact/2Kza9Cax9FNvcK9HeJuBPx). Flow (user, 2026-12-24):
each comment is first changed on the canvas, then everything is built in Unity, where the user checks it.
The canvas artboard named on each line is the design to copy. Change the builders (`Assets/Editor/UI`), rebuild, never
hand-edit prefabs. Tick a line when it is built (the user then checks it in Unity). The Calendar button uses the Chest_Epic icon until a calendar icon exists.

## Town (home screen) — artboard `Main`
- [x] Bottom bar: Heroes, Skills, Backpack, Events, Alliance, PvP (Shop is gone from the bar).
- [x] Right column: no Events; Deals is named Shop; a Lineup button; a Calendar button (the 30-day calendar leaves Events).
- [x] The running-event banner becomes a callout beside the Events button that can be made small and large again.
- [x] Builders / Research / Marches fold into one bar ("Builders · Research · Marches", arrow); tap opens, arrow closes. Same on the World Map.
- [x] A small "help all" button over Alliance (one tap helps every request); it must look like a button, not a badge.
- [x] Campaign and World buttons in the same style, sitting lower.

## Other screens (artboard name in brackets)
- [x] Storehouse: the level number centred at max level, also on the Workshop and every building panel (`Storehouse`).
- [x] Story popup: the tutorial character 50% bigger (`Town_StoryPopup`).
- [x] Town Hall: each newly unlocked feature gives 10 gems, with a Claim button beside it (`TownHall`).
- [x] Research: one panel under the tabs, the details a column on its right behind a divider; the picked node's row tinted teal with an arrow into the details (`Research`).
- [x] Summon Shrine: panel top middle, "Divine Summon" no longer looks like a button, the "Can drop" strip removed, a third button Summon x100, 100 x the shrine price, no discount; its results add up the same rewards into one card each (server allows 1, 10 or 100 pulls; restart the world server) (`Summon`).
- [x] Skill picker: "Free to equip" removed (`Heroes_SkillPicker`).
- [x] Summon results: total coins shown (`Summon_Results`).
- [x] Backpack: the header shows Food, Wood, Stone and Gems beside the coins (`Backpack`).
- [x] Every resource amount (coins, gems, food, wood, stone; prices, costs, rewards, production) in short form: one decimal rounded down, no ".0", K and M (6,660 → 6.6K). Power, points, HP stay full (`RewardItem.Short`). Started 2026-12-24: `Short` now starts at 1,000, so every place already using it (HUDs, pills) follows; 2026-12-24: every screen's coins, gems, food, wood, stone, prices, costs, rewards and rates now use it too; event tokens, scores, HP and the mail texts (the server writes them too) stay full. The World Map cards follow with the Beast card.
- [x] Lineup: a better place for power and Auto; hero level and stars on the faces (`Lineup`).
- [x] Skills: cards as wide as the hero cards (236 instead of 200), 6 a row (`Skills`).
- [x] Coin refill popup: "Your gems" bigger (`Popup_CurrencyRefill`).
- [x] Battle result: VICTORY no longer looks like a button, stars bigger than the word; a Defeat screen beside it; a win shows level select instead of Town, Town on a loss (`Battle_Result`, `Battle_Defeat`).
- [x] Quests: the top rewards bar bigger on Daily and Weekly, the Divine Path bar above it; none on Story (`Quests_Daily`, `Quests_Weekly`, `Quests_Story`).
- [x] Battle: 3-2-1 countdown at any speed (built 2026-12-23).
- [x] Events: Arena, Unranked and Ranked move to a PvP screen (`Events_Live` and the PvP artboard).
- [x] Calendar: its own screen from the Calendar button (`Events_Calendar`).
- [x] Alliance (not a member): header text no longer runs under Join / Create (`Alliance`).

## World Map
- [x] Right column Quests, Events, Mail, Shop (Deals renamed); Find beside Squads (built 2026-12-24).
- [x] Squads: an Auto button on each squad (built 2026-12-24, not yet tried in Play).
- [ ] Find panel: beast tiles in a grid, chosen beast on top, big level stepper, full-width Find (`WorldMap_Find`).
- [x] Folding Builders / Research / Marches bar (all `WorldMap_*`).
- [ ] Beast card: framed rewards with "Win rewards", "Pays Food" tag and wide reward chips (`WorldMap_Beast`).
- [ ] Honor Shop: 4-column scrolling grid of upright cards, filter tabs (All, Castle, Heroes & coins), Honor pill (`WorldMap_Shop`).

## Loading
- [ ] Background, 5 heroes slide in from each side, stop beside the title and float until loading ends (`P_Loading`).
