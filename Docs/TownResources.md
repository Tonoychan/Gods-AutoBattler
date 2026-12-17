# Town resources and new buildings: design and build plan

Agreed with the user 2026-12-16. This covers the **Town (home screen) only**. The World Map is not touched now; it
will pay Food, Wood and Stone later (its own step).

Art prompts for the new buildings, the bigger background and the resource icons: `Docs/Art/TownBuildingPrompts.md`.

## Decisions (user, 2026-12-16)

- Three new resources: **Food, Wood, Stone**. Gold and coins are the same thing; the game keeps calling it coins.
- **Building upgrades and research cost only Food, Wood and Stone** (no coins any more). Rebuilding a ruin too.
- Coins keep every other use: summons, skill upgrades, renames, Store, Deals, alliance, World Map.
- **One of each** new building (no second farm).
- Where the resources come from now: the three producers, **Store packs** (Food / Wood / Stone), and the Town's own
  new buildings (Kubera's Market, Tirtha Hall). The World Map pays them later.
- New buildings (9): **Farm, Lumber Mill, Quarry, Vishvakarma's Workshop, Storehouse, Kubera's Market, Gurukul,
  Yagna Altar, Tirtha Hall**. The Town goes from 5 to 14 buildings.
- Vishvakarma's Workshop only shortens build and research times.
- **Builders: 2 in all: 1 free, 1 bought from the Store as a builder pack** (permanent).
  See "Builders".
- **Taking every building to XXV should take about 180 days** of building with both builders: early levels stay
  quick, high levels get long.
- **Kubera's Market sells Food, Wood and Stone for gems** (not coins).
- The Academy's research for levels XII-XXV: the user is redesigning research; discussed later.
- The Town background gets bigger in width and height.
- **Max building level goes from XI to XXV (25)** for every building. Each building's look changes as it levels
  (simple at I, grand at XXV): 5 drawn looks per building plus small per-level touches added in Unity, see
  "Building looks".

## Resources

| | Food | Wood | Stone |
|---|---|---|---|
| Made by | Farm | Lumber Mill | Quarry |
| Opens | start (ruin to rebuild) | start (ruin to rebuild) | Town Hall IV |
| Used for | buildings, research, Gurukul training, Yagna blessings | buildings, research, blessings | buildings from level V, research rows V+, blessings |

Stone opens later on purpose (Rise of Kingdoms / Kingshot do the same) so a new player starts with two numbers.

The wallet: `PlayerInventory` gets `food`, `wood`, `stone` next to `coins` / `gems`, with Add / Spend / CanAfford
for a **cost bundle** (`ResourceCost { food, wood, stone }`), so one call checks and spends all three.
Online: the server wallet (`players` table) gets the three columns and the same queued ops as coins
(`SaveSync`, `/wallet/spend|grant`), so edited saves can't bring resources into the shared world.

## Buildings

All levels I-XXV, the Town Hall caps every other building's level, one free builder (more from the Store), alliance
help works as now.
Unlocks go in `TownFeatures` (a building before its Town Hall level is a locked ruin, as the Academy now).

| Building | Opens at | What it does (I -> XXV) |
|---|---|---|
| Town Hall | - | as now |
| Summon Shrine | - | as now |
| Coin Mine | - | as now, stretched to 25 levels (output to retune, see "Coins") |
| Academy | TH II | research now costs resources; rows for levels XII-XXV still to design (see "Still open") |
| Alliance Tower | TH III | as now |
| **Farm** | TH I | Food 300/h -> 10,000/h |
| **Lumber Mill** | TH I | Wood 300/h -> 10,000/h |
| **Storehouse** | TH II | producers (Coin Mine, Farm, Mill, Quarry) store 12 h -> 24 h of output (+0.5 h a level) |
| **Vishvakarma's Workshop** | TH II | build time and research time -1% per level (-24% at XXV) |
| **Gurukul** | TH III | hero training: 1 slot, +1 at VIII, XV, XXII (4 max); XP per hour +5% per level |
| **Quarry** | TH IV | Stone 200/h -> 8,000/h |
| **Kubera's Market** | TH IV | trade between resources: get 50% back at I -> 75% at XXV; daily limit 5,000 -> 100,000 received |
| **Yagna Altar** | TH V | timed blessings bought with resources; level raises strength and length |
| **Tirtha Hall** | TH V | pilgrimages: 3 offers a day at I, +1 at IX, XVII, XXV (6 max), better rewards with level |

### Producers (Farm, Lumber Mill, Quarry)
Exactly the Coin Mine's rules, so the code becomes one generic producer (`Producer` entry per building: `since`,
`banked`), and the Coin Mine moves onto it too: rate per level, store = rate x Storehouse hours, a bubble over the
building once 10 minutes' worth is waiting, tap to collect, level-up banks what was made at the old rate.
Popup = the Coin Mine popup with the resource's icon (one builder method for all four).

