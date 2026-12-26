# Prompts for every placeholder (Gemini)

What still uses borrowed or drawn pictures (2026-12-23), most visible first. Do as much of it as you like in any order: each finished character or sheet goes in on its own.

| Part | What | Images |
|---|---|---|
| 1 | Map and event pictures (tents, dig sites, caravan, Krishna and the hill) | 8 |
| 2 | 30 launch heroes | 30 references + 246 |
| 3 | 19 villains | 19 references + 135 |
| 4 | 30 relics, event token, laurel | 4 sheets |
| 5 | 72 skill icons (most innate skills share an icon with another skill) | 9 sheets |

The 15 beasts and High Beasts have their own art already. The heroes and villains wear another hero's or beast's pictures until theirs arrive.

---

## 1. Map and event pictures

One new chat for 1.1 to 1.6. Attach `Assets/Art/Town/CoinMine.png` and `Assets/Art/Town/TownHall.png`. Paste the style block with the first picture, then one message a picture.

### Style block

```
You are drawing map objects for a 2D mobile strategy game themed on Hindu mythology. The attached images are already in the game: every new object must look like it belongs beside them.
- Match the references: isometric view from the front corner, about 30 degrees from above, hand-painted cartoon look, soft cel shading, thin warm dark-brown outlines, warm light from the upper left.
- One object, centred, filling about 80% of a square image, nothing cut off. Strong, simple shape: it is seen small on a phone.
- Flat solid pure green background (#00FF00), edge to edge. No ground, grass, cast shadow or scenery around the object. Never use that green on the object.
- No people, no text, no letters, no logo, no watermark.
Draw this object now:
```

### 1.1 Small demon camp → `CampSmall.png`
```
A small demon camp: one pointed dark-purple tent with torn edges and bone poles, a small red pennant on top, a little campfire ring of stones and two crude spears beside the entrance.
```
### 1.2 Big demon camp → `CampBig.png`
```
A big demon war camp, clearly the stronger brother of the last one: a large crimson tent with horned bone poles between two smaller dark tents, a spiked wooden fence in front, a horned skull over the entrance, two red banners.
```
### 1.3 Barbarian camp → `BarbarianCamp.png`
```
A barbarian siege camp: a round hide-and-fur tent with crossed tusks over the entrance, a wooden palisade, a war drum, a catapult beside it, a brown banner with a white axe (a simple shape, no letters). Browns, greys and dull orange, nothing purple, so it can't be mistaken for the demon camps.
```
### 1.4 Dig site → `DigSite.png`
```
A treasure dig site nobody has opened: a low mound of brown earth with a shallow pit, a pickaxe and a shovel stuck in it, a few old stone slabs, a rope and two wooden stakes.
```
### 1.5 Rich dig site → `DigRich.png`
```
The same dig site, but rich: the same mound and pit with an ancient golden chest half dug out, gold coins and blue gems in the earth, a carved stone lotus beside it.
```
### 1.6 Caravan → `Caravan.png`
```
Different view for this one: straight from the SIDE, facing RIGHT, landscape 3:2 image. A trade caravan: one white humped Indian ox with a red-and-gold blanket and a bell pulls a sturdy two-wheeled wooden cart piled high with tied grain sacks, a small crate and a saffron pennant. No driver. The hooves and wheels stand on one straight line.
```
The `Caravan.png` that came back is a 3/4 view going DOWN-LEFT (ox towards the viewer), so the game uses it for carts going down the screen and needs a second view for carts going up:

### 1.6b Caravan going away → `CaravanBack.png`
```
Attach Caravan.png as the reference: the SAME ox, blanket, bell, cart, sacks, crate and pennant, same style and size. Turn the whole caravan around: 3/4 view from behind, going UP-LEFT, away from the viewer. We see the ox's back, rump and tail on the left going into the picture, and the back of the cart with its sacks in front of it, nearer to us. No driver. Square image, the same isometric camera angle as the reference.
```

### 1.7 and 1.8 Lift Govardhan

New chat. Attach `Assets/Resources/HeroUi/Krishna_Idle.png`.

`KrishnaLifting.png`
```
Draw this exact character (Krishna: same face, crown, clothes, colours, cartoon style and outlines) from the FRONT, standing calm and smiling, legs slightly apart, his LEFT arm stretched straight up over his head with only the little finger raised, as if holding a mountain on it. His other hand rests on a flute at his waist. No weapon. Do NOT draw the mountain. Whole body visible, portrait 3:4 image, the raised finger exactly at the middle of the picture's width. Flat solid pure green background (#00FF00), no shadow, no glow, no text.
```
`GovardhanHill.png`
```
Same chat, same drawing style. Now only the hill he lifts: Mount Govardhan, torn out of the ground, floating. A wide rounded hill with olive and dark-teal trees, small waterfalls, rocks and tiny flowers on top; below, a broken underside of brown earth, stones and hanging roots that is flattest in the middle. No people, no animals. Landscape 16:9 image, the whole hill visible. Flat solid pure green background (#00FF00): the hill's own plants must be clearly darker and more olive or teal than that green. No text.
```

---

## 2 and 3. Heroes and villains: how

**One new chat for each character.** They have no picture yet, so the chat makes one first.

