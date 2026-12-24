# Animation rework: 16 frames a sheet (trial: Hanuman)

Testers liked the art style but not the choppy animations, so every sheet is redrawn with **16 frames** instead of
8 (2026-12-25). Hanuman is the trial: after his sheets we decide whether 16 is enough. Plan and animation lists:
the "Art rework" notes in HANDOFF / memory.

## How we work

1. **One Gemini chat for Hanuman** (Create image, **square 1:1**, 2K). Attach his current Idle sheet:
   `Assets/SpriteSheets/Production/Hanuman_v2/Hanuman_Idle.png` (the reference for his look).
2. First message: the **style block** + the **Hanuman block**, pasted together. Gemini answers "Ready".
3. Then **one animation per message**, in the order below (Idle first). After the new Idle is approved, attach it to
   every later message too: it keeps the size, ground line and pose the same.
4. Send me each sheet. I import it into `Assets/SpriteSheets/Production/Hanuman_v3/` (his v2 art stays until v3 is
   approved), set its timing, show it in the animation check scene, and you approve or ask for a redo.
5. A redo: reply in the same chat `Same character, same layout. Regenerate this sheet fixing: <problem>.`

Hanuman needs 11 sheets: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory, Dig, MenuAction.

---

## What the trial taught us (Idle, 2026-12-25)

Gemini does not draw 16 frames as one continuous motion: it draws short movements of 4 and repeats them across the
rows, and a redo in the same chat comes back nearly the same. What works: give **each row its own job** (key poses in
some rows, in-betweens in others) and let the importer put the frames in order (`<Anim>.frames = ...` in
import.txt, repeats allowed). Hanuman's Idle used rows 1-2 woven and played forward and back
(`Idle.frames = 1,5,2,6,3,7,4,7,3,6,2,5`, 12 fps): approved.

## Style block

```
You are creating production game sprites for a 2D mobile auto-battler. I will ask for one animation at a time.
Every image you make must follow ALL of these rules:

CHARACTER CONSISTENCY
- Same character as the attached reference sheet, in every frame: identical face, fur, crown, jewellery, clothing,
  colours, body proportions, tail and weapon. Only the pose changes.
- Chibi proportions as in the reference (big head, about 3 heads tall), bold clean dark outlines, cel shading with
  soft highlights, rich saturated colours. Hand-painted cartoon look, NOT pixel art, NOT 3D, NOT a photo.

CAMERA AND FRAMING
- Side view (three-quarter at most), character FACING RIGHT in every frame.
- Full body always visible, nothing cropped: weapon, crown, tail and feet stay inside their cell.
- Same scale in every frame: the character is the same size in every cell; never zoom in or out.

LAYOUT (very important)
- One image = one animation. SQUARE image, a grid of 4 columns x 4 rows = 16 equal cells.
- Frames read left to right, top row first: frame 1 top-left, frame 4 top-right, frame 5 starts the second row,
  frame 16 bottom-right.
- Character centred horizontally in each cell; feet on the same invisible ground line about 8% above the bottom of
  each cell (except when the animation lifts or drops the body).
- Standing height about 65% of the cell height. Clear empty space around the character; nothing may cross into a
  neighbouring cell. Keep at least 6% margin around the weapon and tail: anything touching a cell edge gets cut off.
- NO grid lines, NO cell borders, NO frame numbers, NO text, NO labels, NO watermark.

BACKGROUND
- Flat solid pure green background (#00FF00) filling the whole image, completely even: no gradient, texture, floor,
  cast shadow or reflection. It is removed with a chroma key, so never use that green on the character.

NO EFFECTS
- Draw ONLY the character and what he holds. No slash trails, motion lines, speed blur, beams, sparks, glows,
  auras, dust, impact flashes, stars or symbols. The game adds every effect itself.

WEAPON
- The weapon stays in the SAME hand with the SAME grip in every frame of a sheet. It never switches hands.

SMOOTH MOTION (the reason for 16 frames)
- Each frame is a SMALL, EVEN step from the one before: an in-between halfway between its neighbours. No pose may
  jump; if a movement is big, spread it over more frames.
- Use anticipation, follow-through and overlapping action: hair, tail, cloth and jewellery lag behind the body and
  settle a few frames later.
- Loops (when I say "loop") must flow from frame 16 back into frame 1 with no jump: frame 16 is the in-between
  leading into frame 1.
- One-shot animations start on the idle pose (frame 1) and, unless I say otherwise, end on it (frame 16).
```

