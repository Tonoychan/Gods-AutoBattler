# Town art prompts (Gemini): 14 buildings x 5 tiers, bigger background, resource icons

For the Town resources update (`Docs/TownResources.md`). Three parts:

1. **Buildings**: every building (5 old + 9 new) in **5 tiers** (levels I-V, VI-X, XI-XV, XVI-XX, XXI-XXV), simple
   at tier 1 and grand at tier 5, same look as the current Town buildings (`Assets/Art/Town/TownHall.png`,
   `Academy.png`, `CoinMine.png`). 70 images. The small per-level changes inside a tier (more goods, garlands and
   pennants, lamps, glow) are added in Unity on top of the tier sprite, not drawn here (`Docs/TownResources.md`,
   "Building looks"): 350 drawn levels would add about 650 MB to the game.
2. **Background**: the new, bigger Town ground.
3. **Resource icons**: one icon sheet (Food, Wood, Stone...), same pipeline as `Docs/Art/UiIconPrompts.md`.

## Workflow

1. **Buildings: one Gemini chat per building** (the five tiers of one building must clearly be the same building;
   a fresh chat per building keeps them from blending). In every chat, attach the same three references: 
   `Assets/Art/Town/TownHall.png`, `Academy.png` and `CoinMine.png`.
   - **New building:** message 1 = the **style block** + that building's prompt (section 1). That image is its
     **tier 3**. Then the four **tier messages** (section 1b), one at a time, in the order T2, T1, T4, T5. Attach
     the tier 3 image again with each one, so every tier is made from tier 3 and the shape never drifts.
   - **Old building** (Town Hall, Summon Shrine, Coin Mine, Academy, Alliance Tower): also attach its current
     `Assets/Art/Town/<Name>.png`. Message 1 = the style block + "This attached building is tier 3. Keep it." Then
     the four tier messages. The current art stays the tier 3 sprite.
   Save each tier as `<Name>_T1_Source.png` ... `<Name>_T5_Source.png`, cut out to `<Name>_T1.png` ... `_T5.png`.
   Names: `TownHall`, `SummonShrine`, `CoinMine`, `Academy`, `AllianceTower`, `Farm`, `LumberMill`, `Quarry`,
   `Workshop`, `Storehouse`, `KuberaMarket`, `Gurukul`, `YagnaAltar`, `TirthaHall`.
3. **Background: a new chat.** Attach the old `Assets/Art/Town/TownBackground.png` as the style reference and ask
   for **4K, 16:9** (5504 x 3072). Save as `Assets/Art/Town/TownBackground2.png` (the old one stays until the new
   Town is placed).
4. **Icons:** follow `Docs/Art/UiIconPrompts.md` (its style block, Violet icon references) with the `Resources`
   sheet below. Save as `Assets/UI/IconSheets/Resources.png`.
5. Check each image against the checklist at the end. Fix one thing by replying:
   `Same image, same style. Change only: <problem>. Keep everything else exactly as it is.`

---

## 1. Buildings

### Style block (paste first, with the three reference images)

```
You are drawing buildings for the home town of a 2D mobile strategy / auto-battler game themed on Hindu mythology
and ancient India. The attached images are buildings already in the game: every new building must look like it
belongs in the same town.

STYLE
- Match the attached references exactly: isometric view (the building sits on a diamond-shaped footprint, seen from
  the front corner, about 30 degrees from above), cozy hand-painted cartoon look, soft cel shading, thin warm
  dark-brown outlines, warm afternoon light from the upper left.
- Palette: warm sandstone and cream stone, terracotta roof tiles, honey-coloured wood, saffron and marigold orange
  accents, touches of gold. Bright and friendly, not dark or gritty.
- Ancient Indian architecture: carved pillars, arches, chhatri domes, lotus and kalash ornaments, marigold garlands,
  saffron pennants.
- Every building stands on its own raised stone platform with a few steps, like the references, so it can be
  placed on grass anywhere.
- Same scale as the references: the whole building fills about 80% of the image, centred, nothing cut off.
- The building will be drawn in 5 tiers (tier 1 simple, tier 5 grand). The first image of each building is TIER 3:
  the level of the references.

RULES
- Plain pure white background (#FFFFFF), edge to edge. No ground, grass, shadow on the background, or scenery
  around the platform.
- No people, no animals, no text, letters or numbers, no logo, no watermark.
- No soldiers, weapons racks or army things: this town has no troops.
- Square image, as large as you can make it (2048 x 2048 or more).

Draw this building now (tier 3):
```

### The buildings (one message each)

**1. Farm (`Farm`)** — makes Food
```
The Farm (it produces Food). A small farmstead: a cream-walled farmhouse with a thatched or terracotta
roof and a wooden veranda, beside it a few neat rows of golden ripe rice and wheat on the platform, a round clay
granary with a conical straw roof, big clay pots and grain sacks, a small stone water channel, a wooden cart full of
grain sheaves, and a tiny shrine with a garlanded pot of grain. Warm golden harvest colours.
```

