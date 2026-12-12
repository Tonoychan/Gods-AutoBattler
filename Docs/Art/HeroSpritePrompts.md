# Hero sprite prompts (production art, all heroes)

Prompts for generating every hero's animation art with Gemini, then importing it into the game.
Agni was the pilot. What he taught us is built into these prompts and into the importer.

## Per hero: the workflow

1. **New Gemini chat per hero** (never mix heroes in one chat: designs bleed into each other).
2. Attach the hero's reference image: `Docs/Art/References/<Hero>_Reference_Idle.png` (Hamsa has
   none: see its block). Attach the portrait too if you have a better one.
3. First message: **section 1 (style block) + the hero's block from section 3**, pasted together.
4. Then one message per animation from **section 2**: one image per message.
5. Review each image with the checklist (section 4). Regenerate a bad one by replying:
   `Same character as the reference, identical design. Regenerate this image fixing: <problem>.`
6. Save each image as `Assets/SpriteSheets/Production/<Hero>/<Hero>_<Animation>.png`, for example
   `Assets/SpriteSheets/Production/Durga/Durga_Idle.png`. **The folder and file names must match the hero's asset
   name**: `Kartik` (not Kartikeya), `Rama`, `Vishvakarma`.
7. When you've done a batch of heroes, tell me (or run **Tools > Heroes > Import Production Sprites** yourself).

### Which images each hero needs