1. Attach three style pictures: `Assets/Resources/HeroUi/Rama_Idle.png`, `Durga_Idle.png` and `Hanuman_Idle.png` (for a villain: `Oni_Idle.png`, `Ammit_Idle.png` and `Rama_Idle.png`).
2. Paste the **reference message** below with the character's block under it.
3. Happy with the design? Save it as `<Name>_Reference.png`. Not yet: reply `Same character, change only: ...`. Everything after this copies it, so take your time here.
4. Paste the **style block** (section 1 of `HeroSpritePrompts.md`) and attach your new reference again.
5. Send one message for each image in the character's list. The texts are in section 2 of `HeroSpritePrompts.md`; the checklist is section 4.
6. Save them as `<Name>_<Animation>.png`: heroes in `Assets/SpriteSheets/Production/<Name>/`, villains in `Assets/SpriteSheets/Villains/<Name>/`. **Use the names exactly as in the headings** (`ChangE`, `SunWukong`, `BabaYaga`).

Ranged characters never fight up close: no Run and no Attack. Apollo, Artemis and Medusa have a bow, so they also need RangedAttack: text 2.10, with "she" for "he" where it fits, and "the arrowhead is as in the reference". Villains don't walk in the Town: no Walk.

### Reference message

```
Design a new character for a 2D mobile auto-battler. The three attached images are characters already in the game: use them ONLY for the drawing style, not for the design.
- Match their style exactly: chibi proportions (big head, about 3 heads tall), bold clean dark outlines, cel shading with soft highlights, rich colours, the same level of detail. Hand-painted cartoon look, not 3D, not pixel art.
- One full-body picture in a battle-ready idle stance, three-quarter side view, FACING RIGHT, feet on one line, weapon fully visible, nothing cropped. About 80% of the image height, square image.
- Flat solid pure green background (#00FF00), no shadow, no glow, no effects, no text. Never use that green on the character.
- An original design from the old myths, not from any film, comic or other game. Clothing modest and respectful.
```

A good first five, to see the style hold across very different looks: Athena → Thor → Zeus → Isis → Loki.

---

## 2. Heroes

### Athena

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: ATHENA, Greek goddess of wisdom and war.
- Olive skin, calm grey eyes, dark brown hair in a braid under a tall golden Corinthian helmet pushed up on her head, with a deep blue crest.
- White Greek dress under a golden breastplate, short blue cape.
- A round golden shield with an owl on it on her back arm, in every frame.
- Weapon: a long spear with a glowing light-blue crystal spearhead and a gold shaft, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a disciplined forward spear thrust from behind the shield.
- Moves like: composed, precise, unshakeable.
Keep the shield and the owl in every frame.
```

### Baldur

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: BALDUR, Norse god of light.
- Fair skin, kind young face, long bright golden hair, short golden beard, a thin gold circlet.
- White and gold Norse tunic, polished light armour on shoulders and forearms, white fur collar.
- A small round white shield with a golden sun on his back arm.
- Weapon: a straight Norse sword with a glowing light-blue crystal blade and a gold hilt, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a clean, noble forward sword slash.
- Moves like: bright, confident, gentle strength.
```

### Gilgamesh

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: GILGAMESH, Sumerian hero-king of Uruk.
- Bronze skin, strong body, long black beard in neat square curls, black curled hair, a tall golden Mesopotamian crown with small horns.
- Bare chest with a lion skin over one shoulder, fringed royal-blue and gold kilt, gold armbands with rosettes.
- Weapon: a heavy Sumerian battle axe with a glowing light-blue crystal head and a gold-bound handle, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a mighty overhead axe chop.
- Moves like: proud, massive, kingly.
```

### Heimdall

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: HEIMDALL, Norse watchman of the gods.
- Dark brown skin, bright golden eyes, short black beard, a golden helmet with two curved ram horns.
- Heavy white-and-gold armour, long rainbow-edged cape.
- The great curved horn Gjallarhorn hangs at his hip in every frame.
- Weapon: a broad two-handed sword with a glowing light-blue crystal blade and a gold hilt, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a heavy, guarded sideways sword sweep.
- Moves like: watchful, planted like a gate, slow and certain.
Keep the horn at his hip in every frame.
```

### Poseidon

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: POSEIDON, Greek god of the sea.
- Tanned skin, strong broad body, long wavy sea-grey hair and beard, a crown of gold and coral.
- Bare chest, deep-blue wave-patterned cloth around the waist, a belt of shells, pearl armbands.
- Weapon: a trident with a glowing light-blue crystal three-pointed head and a long gold shaft, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a powerful forward trident thrust.
- Moves like: heavy and rolling like the tide.
```

### Apollo

8 images: Idle, Walk, RangedAttack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: APOLLO, Greek god of the sun, music and healing.
- Golden-tan skin, handsome young face, curly blond hair, a golden laurel wreath.
- Short white Greek tunic with gold trim, orange cloak pinned at one shoulder, a quiver on his back, a small golden lyre at his belt.
- Weapon: a golden bow held out on the RIGHT side of the picture (toward the enemy); its arrows have glowing light-blue crystal arrowheads.
- Moves like: graceful, musical, light.
```

### ChangE