**2. Lumber Mill (`LumberMill`)** — makes Wood
```
the Lumber Mill (it produces Wood). A timber-framed sawmill with a terracotta roof and
open sides, a large wooden water wheel turning in a small stream that runs along the platform's edge, a big round
saw blade inside, neat stacks of logs and planks, a wooden log slide, two young trees at the back corner. Honey and
brown wood, blue-green water.
```

**3. Quarry (`Quarry`)** — makes Stone
```
the Quarry (it produces Stone). A pale grey and cream rock outcrop cut into clean
stepped ledges, a wooden crane with a rope and pulley lifting a cut stone block, neat stacks of cut blocks, a
half-carved stone pillar with a lotus top, a small stone cart on rails, a little wooden tool shed with a terracotta
roof. Cool grey stone with the town's warm accents.
```

**4. Vishvakarma's Workshop (`Workshop`)** — shortens build and research times
```
Vishvakarma's Workshop, the workshop of the divine architect. An open-sided sandstone
hall with carved pillars and a terracotta roof, a bamboo scaffold on one side, a large drafting table with a
glowing golden blueprint scroll, giant brass compasses and a plumb line, hammers and chisels on the wall, a small
forge with orange fire, and a golden gear emblem above the entrance. Gold and brass details glow softly.
```

**5. Storehouse (`Storehouse`)** — stores more of every resource
```
the Storehouse. A sturdy square sandstone warehouse with thick walls, a terracotta roof
and big iron-bound wooden double doors, side awnings sheltering stacked grain sacks, a pile of logs and a stack of
cut stone blocks, a large locked wooden chest with gold bands by the door, small barred windows. Solid and safe.
```

**6. Kubera's Market (`KuberaMarket`)** — trades resources
```
Kubera's Market, a bazaar of the god of wealth. A small open market building with a
central carved pavilion topped by a golden kalash, three stalls with striped saffron-and-cream and teal awnings,
brass weighing scales, baskets of grain, bundles of wood, stone blocks and pots of gold coins on the counters,
strings of marigolds and small hanging lanterns. Rich and colourful, gold accents.
```

**7. Gurukul (`Gurukul`)** — trains heroes
```
the Gurukul, a forest school where heroes train. An open pavilion with a thatched roof
on carved wooden posts, under the spreading branches of a big banyan tree growing from the platform's back corner,
woven mats and low reading desks with palm-leaf scrolls, a small sacred fire pit, a wooden practice post and a
bow on a stand, a brass bell, a lotus pond in one corner. Calm, green and gold.
```

**8. Yagna Altar (`YagnaAltar`)** — timed blessings
```
the Yagna Altar, an open-air fire ceremony platform. A square stepped stone fire altar
(havan kund) in the centre with a bright orange sacred fire and soft smoke rising, four carved pillars at the corners
joined by marigold garlands, brass vessels, ghee lamps and a conch on low stands, saffron pennants, golden sparks
in the air. The fire is the brightest thing in the image.
```

**9. Tirtha Hall (`TirthaHall`)** — sends heroes on pilgrimages
```
Tirtha Hall, a pilgrims' rest house. A two-storey sandstone dharamshala with arched
balconies and a terracotta roof, a carved gateway arch with saffron flags in front, stone steps (a small ghat) going
down into a little pool of water at one side with floating diya lamps, walking staffs and cloth travel bundles by
the door, a wooden signpost with blank boards and a rolled map on a bench. Warm and welcoming.
```

### 1b. Tier messages (attach the tier 3 image each time; send in this order)

Every tier keeps: the same building and job, the same diamond footprint and platform corner position, the same
camera angle, scale (about 80% of the image) and white background. Only materials, size and ornament change.

**Tier 2 (levels VI-X)**
```
Using the attached tier 3 image, draw TIER 2 of the same building: the same layout and job, but a bit smaller
and plainer. Rough grey stone base instead of carved sandstone, plain timber posts, simple clay tile roofs, only one
or two small carvings, one pennant, no domes or gold, NO marigold garlands, and less of what the building
makes (for a farm: young green crops instead of ripe ones; for a mill: smaller log piles). Same platform corner, angle, scale and white background.
```

**Tier 1 (levels I-V)**
```
Using the attached tier 3 image, draw TIER 1 of the same building, the humblest version: a small simple structure of mud brick, wooden poles
and a thatched or cloth roof on a low plain stone platform, with only the basic equipment that shows its job
(keep it recognisable as the same building). No carvings, no gold, no domes, NO garlands, and only a little
of what the building makes (for a farm: tiny sprouts; for a mill: a few logs). Same platform corner, angle, scale and
white background.
```

**Tier 4 (levels XVI-XX)**
```
Using the attached tier 3 image, draw TIER 4 of the same building, going up from tier 3: the same layout, grown larger and finer. PALE CREAM MARBLE
walls and pillars (not plaster) with sandstone trims, gold edges on the roofs, one added dome, tower or second storey, richer carvings,
more garlands and saffron banners, small brass lamps, and more and richer of what the building makes (fuller
fields, bigger log stacks, more cut stone...). Same platform corner, angle and white background; the
platform may be one step wider but the building still fills about 80% of the image.
```

