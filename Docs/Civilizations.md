# Civilizations ("Patron pantheon"): design

Status: **phase 1 mostly built (2027-01-02)**: server and game parts below; World Map flag, alliance emblem, the
balance run and an end-to-end check are left. Open decisions marked ❓ use the proposals until the user says otherwise.

**Built, server (uncommitted):** `world-server/Civilizations.cs` (built-in config, blueprint `civilizations` overrides;
table `player_civ`; `POST /civ`, `/civ/choose`, `/civ/change`: free change in 7 days, then 30 days + 500 gems). Hooks:
GachaService patron share (35% of hero / hero-shard rolls) and tutorial forcing limited to the player's own civ trio;
Town: build / research time, Yagna length, producer rates; World Map march speed; battle perks in
`WorldMarchFightTeams.BuildAttackers` (every server fight): HP / attack % for own heroes, and two new FightRules
(`LowHpDealt` 8, `StartShield` 9) that the fight record carries, read by both the server sim and the game (replays of
40 Asgard / Kemet fights check exact). Test: tools/server-tests/test_civilizations.py; full suite passes.

**Built, game (2027-01-02, uncommitted):** `CivClient` (the server's state, kept in PlayerPrefs `civ.state`);
`CivChoiceScreen` + `CivChoiceView` (Tools > UI > Parchment > Rebuild Civilization Choice): four cards, tap one, CHOOSE;
opens after the name prompt and before the tutorial (an older account without a civ sees it once too; offline: none).
`Onboarding.First/Second/ThirdHeroName` follow the chosen civ's trio. The Town's estimates use the perks (build and
research time, production, blessing length). Profile: a Civilization row with Change (free / gems / Choose). HUD name
plate: "Name · Kemet · TH 5". Level 0 check: each civ's first two heroes win 200/200 simulated fights.
Not yet: the castle flag colour on the World Map and the emblem in alliance lists, a rates-screen line, the balance run
for the battle perks, a real end-to-end run against a server with the civ code (hosted Dev needs a deploy).

## The idea in one line

At the start the player picks 1 of 4 civilizations. It chooses their 3 tutorial heroes, gives a bigger share of its
heroes in summons, three small perks (battle, Town, resource), and its banner on the Town and the World Map.
Town art per civilization comes later, only if players care (phase 2).

## Why

- **Identity in minute one** ("I'm Norse"): a reason to care before the player knows the game. Feeds the retention
  plan's D1 goal (Docs/RetentionPlan.md).
- **A collection goal** that is easier to hold than "39 heroes": "collect my pantheon", and star it up.
- **Social flavour**: banners on castles and in alliances; civ-vs-civ events later.
- **Marketing**: lead with the Indian civ in India, Greek in Europe, and so on.

## The four civilizations (phase 1)

Launch roster by pantheon: Indian 10, Greek 10, Norse 6, Egyptian 6, others 7 (Amaterasu, Susanoo, Sun Wukong,
Chang'e, Guanyin, Gilgamesh, Quetzalcoatl). The others stay neutral: everyone can summon them as today.

| | **Bharata** (Indian) | **Hellas** (Greek) | **Asgard** (Norse) | **Kemet** (Egyptian) |
|---|---|---|---|---|
| Theme | dharma, endurance | glory, the strike | the raid, rage | the sun, the afterlife |
| Tutorial heroes | Hanuman (tank), Ganesha (tank), Vishnu (support): **today's, unchanged** | Athena (tank), Zeus (attacker), Apollo (healer) | Heimdall (tank), Thor (attacker), Odin (support) | Anubis (attacker), Isis (healer), Thoth (support) |
| Battle perk (own-pantheon heroes) | **+5% max HP** | **+5% attack** (ATK or INT, whichever they use) | **+10% damage while below 50% HP** | **a shield of 6% max HP at the start of each fight** |
| Town perk | **Yagna blessings last 25% longer** | **Research 10% faster** | **World Map marches 15% faster** | **Building upgrades 5% faster** |
| Resource perk (user, 2027-01-02) | **+10% food** (Farm) | **+5% gold** (Coin Mine) | **+10% wood** (Lumber Mill) | **+10% stone** (Quarry) |
| Colours / emblem ❓ | saffron, lotus | white and blue, laurel | grey and blue, raven | gold and lapis, ankh |

Tutorial trios: Bharata is today's tutorial as it is. Kemet has no launch tank and Asgard no healer, so their trios
are built from what exists (see "Roster gaps").

## Why these perks

Rules I used:
1. **Small**: each worth about 4-5% to a team, so no civ is a must-pick in PvP and mixing heroes stays right.
2. **Battle perks only for the civ's own heroes**: that is what makes the pantheon matter in team building; at
   about 5% a mixed team of stronger heroes still wins.
3. **Different shapes, similar value**, so each plays differently rather than one being "the best":
   - Bharata +5% HP: steady, good with its tanks and healers (Hanuman, Ganesha, Lakshmi).
   - Hellas +5% attack: front-loaded damage (Zeus, Ares, Artemis, Hades).
   - Asgard +10% damage below half HP: comeback fights; about +4-5% over a whole fight (a hero spends roughly half
     of it below 50%).
   - Kemet 6% starting shield: absorbs the opening burst; about the same as +5% HP, but it can be broken by
     Shield Shatter, a counter the player can learn.
4. **Built from what the battle code already has**, so the server and the game agree: HP and attack are stat
   multipliers (like research), Asgard uses the existing conditional-damage effect (`belowHealthPercent`), Kemet the
   timed-shield effect, applied as a passive effect at the fight's start. The fight record already carries each unit's
   final stats, so replays stay exact.
5. **Town perks of similar weight**, each on a different system so they don't stack into one "fastest" civ:
   research 10% (Hellas) ≈ builds 5% (Kemet, builds gate the Town Hall, so worth more per percent) ≈ longer blessings
   (Bharata) ≈ faster marches (Asgard, World Map players). They reuse the factors that exist (the Workshop, Yagna,
   research and march timers).
6. **Resource perks** (user, 2027-01-02): one resource each, on what its producer building makes (not rewards, not
   the idle chest): Bharata food (the fertile Ganges plain, Annapurna), Hellas gold (trade and coin; 5% because coins
   buy summons and are worth the most), Asgard wood (forests and longships), Kemet stone (the pyramids). Stone only
   opens with the Quarry at Town Hall IV, so Kemet's resource perk starts later; its Town perk (faster builds) covers
   the early game. Production rates are one factor in Town.cs (like the Yagna Harvest blessing), so the server pays it.
7. All numbers live in the blueprint, tunable in the admin tool.

Rejected: gem perks and big coin perks (straight economy; gold is kept to 5%), summon discounts (mess with the gacha),
perks on other players' heroes (confusing), anything that changes the rules of a fight (counters, turn order).

## Summons: the patron share

- When a summon rolls a hero or hero shards, **35% of those go to a hero of the player's pantheon** (the rest as
  today, from the whole pool, own pantheon included). Skills are unchanged.
- Today's natural share is 26% for Indian and Greek (10 of 39) and 15% for Norse and Egyptian (6 of 39). A fixed 35%
  evens that out: a bigger boost for the small pantheons, so no civ is the "summon" pick.
- Small pantheons don't run dry: each hero takes 375 shards to reach the top rarity (25/50/75/100/125 since 2027-01-02), so 6 heroes
  absorb a long time of summons.
- Seasonal heroes (all Indian today, plus Maui) aren't in the normal pool; they come through their festival banners,
  so the share doesn't touch them. Revisit when they join the pool.
- The server rolls summons (GachaService), so the share is server-side; the rates screen shows it.

## The choice screen

- After the intro, before the first summon: four large cards (a hero splash, the name, the two perks in one line
  each, the three starting heroes), CHOOSE, then a confirm ("You can change once in your first 7 days").
- No choice = no start: it is the first decision of the tutorial.
- Vishvakarma stays the guide for everyone in phase 1 ("the architect of the gods builds for every pantheon").

## Changing civilization ❓

Proposal: **one free change in the first 7 days**, afterwards **once per 30 days for 500 gems**. A change moves the
summon share and both perks; heroes already owned stay. Tutorial heroes are never given again.

## Where it shows

- Town: the civ's banner over the Town Hall and the emblem by the player's name (HUD, Profile).
- World Map: the castle flag in the civ colour; the player card shows the civ.
- Alliances: members can be any civ; the member list shows each one's emblem.
- Later: a "Pantheon Clash" event (civ vs civ points), and a civ-themed monthly sign-in hero.

## Roster gaps (recommended before or soon after launch) ❓

- **Kemet has no tank**, **Asgard no healer**: their starting trios lean on support. Candidates: Sobek or Ptah
  (Egyptian tank), Eir (Norse healer). Also worth bringing Norse and Egyptian closer to 8-10 heroes each.
- Alternative without new heroes: a 5th civ **"The East"** (Amaterasu, Susanoo, Sun Wukong: attackers; Chang'e,
  Guanyin: healers; no tank either) so the "others" belong somewhere too. Gilgamesh and Quetzalcoatl would stay neutral.

## Phase 2: Town art per civilization (only if phase 1 shows players care)

- 70 building images a style; 4 styles = 4x the Town art and +40-70 MB each. **Ship only the chosen civ's art**
  (Addressables download, Docs/BuildSizePlan.md item 3), so the build doesn't grow.
- Also per civ: building names (Kubera's Market, Yagna Altar, Tirtha Hall, Gurukul are Indian), the guide, tutorial
  texts. Art per Docs/Art pipeline (Gemini, one building at a time).
- Decide with phase 1 analytics: the civ split, D1/D7 by civ, how many change civ.

## Build plan (phase 1)

1. Blueprint `civilizations` section (ids, names, colours, tutorial heroes, perk numbers, patron share, change rules)
   + admin tool page + validator.
2. Server: `player_civ` (civ, chosen at, changes), `POST /civ/choose` and `/civ/change`; GachaService patron share;
   tutorial hero ids per civ (the blueprint's `onboarding.firstHeroId/secondHeroId/thirdHeroId` become per civ);
   Town perk factors (research, builds, Yagna duration, marches); producer rates for the resource perk; battle perks into the unit stats / start effects
   for every server fight (campaign, Arena, PvP, events, World Map). Tests for each.
3. Game: the choice screen (builder + View), tutorial dialogue names from the chosen trio, banner / emblem / flag,
   Profile row, rates screen line.
4. Balance: tools/skill-balance style run with each battle perk on one side (target: within 2% of even); economy
   perks compared as hours saved a week for a mid account.
5. Analytics: `civ_chosen`, `civ_changed`; D1/D7 and summons by civ.

Rough size: a few days of work for phase 1 (no new art). Phase 2 is mostly art.

## Open decisions ❓

- The four civs (or five with "The East"), their names and colours.
- The perk numbers above (start there, tune with the balance run); which civ gets which resource.
- Patron share 35%.
- The change rule (free in 7 days, then 30 days + 500 gems).
- New heroes for the gaps (an Egyptian tank, a Norse healer) and when.
- Whether battle perks apply in Ranked PvP (proposal: yes, they're small; or no, for a pure ladder).
