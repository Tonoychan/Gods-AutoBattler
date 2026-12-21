# UI icon prompts (Gemini)

Prompts for the game-specific icons the new parchment UI needs and no store pack has: items, chests, alliance
tiles and the main navigation. The existing **Violet Theme Ui / Colored Icons** pack (coins, gems, gift, crown,
mail, settings, shield, sword...) covers everything else, so these prompts copy its look: chunky shapes, thick dark
outline, flat cel shading, bright saturated colours.

## Workflow

1. **One Gemini chat for all four sheets** (unlike heroes, the icons *should* share one look). If a sheet drifts in
   style, start a new chat with the style block again.
2. Attach a style reference: a screenshot of a few Violet icons (`Assets/Violet Theme Ui/Colored Icons`: Coin,
   Gift, Crown 1, Shield, Store 1, Book) so Gemini matches outline weight and shading.
3. First message: **section 1 (style block)** + the first sheet from **section 2**. Then one message per sheet.
4. Check each image with the checklist (section 3). Fix one icon by replying:
   `Same style and layout. Redo only icon <N> (<name>): <problem>. Keep the other seven exactly as they are.`
5. Save each image as `Assets/UI/IconSheets/<Sheet>.png` (`Items.png`, `Chests.png`, `AllianceTiles.png`,
   `Navigation.png`). The names file next to it (`<Sheet>.txt`) is already there.
6. Run **Tools > UI > Import Icon Sheets**. Each cell becomes `Assets/UI/Icons/Game/<Name>.png`, keyed, trimmed
   and imported as a sprite.

---

## 1. Style block (paste first)

```
You are drawing game UI icons for a 2D mobile strategy / auto-battler game themed on Hindu mythology.
Every image you make must follow ALL of these rules:

STYLE
- Casual mobile-game icon style, matching the attached reference icons: chunky simple shapes, THICK dark brown
  outline (#3b2a1e) around every icon, flat cel shading with one darker shade and one bright highlight,
  rich saturated colours. Clean vector look. NOT pixel art, NOT 3D render, NOT photo, NOT line art.
- Slight three-quarter view from above, like the reference. Strong readable silhouette at small sizes (64 px).
- Decorative touches may use Indian motifs (gold filigree, lotus, temple shapes), but keep them simple.
- No text, letters or numbers anywhere. No characters or faces. No drop shadow on the ground.

LAYOUT (very important)
- Landscape 16:9 image, a grid of 4 columns x 2 rows = 8 equal cells. Do NOT draw grid lines or borders.
- One icon per cell, centred, filling about 70% of the cell. All eight icons the same visual size.
- Icons never touch or overlap each other or the cell edges.
- Order: left to right, top row first (icon 1 top-left, icon 8 bottom-right).

BACKGROUND
- Solid flat pure green (#00FF00) behind everything, edge to edge. No gradient, no texture, no vignette.
- Do NOT use pure green anywhere in the icons themselves (use teal, olive or emerald instead).
```

---

## 2. The sheets

### Items (`Items.png`)

```
Sheet "Items". The eight icons, in order:
1. XP scroll: a rolled parchment scroll tied with a red ribbon, small glowing green star on the seal.
2. XP tome: a thick closed book with a green leather cover and gold corners, glowing green star on the cover.
3. Skill book: an open book with blue pages, a small swirl of blue magic rising from it.
4. Hero shard: a purple crystal shard, faceted, with a small white sparkle.
5. Upgrade stone: a rough grey-blue stone with a glowing orange rune carved into it.
6. Coin pouch: a brown cloth pouch tied at the top, gold coins spilling out.
7. Gem pile: a small heap of blue cut gems.
8. Temple key: an ornate gold key with a lotus-shaped head.
```

### Chests (`Chests.png`)

```
Sheet "Chests". Treasure chests, same shape and size in every cell, only the material changes.
Top row closed, bottom row the same chest open with light and loot glowing inside.
1. Common chest, closed: plain wood with iron bands.
2. Rare chest, closed: blue-painted wood with silver bands.
3. Epic chest, closed: purple wood with gold bands and a gem on the lock.
4. Divine chest, closed: white and gold, lotus ornaments, soft golden glow around it.
5. Common chest, open.
6. Rare chest, open.
7. Epic chest, open.
8. Divine chest, open, golden rays rising from it.
```

### Alliance tiles (`AllianceTiles.png`)