### Storehouse
Producer store hours: `12 + 0.5 x (level - 1)` (12 h at I, 24 h at XXV). A ruined Storehouse = 12 h.

### Vishvakarma's Workshop
`Buildings.UpgradeSeconds` and `Research.Seconds` multiply by `1 - 0.01 x (level - 1)` (and the alliance factor, as
now). Applies to builds and research started after the level-up.

### Kubera's Market
Give one resource, get another: `received = given x rate`, rate 50% at I up to 75% at XXV (straight line). A daily
"received" limit (5,000 at I up to 100,000 at XXV, resets at the daily-quest reset). Stone can be traded only once the
Quarry is open.
The Market also **sells resources for gems** (user decision 2026-12-16): fixed packs (e.g. 10 gems = 1,000 Food or
Wood, 800 Stone), prices one place in the Market rules; no daily limit on gem buys.

### Gurukul
Pick a hero and a length (1 h / 4 h / 8 h); pay Food up front (`Food per hour x hours`); the hero gains XP when it
ends (claim from the Gurukul or its bubble). The hero is **not locked**: it can still be in lineups, Castle Defence
and World Map squads (so the World Map stays untouched). One hero per slot; a hero can be in one slot. XP per hour
is set against the campaign's hero XP curve when it is built (placeholder: 10% of a level per hour at the hero's
current level, x the Gurukul bonus). Max level / star-up caps apply.

### Yagna Altar
Blessings (one of each kind active at a time, any number of kinds together):

| Blessing | Effect | Length |
|---|---|---|
| Harvest | +25% Food, Wood and Stone production | 4 h |
| Builder | builds started while it lasts take 15% less time | 4 h |
| Scholar | research started while it lasts takes 15% less time | 4 h |
| Teacher | +50% Gurukul XP for training started while it lasts | 4 h |
| Fortune | +25% Coin Mine output | 4 h |

Altar level: effect x `1 + 0.025 x (level - 1)`, length +5 min a level (6 h at XXV). Cost: a resource bundle that
grows with the Altar level. Timed effects only touch timers when something starts, so no running timer changes.

### Tirtha Hall
A list of pilgrimage offers, refreshed once a day (3 at I, +1 at IX, XVII, XXV -> 6). Each offer: a holy place name
(Kashi, Haridwar, Rameswaram, Puri, Kedarnath...), 1-3 hero slots with a condition ("a Fire hero", "rarity 3+",
"level 20+"), a length (1-8 h) and rewards (Food, Wood, Stone, coins, sometimes hero or skill shards; better with
Hall level). Heroes are **not locked** (same reason as the Gurukul); a hero can be on one pilgrimage at a time.
Claim when it ends. **User decision 2026-12-17: no hero conditions, any heroes can go.** Like the bounty boards of AFK-style games and Kingshot's dispatches.

## Costs