**Tier 5 (levels XXI-XXV)**
```
Using the attached tier 3 image and your tier 4 image, draw TIER 5 of the same building, the grandest version:
a magnificent divine palace version of tier 4. Gleaming
white marble and gold, tall golden domes and spires topped with kalash finials, lotus carvings everywhere, rows of
glowing diya lamps, a long saffron and gold banners. NO glow, light rays or
sparkles: the background stays pure white right up to the building's outline (the game adds the glow). It must
clearly be the same building with the same job. Same platform corner, angle and white background; it still fits
inside about 80% of the image.
```

If a tier comes out as a different building, reply: `Same building as the tier 3 image: keep its layout and the
parts that show its job (<the parts>). Only change the materials and ornaments.`

---

## 2. Background (`TownBackground2.png`)

New chat. Attach the old `Assets/Art/Town/TownBackground.png`.

```
Draw the ground of the home town for a 2D mobile strategy game themed on ancient India. The attached image is the
current town ground: match its style exactly (cozy hand-painted cartoon, soft cel shading, thin warm dark-brown
outlines, warm afternoon light from the upper left, same isometric angle), but make the town MUCH bigger: about
twice as wide and twice as tall in content, with room for 14 buildings.

LAYOUT
- 16:9 landscape, 4K (5504 x 3072), seen from above at the same isometric angle as the reference.
- A large walled garden town: carved sandstone walls with small chhatri towers run along the edges, and a grand
  gateway with steps at the bottom centre.
- Inside, open flat lawns joined by curving cobblestone paths with small stone lamps. Leave 14 clear, flat, empty
  grass areas for buildings: one larger area near the centre and 13 medium ones spread evenly over the whole image.
  Nothing (no trees, rocks or flowers) inside those areas.
- Keep the landscape around the edges themed so the resource buildings fit there:
  - top left: a green forest edge with tall trees and a small stream flowing in;
  - top right: grey rocky hills and boulders;
  - left side: golden crop fields in neat rows outside the wall;
  - bottom right: a lotus pond with stone steps.
- Banyan trees and marigold bushes along the walls, like the reference.

RULES
- No buildings, no people, no animals, no text, letters or numbers, no logo, no watermark.
- Fill the whole image edge to edge (no transparent or white borders): the camera pans over all of it.
- Keep the centre and the open areas plain and readable: buildings and UI will sit on top.
```

If Gemini can't hold 14 clear areas, that's fine: ask for "open lawns joined by paths". The buildings stand on
their own platforms and are placed in Unity, so exact plots aren't required.

---

## 3. Resource icons (`Resources.png`)

Use the style block in `Docs/Art/UiIconPrompts.md` section 1 (same chat rules, Violet references), then:

```
Sheet "Resources". The eight icons, in order:
1. Food: a golden sheaf of wheat and rice tied with a red cord, in front of a small cloth grain sack.
2. Wood: two crossed chopped logs with light wood ends showing the rings.
3. Stone: a neat stack of three cut grey stone blocks.
4. Food pack: a big heap of grain sacks with golden sheaves sticking out, overflowing.
5. Wood pack: a large bundle of logs tied with rope.
6. Stone pack: a big pile of cut grey stone blocks on a wooden pallet.
7. Blessing: a small brass fire bowl with a bright orange sacred flame and golden sparks.
8. Training: an open palm-leaf scroll with a small glowing gold star above it.
```

Names file for the importer (`Assets/UI/IconSheets/Resources.txt`) is added in build slice 1:
`Food, Wood, Stone, FoodPack, WoodPack, StonePack, Blessing, Training`.

---

## Checklist

**Each building**
- The five tiers are clearly the same building: same layout, job parts, footprint and platform corner. Tier 1 is
  plainly the simplest and tier 5 the grandest; each tier is a visible step up from the one before.
- Put the five tiers side by side once a building is done: it should read as one building growing.
- Same look as the references: isometric diamond footprint, own stone platform with steps, soft outlines, warm light
  from the upper left.
- Pure white background, nothing around the platform, nothing cut off at the edges.
- No people, animals, text, weapons racks or watermark.
- Roughly the same size in the frame as the Town Hall / Academy references.
- Its job is readable at a glance (fields = Food, water wheel and logs = Wood, cut rock = Stone, fire = Altar...).

**Background**
- 16:9 and 4K (5504 x 3072), filled edge to edge.
- Same angle and style as the old background; clearly bigger (more lawns, longer paths).
- Open areas are flat and empty; forest top left, rocks top right, fields left, pond bottom right.
- No buildings, text or watermark. (The old background has a Gemini sparkle in the bottom-right corner: check for it
  and crop or paint it out.)

**Icons**: the checklist in `Docs/Art/UiIconPrompts.md` section 3.