```
Sheet "AllianceTiles". Slightly more detailed illustrated icons (they sit on large menu tiles), in order:
1. War: two crossed swords with gold hilts over a round wooden shield.
2. Gift chests: a stack of two small wrapped gift boxes with a ribbon, sparkles.
3. Temples: a small Indian temple (shikhara tower) in sandstone with an orange flag on top.
4. Expedition: a red pennant flag on a pole planted in a small grassy mound with a rolled map beside it.
5. Alliance shop: a small market stall with a striped red-and-cream awning and a gold coin sign.
6. Research: an open scroll with diagrams and a feather quill, a small glowing blue orb above it.
7. Rankings: a gold trophy cup with two handles on a small wooden base, a laurel around it.
8. Quests: a wooden notice board on two posts with three pinned paper notes.
```

### Navigation (`Navigation.png`)

```
Sheet "Navigation". Icons for the bottom menu bar and side buttons, in order:
1. Campaign: a rolled map with a red route line and a small crossed-swords mark.
2. Heroes: a golden warrior helmet (crown-like, Indian style) in side view.
3. Backpack: a brown leather backpack with buckles.
4. Shop: a small shop front with a striped awning.
5. Alliance: a tall blue banner on a pole with a gold emblem.
6. Events: an unrolled scroll with a red wax seal and a small star.
7. Summon: a glowing pink lotus flower with light rays.
8. Mail: a cream envelope with a red wax seal.
```

---

### Research: Combat (`ResearchCombat.png`)

These sit inside the round research nodes: the game draws the medallion, its colour (teal open, gold maxed) and the
grey locked look, so draw ONLY the emblem, no circle or badge behind it.

```
Sheet "ResearchCombat". Emblems for hero-stat research, each a single bold object with no circle or frame behind it.
1. Might (attack): two crossed curved swords with gold hilts, blades glinting.
2. Vitality (max HP): a plump red heart with a small gold lotus at its top.
3. Wisdom (intelligence): a glowing third eye, almond-shaped, teal iris, gold lashes, small rays around it.
4. Guard (defense): a round bronze shield with a gold rim and a lotus boss in the centre.
5. Fortune (luck): a gold coin with a four-petal lotus stamped on it, two small sparkles.
6. Swiftness (speed): a jagged golden lightning bolt with short white speed streaks behind it.
7. Armour (armour): a warrior's bronze helmet with a gold crest and cheek guards, seen from the front.
8. Blessing (all stats): a golden sun with a calm lotus at its centre and straight rays.
```

### Research: Development (`ResearchDevelopment.png`)

```
Sheet "ResearchDevelopment". Emblems for town and world research, same rules (no circle or frame behind them).
1. Builder (faster building): a wooden mallet crossed with a stone chisel over a small sandstone brick.
2. Scholar (faster research): an open palm-leaf manuscript with a teal ribbon and a small brass oil lamp beside it.
3. Harvest (more Food): a tied bundle of golden wheat stalks with a small sack at the bottom.
4. Timber (more Wood): two stacked brown logs with pale cut ends showing rings, a small axe leaning on them.
5. Masonry (more Stone): three grey cut stone blocks stacked, a small iron hammer resting on top.
6. Forager (more loot from world resource points): a red pennant on a short pole planted in a small mound with wheat, a log and a stone at its foot.
7. Divine Ascension (top all-stats research): a radiant golden lotus in full bloom floating above small clouds, soft halo.
8. Development tab emblem: a small sandstone temple tower (shikhara) with scaffolding on one side and an orange flag.
```

### Research: Technical (`ResearchTechnical.png`)

```
Sheet "ResearchTechnical". Emblems for research that makes gem actions cheaper, same rules (no circle or frame
behind them). Each one pairs the action's object with a small blue cut gem and a small down arrow in teal (cheaper).
1. Shield: a translucent blue lotus-shaped dome over a tiny castle, with the gem and arrow at its lower right.
2. Teleport: a swirling violet portal ring, with the gem and arrow at its lower right.
3. Healer: a red medicine pouch with a white cross and a green leaf (emerald, not pure green), gem and arrow lower right.
4. Fire Ward: a blue water drop putting out a small orange flame below it, gem and arrow lower right.
5. Kubera: a small gold coin pot overflowing with coins, gem and arrow lower right.
6. Exchange: a blue gem and a gold coin with two curved arrows between them (trading), teal down arrow lower right.
7. Arena: two crossed swords over a small round arena gate, gem and arrow lower right.
8. Technical tab emblem: a brass astrolabe with a blue gem set in its centre.
```

## 3. Checklist (each sheet)

- Exactly 8 icons in a 4 x 2 grid, in the order asked, none missing or doubled.
- Background is flat pure green to the edges; no grid lines, frames or shadows.
- Every icon has the thick dark outline and the same shading style as the reference.
- Icons are the same size and well apart; nothing touches a cell edge.
- No text, numbers or faces.
- No pure green inside an icon (it would be cut out).