7 images: Idle, Walk, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: CHANG'E, Chinese goddess of the moon.
- Pale skin, gentle face, long black hair in high loops with silver moon hairpins.
- Flowing white and pale-lilac Chinese hanfu dress with very long sleeves and ribbons.
- No rabbit and no moon behind her: only the character.
- Weapon: a slender silver staff topped with a glowing light-blue crystal crescent moon, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: floating, slow, dreamy; sleeves trail behind every move.
```

### Guanyin

7 images: Idle, Walk, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: GUANYIN, East Asian goddess of mercy.
- Fair skin, serene face with half-closed kind eyes, black hair in a high bun under a white veil, a small golden crown.
- Layered pure-white robes with soft gold edges, a long jade-and-pearl necklace.
- Her back hand holds a small white porcelain vase with one willow twig in every frame.
- Weapon: a slim white-and-gold staff with a glowing light-blue crystal lotus bud on top, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: calm, soft, merciful; never aggressive.
Keep the vase and willow twig in every frame.
```

### Isis

7 images: Idle, Walk, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: ISIS, Egyptian goddess of magic and healing.
- Warm brown skin, dark kohl-lined eyes, straight black hair with gold beads, a golden throne-shaped crown.
- Fitted white and gold Egyptian dress with a wide turquoise collar.
- Long feathered wings in blue, gold and red attached along her arms.
- Weapon: a golden staff with a glowing light-blue crystal ankh on top, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: regal, protective; the wings open and close gently.
Keep both wings in every frame.
```

### Osiris

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: OSIRIS, Egyptian god of the afterlife and rebirth.
- Dusky TEAL-BLUE skin (never green), calm face, thin black braided chin beard, the tall white Atef crown with two ostrich feathers.
- Body wrapped in white linen with a broad gold and lapis collar, red sash.
- His back hand holds a golden flail in every frame.
- Weapon: a long golden crook-staff with a glowing light-blue crystal hook, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a slow, sweeping staff strike.
- Moves like: solemn, stately, timeless.
No green anywhere on him: it would be cut out.
```

### Aphrodite

7 images: Idle, Walk, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: APHRODITE, Greek goddess of love.
- Fair rosy skin, beautiful smiling face, long wavy rose-gold hair with pink roses and pearls.
- Modest flowing pink and white Greek gown with a gold belt, a light shawl.
- Weapon: a short golden sceptre with a glowing light-blue crystal heart on top, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: charming, playful, graceful.
```

### Hera

7 images: Idle, Walk, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: HERA, Greek queen of the gods.
- Fair skin, proud stern beautiful face, dark auburn hair in a regal updo, a tall golden diadem.
- Royal purple and gold gown, a long cape patterned like peacock feathers in blue and teal.
- Weapon: a tall golden royal sceptre with a glowing light-blue crystal orb on top, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: majestic, commanding, every gesture an order.
```

### Hermes

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: HERMES, Greek messenger of the gods.
- Light tan skin, cheeky young face, short curly brown hair, a round golden cap with small white wings.
- Short sky-blue tunic, light travel cloak, a leather satchel, golden sandals with small white wings.
- Weapon: the caduceus: a short golden staff with two snakes around it and a glowing light-blue crystal tip, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a very quick dashing staff jab.
- Moves like: fast, light, always on his toes.
Keep the wings on cap and sandals in every frame.
```

### Loki

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: LOKI, Norse trickster god.
- Pale skin, sharp face with a sly grin, messy fiery-red hair, small pointed beard, a dark iron circlet with two short curved horns.
- Dark plum and black Norse leathers with bronze details, a ragged fur collar. His own original design from the myths, not from any film.
- Weapon: one curved dagger with a glowing light-blue crystal blade, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a sneaky low lunge ending in a dagger slash.
- Moves like: sly, twitchy, theatrical.
Exactly one dagger, never two.
```

### Odin

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: ODIN, Norse all-father.
- Weathered fair skin, long grey beard with two braids, one bright blue eye and a black patch over the other, a wide-brimmed dark hat over a winged iron helmet.
- Long midnight-blue cloak with a fur collar, runes on the hem, dark armour.
- Weapon: the spear Gungnir with a glowing light-blue crystal spearhead carved with runes and a dark wooden shaft, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a sure, deadly spear thrust.
- Moves like: old, wise, dangerous.
The eye patch stays on the same eye in every frame.
```

### Thoth

7 images: Idle, Walk, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: THOTH, Egyptian god of writing and wisdom.
- The head of a white ibis with a long curved dark beak, blue-and-gold striped Egyptian headdress with a silver crescent disc.
- Slim brown human body, white pleated kilt, broad gold and turquoise collar.
- His back hand is empty (no scroll, no papyrus).
- Weapon: a tall golden staff shaped like a reed pen with a glowing light-blue crystal nib on top, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: scholarly, exact, bird-like tilts of the head.
Keep the ibis head and beak identical in every frame.
```

### Amaterasu