## Hanuman block (paste right after the style block)

```
THE CHARACTER: HANUMAN, Hindu monkey god, exactly as in the attached reference sheet.
- Monkey face with a reddish-orange muzzle, orange-red fur, a long curling tail (always visible), strong body.
- Tall golden crown, gold earrings, necklaces and armbands.
- Red-orange dhoti with a gold border.
- Weapon: a mace (gada) with a large round glowing light-blue crystal head and a gold handle, held in the hand on
  the RIGHT side of the picture, as in the reference.
- Melee attack: a leaping overhead mace smash.
- Moves like: energetic, bouncy, mighty and loyal.
Keep the tail in every frame.
Reply "Ready" and wait for my first animation request.
```

---

## Animation prompts (one message each)

Save each sheet as `Hanuman_<Animation>.png`. A **key frame** is the frame the game syncs to (the hit lands, the
skill fires): draw that pose exactly on that frame.

### 1. Idle (loop) → `Hanuman_Idle.png`
```
Animation: IDLE, 16 frames, loop. Battle-ready stance facing right, as in the reference: feet apart, knees slightly
bent, mace held exactly as in the reference. Slow powerful breathing: chest and shoulders rise over frames 1-8 and
settle over frames 9-16. The tail curls and uncurls slowly, the dhoti and jewellery sway gently, the mace bobs a
little. Small movement only; the feet never move. Frame 16 flows back into frame 1.
```

### 2. Walk (loop) → `Hanuman_Walk.png`
Rows 1-2 are the key poses, rows 3-4 the in-betweens; the importer weaves them into one cycle
(`Walk.frames = 1,9,2,10,3,11,4,12,5,13,6,14,7,15,8,16`).
```
Animation: WALK, 16 frames, loop. A calm, confident walk to the right (strolling in town), walking in place: he
stays centred in each cell. The mace held relaxed and low in the SAME hand with the SAME grip in all 16 frames; the
free arm swings opposite to the legs; a gentle bob of the body; the tail sways behind.
Lay the 16 frames out like this (each row has its own job):
- Row 1 (frames 1-4), the first step's key poses: 1 contact (right foot forward, heel down), 2 down (weight drops
  onto it, knees bent), 3 passing (left leg swings past the right), 4 up (body at its highest, left foot reaching).
- Row 2 (frames 5-8), the second step's key poses, mirrored: 5 contact (left foot forward), 6 down, 7 passing
  (right leg swings past), 8 up (right foot reaching).
- Row 3 (frames 9-12), in-betweens of the first step: 9 exactly halfway between frames 1 and 2, 10 halfway between
  2 and 3, 11 halfway between 3 and 4, 12 halfway between 4 and 5.
- Row 4 (frames 13-16), in-betweens of the second step: 13 halfway between 5 and 6, 14 halfway between 6 and 7,
  15 halfway between 7 and 8, 16 halfway between 8 and 1.
Every frame is a different pose: no row repeats another row.
```

### 3. Run (loop) → `Hanuman_Run.png`
```
Animation: RUN, 16 frames, loop. An energetic sprint to the right toward an enemy (dashing in to attack and running
back). Body leaning forward, mace held low and forward ready to strike, in the SAME hand with the SAME grip in all
16 frames. Frames 1-8 one stride, 9-16 the other, with both feet off the ground around frames 5-6 and 13-14. The
tail and dhoti stream behind. Run in place: he stays centred in each cell. Frame 16 flows back into frame 1.
```

### 4. Attack (once) → `Hanuman_Attack.png`
```
Animation: MELEE ATTACK, 16 frames, plays once, toward the right: a leaping overhead mace smash.
1 idle pose.
2-4 anticipation: crouches low, mace swung back behind him, weight on the back foot.
5-7 springs up and forward, mace rising behind his head, tail curling up.
8-9 top of the leap, mace raised high overhead with both hands.
10 SMASH (key frame): lands with the mace slamming down in front of him at full reach toward the right, front knee
   bent. Keep the mace head at least 6% away from the cell edge.
11-12 follow-through: the mace low after the smash, body settling from the landing.
13-16 recovery back to the idle stance; frame 16 matches frame 1.
No trails, dust or effects.
```