### Building upgrades (draft numbers, one place: `Buildings`)
`Food = Wood = 500 x 1.33^(level - 2)`, `Stone = 400 x 1.33^(level - 2)` from level V. Town Hall x1.5. Rounded to 10.
Build time `60 s x 1.507^(level - 2)` (replaces today's doubling, which would reach years by XXV): minutes up to
level X, hours in the teens, days from XX. Less with the Workshop, alliance help and the Builder blessing.

| To level | Food | Wood | Stone | Build time |
|---|---|---|---|---|
| II | 500 | 500 | - | 1 min |
| V | 1,180 | 1,180 | 940 | 3 min |
| X | 4,900 | 4,900 | 3,920 | 26 min |
| XII | 8,660 | 8,660 | 6,930 | 1 h |
| XV | 20,370 | 20,370 | 16,300 | 3 h 26 m |
| XVIII | 47,930 | 47,930 | 38,340 | 11 h 46 m |
| XX | 84,780 | 84,780 | 67,820 | 1 d 2 h |
| XXII | 149,970 | 149,970 | 119,980 | 2 d 12 h |
| XXIV | 265,280 | 265,280 | 212,220 | 5 d 17 h |
| XXV | 352,820 | 352,820 | 282,260 | 8 d 15 h |

Check: a XXV Farm (10,000/h) makes one XXV upgrade's Food in about 35 h; Store packs fill the gap. One building
from I to XXV takes about 25.7 days of build time; all 14 take about **180 days with both builders** (about 360 with
one). The Workshop (up to -24%), alliance help and Builder blessings shorten this, so the real total lands around
140-160 days for an active player; raise the 1.507 a little if that turns out too fast.
Rebuilding a ruin costs the level II bundle (500 Food + 500 Wood).

**Existing buildings past XI:** every per-level formula that clamps at 11 (`Buildings.MaxLevel`, `Roman`, Summon
Shrine discount, Coin Mine rate, Academy tier and discount, Alliance Tower help) is stretched to 25. The Summon
Shrine discount becomes 1.25% a level (30% at XXV) so summons don't get nearly free. Players' current levels stay.

### Research (one place: `Research.Cost`)
`Food = Wood = 300 x row x level`, `Stone = 250 x row x level` from row V; less the Academy discount, as now.

### Coins
With upgrades and research gone from coins, the Coin Mine and coin rewards are now too generous. Retune after the
first playtest (cut Coin Mine output, or find coins new uses). Also still open from before: gem pack
sizes vs 1 gem = 500 coins.

## Builders
- Everyone has 1 builder. One builder pack in the Store adds a second builder, permanently (2 in all). Placeholder prices, mocked buying like the other packs.
- `PlayerBuildings.BuilderBusy` becomes "all builders busy": as many builds (and rebuilds) at once as builders owned.
- The Town HUD shows a builder pill ("Builders 1/2", busy ones with their timers); the "+" opens the builder packs.
- Server: builders owned are part of the server save (a bought builder can't be edited in).

## Store
New **Resources** tab (or three packs on the Coins tab): Food, Wood, Stone packs in three sizes each plus a mixed
"Builder's bundle" (resources). **Builder pack**: 1, bought once, adds the second builder. Placeholder prices like the other packs, mocked buying, first-buy x2 as on the other tabs.

## Existing players
- Building levels and research stay. The 9 new buildings start as ruins (locked until their Town Hall level).
- A one-time welcome grant so they can start: 5,000 Food, 5,000 Wood, 2,000 Stone (once, flag in the save).
- A new game starts with enough Food and Wood to rebuild the Farm and Lumber Mill at once (the tutorial rebuilds
  them right after the Coin Mine).

## UI (parchment, builders as always)
- **Town HUD:** builder pill (see "Builders"). Food / Wood / Stone pills next to coins and gems (Stone hidden until the Quarry opens). The "+" opens
  the Store's resource packs. Landscape 1920 and 2400 wide must both fit; shrink the pills to icon + number.
- **Upgrade panel / Research details:** the cost becomes a row of up to three chips (icon + amount, red when short).
  Tapping a short Upgrade says which resource is short and offers the Store (like `CurrencyRefillPrompt`).
- **Producer popup:** the Coin Mine popup, generic (one builder method, four prefabs or one prefab with an icon).
- **New screens:** Kubera's Market, Gurukul, Yagna Altar, Tirtha Hall (full parchment screens). Storehouse and
  Workshop use the plain upgrade panel (their benefit table is enough).
- **Town Hall feature list:** the new buildings listed by unlock level.
- **Backpack Resources tab:** Food, Wood, Stone cards.
- **Quests:** "Collect resources" counts all producers; new quests for training, blessings and pilgrimages.
- Icons: `Assets/UI/Icons/Game/Food.png`, `Wood.png`, `Stone.png` (sheet `Resources` in the prompts doc).

## Building looks (art tiers)
Every building (the 5 old ones too) gets **5 drawn looks**, one per tier, drawn from the current art as the
reference (user decision 2026-12-16; drawing all 25 levels would add about 650 MB to the game):

| Tier | Levels | Look |
|---|---|---|
| 1 | I-V | simple: mud brick, wood, thatch, a cloth awning |
| 2 | VI-X | sturdy: rough stone base, timber, clay tiles, first carvings |
| 3 | XI-XV | the current art's level: carved sandstone, terracotta roofs, garlands |
| 4 | XVI-XX | fine: pale marble with sandstone, gold trims, a dome or tower added, more ornaments |
| 5 | XXI-XXV | grand: white marble and gold, tall domes and spires, glowing divine details, banners |

Same footprint and platform corner in all five, so the sprite swaps in place. Sprites:
`Assets/Art/Town/<Name>_T1.png` ... `_T5.png`. 14 buildings x 5 = **70 images**, imported at 1024 px.
**Inside a tier, each level still looks a bit different**, added in Unity on top of the tier sprite (shared,
building-independent pieces placed by anchor points on each prefab): the 2nd level of a tier adds pennants, the 3rd
marigold garlands, the 4th lamps / diyas, the 5th a soft glow and sparkles. So all 25 levels differ, and a level-up
always shows a change. The upgrade panel's "Next look" shows the next tier's sprite when the next level starts a
new tier.

## Town map
- New background, about 2x the old one each way (old 2,752 x 1,536; new 5,504 x 3,072, Gemini's 4K 16:9).
- `TownCamera` currently fits the whole art height on screen. With the bigger art it needs a fixed view size (about
  the old map's size on screen) and drags in both directions; pinch / wheel zoom between that and "whole town".
- Buildings sit on their own stone platforms (as now), so the background only needs open ground and paths. Places
  are set in the scene; producers near their landscape (Farm by the fields, Mill by the forest and stream, Quarry by
  the rocks).
- Ruins: the shared `Ruins.png` works for every building.

## Build plan (commit and push each slice; test in Play mode)
1. **Resources in the wallet:** `PlayerInventory` food/wood/stone + `ResourceCost`, save, server wallet columns and
   queued ops, HUD pills, Backpack cards, debug "give resources". Icons (placeholder until the sheet arrives).
2. **Costs switch:** building upgrades, rebuilds and research pay resources; upgrade panel and research cost chips;
   "not enough" prompt; welcome grant for existing saves. Tutorial and quests still pass.
3. **Producers:** generic producer (Coin Mine moved onto it), Farm, Lumber Mill, Quarry + popups and bubbles.
4. **Storehouse and Workshop** (numbers only, upgrade panel).
5. **Bigger Town and levels to XXV:** max level 25 and the stretched formulas, new background, camera pan and zoom,
   place all 14 buildings, tier sprites + per-level touches (placeholders until the art).
6. **Kubera's Market.**
7. **Gurukul.**
8. **Yagna Altar.**
9. **Tirtha Hall.**
10. **Store resource packs and builder packs** (two builds at once) and the Town Hall feature list; full UI check at 1920 and 2400 wide.

## Still open
- Research redesign and Academy levels XII-XXV: the user has more changes planned; discuss before building.
- Coin Mine / coin reward retune once upgrades no longer use coins.
- All numbers above are first drafts for playtesting.
