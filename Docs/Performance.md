# Performance notes

Last updated: 2026-12-11. Notes for a later pass. Nothing here is done yet.

Do not change combat rules, skill data, rewards, or what a screen shows. Each item below is a draw or a rewrite that repeats work the player cannot see. Check the result in Play Mode on the Town, then on a battle.

Already in good shape, leave these alone:

- `HeroHUD` skips the bar when health is unchanged.
- `UiButtonFx` stops writing scale once a button is at rest.
- `SafeAreaLayout` returns when the safe area and the screen size are unchanged.
- Damage numbers are pooled (`DamageNumber` hands itself back).
- `GameChat.Tick` and the town HUD timers already wait a second between passes.
- Opening a full-screen screen already switches the town world off (`TownController.SetWorldVisible`).

## 1. Town name tags rebuild the whole canvas every frame

`TownController.PlaceNameTags` runs from `Update` whenever the town is visible. For every building it calls `Camera.main`, writes `anchorMin` and `anchorMax` again, and sets a new `anchoredPosition`. The plaques and the coin bubble live on the one town Canvas (`Assets/Scenes/Town.unity`, Screen Space Overlay), so the HUD rebuilds even while the camera is still.

Do this:

- Cache the camera the way `SetWorldVisible` already caches `worldCam`. Do not call `Camera.main` per frame.
- Set each tag's anchors when the tag is created. Write a position only after the camera or that building has moved.
- Put the name plaques, timers, and the coin bubble on their own Canvas. A moving label then does not rebuild the HUD.

The labels stay in the same places. They just stop being rewritten while nothing moves.

## 2. Open screens rewrite themselves on a timer

These rebuild even when the numbers on screen are the same.

`AllianceScreen.Tick` (`Assets/Scripts/Alliance/AllianceScreen.cs`) calls a full `Refresh` every second, even when `dirty` is false. That rewrites every row and rebinds every button. `Changed` already sets `dirty` when a bot helps or funds research. Keep the one-second pass for countdown text only. Run the full refresh when `dirty` is set.

`ResearchScreen.Tick` calls `Refresh` twice a second and recolours every node. While nothing is researching, skip it. While something is, update only the "time left" line, about once a second.

`BuildingPanel.Tick` rewrites the whole panel five times a second (`nextRefresh` is 0.2s). Keep the glow colour, the scale pulse, and the picture bob on every frame. Update the texts when the displayed second changes.

What the player reads stays the same. The lists stop being rebuilt underneath it.

## 3. Renderers are written again with the same value

`TownWalkers.Update` assigns the sprite, the sorting order, and the shadow scale every frame, including frames where none of those changed. Assign them only when the new value differs. `Pick` also builds two lists with LINQ each time a walker chooses the next point. Store the neighbour lists on the waypoint.

`TownBuilding.Update` sets `sr.color = Color.white` every frame while the pointer is elsewhere. Set the colour when hover starts and when it ends. Leave the breathing scale as it is. That is the look of the building.

## 4. Opening the town can simulate a day's bots in one frame

`LocalAllianceService.Tick` catches up missed minutes in one loop, capped by `MaxCatchUpMinutes`. `GameChat.Tick` can walk up to six hours of minutes on one call. Opening the town after being away hitches on that loop.

Spread those same minutes across a few frames. The bots still play out the same minutes. They do not all run on the frame the scene loads. Do not change what a simulated minute does.

`Upkeep2` through `Upkeep5` run every town frame, but each one returns immediately unless a day or a week has rolled over. Leave them.

## 5. Memory

Hero sheets (`Assets/SpriteSheets/Heroes/<Hero>.png`) allow 4096 on the default platform and 2048 on the others. On a phone, cap them at 2048. Battle sprites are a few hundred pixels tall, so the picture does not get softer.

`Assets/Resources/HeroUi` stores a second idle image and a portrait per hero. Anything under Resources stays in memory for the whole session. Where the menu picture is the same sprite as the one in the hero sheet, point the menu at that sprite instead of a second PNG.

`SampleScene` and `FightTest` are enabled in `ProjectSettings/EditorBuildSettings.asset`. They are test scenes. Take them out of the player build. Town, Lineup, and Battle stay.

## Check

Town, camera still: the frame time should drop, and the name plaques should not move. Pan the camera: plaques follow as they do now.

Alliance research, left open: the bar stays on its funded amount and the buttons stay still. A bot funding research still moves the bar.

Academy and a building upgrade panel: the timer still counts down. The building picture still bobs.

Walkers: same paths, same walk cycle. No pop in the sprite or the sort order.

Town after a long gap: bots and chat still catch up. The first frame should not do the whole catch-up.
