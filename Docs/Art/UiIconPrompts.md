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

## 3. Checklist (each sheet)

- Exactly 8 icons in a 4 x 2 grid, in the order asked, none missing or doubled.
- Background is flat pure green to the edges; no grid lines, frames or shadows.
- Every icon has the thick dark outline and the same shading style as the reference.
- Icons are the same size and well apart; nothing touches a cell edge.
- No text, numbers or faces.
- No pure green inside an icon (it would be cut out).