| Images | Heroes |
|---|---|
| **9**: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory | every hero except the two below |
| **8**: Idle, Walk, RangedAttack, Cast, Hit, Stunned, Death, Victory (no Run or Attack: he never fights up close) | Rama |
| **3**: Idle, Hit, Death | Hamsa (Brahma's summoned swan, never takes a turn) |

**You don't need** Dodge or RangedAttack for anyone else. The game makes the dodge itself (a quick hop back), and
the ranged attack is built from the Cast image automatically: the hero raises the weapon and the shot leaves from
its tip. If you do give a hero a Dodge image, the importer uses it.

### Weapon hand: expect it to vary

Gemini often puts the weapon in the other hand in Walk and Run. **Inside one image the hand must stay the same in
all frames**, or the animation flickers: always regenerate when it switches mid-image. Between images (Idle in one
hand, Run in the other) it's acceptable: the game cuts between them quickly.

---

## 1. Style block (paste first, with the hero block)

```
You are creating production game sprites for a 2D mobile auto-battler. I will ask for one animation at a time.
Every image you make must follow ALL of these rules:

CHARACTER CONSISTENCY
- Same character as the attached reference image, every frame: identical face, hairstyle, crown, jewellery,
  clothing, colours, body proportions, number of arms and weapon. Only the pose changes.
- Chibi proportions as in the reference (big head, about 3 heads tall), bold clean dark outlines, cel shading with
  soft highlights, rich saturated colours. Hand-painted cartoon look, NOT pixel art, NOT 3D, NOT photo.

CAMERA AND FRAMING
- Side view (three-quarter at most), character FACING RIGHT in every frame.
- Full body always visible, nothing cropped: weapon tips, hair, crown and feet stay inside the frame.
- Same scale in every frame: the character is the same size in every cell; do not zoom in or out.

LAYOUT (very important)
- One image = one animation. Landscape 16:9 image, a grid of 4 columns x 2 rows = 8 equal cells.
- Frames read left to right, top row first (frame 1 top-left, frame 8 bottom-right).
- Character centred horizontally in each cell; feet resting on the same invisible ground line about 8% above the
  bottom of each cell (except when the animation lifts or drops the body, e.g. a fall).
- Standing height about 70% of the cell height. Leave clear empty space between characters; nothing may cross into
  a neighbouring cell. Keep at least 5% margin around the weapon too: a weapon touching the cell edge gets cut off.
- NO grid lines, NO cell borders, NO frame numbers, NO text, NO labels, NO watermark.

BACKGROUND
- Flat solid pure green background (#00FF00) filling the whole image, completely even, no gradient, no texture,
  no floor, no cast shadow, no reflection. (It is removed with a chroma key, so never use that green on the
  character.)

NO EFFECTS
- Draw ONLY the character and what they hold. No slash trails, no motion lines, no speed blur, no magic beams,
  projectiles, sparks, glows, auras, dust, impact flashes, stars or symbols. The game adds all effects itself.
  (A halo or ornament that is part of the character's design in the reference stays.)

WEAPON
- The weapon stays in the SAME hand with the SAME grip in every frame of an image. It never switches hands
  between frames. Extra arms (if any) keep holding the same items in every frame.

ANIMATION QUALITY
- Smooth motion: each frame is a small, clear step from the previous one; use anticipation, follow-through and
  overlapping action (hair, cloth and jewellery lag behind the body and settle).
- Loops (when I say "loop") must flow from frame 8 back into frame 1 with no jump.
```

---

## 2. Animation prompts (one message each)

Written for any hero: "the weapon" is the weapon from the hero block, and the attack uses the hero block's
**Melee attack** line. Draw the key pose on the frame marked as the key frame: the game syncs to it (damage lands,
the shot fires).

### 2.1 Idle (8 frames, loop) → `<Hero>_Idle.png`
```
Animation: IDLE, 8 frames, loop. Battle-ready stance facing right, as in the reference: feet apart, knees slightly
bent, weapon held exactly as in the reference. Slow powerful breathing: chest and shoulders rise over frames 1-4
and settle over frames 5-8; hair, cloth and jewellery sway gently; the weapon bobs slightly. Small movement only;
feet never move. Frame 8 flows back into frame 1.
```

### 2.2 Walk (8 frames, loop) → `<Hero>_Walk.png`
```
Animation: WALK, 8 frames, loop. A calm, confident walk to the right (used while strolling in town). Full walk
cycle: contact, down, passing, up for each leg (frames 1-4 one foot forward, 5-8 the other). The weapon held
relaxed and low in ONE hand, the SAME hand and the SAME grip in all 8 frames; the free arm swings opposite to the
legs; gentle up-and-down bob of the body; hair and cloth trail slightly. Walk in place: the character stays
centred in each cell. Frame 8 flows back into frame 1.
```

### 2.3 Run (8 frames, loop) → `<Hero>_Run.png`
```
Animation: RUN, 8 frames, loop. An aggressive sprint to the right toward an enemy (used when dashing in to attack
and running back). Body leaning forward, weapon held low and forward ready to strike, in the SAME hand with the
SAME grip in all 8 frames. Long strides with a clear moment where both feet are off the ground (frames 3 and 7).
Hair and cloth stream behind. Run in place: the character stays centred in each cell.
```

### 2.4 Attack, melee (8 frames) → `<Hero>_Attack.png`
```
Animation: MELEE ATTACK, 8 frames, plays once, toward the right. Use the "Melee attack" motion from the character
description.
1-2 anticipation: coils back, weapon drawn back, weight on the back foot.
3-4 lunge: steps forward, weapon starts moving forward.
5 STRIKE (key frame): the hit at full extension toward the right at chest height, front knee bent, maximum
  reach. Keep the weapon tip at least 5% away from the cell edge.
6 follow-through past the strike.
7-8 recovery back toward the idle stance; frame 8 matches the idle pose.
No trails or effects, only the character and weapon.
```

### 2.5 Cast / skill (8 frames) → `<Hero>_Cast.png`
This image is also used for the ranged attack: the shot leaves from the raised weapon's tip on frame 5.
```
Animation: CAST SKILL, 8 frames, plays once. Calling on divine power (used when a special skill triggers).
1-2 plants the feet wide and brings the weapon up in front of the face.
3-4 raises the weapon high above the head (both hands on it if it fits the weapon), chest out, head tilted up.
5 POWER (key frame): peak pose, weapon pointing straight up at the sky, body stretched tall, a fierce battle cry.
6 holds the peak with slight trembling energy in the pose.
7-8 brings the weapon back down to the idle stance; frame 8 matches idle.
No glow, fire, aura or symbols: only the pose.
```

### 2.6 Hit (4 frames) → `<Hero>_Hit.png`
```
Animation: HIT REACTION, 4 frames in ONE row (4 columns x 1 row, 16:9 image, same cell rules), plays once.
Taking a blow from the right.
1 impact: head and upper body snap back to the left, eyes squeezed shut, teeth gritted.
2 deepest recoil: leaning back, one foot sliding back.
3 recovering: straightening up, angry expression.
4 back in the idle stance (matches idle frame 1).
Feet stay on the ground; the weapon stays in the same hand; no stars, blood or effects.
```

### 2.7 Stunned (8 frames, loop) → `<Hero>_Stunned.png`
```
Animation: STUNNED, 8 frames, loop. Dazed and unable to act.
Slumped stance, knees bent, weapon hanging loosely in the same hand with its tip toward the ground, head drooping,
eyes half-closed and unfocused, mouth slightly open. The upper body sways slowly in a small circle (left, back,
right, forward) across the 8 frames and returns to the start. Feet stay planted. Do NOT draw stars, birds or
swirls above the head: the game adds them.
```

### 2.8 Death (8 frames) → `<Hero>_Death.png`
```
Animation: DEATH, 8 frames, plays once and holds the last frame.
1 hit hard: staggers back, head thrown back, weapon arm going limp.
2-3 knees buckle, drops to one knee, the weapon slipping from the grip and falling beside them.
4 kneeling on both knees, swaying, head down.
5-6 topples backward to the left, body falling toward the ground.
7 lying on the back on the ground line, arm outstretched, weapon lying beside the hand.
8 same as 7, completely still (the resting pose the game holds).
The body stays inside the cell and lands on the same ground line as the feet were. No spin, no flip, no effects.
```

### 2.9 Victory (8 frames) → `<Hero>_Victory.png`
```
Animation: VICTORY, 8 frames. Frames 1-4 play once, then frames 5-8 loop (used when the team wins).
1-2 straightens up proudly and swings the weapon up.
3-4 thrusts the weapon high in triumph, free fist pumping, big confident smile.
5-8 loop: holds the weapon raised, chest out, laughing, small bounce on the toes; frame 8 flows back into frame 5.
No confetti, glow or effects.
```

### 2.10 Ranged attack: Rama only (8 frames) → `Rama_RangedAttack.png`
```
Animation: RANGED ATTACK, 8 frames, plays once. He shoots one arrow to the right without moving his feet.
1-2 takes an arrow from the quiver and nocks it on the bow string, bow held out to the right.
3 draws the string back to his cheek, bow arm fully extended toward the right, arrow pointing right at chest
  height; the arrowhead is light-blue crystal.
4 FIRE (key frame): full draw, perfectly still, aiming. The arrow is still on the string.
5 release: the string snaps forward, the arrow is gone (the game draws it in flight), bow arm still extended.
6 follow-through: drawing hand open behind the head.
7-8 lowers the bow back to the idle stance; frame 8 matches idle.
No arrow trail, glow or effects.
```
Then put this `import.txt` in `Assets/SpriteSheets/Production/Rama/`:
```
RangedAttack.ChargeStart = 2
RangedAttack.Fire = 4
RangedAttack.EndBeam = 6
RangedAttack.holds = 3:2,4:3
```

---

## 3. Hero blocks (paste right after the style block)

Each block ends with `Reply "Ready" and wait for my first animation request.`, which is left out below to keep
the list short: add that line. The descriptions come from the current small sprites, so **the reference image
wins** where they differ: fix the block if you spot a mismatch.

### Agni - Done
```
THE CHARACTER: AGNI, Hindu god of fire, as in the attached reference.
- Deep red-brown skin, black beard and long black hair, fierce determined eyes.
- Golden crown shaped like rising flames (orange-yellow), gold earrings, gold necklaces and armbands.
- Bare chest; dark maroon dhoti with orange-red flame patterns at the hem, grey sash at the waist.
- Weapon: a straight sword with a glowing light-blue crystal blade and a small gold hilt, held in the hand on the
  RIGHT side of the picture (toward the enemy), as in the reference. Never a spear, never two weapons.
- Melee attack: a powerful forward sword slash.
- Moves like: powerful, proud, aggressive, quick bursts like a flame.
```

### Annapurna - Done

```
THE CHARACTER: ANNAPURNA, Hindu goddess of food and nourishment, as in the attached reference.
- Warm brown skin, kind but determined face, long black hair in a thick braid down her back.
- Tall golden crown, gold earrings, necklaces and bangles.
- Golden-orange saree with a rich border, purple-magenta blouse.
- Weapon: a straight sword with a glowing light-blue crystal blade and a gold hilt, held in the hand on the RIGHT
  side of the picture, as in the reference.
- Melee attack: a graceful sweeping sword slash.
- Moves like: warm, graceful, generous, but firm in battle.
```

### Bhudevi - Done

```
THE CHARACTER: BHUDEVI, Hindu goddess of the earth, as in the attached reference.
- Brown skin, calm strong face, black hair tied back with flowers.
- Golden crown with a green gem, gold earrings, necklaces and bangles.
- Deep green saree with a gold border, green blouse.
- Weapon: a straight sword with a glowing light-blue crystal blade and a gold hilt, held in the hand on the RIGHT
  side of the picture, as in the reference.
- Melee attack: a heavy, grounded downward sword slash.
- Moves like: steady and grounded like the earth, deliberate, unshakeable.
```

### Brahma - Done

```
THE CHARACTER: BRAHMA, Hindu god of creation, as in the attached reference.
- FOUR bearded faces on one head (three visible from the side: front and both sides), each with a long white
  beard and moustache; golden-tan skin; a cluster of tall golden crowns, one per face.
- Bare chest with gold necklaces and armbands.
- Saffron-orange dhoti with a red sash.
- Weapon: a straight sword with a glowing light-blue crystal blade and a gold hilt, held low in front of him in the
  hand on the RIGHT side of the picture, as in the reference.
- Melee attack: a deliberate, measured sword slash.
- Moves like: ancient, wise, calm and deliberate; never hurried.
Keep all the faces and crowns in every frame.
```

### Chandra - Done

```
THE CHARACTER: CHANDRA, Hindu god of the moon, as in the attached reference.
- Pale, fair skin, serene youthful face, black hair.
- Silver crown with a crescent moon, a thin silver halo ring behind his head (part of his design), silver
  necklaces and armbands.
- Bare chest; pale lavender-blue dhoti with a darker purple sash.
- Weapon: a straight sword with a glowing light-blue crystal blade and a silver hilt, held in the hand on the
  RIGHT side of the picture, as in the reference.
- Melee attack: a cool, elegant sword slash.
- Moves like: serene, cool, graceful, like moonlight.
```

### Durga - Done

```
THE CHARACTER: DURGA, Hindu warrior goddess, as in the attached reference.
- Brown skin, fierce beautiful face, long flowing black hair, golden crown, gold jewellery.
- EIGHT arms, as in the reference.
- Red saree with a gold border.
- Main weapon: a trident with a glowing light-blue crystal head and a long gold shaft, held across her body in her
  front hands as in the reference. Her other arms keep holding their items in every frame (conch, discus, lotus,
  etc., as in the reference).
- Melee attack: a fierce forward trident thrust.
- Moves like: fearless, unstoppable, every arm alive with power.
Keep exactly eight arms in every frame.
```

### Ganesha - Done

```
THE CHARACTER: GANESHA, Hindu elephant-headed god, as in the attached reference.
- Elephant head with big ears, a curled trunk and one tusk; peach-pink skin; round belly; FOUR arms.
- Tall golden crown with a red gem, gold necklaces and armbands.
- Red-orange dhoti with a green sash.
- Main weapon: a battle axe with a glowing light-blue crystal double blade on a long gold handle, held in his front
  hands as in the reference. A raised back hand holds a small gold axe-goad in every frame.
- Melee attack: a big overhead axe chop.
- Moves like: jolly but mighty; heavy, bouncy steps.
Keep exactly four arms in every frame.
```

### Ganga - Done

```
THE CHARACTER: GANGA, Hindu goddess of the river Ganges, as in the attached reference.
- Fair-brown skin, gentle face, long black hair.
- Silver crown with gems, silver and pearl jewellery.
- Turquoise-aqua saree with silver details, a pink shawl over one shoulder.
- Weapon: a straight sword with a glowing light-blue crystal blade, held in the hand on the RIGHT side of the
  picture, as in the reference.
- Melee attack: a flowing, curving sword slash like a wave.
- Moves like: flowing and graceful like water; smooth, unbroken motion.
```

### Hamsa (Brahma's swan, 3 images only)
Hamsa has no art yet. There's no reference image: describe it from scratch and generate **Idle first**. Then
attach that Idle image as the reference for Hit and Death.
```
THE CHARACTER: HAMSA, the divine white swan who carries Brahma, a guardian summoned in battle.
- A large, noble white swan, chibi proportions (big head, round body), standing on the ground facing right.
- Pure white feathers with soft lavender-grey shading, golden beak and feet, kind dark eyes.
- A small golden crown on its head, a gold jewelled necklace, gold bands on the wing tips.
- No weapon. Its wings are its shield.
- Moves like: calm, protective, majestic.
```
Animation prompts for Hamsa:
```
Animation: IDLE, 8 frames, loop. Standing guard facing right, chest proud, wings half-open and gently lifting and
settling like slow breathing over the 8 frames, head bobbing slightly. Feet stay planted. Frame 8 flows into 1.
```
```
Animation: HIT REACTION, 4 frames in ONE row (4 columns x 1 row, 16:9 image, same cell rules), plays once.
1 impact from the right: head and neck snap back, wings flare out, eyes shut. 2 deepest recoil, leaning back.
3 recovering, wings folding. 4 back to the idle pose.
```
```
Animation: DEATH, 8 frames, plays once and holds the last frame.
1-2 staggers, wings drooping. 3-4 sinks down, neck bending. 5-6 tips over to the left onto its side.
7 lying on its side on the ground line, wings folded, eyes closed. 8 same as 7, completely still.
No feathers flying, no effects.
```

### Hanuman - Done

```
THE CHARACTER: HANUMAN, Hindu monkey god, as in the attached reference.
- Monkey face with a reddish-orange muzzle, orange-red fur, a long curling tail (always visible), strong body.
- Tall golden crown, gold earrings, necklaces and armbands.
- Red-orange dhoti with a gold border.
- Weapon: a mace (gada) with a large round glowing light-blue crystal head and a gold handle, held in the hand on
  the RIGHT side of the picture, as in the reference.
- Melee attack: a leaping overhead mace smash.
- Moves like: energetic, bouncy, mighty and loyal.
Keep the tail in every frame.
```

### Indra - Done

```
THE CHARACTER: INDRA, Hindu king of the gods, lord of thunder, as in the attached reference.
- Brown skin, thick black beard and moustache, strong regal face.
- Tall ornate golden crown, gold necklaces and armbands.
- Bare chest; green dhoti with gold trim.
- Weapon: a straight sword with a glowing light-blue crystal blade and a gold hilt, held in the hand on the RIGHT
  side of the picture, as in the reference.
- Melee attack: a commanding, thunderous downward sword strike.
- Moves like: regal, commanding, sudden like thunder.
```

### Kali - Done

```
THE CHARACTER: KALI, Hindu goddess of time and destruction, as in the attached reference.
- Very dark blue-black skin, wild long black hair, fierce glaring eyes, red bindi.
- Golden crown, gold jewellery.
- Black outfit with a red sash flowing from the waist.
- Weapon: a curved scimitar with a glowing light-blue crystal blade, held in the hand on the RIGHT side of the
  picture, as in the reference.
- Melee attack: a wild, ferocious sweeping slash.
- Moves like: ferocious, wild, fast and unpredictable.
```

### Kamadeva - Done

```
THE CHARACTER: KAMADEVA, Hindu god of love, as in the attached reference.
- Fair skin, black moustache, charming face, black hair with a pink flower.
- Golden crown, flower garlands and gold jewellery.
- Rose-pink dhoti with gold trim.
- Weapon: a straight sword with a glowing light-blue crystal blade, held in the hand on the RIGHT side of the
  picture, as in the reference.
- Melee attack: a quick, playful flourish ending in a slash.
- Moves like: charming, playful, light-footed.
```

### Kartik (Kartikeya) - Done

```
THE CHARACTER: KARTIKEYA, youthful Hindu god of war, as in the attached reference.
- Young face, warm brown skin, black hair, focused eyes.
- Golden crown with a peacock feather, gold necklaces and armbands.
- Saffron-orange dhoti with a blue sash.
- Weapon: a long spear (vel) with a glowing light-blue crystal spearhead and a gold shaft, held across his body as
  in the reference.
- Melee attack: a fast, straight forward spear thrust.
- Moves like: swift, disciplined, precise.
```

### Krishna - Done

```
THE CHARACTER: KRISHNA, Hindu god, as in the attached reference.
- Blue skin, youthful confident face, black hair.
- Golden crown with a peacock feather, a long white pearl garland, gold jewellery.
- Yellow dhoti with a red sash.
- Weapon: a straight sword with a glowing light-blue crystal blade, held in the hand on the RIGHT side of the
  picture, as in the reference.
- Melee attack: an effortless, elegant sword slash.
- Moves like: playful confidence, graceful, always a slight smile.
```

### Kubera - Done

```
THE CHARACTER: KUBERA, Hindu god of wealth, as in the attached reference.
- Plump body with a round pot belly, brown skin, black beard and moustache, jolly face.
- Golden crown with a red gem, lots of gold necklaces, armbands and rings.
- Purple dhoti with a gold border, green scarf.
- Weapon: a straight sword with a glowing light-blue crystal blade, held in the hand on the RIGHT side of the
  picture, as in the reference.
- Melee attack: a heavy, swinging sword chop with his weight behind it.
- Moves like: jolly and heavy; his belly and jewellery bounce.
```

### Lakshmi - Done

```
THE CHARACTER: LAKSHMI, Hindu goddess of wealth and fortune, as in the attached reference.
- Fair-brown skin, gentle face, long black hair, golden crown, gold jewellery; FOUR arms.
- Red saree with a gold border.
- Main weapon: a long spear-sceptre with a glowing light-blue crystal lotus head, held across her body in her
  front hands as in the reference. Her raised back hands hold pink lotus flowers in every frame.
- Melee attack: a graceful forward thrust with the sceptre.
- Moves like: graceful, gentle, radiant, yet powerful.
Keep exactly four arms in every frame.
```

### Parvati - Done

```
THE CHARACTER: PARVATI, Hindu goddess of power and devotion, as in the attached reference.
- Warm brown skin, determined face, long black hair, golden crown, gold jewellery; FOUR arms.
- Green saree with red-orange accents.
- Main weapon: a trident with a glowing light-blue crystal head and a gold shaft, held across her body in her front
  hands as in the reference. Her back hands hold a pink lotus and the items shown in the reference, in every
  frame.
- Melee attack: a strong forward trident thrust.
- Moves like: graceful and strong, calm resolve.
Keep exactly four arms in every frame.
```

### Radha - Done

```
THE CHARACTER: RADHA, beloved of Krishna, as in the attached reference.
- Young woman, fair-brown skin, sweet determined face, black hair.
- Simple gold jewellery, a red-pink veil (dupatta) over her head.
- Dark blue saree with a gold border.
- Weapon: a long wooden staff with gold caps, held across her body in both hands as in the reference.
- Melee attack: a quick swinging staff strike.
- Moves like: gentle and devoted, but brave and nimble.
```

### Rama (ranged only: see 2.10) - Done

```
THE CHARACTER: RAMA, Hindu prince and god, master archer, as in the attached reference.
- Blue skin, calm noble face, black hair.
- Golden crown, gold necklaces and armbands.
- Yellow dhoti with a red sash; a quiver of arrows on his back.
- Weapon: a large golden bow, held in the hand on the RIGHT side of the picture as in the reference. Arrows have
  light-blue crystal arrowheads.
- He never fights up close: no melee attack.
- Moves like: calm, noble, precise; perfectly balanced.
```

### Rukmini - Done
```
THE CHARACTER: RUKMINI, Hindu queen, wife of Krishna, as in the attached reference.
- Fair-brown skin, regal face, long black hair in a braid.
- Golden crown with a red top ornament, gold jewellery.
- Red saree with a gold border.
- Weapon: a straight sword with a glowing light-blue crystal blade, held in the hand on the RIGHT side of the
  picture, as in the reference.
- Melee attack: a precise, royal sword slash.
- Moves like: royal, elegant, composed.
```

### Saraswati - Done

```
THE CHARACTER: SARASWATI, Hindu goddess of knowledge and music, as in the attached reference.
- Fair-brown skin, wise serene face, long black hair, golden crown, gold jewellery; FOUR arms.
- White saree with a red and gold border.
- Main weapon: a veena (stringed instrument) made of glowing light-blue crystal, held across her body in her front
  hands as in the reference. Her back hands hold the items shown in the reference (a lotus, prayer beads) in
  every frame.
- Melee attack: swings the veena forward like a staff, striking with its round end.
- Moves like: calm, wise, flowing like music.
Keep exactly four arms in every frame.
```

### Shiva - Done

```
THE CHARACTER: SHIVA, Hindu god of destruction and transformation, as in the attached reference.
- Blue-grey skin, intense calm face, dark matted hair in a high top-knot with a crescent moon, a snake around his
  neck.
- Bead and gold jewellery.
- Red and gold dhoti.
- Weapon: a trident (trishul) with a glowing light-blue crystal head and a long shaft, held low across his body as
  in the reference.
- Melee attack: a powerful forward trident thrust.
- Moves like: calm and still, then devastatingly powerful.
```

### Sita - Done

```
THE CHARACTER: SITA, Hindu goddess and queen, wife of Rama, as in the attached reference.
- Young woman, warm brown skin, composed brave face, long dark hair.
- Simple gold jewellery.
- Saffron-orange saree.
- Weapon: a long wooden staff, held across her body in both hands as in the reference.
- Melee attack: a firm swinging staff strike.
- Moves like: composed, brave, enduring.
```

### Surya - Done

```
THE CHARACTER: SURYA, Hindu god of the sun, as in the attached reference.
- Golden-brown skin, proud radiant face, black hair.
- Golden crown, a golden sun-ray halo ring behind his head (part of his design), gold necklaces and armbands.
- Bare chest; golden-yellow dhoti with a red sash.
- Weapon: a straight sword with a glowing light-blue crystal blade, held in the hand on the RIGHT side of the
  picture, as in the reference.
- Melee attack: a blazing, wide sword slash.
- Moves like: radiant, proud, bold.
```

### Varuna - Done
```
THE CHARACTER: VARUNA, Hindu god of the oceans, as in the attached reference.
- Brown skin, dark beard and moustache, stern calm face.
- Golden crown, gold jewellery.
- Bare chest; deep navy-blue dhoti.
- Weapon: a straight sword with a glowing light-blue crystal blade, held in the hand on the RIGHT side of the
  picture, as in the reference.
- Melee attack: a rolling, wave-like sword slash.
- Moves like: steady and relentless like the tide.
```

### Vayu - Done
```
THE CHARACTER: VAYU, Hindu god of the wind, as in the attached reference.
- Light brown skin, black moustache, lively face.
- Silver crown with a green gem, silver jewellery.
- Bare chest; teal-grey dhoti.
- Weapon: a straight sword with a glowing light-blue crystal blade, held in the hand on the RIGHT side of the
  picture, as in the reference.
- Melee attack: a quick, whirling sword slash.
- Moves like: quick, light, airy; clothes always fluttering.
```

### Vishnu
```
THE CHARACTER: VISHNU, Hindu god, the preserver, as in the attached reference.
- Blue skin, calm majestic face; FOUR arms.
- Tall golden crown, a red-and-white flower garland, gold jewellery.
- Yellow dhoti with a red sash.
- Main weapon: a straight sword with a glowing light-blue crystal blade, held in his front hand as in the
  reference. One raised back hand balances a golden discus (chakra) on a finger, the other holds a white conch
  shell, in every frame.
- Melee attack: a majestic, sweeping sword slash.
- Moves like: calm, majestic, perfectly in control.
Keep exactly four arms in every frame.
```

### Vishvakarma - Done
```
THE CHARACTER: VISHVAKARMA, Hindu divine architect and craftsman, as in the attached reference.
- Older man, tan skin, long white beard and moustache, wise face.
- Copper-gold crown, gold jewellery.
- Rust-orange dhoti.
- Weapon: a straight sword with a glowing light-blue crystal blade, held in the hand on the RIGHT side of the
  picture, as in the reference.
- Melee attack: a precise, measured sword chop, like striking an anvil.
- Moves like: sturdy, methodical, experienced.
```

### Yama - Done
```
THE CHARACTER: YAMA, Hindu god of death, as in the attached reference.
- Olive-green skin, big black moustache, grim stern face.
- Dark crowned helmet with buffalo horns and a red gem, gold jewellery.
- Black dhoti with a maroon sash.
- Weapon: a straight sword with a glowing light-blue crystal blade, held in the hand on the RIGHT side of the
  picture, as in the reference.
- Melee attack: a slow, heavy, inevitable downward sword strike.
- Moves like: grim, heavy, unhurried, inevitable.
```

### Yamuna - Done
```
THE CHARACTER: YAMUNA, Hindu goddess of the river Yamuna, as in the attached reference.
- Dark brown skin, graceful face, long black hair in a braid.
- Golden crown, gold jewellery.
- Purple-violet saree with a gold border.
- Weapon: a straight sword with a glowing light-blue crystal blade, held in the hand on the RIGHT side of the
  picture, as in the reference.
- Melee attack: a smooth, flowing sword slash.
- Moves like: graceful, deep, flowing like a calm river.
```

---

## 4. Checklist for each image

- [ ] Same face, crown, clothes, colours, weapon and **number of arms** as the reference.
- [ ] The weapon stays in the same hand in all frames of the image.
- [ ] Facing right, full body, nothing touching or crossing the cell edges, no grid lines or numbers.
- [ ] Flat #00FF00 background, no shadows, no effects.
- [ ] Loops (Idle, Walk, Run, Stunned) flow from the last frame back to the first.
- [ ] Death: lying flat on the ground line in frames 7-8.

---

## 5. Importing

1. Images in `Assets/SpriteSheets/Production/<Hero>/<Hero>_<Animation>.png`.
2. Unity: **Tools > Heroes > Import Production Sprites** imports every hero folder. It keys out the green and the
   Gemini watermark, cuts each frame along the character, matches every animation to the Idle size and ground
   line, packs `Assets/SpriteSheets/Heroes/<Hero>.png`, and fills the hero's animations, fire point and face
   portrait.
3. Optional `import.txt` in the hero folder for fixes (frame numbers in `frames` count the image's frames; events,
   holds and loopFrom count positions in the finished animation):
   ```
   Walk.frames = 1-7          # drop a frame that doesn't match (here frame 8)
   Attack.frames = 1-4,6-8    # drop a broken frame
   Attack.Strike = 4          # the hit lands on the clip's 4th frame
   Attack.holds = 4:2,7:2     # hold the 4th and 7th frames for 2 ticks
   Death.scale = 1.0          # size vs Idle when the automatic match is off
   Dodge.frames = 3,4         # use only part of a Dodge image
   RangedAttack.source = Cast # build an animation from another image
   ```

What the Agni pilot taught us:
- Gemini draws Hit/Dodge about 12% bigger and Cast about 12% smaller than Idle: the importer evens it out.
- A pose leaning back (Death frame 1) can fool the size match: `Death.scale = 1.0`.
- Gemini can't hold the weapon hand steady in a ranged wind-up or a dodge: hence Cast-based ranged attacks and the
  game-made dodge hop.