### 5. Cast / skill (once) → `Hanuman_Cast.png`
```
Animation: CAST SKILL, 16 frames, plays once. Calling on divine power (a special skill).
1 idle pose.
2-4 plants the feet wide, brings the mace up in front of his chest.
5-8 raises the mace high above his head with both hands, chest out, head tilted up, tail rising.
9 POWER (key frame): peak pose, mace pointing straight at the sky, body stretched tall, a mighty roar.
10-11 holds the peak with a slight trembling of power in the pose.
12-16 brings the mace back down to the idle stance; frame 16 matches frame 1.
No glow, aura or symbols: only the pose.
```

### 6. Hit (once) → `Hanuman_Hit.png`
```
Animation: HIT REACTION, 16 frames, plays once. Taking a blow from the right.
1 idle pose.
2-4 impact: head and upper body snap back to the left, eyes squeezed shut, teeth gritted.
5-7 deepest recoil: leaning back, one foot sliding back, tail flicking.
8-12 recovering: straightening up, shaking it off, angry expression.
13-16 settles back into the idle stance; frame 16 matches frame 1.
Feet stay on the ground; the mace stays in the same hand; no stars, blood or effects.
```

### 7. Stunned (loop) → `Hanuman_Stunned.png`
```
Animation: STUNNED, 16 frames, loop. Dazed and unable to act. Slumped stance, knees bent, mace hanging loosely in
the same hand with its head resting near the ground, head drooping, eyes half-closed and unfocused, mouth slightly
open, tail limp. The upper body sways slowly in a small circle (left, back, right, forward) across the 16 frames and
returns to the start. Feet stay planted. Do NOT draw stars, birds or swirls: the game adds them. Frame 16 flows back
into frame 1.
```

### 8. Death (once, holds the last frame) → `Hanuman_Death.png`
```
Animation: DEATH, 16 frames, plays once and holds the last frame.
1 idle pose.
2-3 hit hard: staggers back, head thrown back, mace arm going limp.
4-6 knees buckle, drops to one knee, the mace slipping from his grip.
7-8 kneeling on both knees, swaying, head down; the mace falls beside him.
9-12 topples backward to the left, body falling toward the ground, tail trailing.
13-14 lying on his back on the ground line, arm outstretched, mace lying beside his hand.
15-16 same as 14, completely still (the resting pose the game holds).
He stays inside the cell and lands on the same ground line as his feet were. No spin, no flip, no effects.
```

### 9. Victory → `Hanuman_Victory.png`
```
Animation: VICTORY, 16 frames. Frames 1-8 play once, then frames 9-16 loop (the team won).
1 idle pose.
2-4 straightens up proudly and swings the mace up.
5-8 thrusts the mace high in triumph, free fist pumping, big confident grin, tail curling up.
9-16 loop: holds the mace raised, chest out, laughing, a small bounce on his toes; frame 16 flows back into frame 9.
No confetti, glow or effects.
```

### 10. Dig (loop) → `Hanuman_Dig.png`
```
Animation: DIG, 16 frames, loop. Digging for treasure in the ground just in front of him, facing right, using the
head of his mace like a pickaxe.
1-4 raises the mace up over his shoulder with both hands.
5-6 swings it down.
7 strikes the ground in front of his feet (the mace head touches the ground line, at least 6% from the cell edge).
8-10 pulls the mace back up a little, leaning in to look at the hole.
11-14 lifts the mace again over his shoulder.
15-16 in-betweens leading back into frame 1.
Feet stay planted, knees bent, tail swaying. Draw no hole, dirt, rocks or effects: only the character and mace.
```

### 11. MenuAction (once) → `Hanuman_MenuAction.png`
```
Animation: MENU ACTION, 16 frames, plays once: his signature personality move, shown on his hero screen.
1 idle pose.
2-4 tosses the mace up a little and catches it, then swings it up to rest on his shoulder.
5-8 puffs out his chest and pounds it twice with his free fist, a proud, playful grin.
9-11 a cheeky tail flick and a wink toward the viewer.
12-16 brings the mace down from his shoulder back to the idle stance; frame 16 matches frame 1.
No effects: only the character and mace.
```
