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

1. ☑ Unity Build Report (2027-01-01, from the CI log of GitHub run 53167469111 at 17edc78): **APK 779 MB**; textures
   1.3 GB uncompressed = 96.6% of user assets. `SpriteSheets/Heroes` (94 battle sheets) 694 MB, **`Resources/HeroUi`
   474 MB** (94 `<Hero>_Idle` menu sheets, a second copy of each idle, + portraits), Art/Buildings 70 MB, the rest small.
   Corrections to the notes above: the Android 2048 cap is NOT applied (the Android override is off, so the Default
   4096 is used: Zeus imports at 4096x2464), and the format is **ASTC 4x4** (8 bits/pixel), not 6x6. The other
   SpriteSheets folders (Production, Villains, Beasts, HighBeasts) are source copies and don't ship.
   Shipping texture data by setting (computed from sizes): now ~1,350 MB; 6x6 ~600; 8x8 ~340; **2048 cap + 6x6 ~215**;
   2048 cap + 8x8 ~120. Look check (Zeus, in-memory compress, 4x zoom, scratchpad astc_compare_zoom.png): 6x6 is close
   to today, 8x8 shows block artifacts on faces and cloth.
2. ☑ Item 2, changed (user, 2027-01-01: "2048 cap + 6x6"): Android override on for the 94 battle sheets
   (`SpriteSheets/Heroes`) and all of `Resources/HeroUi`: max 2048, ASTC 6x6 (251 .meta files). Shipping texture data
   1,350 MB -> **213 MB** (measured in the editor, all 282 now ASTC_6x6, none over 2048). Checked in Play mode: Heroes
   cards and the Ganesha stage look sharp, the right size and centred. Measured (GitHub run 53180771864 at 84bad82):
   **APK 779 MB -> 277 MB**; textures 1.3 GB -> 371 MB uncompressed, all user assets 406 MB. That build crashes on hero
   faces (faceRect was in pixels of the 4096 import; fixed with HeroDefinition.faceUv after it): don't install it.
   Still to do: the user's look at heroes in a phone build (6x6 or back to 4x4 + 2048 cap). Undo: turn the Android override off on those textures.
   Options looked at after step 2 (2027-01-02, pictures in the session scratchpad):
   - Menu idles from the battle sheets instead of `HeroUi/<Hero>_Idle` (~97 MB): **no**. Battle frames are ~150x190 px,
     menu frames ~290x330; on the Heroes stage (~650 px tall) the battle frame is blurry and washed out. Cheaper fallbacks
     if ever needed: menu idle at half the frames (~48 MB) or a still (~95 MB).
   - Town buildings: all 70 shipped images are ASTC 4x4 (70 MB); 6x6 = ~31 MB, nearly identical at 3x zoom (TownHall_T5).
   User (2027-01-02), after the pictures: **no visible quality trade-offs**: menu idles and buildings stay as they are.
   The heroes' 2048 + 6x6 (step 2) waits for the user's look in the Dev phone build (run 53180771864); fallback = back
   to ASTC 4x4 keeping the 2048 cap (~480 MB). Only lossless options remain: Sprite Atlases, seasonal heroes downloaded
   later, Play asset packs, HeroUi out of Resources.
3. ☐ Item 1: Sprite Atlases; check animations; measure.
4. ☐ Item 3: Addressables + remote seasonal heroes; measure.
5. Later: items 4-6 (with the Play Store / AAB move for 5).

## 2027-01-02: quality first (user: "make the art quality good for all the sprites")
All 3,161 sprites moved to High Quality compression: ASTC 4x4 on Android (was 6x6 / Normal), BC7 on PC. The 2048 cap on
the battle sheets stays (lifting it would be about 4x their size again). Menu portraits: no mipmaps (they blurred).
Expected: texture data ~215 MB -> ~480 MB, APK ~277 MB -> ~500 MB: over Google Play's base size, so the store build
needs Play Asset Delivery (item 5). Tester APKs are fine. Undo: textureCompression back to 1 in the metas (git history).

