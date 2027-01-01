# Build size plan

Started 2027-01-01. The Android build was ~118 MB on 2026-12-12 and **700+ MB on 2026-12-30**, after the RIFE-smoothed
sprite sheets (Art batches 1-6).

## Why it's big (measured 2027-01-01)

- `Assets/SpriteSheets`: **872 sheets** (heroes, villains, beasts), 870 of them capped at 2048 px, about **3.1 billion
  pixels** = ~1.3 GB of texture data at ASTC 6x6; the APK compresses that to ~700 MB. They are basically the whole build.
- Sheets are grids with a lot of transparent space around each pose; fixed-rate texture compression pays for it too.
- Lowering the max size is not the answer: a typical sheet (Zeus, 4096 px source) already imports at 2048, which is
  about one texel per screen pixel on a 1080-tall phone; smaller would blur the heroes.
- `Assets/Resources/HeroUi`: 571 MB of menu art on disk; everything in `Resources` ships, unused or not.

## The options, biggest win first

| # | Change | Rough saving | Cost |
|---|---|---|---|
| 1 | **Pack frames tightly with Sprite Atlases** (drop the empty space around each pose) | ~30-50% | moderate: atlas setup, check animations still line up |
| 2 | **ASTC 8x8 instead of 6x6 for sheets** (compare on the VFX bench first) | ~44% | low: an import setting |
| 3 | **Don't ship seasonal heroes at launch** (21 of 60): Addressables, loaded remotely when their banner/season starts | ~30% | moderate: Addressables + a CDN |
| 4 | **Fewer frames where smoothness isn't seen** (RIFE on attacks/skills, half the frames on idle/walk) | ~20-30% | art decision (user) |
| 5 | **Play Asset Delivery**: small base download, hero art as a pack right after install (Play's base size limit forces it anyway) | base small, same total | moderate: AAB builds for the Play Store |
| 6 | **`Resources/HeroUi` out of Resources**, compressed | from the Build Report | low |

Items 1-3 together: roughly 700 MB -> 150-250 MB (estimate; measure each).
System: **Addressables** (groups, remote catalog for seasonal content, Play Asset Delivery); not plain AssetBundles.

## Order (user, 2027-01-01: start only after the whole retention plan, Docs/RetentionPlan.md, is done; then 1-3 first to see the impact)

1. ☐ Unity Build Report: the heaviest assets, a baseline size.
2. ☐ Item 2: ASTC 8x8 on the sheets; bench check; measure.
3. ☐ Item 1: Sprite Atlases; check animations; measure.
4. ☐ Item 3: Addressables + remote seasonal heroes; measure.
5. Later: items 4-6 (with the Play Store / AAB move for 5).