8 images: Idle, Walk, RangedAttack, Cast, Hit, Stunned, Death, Victory (RangedAttack: a quick one-hand mirror flash; Cast: Sun's Radiance, the big two-hand beam)

```
THE CHARACTER: AMATERASU, Japanese goddess of the sun.
- Fair skin, radiant calm face, very long straight black hair, a golden sun-ray crown.
- White and vermilion shrine-style kimono with gold sun patterns, long sleeves, a red sash, a necklace of curved jade-blue beads.
- Weapon: a golden staff topped with a round mirror of glowing light-blue crystal, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: luminous, dignified, slow and sure.
```

### Anubis

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: ANUBIS, Egyptian god of the dead.
- A black jackal head with tall ears and golden eyes, gold-and-blue striped headdress.
- Lean black-skinned human body, white and gold kilt, broad gold collar, gold bracers and anklets.
- Weapon: a curved Egyptian khopesh sword with a glowing light-blue crystal blade and a gold hilt, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a fast, exact downward khopesh cut.
- Moves like: silent, precise, a judge.
Keep the jackal head and both ears in every frame.
```

### Ares

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: ARES, Greek god of war.
- Tanned scarred skin, fierce face, short black beard, a black-bronze Greek helmet with a tall blood-red crest.
- Dark bronze armour, torn red cape, leather war skirt.
- Weapon: a broad war sword with a glowing light-blue crystal blade and a dark bronze hilt, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a brutal, full-body sword chop.
- Moves like: furious, heavy, hungry for battle.
```

### Artemis

8 images: Idle, Walk, RangedAttack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: ARTEMIS, Greek goddess of the hunt.
- Light tan skin, focused young face, silver-blonde hair in a high ponytail, a thin silver crescent moon circlet.
- Short forest-brown and silver hunting tunic, leather bracers and boots, a grey fur mantle, a quiver on her back.
- Weapon: a silver bow held out on the RIGHT side of the picture (toward the enemy); its arrows have glowing light-blue crystal arrowheads.
- Moves like: alert, silent, quick as a deer.
```

### Freya

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: FREYA, Norse goddess of love and war.
- Fair skin, freckles, brave beautiful face, long strawberry-blonde braids, a golden winged headband.
- Silver and gold Valkyrie armour over a deep red dress, a long cloak of brown falcon feathers, a golden amber necklace.
- Weapon: a slender Norse sword with a glowing light-blue crystal blade and a gold hilt, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a spinning, elegant sword slash.
- Moves like: fearless, graceful, wild.
```

### Hades

7 images: Idle, Walk, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: HADES, Greek god of the underworld.
- Ash-grey skin, sharp noble face, long black hair and trimmed beard, a jagged black iron crown.
- Long black and dark-purple robes with silver skull clasps, smoky ragged hem (cloth, not smoke).
- Weapon: a two-pronged black iron staff (bident) with a glowing light-blue crystal gem between the prongs, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: cold, unhurried, absolute.
```

### Maui

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: MAUI, Polynesian demigod.
- Brown skin, broad strong body, big friendly grin, thick curly black hair in a topknot.
- Skirt of dark ti leaves (dark brown-olive), a whale-tooth necklace, simple original geometric tattoos on shoulders and arms. His own original design, not from any film.
- Weapon: a giant carved fish hook with a glowing light-blue crystal hook and a wooden handle, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a huge swinging hook strike.
- Moves like: joyful, boastful, bouncing with strength.
Tattoos stay the same in every frame.
```

### Quetzalcoatl

7 images: Idle, Walk, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: QUETZALCOATL, Aztec feathered serpent god.
- Human form: bronze skin, face with a gold serpent-jaw helmet, a tall fan of long feathers in turquoise-blue, red and gold.
- Feathered cape down his back, a gold and jade-blue chest plate, white loincloth with step patterns, shell anklets.
- Weapon: a short ceremonial staff shaped like a feathered serpent with a glowing light-blue crystal in its jaws, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: gliding, noble, like wind in feathers.
No bright green feathers: use turquoise-blue.
```

### Ra

7 images: Idle, Walk, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: RA, Egyptian god of the sun.
- The head of a golden-brown falcon with fierce orange eyes, blue-and-gold headdress with a red sun disc on top and a small gold cobra.
- Strong bronze human body, white and gold kilt, wide gold collar set with red and blue stones.
- Weapon: a tall golden was-sceptre with a glowing light-blue crystal tip, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: blazing pride, slow powerful gestures.
Keep the falcon head and sun disc in every frame.
```

### Set

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: SET, Egyptian god of storms and chaos.
- The head of the Set beast: long curved dark snout, tall square-tipped ears, burning red eyes, red-brown fur.
- Lean dark-red-brown human body, black and crimson kilt, ragged desert scarf, dark bronze jewellery.
- Weapon: a curved double-ended desert blade on a short pole with glowing light-blue crystal edges, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a whirling, vicious slash.
- Moves like: restless, cruel, sudden.
Keep the head shape and square ears identical in every frame.
```

### SunWukong

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: SUN WUKONG, Chinese Monkey King.
- Golden-brown monkey fur, a peach-coloured heart-shaped face, mischievous grin, long tail always visible.
- Golden chainmail, red cape, tiger-skin kilt, a golden cap with two very long red pheasant feathers.
- Weapon: the magic iron staff: a long red-and-gold staff with glowing light-blue crystal ends, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a leaping overhead staff smash.
- Moves like: acrobatic, cheeky, never still.
Keep the tail and both feathers in every frame.
```

### Susanoo

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: SUSANOO, Japanese god of storms and the sea.
- Tanned skin, wild untamed black hair and short beard, a fierce scowl.
- Dark indigo samurai-style armour over a white robe, thick straw rope belt with white paper streamers, wooden sandals.
- Weapon: a long katana with a glowing light-blue crystal blade and a dark blue wrapped hilt, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a lightning-fast drawing slash.
- Moves like: stormy, reckless, explosive.
One katana only.
```

### Thor

9 images: Idle, Walk, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: THOR, Norse god of thunder.
- Fair ruddy skin, huge arms, big RED beard with braids and long red hair, an iron helmet with small gold wings.
- Dark blue tunic, iron belt with a big gold buckle, iron gloves, brown bear-fur cloak. His own original design from the myths, not from any film.
- Weapon: the short-handled war hammer Mjolnir with a big square glowing light-blue crystal head and gold knotwork, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a crushing overhead hammer smash.
- Moves like: loud, hearty, unstoppable.
```

### Zeus

7 images: Idle, Walk, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: ZEUS, Greek king of the gods.
- Tanned skin, powerful build, long white wavy hair and full white beard, a golden laurel crown.
- White Greek robe over one shoulder with a wide gold border, gold armbands and sandals.
- Weapon: a jagged golden sceptre shaped like a lightning bolt with a glowing light-blue crystal point, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: commanding, thunderous, larger than life.
```

---

## 3. Villains

Their weapons are crimson instead of the heroes' light blue, so players tell the sides apart at a glance.

### Bhasmasura

8 images: Idle, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: BHASMASURA, Hindu demon whose touch turns everything to ash, a villain.
- Charcoal-grey cracked skin with ember-orange lines (part of his skin, no glow around him), bald head with a black topknot, small tusks, wild eyes.
- Ash-smeared bare chest, burnt dark-orange dhoti, bone bracelets, iron crown with short horns.
- NO weapon: his right palm is a big clawed hand with a crimson crystal set in it.
- Melee attack: a greedy lunging palm strike with the open right hand.
- Moves like: jittery, greedy, laughing.
```

### Hiranyakashipu

8 images: Idle, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: HIRANYAKASHIPU, Hindu demon king who believed nothing could kill him, a villain.
- Dark bronze skin, massive chest, thick curled black moustache, small tusks, a very tall spiked golden crown.
- Heavy golden armour plates, royal purple dhoti, many gold chains.
- Weapon: a huge golden mace with a round glowing crimson crystal head, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: an arrogant, crushing mace swing.
- Moves like: vain, slow, sure he can't be hurt.
```

### Humbaba

8 images: Idle, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: HUMBABA, Mesopotamian guardian of the Cedar Forest, a villain.
- A giant with bark-brown rough skin, a broad lion-like face whose wrinkles look like coiled roots, a mane of dark cedar needles (dark olive-brown), two short branch horns.
- Moss-brown fur skirt, vines and cedar cones as jewellery, huge clawed hands.
- Weapon: a torn-out cedar trunk as a club, with glowing crimson crystal shards driven into its end, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a huge slow overhead club slam.
- Moves like: ancient, heavy, like a walking tree.
Browns and dark olive only, no bright green.
```

### Kumbhakarna

8 images: Idle, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: KUMBHAKARNA, Hindu giant who sleeps for months, a villain.
- An enormous fat grey-blue ogre with sleepy half-shut eyes, big belly, wide mouth with two tusks, messy black hair.
- Golden shoulder pieces too small for him, dark red dhoti, big gold earrings, a crooked golden crown.
- Weapon: a gigantic spiked iron club with glowing crimson crystal spikes, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a yawning wind-up into an earth-shaking club slam.
- Moves like: drowsy, clumsy, suddenly terrifying.
```

### Mahishasura

8 images: Idle, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: MAHISHASURA, Hindu buffalo demon, a villain.
- The head of a black water buffalo with huge curved horns, a gold nose ring and red eyes.
- Giant muscular dark-brown human body, bronze armour on shoulders and belt, dark red dhoti.
- Weapon: a broad curved great-sword with a glowing crimson crystal blade and a bronze hilt, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a horn-first charge ending in a wide sword chop.
- Moves like: snorting, stamping, unstoppable.
Keep both horns full size in every frame.
```

### Narakasura

8 images: Idle, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: NARAKASURA, Hindu demon tyrant, a villain.
- Dark maroon skin, cruel handsome face with fangs, long black hair, thick moustache, a horned golden war crown.
- Black and gold armour, torn crimson cape, a belt of small skulls.
- Weapon: a jagged war sword with a glowing crimson crystal blade and a black hilt, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: two hard slashes in one flowing motion, the second is the hit.
- Moves like: cruel, quick, commanding.
```

### Raktabija

8 images: Idle, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: RAKTABIJA, Hindu demon whose blood makes copies of him, a villain.
- Blood-red skin with darker red vein patterns, wiry muscular body, bald with a short black mohawk, sharp teeth in a mad grin.
- Dark brown leather straps, ragged black dhoti, iron cuffs with broken chains.
- Weapon: a short crooked cleaver with a glowing crimson crystal blade, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a wild hacking slash.
- Moves like: frantic, mocking, never stops moving.
No blood drops or splashes.
```

### Sekhmet

8 images: Idle, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: SEKHMET, Egyptian lioness goddess of war, a villain.
- The head of a lioness with golden fur and burning amber eyes, a red sun disc with a gold cobra above it.
- Athletic human body in a fitted red and gold Egyptian battle dress, broad gold collar, clawed hands.
- Weapon: a curved war blade with a glowing crimson crystal edge and a gold handle, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a pouncing claw-and-blade slash.
- Moves like: predatory, hot-tempered, feline.
Keep the lioness head and sun disc in every frame.
```

### Surtr

8 images: Idle, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: SURTR, Norse fire giant, a villain.
- A giant with black volcanic-rock skin and orange lava cracks, a beard and hair shaped like solid flames in orange and red, white-hot eyes.
- Scorched black iron armour, chains around the waist.
- Weapon: a giant burning-red greatsword: a glowing crimson crystal blade with a black iron hilt, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a wide, world-ending greatsword sweep.
- Moves like: slow, vast, inevitable.
The flame hair is a solid drawn shape, no loose sparks.
```

### Thrym

8 images: Idle, Run, Attack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: THRYM, Norse king of the frost giants, a villain.
- A giant with pale ice-blue skin, a long white frozen beard with icicles, a crown of jagged ice, small dark eyes.
- Thick white and grey furs, bone buckles, a huge belly under a leather harness.
- Weapon: a massive stone war hammer with a cracked glowing crimson crystal face, held in the hand on the RIGHT side of the picture (toward the enemy).
- Melee attack: a slow, freezing overhead hammer slam.
- Moves like: greedy, stiff, creaking like ice.
```

### BabaYaga

6 images: Idle, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: BABA YAGA, Slavic forest witch, a villain.
- An old hunched witch with grey-pale wrinkled skin, a very long hooked nose, one iron tooth, wild grey hair under a patterned red headscarf.
- Patched brown and dark-red folk dress, a shawl with bones and small charms. No hut and no mortar.
- Weapon: a gnarled wooden broom-staff with a small skull holding a glowing crimson crystal, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: crooked, cackling, surprisingly quick.
```

### Circe

6 images: Idle, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: CIRCE, Greek enchantress, a villain.
- Light olive skin, seductive cunning smile, long black hair with violet streaks, a golden snake hairband.
- Modest dark violet Greek gown with gold trim.
- Her back hand holds a golden cup in every frame.
- Weapon: a slim dark wand-staff with a glowing crimson crystal on top, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: elegant, amused, dangerous.
Keep the cup in every frame.
```

### Echidna

6 images: Idle, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: ECHIDNA, Greek mother of monsters, a villain.
- From the waist up a pale-olive woman with sharp yellow eyes, long dark tangled hair and small horns; from the waist down one thick coiled serpent body in dark purple and bronze scales.
- Bronze scale armour covering her chest, bronze arm rings.
- Weapon: a crooked bronze staff with a glowing crimson crystal held by two small snake heads, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: swaying, hissing, protective of her brood.
No legs ever: she always rests on the same coiled tail. Where a prompt speaks of feet or legs, the tail does it.
```

### Eris

6 images: Idle, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: ERIS, Greek goddess of discord, a villain.
- Pale skin, wicked grin, spiky black hair with a dark red streak, smudged dark eyes, small ragged black wings.
- Asymmetrical torn black and dark-red dress, thorn bracelets.
- Her back hand tosses nothing: it holds one golden apple in every frame.
- Weapon: a short twisted black sceptre with a glowing crimson crystal, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: restless, teasing, chaotic.
Keep the golden apple in every frame.
```

### Hel

6 images: Idle, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: HEL, Norse queen of the dead, a villain.
- Her face and body are split down the middle: the right half a fair young woman with black hair, the left half blue-grey and skeletal with white hair.
- Long tattered black gown, a tall crown of dark antlers, grey fur collar.
- Weapon: a long bone staff with a glowing crimson crystal in a ribcage-shaped head, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: cold, still, mournful.
The living half and the dead half stay on the same sides in every frame.
```

### Kronos

6 images: Idle, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: KRONOS, Greek titan of time, a villain.
- A towering old titan with stone-grey skin, golden glowing eyes, a long grey beard, a crown of broken bronze gears and sun dials.
- Dark bronze armour with clockwork rings, a long torn midnight-blue robe.
- Weapon: a tall scythe-staff with a glowing crimson crystal blade, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: slow as time itself, crushing calm.
```

### Medusa

7 images: Idle, RangedAttack, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: MEDUSA, Greek gorgon, a villain.
- Pale olive-grey skin, a fierce beautiful face with glowing yellow eyes, hair of living bronze-and-purple snakes.
- Legs of a woman in dark bronze greaves, fitted purple Greek armour dress, scales on arms and neck, a quiver on her back.
- Weapon: a dark bow shaped like two snakes, held out on the RIGHT side of the picture (toward the enemy); its arrows have glowing crimson crystal arrowheads.
- Moves like: gliding, venomous, unblinking.
Snakes stay the same number and length. No bright green.
```

### Pazuzu

6 images: Idle, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: PAZUZU, Mesopotamian demon of the plague wind, a villain.
- A lean demon with sickly ochre-brown skin, a snarling dog-lion face with bulging eyes and small horns, four ragged feathered wings, bird talons for feet, a scorpion tail.
- A ragged dark kilt, bronze amulets.
- Weapon: a crooked bronze rod with a glowing crimson crystal claw on top, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: jerky, buzzing, hovering on his toes.
Keep four wings and the tail in every frame.
```

### Ravana

6 images: Idle, Cast, Hit, Stunned, Death, Victory

```
THE CHARACTER: RAVANA, Hindu demon king of Lanka, a villain.
- TEN heads in one row: one big main face in the middle with a thick moustache and small tusks, smaller heads fanned out at both sides, each with a golden crown.
- Dark brown skin, broad body, TWO arms, rich gold armour, crimson and gold royal dhoti, many necklaces.
- Weapon: a long royal sceptre-sword with a glowing crimson crystal blade, held in the hand on the RIGHT side of the picture (toward the enemy).
- Moves like: brilliant, haughty, a king on his own stage.
Exactly ten heads and two arms in every frame.
```

---

## 4. Relics, event token, laurel (4 sheets)

One chat for all four. Use the style block and workflow of `UiIconPrompts.md` (attach `Assets/UI/Icons/Game/Research_Might.png`, `Research_Guard.png` and `Coin.png` as the style). Add this line under it: `Each icon is one single holy object. The elephant, the cobra and the turtle shell are allowed although the rules say no characters.` Save in `Assets/UI/IconSheets/`.

**Relics1.png**

```
Sheet "Relics1". The eight icons, in order:
1. Kavacha: a golden divine breastplate with a sun on it.
2. Amrita: a small golden pot with glowing white nectar.
3. Vajra: a golden double-ended thunderbolt weapon with prongs.
4. Agneya: a flaming arrow with a red-gold head.
5. Padma: an open pink lotus.
6. Pushpaka: a tiny golden flying palace with wings.
7. Khadga: a broad curved Indian sword.
8. Akshaya: a quiver full of golden arrows.
```

Names: Kavacha, Amrita, Vajra, Agneya, Padma, Pushpaka, Khadga, Akshaya

**Relics2.png**

```
Sheet "Relics2". The eight icons, in order:
1. Rudraksha: a string of brown rudraksha beads with a gold bead.
2. Kundala: a pair of large golden earrings with red gems.
3. Kalasha: a copper pot with mango leaves (dark teal) and a coconut on top.
4. Shankha: a white conch shell with gold mounts.
5. Trishula: a golden trident head with a red ribbon.
6. Kamandalu: a brass water pot with a handle.
7. Gandiva: a great golden bow.
8. Pinaka: a dark blue divine bow with a silver crescent.
```

Names: Rudraksha, Kundala, Kalasha, Shankha, Trishula, Kamandalu, Gandiva, Pinaka

**Relics3.png**

```
Sheet "Relics3". The eight icons, in order:
1. Veena: an Indian veena instrument.
2. Kaumodaki: a golden mace with a round head.
3. Nandaka: a straight divine sword with a lotus hilt.
4. Kaustubha: a radiant red gem in a gold setting.
5. Airavata: the head of a white elephant with a golden headpiece.
6. Garuda: a golden eagle wing with a gold band.
7. Syamantaka: a sun-yellow jewel on a gold chain.
8. Shesha: a coiled cobra with a spread hood, purple and gold.
```

Names: Veena, Kaumodaki, Nandaka, Kaustubha, Airavata, Garuda, Syamantaka, Shesha

**Relics4.png**

```
Sheet "Relics4". The eight icons, in order:
1. Sudarshan: a golden spinning discus with sharp teeth.
2. Brahmastra: a white-hot arrow with four golden wings.
3. Parijata: a branch with white and orange blossoms.
4. Kurma: a golden turtle shell with carved patterns.
5. Chintamani: a blue wish-granting jewel in golden flames.
6. Narayana: a golden crown over crossed arrows.
7. EventToken: a thick gold coin with a pink lotus embossed on it.
8. Laurel: a round emerald-teal medal with a golden laurel wreath on it.
```

Names: Sudarshan, Brahmastra, Parijata, Kurma, Chintamani, Narayana, EventToken, Laurel

---

## 5. Skill icons (9 sheets)

One chat for all nine. Attach three of the current ones as the style: `Assets/500FreeSkillIcons/Icons/skill_079.png`, `skill_280.png` and `skill_522.png`. Save in `Assets/UI/IconSheets/`.

```
You are painting skill icons for a 2D mobile auto-battler themed on world mythology. Match the attached icons: dramatic digital painting, one glowing subject in the middle, strong light against a dark background, rich colours, readable at 64 pixels.
LAYOUT
- Landscape 16:9 image, 4 columns x 2 rows = 8 square icons of exactly the same size, left to right, top row first.
- Each icon is a full SQUARE painting with sharp straight edges and its own dark background up to those edges. No frame, no rounded corners.
- Wide even gaps of flat pure green (#00FF00) between the squares and around them. Never use that green inside an icon.
- No text, letters or numbers. No blood, no gore.
```

**Skills1.png**

```
Sheet "Skills1". The eight icons, in order:
1. A golden round shield with an owl catching a red strike.
2. A radiant man of light, arrows bending away from him.
3. A stone lion face, two thirds of it turned to gold.
4. A great curved horn blown, golden sound waves.
5. A towering wave shaped like a wall with a trident in it.
6. A golden lyre with glowing notes of light.
7. A small jade cup of silver light under a full moon.
8. A white vase pouring glowing water, a willow twig.
```

Names: AegisGuard, Untouchable, TwoThirdsDivine, GjallarhornWatch, TidalWall, HealingHymn, MoonlightElixir, VaseOfPureWater

**Skills2.png**

```
Sheet "Skills2". The eight icons, in order:
1. Two blue-gold wings folding around a glowing heart.
2. A hand of light rising from a golden sarcophagus.
3. A glowing pink heart with a lip print and small hearts.
4. A golden sceptre over a peacock feather fan.
5. A golden winged sandal with speed streaks.
6. A gloved hand snatching a glowing orb, purple smoke.
7. One glowing blue eye with two ravens.
8. A papyrus with glowing blue signs and a reed pen.
```

Names: WingsOfIsis, Resurrection, EnchantingKiss, QueensDecree, SwiftMessenger, TrickstersTheft, AllSeeingEye, ScribesInsight

**Skills3.png**

```
Sheet "Skills3". The eight icons, in order:
1. A round mirror firing a broad beam of sunlight.
2. Golden scales with a heart and a feather.
3. A roaring red-crested helmet in red flames.
4. A silver crescent and an arrow locked on a glowing target.
5. A winged warrior spirit of light with a raised sword.
6. Blue ghost souls pulled into a dark crown.
7. A giant glowing fish hook on a rope dragging a figure.
8. A storm of turquoise and gold feathers in a whirlwind.
```

Names: SunsRadiance, WeighingOfTheHeart, RageOfWar, ArtemisMark, ValkyriesChoice, TollOfTheDead, HookOfMaui, FeatheredGale

**Skills4.png**

```
Sheet "Skills4". The eight icons, in order:
1. A burning red-gold sun disc with flames all around.
2. A dark beast head in a whirling orange sandstorm.
3. A monkey warrior and two pale golden copies with staffs.
4. A katana splitting into two lightning slashes.
5. A war hammer striking the ground, lightning cracks.
6. A hand throwing a huge jagged lightning bolt.
7. A pink lotus dripping golden healing light.
8. A giant monkey warrior lifting a mountain.
```

Names: SolarFlare, Sandstorm, SeventyTwoTransformations, StormBlade, MjolnirsThunder, Thunderbolt, LotusBlessing, MountainBearer

**Skills5.png**

```
Sheet "Skills5". The eight icons, in order:
1. A golden chariot wheel with a peacock feather.
2. Eight golden arms with weapons fanned out.
3. An elephant head breaking through a rock wall.
4. A golden discus and conch over a protective blue dome.
5. A flaming golden arrow drawn on a divine bow.
6. A dancing figure in a ring of fire.
7. A charging black buffalo with red eyes.
8. A demon king inside a cracked but unbroken golden shell.
```

Names: CharioteersCounsel, EightArmedFury, RemoverOfObstacles40, PreserversGrace, KodandaArrow, Tandava, BuffaloCharge, BoonOfInvincibility

**Skills6.png**

```
Sheet "Skills6". The eight icons, in order:
1. A tree-faced giant between huge cedar trunks.
2. One huge sleepy eye opening in the dark.
3. An ice hand closing around a sword.
4. A clawed hand turning a skull to ash.
5. Two crossing jagged red sword slashes.
6. One red demon face with two dark-red copies behind.
7. A roaring lioness head with red claw marks.
8. A burning greatsword over a world on fire.
```

Names: CedarGuardian, WakingGiant, FrozenGrip, TouchOfAsh, TyrantsAssault, BloodClones, Rampage, FlamesOfRagnarok

**Skills7.png**

```
Sheet "Skills7". The eight icons, in order:
1. A skull charm with purple curse smoke.
2. A golden cup, a pig shape in its violet steam.
3. A serpent woman's shadow with many glowing eyes.
4. A golden apple with a sinister red shine.
5. A face, half living and half skull, with an antler crown.
6. A cracked golden clock face held in chains.
7. Two glowing yellow eyes among snakes, stone cracks.
8. A dark wind with a demon face and flies.
```

Names: WitchsHex, BeastPotion, MotherOfMonsters, GoldenApple, QueenOfTheDead, SlowingOfTime, PetrifyingGaze, PlagueWind

**Skills8.png**

```
Sheet "Skills8". The eight icons, in order:
1. Ten furious crowned faces in a fan, red light.
2. Open crocodile jaws around a glowing heart.
3. Three snarling dog heads.
4. One great eye over a falling giant club.
5. A skeletal hand bursting from a grave.
6. A wolf breaking a glowing chain.
7. A cut serpent neck growing two new heads.
8. A giant serpent around the world, dripping purple venom.
```

Names: TenHeadedWrath, Devour, TripleBite, CrushingClub, Undying, Unchained, RegrowingHeads, WorldVenom

**Skills9.png**

```
Sheet "Skills9". The eight icons, in order:
1. A charging bull head bursting out of a maze.
2. Two cobra fangs dripping purple venom.
3. A spiked iron club cracking a piece of armour.
4. Eight dragon heads striking at once.
5. Three red claw slashes in the dark.
6. An arrow with a dripping purple tip and a scorpion tail.
7. A fist made of rough mossy grey stone.
8. A dark serpent coiled around cracked dry earth.
```

Names: LabyrinthCharge, VenomBite, IronClub, EightHeads, SavageSlash, PoisonArrow, StoneHide, DroughtCoil

---

## When something is ready

Tell me which folders or sheets are done. I check every frame, cut them out, import them and replace the stand-ins (the villains' folder, the new sheets and the barbarian camp need a few lines of code: I do those with the first batch).
