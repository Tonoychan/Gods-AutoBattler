# Painted Spells Free Sample — Unity guide

4 painted 2D spell effects from Painted Spells Vol.1 and Vol.2 as ready prefabs: a build-up, a main body, a burst on contact and a clean fade-out,
30 fps, transparent background.

## Quick start
1. Open `PaintedSpells/Demo/PaintedSpellsDemo.unity` and press Play: every spell plays in turn (click a name to replay one).
2. Drag any prefab from `PaintedSpells/Spells/NN_Name/` into a scene, or cast it from code:

```csharp
using PaintedSpells;

public PaintedSpell fireball;                       // assign a prefab in the inspector
void Hit(Vector3 target) {
    PaintedSpell.Cast(fireball, target);            // plays once, then removes itself
    PaintedSpell.Cast(fireball, target, 0.8f);      // at 80% size
    PaintedSpell.Cast(fireball, target, 1f, 180f);  // with the hue turned 180 degrees
}
```

## The PaintedSpell component
| Field | What it does |
|---|---|
| `duration` | length of the animation in seconds (filled in on import) |
| `anchor` | where the pivot sits: **Center** = the impact point, **Bottom** = the ground point, **Left** = the caster's hand (beams, breaths, lances) |
| `loop` | auras, walls and fields can loop; one-shot spells ignore it |
| `destroyWhenDone` | remove the object when a one-shot spell ends |
| `speed` | playback speed, 1 = 30 fps (0.8 reads heavier, 1.2-1.3 snappier) |

### Look: live recolouring (works in the editor too)
| Field | What it does |
|---|---|
| `hueShift` | rotate the hue, -180 to 180 degrees. A fire spell at 180 turns icy blue, at 90 poison green, at -60 violet |
| `saturation` | 0 = grey, 1 = as painted, 2 = more vivid |
| `brightness` | glow strength: below 1 dims, above 1 brightens |
| `tint` + `tintAmount` | tint towards a colour while keeping the light and shade (gold at 0.85 for a holy version) |
| `additive` | additive blending glows over dark scenes; off = normal alpha, better over bright backgrounds |
| `flipX` | mirror the spell to cast the other way |

Change them from code, then call `ApplyLook()`. The shader is `PaintedSpells/Recolor` (Built-in and URP, an unlit
sprite pass) and can go on any sprite. Its two materials are in `Runtime/Resources`.

## Placing and timing
- Size: 0.5-1.25x looks clean. `left`-anchored spells start at the hand and point right; rotate them to aim (+-30 degrees
  stays natural), flip X to cast left.
- `info.json` in every spell folder lists `hits`: each contact frame (`frame`) and its point in canvas
  pixels (`x`, `y`, from the top-left of a spell's full canvas (`size` in info.json)). Put damage numbers, a 2-3 frame hit-stop and camera shake there,
  and the impact sound on the hit frame rather than frame 0: most spells have a build-up first.
  Time of a hit = frame / 30 / speed.
- `target_feet` in `info.json` is where the target's (or, for buffs, the caster's) feet go relative to the canvas.
- Holding: to keep a shield, bind, wall or field up for longer, loop a range of frames from the middle of the clip and
  play the rest when it ends.
- Sorting: the spells draw on the default sorting layer; raise the SpriteRenderer's order to draw over your characters.

## The spells
### Frost Burst  (`Spells/01_FrostBurst`)
An ice dart flies into the target; cold gathers into a core on him, the ice flower snaps open behind him in two beats, then breaks and its chips fly off.

*Good for:* ice bolts, freeze, single-target control. *Anchor:* left. *Length:* 2.0 s, 2 hit(s). *Tip:* two hits: the dart, the full bloom.

### Ember Crescent  (`Spells/02_EmberCrescent`)
A fiery crescent flies low across the ground with its after-images, cuts through the target, a second cut flashes across the body and violet crystals shatter out of the wound.

*Good for:* sword waves, ranged slashes, blade skills, piercing attacks that pass through. *Anchor:* left. *Length:* 2.0 s, 2 hit(s). *Tip:* play 1.2× for a light skill; flip X to swing the other way; two hits (cut, cross cut).

### Verdant Mend  (`Spells/03_VerdantMend`)
A leaf seal lights under the caster, strands of green light wind round them with big leaves, a white-green column shoots up at the heal, then leaves drift away.

*Good for:* heals, regeneration, nature buffs. *Anchor:* bottom. *Length:* 2.8 s, 0 hit(s). *Tip:* loop 0.8–1.3 s to channel the heal longer.

### Gilded Deflection  (`Spells/04_GildedDeflection`)
Curved bronze-gold scales open in front of the caster; a blow comes in, scrapes along them and sprays away, then one scale is flung back at the target like a blade.

*Good for:* parries, counters, reflects. *Anchor:* left. *Length:* 2.1 s, 1 hit(s). *Tip:* the incoming blow is drawn in; if your own projectile is the blow, cut the first spark.

The full packs: **Painted Spells Vol.1** (37 spells) and **Vol.2** (30 spells) on itch.io (renlandrew77) — same format and the same `PaintedSpell` component.

## Licence
Free for commercial and non-commercial games and videos; see LICENSE.txt in the download. You may not redistribute the files, and you may not use the files (or anything rendered from them) to train AI models.

## AI disclosure
The painted source textures were generated by the author with AI, then hand-selected and retouched; all animation,
timing, hit frames and layered compositing were written by the author in code, frame by frame.
