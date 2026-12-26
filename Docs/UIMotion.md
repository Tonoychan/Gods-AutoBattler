# UI motion

How the game's UI moves. Every change the player causes is animated: no silent jumps. Built with DOTween.

## Rules already in place (user, 2026-12-10/11)

- Bars slide (ease-out) to a new value; they do NOT fill up when a window opens (UiProgressBar shows the value at once
  on appear; SetInstant when switching what a panel shows; SlideBetween(before, after) for a real gain on a fresh
  screen, like Level End XP).
- Claims fly to their counter while it counts up (Quests stars into the activity number). No "+15" text callouts.
- Ready items shake as if bursting open (chests). No bob, no glow circle.
- Calendar claims stamp a tick.
- Lists that refresh every second reuse their rows (no destroy and recreate: it flickers and refills bars from 0).

## The 29 patterns and where they go

Status: **Done** (in the game), **Use** (apply when the screen is built or restyled), **Later**, **Skip**.

| # | Pattern | What it does | Where in this game | Status |
|---|---|---|---|---|
| 1 | Pulse to confirm | One soft pulse when an action succeeds | Level up, Star up, upgrade started, summon bought, squad sent | Use |
| 2 | Expand same element | A card grows into its detail screen | Hero card → Hero page, castle on map → castle card, mail row → letter | Use |
| 3 | Crossfade icons with blur | Icon swaps blur out and in | Bottom bar and tab icons on select, toggle icons | Use |
| 4 | Rubber band past edge | Lists stretch and spring back at the ends | Every scroll list: heroes, mail, store, quests, chat, alliance members | Use |
| 5 | Reveal with masks | Content appears through a growing shape | Summon result card (diamond mask), new hero unlock, rewards popup | Use |
| 6 | Stage the focus | Most important thing animates first, the rest follow | Rewards popup (big item first), Level End (result, then XP, then loot), Hero page open | Use |
| 7 | Fitts's law | Key buttons big and in thumb reach | All screens; checked by `/ux-review` | Rule |
| 8 | Hick's law | Few choices on first view | All screens; checked by `/ux-review` | Rule |
| 9 | Doherty threshold | Feedback within 0.4 s, else show progress | Every server call (World Map, Alliance, Arena, Store): press state at once, skeleton or spinner | Rule |
| 10 | Dark mode wipe | Theme change sweeps across | No dark mode | Skip |
| 11 | Number odometer | Digits roll to the new value | Coins, gems, food, wood, stone, Power, Honor on every change | Use (count-up exists, add the roll) |
| 12 | Text decode | Letters scramble then settle | Mythic/Legendary hero name on summon reveal only | Later |
| 13 | Drag lift | A dragged item lifts, grows a little, casts a shadow | Lineup formation drag, skill equip drag | Use |
| 14 | Avatar fan out | Stacked faces spread on tap | March squad faces on World Map and Town, alliance member stacks | Use |
| 15 | Toast stack | Small notices stack and slide away | "Upgrade done", "Research done", "Mail received", "Squad returned" | Use |
| 16 | Swipe actions | Swipe a row to reveal an action | Mail rows (claim / delete) | Later |
| 17 | Check mark draw | The tick draws itself | Quest complete, sign-in day claimed (with the stamp), task done | Use |
| 18 | Carousel depth | Side items smaller and further back | Summon banners, event picker, hero strip on the Hero page | Use |
| 19 | Delete collapse | Removed row shrinks, others close the gap | Mail delete, claimed quest leaving the list, sold item | Use |
| 20 | Toggle squash | Switch knob squashes as it slides | Settings toggles (sound, music, button sounds) | Use |
| 21 | Hold to confirm | Hold to fill before a risky action | Spending gems, buying back missed sign-in days, dismantling | Use |
| 22 | Magnetic button | Button leans toward the cursor | Needs a mouse | Skip |
| 23 | Tab pill glide | The selected-tab marker slides between tabs | Every tab bar (Quests, Store, Hero page, Alliance, Events, Mail) | Use |
| 24 | Skeleton handoff | Grey placeholders, then real content fades in | World Map load, Alliance lists, Arena opponents, Rankings, Mail | Use |
| 25 | Button to progress | The button turns into its own timer bar | Building upgrade, research, march send, summon ×10 while it plays | Use |
| 26 | Origin-aware menu | A popup grows from the button that opened it | Every popup (rewards, building, castle card, settings, confirm) | Use |
| 27 | Search expands | Search icon opens into a field | Alliance search, World Map Find, hero filter | Use |
| 28 | Velocity tilt | Dragged item tilts with drag speed | Pairs with 13 on Lineup | Use |
| 29 | Liquid heart | Squishy like effect | Favourite hero, like a chat message | Later |

## Per screen (G style boards on the design canvas)

| Screen | Patterns |
|---|---|
| Town | 11 resources, 25 builder/research timers, 14 march faces, 15 toasts, 1 on upgrade start, 26 building popup |
| Hero page | 2 open from card, 6 staged open, 18 hero strip, 23 tabs, 1 + 11 on Level up (Power rolls), 13 skill equip |
| Summon | 5 diamond reveal, 6 staged results, 12 Mythic name, 18 banners, 25 ×10 button |
| World Map | 24 load, 2 castle card, 14 squads, 25 send, 27 Find |
| Rewards popup | 26 grow from source, 6 big item first, 5 mask reveal, then items fly to the counters (rule) + 11 |
| Building upgrade | 26, 21 when paying gems to finish, 25 the Upgrade button becomes the timer, 1 on start |
| Quests | 23 tabs, 17 tick, 19 claimed row leaves, claim flies to the activity counter (rule), chests shake when ready (rule) |
| Mail | 4, 19 delete, 2 open letter, 16 swipe (later), rewards fly to counters |
| Store | 23 tabs, 18 featured deals, 21 gem purchases, 1 on buy, 11 currency |
| Lineup | 13 + 28 drag, 1 when a hero lands in a slot, 11 team Power |
| Battle result | 6 staged (result, stars, XP bars slide between, loot), 5 loot reveal |
| Campaign map | 2 level node → level card, 1 on start, stars stamp (17-like) |
| Alliance | 24 lists, 4, 23 tabs, 15 help received |
| Profile and settings | 20 toggles, 23 tabs, sliders slide |
