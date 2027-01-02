# Handoff notes (for whichever agent picks this up next)

## START HERE (updated 2026-12-13, read this before the older sections below)
The user moves between agents (Claude Code, Cursor) when usage limits run out. This section is current; anything
below that disagrees with it is older history.

### Rules
- **Branches:** World Map / server work is committed and pushed on `feature/world-map`. When a whole build-plan step
  (Docs/WorldMap.md) is finished and checked, fast-forward `main`, `feature/ServerBlueprintSetup`,
  `feature/equip-skills-fighttest` and `feature/optimization` to it and push all of them. All 5 branches were
  fast-forwarded 2026-12-25 to fd96eb9 (server rewards plan done).
- **Commit after every verified change** and push (the user can't see the agent's usage; an unpushed change can be
  lost). Never commit `Assets/Resources/ServerBlueprintSettings.asset`, `ProjectSettings/ProjectSettings.asset`
  (Unity rewrites both by itself) or `.idea/`. End commit messages with the agent attribution line.
- **The user leaves ALL server work to the agent** (design, code, hosting, setup). When something needs the user
  personally (accounts, payments, store consoles), give exact numbered steps.
- **UI:** every screen is a prefab built by an editor builder (`Assets/Editor/UI/HyperCasualKit.*.cs`, menu
  Tools > UI > Parchment > Rebuild ...). Change the builder, rebuild, never hand-edit the prefab. Runtime code only
  binds data through a View script (`Assets/Scripts/UI/Views`). Landscape mobile, test at 2400x1080 too.
- **Before reusing a class name, grep for it** (a new `ShopCardView` once overwrote the Alliance shop's).

### Where things stand
- **2027-01-02 (user): art quality first.** Every sprite is High Quality compression (Android ASTC 4x4, PC BC7); the
  editor shows Android (active target), which is why art looked soft before. Portrait mipmaps removed. APK will grow to
  ~500 MB: the Play Store build needs Play Asset Delivery (Docs/BuildSizePlan.md, last section).
- **2027-01-02 (user): faces + XP.** All 39 heroes' face crops (faceUv) re-made with Athena's framing (crop 46% of the
  figure height, its top just above the head: crowns, helmets, ears never cut); the earlier zoom-ins are undone.
  FacePortraitGenerator defaults are now 0.46 / 0.20, so Tools > Heroes > Generate Face Portraits reproduces them. Menu
  portraits (Resources/HeroUi/*_Portrait) have mipmaps + trilinear: sharp when shrunk to avatars. Campaign XP: a flat
  60 per hero for a win, 30 for a loss, every stage (admin gameRules.campaign.winXp; game Progression.LevelXp).
- **2027-01-02 (user batch): fixes parts 1-2** (b96fb4e + next). Level 0 gives the civ's own third hero; quest chests
  wait for claims in flight (the "not_enough_points" race); Next goal refreshes after inventory changes, one-piece hover,
  finish-now for gems (`/quests/main/skip`, admin gameRules.mainQuest.skipGems); Heroes tutorial unfolds its pantheon, no
  header hover; campaign remembers the chapter, "Next Chapter" after X-10, unlock line on the result; Arena/PvP settle
  past days before a newcomer joins; face crops fixed for Ra, Set, Osiris, Quetzalcoatl, Sun Wukong; battle loading waits
  for the teams (LevelBattleController is ISceneReady); 7 Days + Divine Path moved out of Events to a second right
  column on the Town HUD; Alliance intro first points at the ruined Alliance Tower; tutorial Skip button
  (`/rewards/tutorial/skip` mails what's missing; short intros: all marked seen); Loc {0} patterns ("Clear campaign
  {0}") + goal texts and building names in 9 languages. OPEN for the user: Deals face framing (tight vs Athena's old
  loose look), hero XP pace (see chat).
- **2027-01-02 (user): tutorials back ON for Dev** (local Dev_Default and hosted Development/Dev_Default, now v12). The
  Welcome-letter code stays: it only sends when `allowTutorial` is false.
- **2027-01-02 (user): civilization choice fixes.** Couldn't be tapped from Boot (no EventSystem in Boot; the screen
  now adds one when the scene has none, like ConsentPopup). Faces: round mask inside a gold ring. Loading background
  compressed High Quality (was Normal: blocky). Face crops (faceUv) tightened for Athena, Odin, Anubis, Isis, Thoth so all
  12 starting heroes fill their circle alike; this shows everywhere those faces appear. Note: Tools > Heroes > Generate
  Face Portraits no longer reproduces the current crops (they are ~1.7x its default size): don't run it on all heroes.
- **2027-01-02 (user): Reset All Game Data resets everything.** Server `/debug/reset-me` now also clears the
  civilization (the choice and the tutorial-off Welcome letter come again), Kingdom War picks, knockout sign-ups (a
  seat in a bracket already drawn stays: other players' matches point at it), an unfinished dig, Arena / PvP records and
  the player's place in every season ladder, and the analytics seen-today mark. test_reset_me now sweeps every table and
  column for the player's id after a reset. Game side: HeroFights, LiveEvents (frames, blessing) and the Town Hall
  feature claims are cleared too. Kept on purpose: device settings (volume, language, notifications, analytics consent,
  chat tab).
- **2027-01-02 (user): tutorial off on Dev, its gifts by Mail.** With blueprint `featureFlags.allowTutorial` false,
  `/civ/choose` sends a new player (no heroes yet) one held letter "Your first heroes" (SkippedTutorial in
  ServerRewards.cs): the civ's three tutorial heroes, the first skill (20_WarCry), Level 0's 500 coins, 2,000 Food +
  Wood; the 7 days start; the tutorial's finish_gift / level0 claims are marked so nothing pays twice. Held letters got
  a `skill` kind. Test: test_skipped_tutorial.
- **2027-01-02 (user): Hindi + long words fixed, Dev tutorial off.** Hindi pre-shaped with HarfBuzz
  (`tools/loc/shape_hindi.py` -> `ui-strings.hi-shaped.tsv` + patched Noto Devanagari font; run it before Import
  Strings when Hindi changes). Translated labels shrink to 65% to fit; Tools > Localization > Check Languages lists
  the rest (3 found and shortened). Fixed: translations set inside TMP's callback weren't drawn (now applied before
  canvases render). **Tutorial off on Dev:** `featureFlags.allowTutorial = false` in the local
  `server/data/workspaces/Development/Dev_Default.json` (git-ignored; the local blueprint server on :3000 must be
  running, otherwise the game falls back to built-in defaults with tutorials on). Hosted Dev too (2027-01-02): Development/Dev_Default
  saved with allowTutorial false (admin API, now version 11) and the Dev server redeployed (run 53244700949) with
  the Welcome-letter code. See Docs/Localization.md.
- **2027-01-02 overnight step 5: languages.** Unity Localization (+ Addressables) with 10 locales, table "UI" keyed by
  English, source `Assets/Localization/ui-strings.tsv` -> Tools > Localization > Import Strings. `Loc` translates
  every TMP text that shows a known English string (no per-label components). Profile > Settings > Language row +
  picker. Noto Sans Bold fallback fonts (Devanagari, KR, JP, SC; +18 MB). 143 core strings drafted in 9 languages;
  1,180 prefab texts still untranslated (Export Untranslated). Tested in Play: Japanese, Korean, Spanish, French,
  Vietnamese and back to English, choice kept across restarts, picker buttons. **Hindi is mis-shaped (TMP has no Indic
  shaping)**. Details in Docs/Localization.md.
- **2027-01-02 overnight step 4: overlapping UI.** New Tools > UI > Check Overlaps (all 68 screen prefabs at 16:9,
  20:9, 4:3; `UiOverlapCheck.Snapshot` renders one to a PNG). Fixed at 16:9 / 4:3: Lineup header, Kubera's Market
  header, Choose your civilization window. Everything else it flags is two states the game never shows together, or
  resized at runtime; details and what wasn't done (no real-data pass) in Docs/UI-Check-2027-01-02.md.
- **2027-01-02 overnight step 3: admin controls.** Live ops > Game rules gets **Rewarded ads** (switch + coins / gems /
  shards per video and videos a day each; `gameRules.ads`), read by the world server (GameRules.AdOffer) and the game
  (`BlueprintLiveOps.AdOffers` / `RewardedAds`: the Free tab shows the admin's numbers, "Paused" when off). Store
  purchases note reworded for the Billing test mode. Purchases and ads analytics switches were already there (step 1).
  Not looked at in a browser (same generic renderer as the other rules); ad keys / real billing have no admin fields
  on purpose (they belong in the build's GameEnvironment profile).
- **2027-01-02 overnight step 2: IAP + rewarded ads groundwork (test mode).** Packages `com.unity.purchasing` 5.6.2
  and `com.unity.services.levelplay` 9.7.1. `Billing` (Assets/Scripts/Store/Billing.cs): every real-money button
  (Store, Deals x5, Divine Path) pays through Unity IAP as a consumable **price tier** (`$4.99` -> `gods.tier499`, list
  in `Billing.Prices`; a price not in it is refused with a warning), then the server grant runs, then the order is
  confirmed. No store / Unity Services down -> granted directly while mock purchases are on. IAP 5 needs Unity Services
  started first (Billing calls `Account.SignIn`, 8 s cap). NOT DONE before real money: receipt check on the server,
  and orders the store hands back on a later start are ignored. `RewardedAds` (LevelPlay): simulated (1 s wait) in the
  editor and while the GameEnvironment profile's new `adsAppKeyAndroid/Ios` + `adsRewardedUnit` are empty (they are);
  `is_test_suite` on. **Store > Free tab**: 1,000 coins x5, 10 gems x3, 3 hero shards x3 a day; server
  `/store/ad` (StoreService.Ad, keys `ad_<id>@<day>` in the store state's `bought`, so the game's counts sync), numbers
  and switch in blueprint `gameRules.ads` (`rewarded`, `coins`, `coinsPerDay`, `gems`, `gemsPerDay`, `shards`,
  `shardsPerDay`) for step 3's admin controls; shortcut: the server trusts "watched" until LevelPlay's server-to-server
  callback. Checked: test_store.py passes (ad caps, admin numbers, switch off); Play mode: Free tab, coins via the server
  (cap 5 then "Back tomorrow", 6th refused by the server), gems/shards offline, gem pack via the fallback. **Not
  verified:** the IAP fake-store dialog path in the editor (see gotcha). Gotchas: this project has **Enter Play Mode
  without domain reload**; the MCP plugin's define sync recompiles a few seconds into Play, after which Unity Services
  init hangs ("Initializing") for the rest of that editor session: `EditorUtility.RequestScriptReload()` outside Play
  resets it. Android: EDM added the LevelPlay SDK to `Assets/Plugins/Android/mainTemplate.gradle` and switched
  `useCustomMainGradleTemplate/GradleSettings/GradleProperties` on in ProjectSettings.asset (not committed, as the rule
  says): check the next phone build still packs Firebase + LevelPlay.
- **2027-01-01 END (usage limit), UNCOMMITTED since 7a31125:** idle chest game side (Town HUD chest), phone notifications (step 3, package com.unity.mobile.notifications, Settings row, Profile rows 118), beginner login server (step 4, `/rewards/beginner`, blueprint `beginnerLogin` + `beginner_d1..d7`, test passes) + game popup `BeginnerLoginScreen`/`BeginnerLoginView` (built by Rebuild Events Screen, opens from TownController Start; compiled, prefab built, **not yet looked at in Play mode**). Admin validator (`server/lib/validate.js`) now allows `idle` and `beginnerLogin`. **Next:** Play-mode check of Welcome Gifts (needs a server with /rewards/beginner: redeploy hosted Dev after committing, and add `beginnerLogin` + `idle` + `beginner_d*` rewards to the hosted Development blueprints the same way as skills 61-67), commit, new Android Dev build; GitHub build 53100015865 (Firebase) was still running.
- **2027-01-01 later:** committed + pushed 7a31125 (feature/world-map); GitHub Android Dev build 53100015865 started (Firebase check); **hosted Dev server redeployed** (private chat, event log, idle chest live; /idle and /world/dm answer). Idle chest game side built after the commit (uncommitted). Hosted **Development** blueprints updated the same day: skills 61-67 added to `Dev_Default` (saved v9) and `dev_1.0` (v11), and Maui switched off in `Dev_Default` (it was still live there: **the Dev world server reads Development/Dev_Default, not dev_1.0**). How: the admin API can't add skill ids on the hosted server (no Unity folder there), so a draft was written over SSH (`docker run -v gods_gamedata:/data`) and saved with `POST /workspaces/Development/<name>/save-blueprint`; backups in `~/blueprint-backups` on the server. STILL TODO: Staging `dev_1.0` (skills 61-67 + Maui off) at the next Staging deploy.
- **2027-01-01, retention step 1 in progress (UNCOMMITTED): Firebase + server event log** — see Docs/RetentionPlan.md step 1 for what's built. Also fixed the stale roster count in tools/server-tests/test_summon_festival.py (39 launch heroes). User TODO: add the `GOOGLE_SERVICES_JSON` GitHub secret; Firebase console: link Google Analytics, enable Crashlytics.
- **2027-01-01, queue (user):** finish retention step 1 (local build check -> commit + push -> GitHub Dev build -> user installs), then retention steps 2-8; **only after the whole retention plan: build size (`Docs/BuildSizePlan.md`, items 1-3 first)**.
- **2027-01-01: retention step 5a done (32df27b + 5592e37, pushed):** features unlock by campaign stage (Daily Quests
  1-5, Arena 1-10, World Map 2-1, Alliances 2-5, Events 2-5) + short unlock intros, details in RetentionPlan 5a.
  Hosted **Dev** redeployed with it; **Staging (testers + admin page) NOT**: deploy it together with the next tester
  build (the old build expects Arena at Town Hall 3).
- **2027-01-02: campaign 20 chapters (user), UNCOMMITTED:** CampaignLevelGenerator LastArea 20, curve spread (AreaGrowth
  1.0856, PerLevel 0.0095, 20-10 +6%): Measure Difficulty (no equip skills) 10-10 lv ~28 (was 58), 20-10 lv ~57-60.
  11-20: the old bosses return; new titles; CampaignAreas 11-20 reuse the art of 1-10 (own art later). Exported to
  server/campaign-levels.json (200). Chapter reward: first clear of X-10 gives the chapter's hero whole, or 10 shards if
  owned (CampaignFights.PayChapterHeroes, claim ledger "chapter_hero"; chapters cleared before are paid on the next win);
  list in CampaignFights.DefaultChapterHeroes / BlueprintLiveOps (blueprint campaign.chapterHeroes overrides). Result
  screen line + rewards popup; the map pill "Clear 11-10: Kali joins you". Test: test_chapter_heroes. Late-chapter
  replays check exact.
- **2027-01-02: shard costs x2.5 (user):** star-ups 25/50/75/100/125 (375 to the top), skill levels 25 x level
  (1,375 from 1 to 11); `Progression.ShardStep` / `HeroProgression.ShardStep` = 25 on both sides. Combining a hero or
  skill still takes 10. The main quest's "hero level 10" gift is now 25 shards (one first star-up).
- **2027-01-01: retention steps 5b (7f2741b), 5c, 6, 7, 8 built** (5c-8 UNCOMMITTED), see RetentionPlan. Alliances now open
  at 1-5. Hosted servers have none of 5b-8 yet. Left in the plan: timed daily playtest, teaching stages for the counters
  (level design), phone checks of steps 1-4. Then build size (Docs/BuildSizePlan.md items 1-3).
- **OPEN (user, 2027-01-01): replays on recent phone builds say "the battle rules changed since".** Checked: 34 fresh
  server fights (campaign 1-30 + Arena) replay fine in the editor with the current code, so the code agrees with itself.
  Suspects: the phone build and the hosted server it talks to are different versions (Staging is old), or ARM vs x64
  float rounding (`MatchRecord.SameEnding` needs exact HP). Next: the phone's Debug menu > INFO after a failed replay
  shows the line "Replay '...' not shown: recorded ...; now ..."; that tells which.
  test_kingdoms and test_treasure_hunt fixed 2027-01-02: both tests were older than two decisions (Govardhan's fixed goal
  2026-12-26, villains without skills 2026-12-29); the server was right. The whole suite passes.
- **2027-01-01, NEXT (user): retention plan `Docs/RetentionPlan.md`** (analytics -> idle chest + notifications -> beginner login -> first-5-hours pacing -> defeat advice -> 15-min daily loop -> first-session wow). Work it step by step; every new reward via the server claim ledger (Docs/ServerRewards.md).
- **2027-01-01, battle HUD + stun rule (UNCOMMITTED):** (1) badges over heroes show the icon of the SKILL that applied the effect (`StatusEffectInstance.Source`, set in ApplyEffectAction and BattleManager.ApplyPassiveEffects; fallback the effect's icon). (2) Bottom corners of the battle HUD (`BattleSideView`, built in HyperCasualKit.Battle `MakeBattleSide`, in the BattleHeader prefab; bound in LevelBattleController): last 3 skills that side used (fade after ~4 s; `BattleManager.SkillUsed` event, passives excluded) and the side's effects grouped per effect+skill (icon, name, '5 heroes' or the hero, rounds on the icon corner), buffs first, 3 lines + '+N more' (phone pass: rows 60, icon 52, text 28/24, 1 recent skill; `BattleSideView.FitToScreen` scales it to 75-100% by canvas width so 16:9 stays clear of heroes; checked at 2400x1080 and 1920x1080). Your team left, enemy right (replays with the player on the right: not swapped yet). (3) **Stun rule (user):** a stun stops the normal attack and Active + Assault skills only, whatever triggers them; Command and Passive (and hero innates' reactions) still work. `StunRule` (SkillTriggers.cs, shared) checked in ChooseReaction + AnswerAttack in both engines; the reaction loop no longer skips stunned heroes; skill `type` now exported to the sim. Fixtures re-recorded, 92/92.
- **2027-01-01, 7 counter skills (UNCOMMITTED):** equip skills 61-67, so every mechanic can be answered. 61 Soul Seal (Assault, every attack: target can't be revived/saved 2 rounds; `SoulSealComponent`, checked by ReviveAction + WouldDieTrigger; Unity clears effects at death so `HeroStatusEffects.SealedAtDeath` remembers it), 62 Death Ward (team aura: no instant kills + -20% damage below 30% HP; `DeathWardComponent` in ExecuteAction, new `DamageTakenModifierComponent.belowHealthPercent`), 63 Keen Sight (team aura: normal attacks ignore taunts/guards/intercepts, +50% vs summons; BattleManager + SimBattleRunner PickTarget), 64 Stalwart (team aura: attackers -10% crit chance / -25% crit dmg; Combat.Hit both engines), 65 Chilling Wind (30%: all enemies -30% speed + no extra attacks 2 rounds; GrantExtraAttack both engines + ExtraAttackAction), 66 Piercing Will (team aura: hits ignore damage reduction, break immunity; Combat.Hit both engines), 67 Suppress (40%: enemy with most passives (new TargetPick.MostPassives, appended) loses them 3 rounds: `StatusEffectInstance.FromPassive` -> Power 0). Team auras = PassiveTrigger + Allies(All) (generator `Aura`). Icons skill_338/208/012/026/274/399/344. Also: Clear Mind + Unshakable texts now list all 6 controls (they already resisted all). Checked with tools/skill-balance: all 7 at 44-54% in random fights (levels 1/6/11); vs their own threat (scratch check) Soul Seal, Death Ward, Keen Sight, Stalwart beat the average skill, Chilling Wind + Suppress tie it, Piercing Will trails (single-hero threats are mild). Tests: battle-sim-tests/CounterSkillTests.cs, 91/91; fixtures re-recorded. Blueprint: added to server/blueprint.json + local Development Dev_Default/dev_1.0. **TODO at next deploy: add 61-67 to the hosted admin blueprints (Dev, Staging)** or the server won't summon them. World servers need a rebuild. VFX bench has them (auto tests) for the look review.
- **2027-01-01, skill balance pass (UNCOMMITTED):** user's target: every skill 40-60% win vs an average skill, at skill levels 1, 6 and 11. Measured with `tools/skill-balance` (random matchups of 5 launch heroes, lv 30 r3, innates on; the tested skill vs Twin Strike (equip) or Queen's Decree (innate), both ways round). Before: 12 of 120 above 60% (all healing, revives, Taunting Roar, Disarming Strike), ~8 weak. Changed (assets + generators + descriptions + effect texts, exported, fixtures re-recorded, 84/84): Endless Feast 12->4%, Wings of Isis heal 20->9% shield 15->7%, Healing Light 15->7%, Shakti Bond 25->11%, Regeneration 12->5%, Resurrection revive 50->25% HP, Healing Hymn 15->9%, Preserver's Grace 20/20->16/16%, Vase of Pure Water 8->6%, Taunting Roar -50->-35% dmg, Lotus Blessing 20->16%, Disarming Strike 20->16% chance, Guardian Ward 12->10%, Purifying Flow 8->7%, Tidal Wave 60->50% dmg, Moonlight Elixir 5->4%, Smoke Screen 30->25%; up: Sacred Flame burn 10->20% ATK, Clear Mind 25->35%, Twilight Hex -25->-50% ATK, Purge 35->60%, Sunder 30->50%, Dispel 35->50%, Waxing Moon 40->55%. After: all 120 within 42-61% at levels 1/6/11. Shakti Bond and Preserver's Grace have no generator code (asset only). World servers need a rebuild. NEXT (user): duplicates, then the new counter skills (audit in chat 2027-01-01).
- **2027-01-01, online World chat + private messages (UNCOMMITTED):** a real player's World chat line had no face and no tap (GameChat.WorldPerson only knows offline bots): `ChatScreen.ServerPerson` now builds the person from the line + their map castle (`u:` + playerId: avatar, tag). **Private messages on the world server:** table `private_chat` (GameDatabase.PrivateChat.cs; in the reset list + Postgres migrator), `WorldPrivateChatService`, `GET /world/dm?sinceId=` (the player's lines both ways; 0 = newest 100) and `POST /world/dm/send {to, senderName, text}` (to = player id or `u:` castle id; refuses self, unknown players, empty, >280 chars); keeps 200 lines per conversation. Client: `WorldServer.Get/SendPrivateChatAsync`, polled with shard chat every 5 s (`ShardChatSync`), merged by `GameChat.MergeServerPrivate` into conversations id `u:<playerId>` (ChatLine.id = server id; read position = newest id held). Online: no bot replies, Private tab shows only server conversations, Message/Invite only for real players (`GameChat.CanMessage`: `u:` ids and online alliance members `m:<alliance>:<playerId>`). Tests: tools/server-tests/test_private_chat.py (new), test_chat + test_reset_me still pass; client merge checked in the editor. Hosted servers need a redeploy before phones can use it.
- **2026-12-30 evening, skill VFX pass on the VFX bench (SampleScene, `VfxTestController.TestIndex` = test number - 1), UNCOMMITTED:** done through test 26 (Hades). Decisions: Ares Rage of War (70/40/15% HP: +1/+2/+3 targets, charges each), Hunter's Mark = green reticle (`StunMarks.Style.Target`, drawn over all heroes) + "Marked!" text, no flash; ALL debuffs land as look B (`DebuffApply = RedOutlineTint`); Aegis Guard: the guard dashes in front of the ally (`HeroCombatant.StepInFront/StepBack`); Untouchable: gold held outline (`StatusEffectDefinition.glowWhileActive`) + IMMUNE number (`DamageResult.immune`, log "immune!"); shield = look G (cartoon rim in front, hex cells BEHIND the hero, sized once to the hero's body, no motion; canvas https://claude.ai/artifact/TA9d61drYcb2zFgNv7akPV); every debuff removal = soft sparkles (`BattleFxLibrary.cleanse`); Hades = `SkillVfxStyle.SoulDrain` (`SoulWisp`, look C: wisp then flare). **Rule change (user):** "when hit" and "when a hero falls" skills fire EVERY time, not once a round (`SkillTrigger.RepeatsInRound`, in HeroSkills + battle-sim SkillState); skill/hero combat JSON re-exported, parity fixtures re-recorded, 83/83 battle-sim tests pass. Local/hosted world servers need a rebuild to use it. Heimdall Gjallarhorn Watch now fires on rounds 5+10 of each cycle (every 5th round), a taunt shows "Taunted!" over every enemy (SkillActions ApplyEffectAction). Isis Wings of Isis = SkillVfxStyle.WingWrap, look B (teal outline flare; the wings fold look A stays on the bench); bench: ally-watching threshold skills start teammates low. Loki bench: buffed enemies + 2 teammates. Maui (test 32) skipped: user says he is NOT in the launch 40, but the catalog lists him there (ask before moving him to seasonal). Odin's innate changed (innate skills must be unique): All-Seeing Eye (a mark like Artemis's) -> Ravens' Foresight (id AllSeeingEye kept): 30% each round, all allies 2 rounds: attacks can't be dodged + 15% crit (effect RavensForesight), blue outline glow; data re-exported, fixtures re-recorded, 83/83. Maui moved to seasonal (user): 39 launch heroes; `NotAtLaunch` in LaunchRoster.cs, Maui.seasonal, catalog refreshed, blueprint.json + local Development Dev_Default/dev_1.0 have Maui live/inSummonPool/inDeals false (hosted Dev done 2026-12-31 (admin Development/dev_1.0 saved v10); STILL TODO for Staging: switch Maui off (live/inSummonPool/inDeals false) in the hosted admin Staging blueprint at the next Staging deploy); battle-sim test counts 39. Roster doc writer fixed (villains have no skill). Ravens' Foresight icon = skill_182 (raven). Bench now has 102 tests (Odin = 32). Revive look (user): the revived hero plays its Death animation backwards (~0.7 s), then snaps to Idle (`HeroCombatant.RiseFromDeath`), for every revive. Poseidon's innate changed (unique rule): Tidal Wall (taunt, like Heimdall) -> Tidal Wave (id TidalWall kept): 25% each round, 60% magic to ALL enemies (water-blue Shockwave toward targets + Water_blast_blue), all allies get Tide's Blessing (+5% base max HP per stack, 3 stacks, rest of the cycle, icon skill_047). Bench: skills with an ally 'elsewhere' part get teammates. Exported, fixtures re-recorded, 83/83. Tidal Wave look (user, 2026-12-31): SkillVfxStyle.FieldRain = a short heavy rain from the TOP OF THE SCREEN across its full width (BattleFxLibrary.fieldRain = CFXR4 Rain Falling, patches tiled over the camera width, 0.4 s, x2.5 drops, lifetime stretched to reach the ground; the hits and buffs wait for it: LeadTime = BattleFx.FieldRainLead() = fall time to the heroes + 0.25 s, ~0.6 s), then only the enemies' hit animation and the allies' buff glow (no bursts; FieldRain counts as own impact). Max-HP buffs fill the new HP quietly (HeroHealth.Heal quiet). Canvas of options: https://claude.ai/artifact/NDQHtgBMjSRuW5oa7SpRKB. Quetzalcoatl Feathered Gale look (user): SkillVfxStyle.Serpent = SerpentSwoop, a feathered serpent glides from his staff through every enemy (Catmull-Rom path, tapered LineRenderer body); art from the user's Gemini images in Assets/Resources/Serpent (Head.png: 1 unit = neck stub, pivot at the neck; Scales.png: the body strip straightened on its belly line, tiled). Hit effect on the enemies still to choose (currently CFXR4 Wind Trails); the attack-down debuff shows the snail icon. Canvas: https://claude.ai/artifact/NMtJnB4G7P2FRZaFhKWqUC. Burns had no tick look and fell back to the library's effectTick (a poison cloud): Solar Burn (Ra) and Ragnarok's Fire (Surtr) now use CFXR Fire for tick + idle (LaunchRoster .Flames()); Solar Burn colour #ff8a2a. Ra's Solar Flare look (user's sketch, 2026-12-31): SkillVfxStyle.SunBeam = `SunBeam.cs`, one straight fire beam from his sun disc (RangedBeamAttack.FirePosition) across the whole field, starting just above the top enemy and pivoting down past the lowest like a searchlight; each enemy is hit as the beam crosses it (a travelling style: `SkillVfxPlayer.TravelOrder` = highest slope from the caster's grid home spot first, nearer first on ties; battle-sim Bridge has the same TravelOrder, so server hits match). Exported, fixtures re-recorded, 83/83. **Parity re-record gotcha:** in Play mode on SampleScene, disable the VfxTestController + BattleManager first (the bench fight running alongside spoils the recording: 53 fails). Look = his ranged-attack beam (same strip, pulsing orb and sparks) in fire colours at 50% width; user OK'd it 2026-12-31. Burn look: user tried 4 new ones (fire bed, three flames, smoulder, bed + glow) and kept the current small CFXR Fire (2026-12-31); trial code removed. Store fire packs in the 2D renderer: only CFXR Fire and CFXR2 Firewall A draw well. **Test 37 Set's Sandstorm (user, 2026-12-31):** SkillVfxStyle.Sandstorm = `SandstormFx.cs`, a sand whirlwind on each enemy (soft sand puffs on the normal sprite material, flat streaks circling the body, far side behind it), hits at 0.45 s with the skill's smoke burst (`SkillVfxPlayer.ImpactsAt`). A screen-wide dust storm and storm + whirl were tried and dropped. LaunchRoster + asset set, skill-combat.json re-exported, 83/83. **Test 38 Sun Wukong, Seventy-Two Transformations (user, 2026-12-31): RULE CHANGED:** 2 DIFFERENT random enemies (Several/Random/2, was one + one 'elsewhere' that could repeat), 50% physical each, and 50% chance (only if the hit landed) to petrify for 2 rounds = new effect `Petrified` ('Turned to Stone', SkipTurn, control, stun icon, 'Stone!' text). Look: SkillVfxStyle.ClonePop = `ClonePop.cs`, a copy of his Visual (beam script removed, `HeroSpriteAnimator.UseDefinition`) pops up beside each target in a small CFXR Magic Poof, plays his Attack, hit at 0.4 s, vanishes at 0.8 s. Petrified look: new `StatusEffectDefinition.statueSprite/statueTint`, drawn by HeroStatusVfx in place of the hero (hero sprite hidden, no stun stars). Statue art = `Assets/Resources/Statues/StoneWukong.png`, a PLACEHOLDER baked from his Idle frame 0 in grey; the user may generate a real stone Wukong statue: overwrite that file (same name), keep it bottom-centred, transparent. Skill data applied to the assets by a snippet (not Build Launch Roster), LaunchRoster.cs matches; exported, fixtures re-recorded (6 fights include petrify), 83/83. No crumble effect when the stone ends yet. **Test 39 Susanoo Storm Blade (user, 2026-12-31):** SkillVfxStyle.SlashFlurry = `SlashSwipe.Flurry`: 7 quick cuts at random angles, 0.05 s apart, drawn over every hero (`onTop`, 1.3x bolder) on the second strike; no impact prefab burst (the cuts are the impact). `SlashSwipe.Play` gained angle/length/onTop. Asset + LaunchRoster set, exported, 83/83. Second hit raised 80% -> 180% damage (user, 2026-12-31): exported, fixtures re-recorded, 83/83. **Test 40 Thor Mjolnir's Thunder (user, 2026-12-31):** ground slam = existing SkillVfxStyle.EarthShatter (fissure + cracks + rocks under the target, then the front-row 'elsewhere' hits shatter too via PlayImpacts) + the electric hit prefab on each; Thor stays home (no leap). Asset + LaunchRoster set, exported, 83/83. **Test 41 Thoth Scribe's Insight (user, 2026-12-31):** SkillVfxStyle.Hieroglyphs = `HieroglyphFx.cs`, 4 gold line-drawn glyphs (ankh, eye, water, feather, sun, reed; no repeats on one hero) float up around each ally and fade over 1.1 s, plus the outline glow. Asset + LaunchRoster set, exported, 83/83. User asked that the +10% also count for equipped skills: it already did (every SkillState, innate + equips from `Loadout.All()`, rolls through `SkillTrigger.Roll`, which adds `SkillChancePoints`; same in battle-sim); only the skill and effect wording now say 'innate and equipped'. **Test 42 Zeus Thunderbolt (user, 2026-12-31): 'more realistic thunder':** `ChainLightning.cs` rewritten (also Indra's Vajra): LineRenderer strokes on Custom/AdditiveSprite, midpoint-displacement path (33 points, rough 0.22, falloff 0.62, sharp corners), 2-4 side forks that die in ~0.09 s, dim leader during the hop then a white return stroke + pale violet-blue glow + haze, 2 re-strikes (0.07 / 0.15 s, same channel wiggled, new forks), white screen flash on each strike (0.3 sky strike, 0.16 otherwise). Hit timing unchanged (hop arrivals). Visual only: no data change. Tests 43 Armour Breaker and 44 Cleave: kept as they were (user). **Test 45 Disarming Strike (user, 2026-12-31):** Disarm now 2 rounds (EquipSkillGenerator + assets; was 1); look = new `StunMarks.Style.Disarmed` (white sword crossed out by a red slash, bobbing in front of the head, drawn over every hero) + 'Disarmed!' text, set on Equip/Disarm.asset (headMark/applyText) and in the generator. Exported, fixtures re-recorded (several include Disarm), 83/83. **Test 46 Ember Strike (user, 2026-12-31):** fiery slash = SkillVfxStyle.Slash in #ff7a1a + CFXR3 Hit Fire B (Air) 0.35 on the hit, then the usual burn flames (EquipSkillGenerator + asset). Exported, 83/83. Test 47 Executioner's Edge (passive): kept, no visual (user). **Test 48 Heal Breaker (user, 2026-12-31):** kept the original red CFXR2 Broken Heart apply burst (a green cracking heart and a lasting head mark were tried and dropped: 'the red heart break was better'); added only the 'Heal Break!' text. **Test 49 Hush Blow (user, 2026-12-31):** look kept (crossed speech bubble, StunMarks.Muted); Silence now 2 rounds (was 1; EquipSkillGenerator + Equip/Silence + 11_HushBlow assets). Exported, fixtures re-recorded, 83/83. Test 50 Momentum: kept (user). **Test 51 Rending Blow (user, 2026-12-31):** blood-red slash = SkillVfxStyle.Slash #b3121c + CFXR Hit A (Red) 0.35, then the bleed (generator + asset). All single Slash-style cuts (Cleave, Ember Strike, Rending Blow) now draw over every hero (`SlashSwipe onTop`, 1.3x bolder) so a back-row target's cut stays visible. Exported, 83/83. **Test 52 Shield Shatter (user, 2026-12-31): RULE CHANGED:** removes the WHOLE shield (ShatterShieldAction percent 100, was 50), still picks a shielded enemy first (TargetPick.Shielded); no shield anywhere: 25% INT magical (was 50%). Look: `GlassShatter.cs` via new `SkillVfxPlayer.ShieldShatter(target, attacker)` (called by ShatterShieldAction; battle-sim Bridge stub): a pale glass dome, cracks race from the attacker's side while it shudders, then glass shards burst, spin, fall and fade + white flash. The general ShieldBreak (any shield knocked off) is unchanged. Bench: `TestCase.enemyShield` (40 for shield-breaking skills), given at the start of round 1 (the fight clears shields as it starts). Generator + asset, exported, fixtures re-recorded, 83/83. Shards enlarged after the last screenshot (not re-checked). **Shield bubble fix (user, 2026-12-31, all shields):** bubbles were sized from the whole sprite frame (weapons included), so a formation's bubbles overlapped and a back-row hero washed out behind the front row's hex fill. `HeroStatusVfx.MeasureBubble` now max(frame w x0.85, h x0.58) by h x1.02 (was x1.08 / x0.66 / x1.12); rim 0.9, hex cells 0.45 (was 0.9), glow 0.12 (was 0.35). Checked on the bench. **Test 53 Spark Touch (user, 2026-12-31):** bigger zap (`ZapHit`, only Spark Touch uses it): 6 bolts (was 4), longer (0.45-0.7 h), thicker (0.05 h), flash 0.75 h, life 0.34 s, drawn over every hero. Visual only. **Test 54 Stunning Bash (user, 2026-12-31):** 20% chance (was 15%), stun 2 rounds (was 1; only this skill's ApplyEffect duration, the shared Equip/Stun effect unchanged); its WHAM! burst draws over every hero via new `SkillVfx.impactOnTop` (only this skill; other hit bursts stay under heroes in front: user). Generator (`OnTop(V(...))`) + asset, exported, fixtures re-recorded, 83/83. Test 55 Twin Strike: kept (user). **Test 56 Venom Edge (user, 2026-12-31):** toxic green slash (SkillVfxStyle.Slash #5fd11f) on the hit, then the poison cloud. Note: the generator lists a CFXR4 _POISONED_ text burst but the asset has no impact prefab (asset and generator differ; left as is). Asset + generator, exported, 83/83. **Test 57 Assassinate (user, 2026-12-31): RULE CHANGED:** targets the REARMOST enemy (new `TargetPick.Farthest` = farthest from the caster by x, shared with battle-sim; was back-row lowest HP) and the hero dashes PAST it, turns, strikes from behind, then runs home (new `SkillVfx.fromBehind` -> `HeroCombatant.StrikeFromBehind`, one-shot, set in BattleManager for Melee skills; spot = target.x + dir * meleeDistance * 0.7). Generator (`Behind(V(...))`) + asset, exported, fixtures re-recorded (several include it), 83/83. Name colour brightened #7a1f3d -> #ff4d6d (user; also tints its glow), exported. **Test 58 Chaos Chant (user, 2026-12-31):** look kept; the confused attacker now ALWAYS hits its own ally: new effect `Equip/ChaosConfuse` (copy of Confuse, ConfuseComponent 100%, same '#' head mark) used only by Chaos Chant; the shared `Equip/Confuse` (Eris's Golden Apple) stays 50%. Generator fixed to match the asset (when attacked, TriggerSource; it still said 'on turn'). Exported, fixtures re-recorded, 83/83. Test 59 Dispel: kept (user). **Test 60 Earthshaker (user, 2026-12-31): RULE CHANGED:** hits ALL enemies (was front row only), same 70% physical + 15% stun each, same EarthShatter look (generator still said Shockwave: fixed to match the asset). Exported, fixtures re-recorded, 83/83. **Server parity fix (found through Earthshaker's new fights):** battle-sim `RoundStartSkills` / `RoundEndSkills` did not call `AnnounceDeaths()` after a skill (Unity does), so a hero killed by a round-start skill (e.g. Hades's Ambush) fell one action late and 'when a hero falls' skills fired late on the server. Fixed in SimBattleRunner; 83/83. World servers need a rebuild to use it. **Test 61 Fire Arrow Volley (user, 2026-12-31): RULE CHANGED:** real flaming arrows (SkillVfxStyle.Arrow, #ff6a2a streak; BattleManager now fires one arrow to EACH target of a multi-target Arrow skill, hits land with the main arrow) + new Burn (Equip/Burn, 8% ATK/round) for 2 rounds on each enemy hit (only if the hit landed). Generator + asset, exported, fixtures re-recorded, 83/83. Test 62 Guardian Ward: kept (user). **Shield bubble bug (user spotted, 2026-12-31):** the hex cells sometimes vanished (seen on a shielded hero mid-dash): bubbleGlow and bubbleHex shared one sorting order and Unity sometimes drew the glow last, washing the cells out. Now hex = heroOrder-1, glow = heroOrder-2 (HeroStatusVfx). Checked live on the paused frame. Weapons poking past the bubble edge are expected since the tighter fit. Tests 63 Healing Light, 64 Hunter's Mark (equip): kept (user). **Test 65 Meteor Fall (user, 2026-12-31): RULE CHANGED:** 10% each turn (was 20%), still 10% to strike again, on a landed hit Burn 1 round (Equip/Burn) + Stun 1 round (Assets/Heroes/StatusEffects/Stun.asset); impact adds EarthShatter cracks under the target (look only, no extra burst). Meteor art slot: `Assets/Resources/Meteor/Meteor.png` (DONE: the user's Gemini meteor, grey background keyed out + watermark cleared + 320x640, pivot (0.5, 0.23) on the rock, PPU 320; drawn 3.6x the rock size, tail rotated back along the fall; source C:\Users\tonoy\Downloads\Gemini_Generated_Image_6fa99af6c2a49f18.png). Generator + asset, exported, fixtures re-recorded, 83/83. **Test 66 Piercing Spear (user, 2026-12-31): RULE CHANGED:** ignores ALL armour (pen 100, was 30); generator now also has the asset's Thrust look (#4585f2, it was missing). Ranged heroes keep running in for melee equip skills (user: keep as is). Spear made more visible (`ThrustPierce.cs`, only this skill): 40% thicker, longer, slower (0.16 s drive / 0.55 s linger), drawn over every hero, dark outline, 8 bigger shards. Bench: new `VfxTestController.equipHost` (equip-skill tests on any hero; empty = Vishnu). Exported, fixtures re-recorded, 83/83. Tests 67 Purge, 68 Rally, 69 Rejuvenate, 70 Smoke Screen, 71 Sunder: kept (user; Rejuvenate generator now has the asset's OutlineGlow, Sunder's generator lost its fire burst to match the asset). **Test 72 Taunting Roar (user, 2026-12-31): RULE CHANGED:** taunt 2 rounds (was 1), the hero takes 50% less damage (was 15%; skill level scales it, lv 11 = -80%); look kept plain (generator's Ground Hit burst removed to match the asset). Generator + skill + effect assets, exported, fixtures re-recorded, 83/83. **Test 73 Thunderclap (user, 2026-12-31):** the 360-degree Shockwave ring replaced by look A = SkillVfxStyle.ChainLightning (the Zeus lightning hopping enemy to enemy, CFXR3 Hit Electric C 0.45, #7ad7ff, shake); options A-E stay in VfxTestController.LookOptions. A travelling style changes hit order, so exported + fixtures re-recorded, 83/83. Unity `SkillVfxPlayer.ChainOrder` now uses grid home spots like the server (as SweepOrder). **Bench gotcha:** Play mode has domain reload OFF, so the look picker's statics survived sessions and put an old look back in memory on stop (that spoiled one parity recording); now cleared at each Play start (`ResetLookPicker`). Test 74 War Cry: kept (user). **Test 75 Weakening Curse (user, 2026-12-31):** the Weakness debuff's apply burst = Lana `Flash/Flash_blue_purple` 0.09 (was CFXR2 Souls Escape skulls; Weakness asset + generator; only this skill uses Weakness; Queen of the Dead and Vengeful Spirits keep the skulls). Bench impact picker CurseOptions A-E kept for later. Visual only. Test 76 Arcane Focus (passive): kept, no visual (user). **Test 77 Bloodlust (user, 2026-12-31): RULE CHANGED:** the +15% ATK stacks last the WHOLE FIGHT, not cleared at a new 10-round cycle: new `StatusEffectDefinition.survivesCycles` (Unity + battle-sim, exported as `survivesCycles`, editor field 'Survives Cycle Reset'; `ClearForCycle` skips it on both sides), set only on Bloodlust; wording 'for the whole fight'. Exported, fixtures re-recorded (2 cross a cycle with Bloodlust), 83/83. World servers need a rebuild. Look (user): a vivid red outline flare on the hero at each kill = skill vfx OutlineGlow #ff1f3d, no burst (the generator's Skull Head Alt removed). **Test 78 Brutal Crits (user, 2026-12-31): RULE CHANGED:** +15% crit chance added (CritModifierComponent critChance 15, critDamage 30 kept; it was only +30% crit damage, worth ~3% damage at normal LUK). Look kept (passive, no visual). Generator + effect + skill assets, exported, fixtures re-recorded, 83/83. **Test 79 Counter Stance (user, 2026-12-31):** counters did land (5-9 dmg on the bench's 120 HP enemies) but did not read: (1) the attacker was still mid-swing, the Hit trigger waited (no Attack->Hit transition) and fired late on the run home: now `HeroCombatant.FlinchAfterSwing` (set in Unity Combat's counter branch when `IsAttacking`) plays Hit right after the swing, before going home (melee and ranged; visual only, battle-sim untouched); (2) BENCH bug: VfxTestController.Spawn never called `HeroHUD.SetSide`, so bars guessed the team from facing and an enemy's bar turned green on its walk home; fixed (as BattleSetup). (3) the bench did not force counter chances (only skill triggers), so a fight could have no counter at all: `HeroStatusEffects.CounterChance` returns 1 when `SkillDebug.ForceChances` (bench only). (4) "sand" specks around a glowing hero (user spotted): hero sheets carry faint stray pixels (Vishnu Idle_3: ~2100 at 1-10% alpha, bg residue + RIFE), invisible on the hero but stacked 16x by SpriteGlow's outline+halo copies; `Assets/VFX/SpriteSilhouette.shader` now smoothsteps alpha 0.1-0.3 (all glows, all heroes; checked clean on the bench). Counter look + damage kept (user). **Test 80 Critical Eye (user, 2026-12-31): RULE CHANGED:** +25% crit chance (was 10%, Brutal Crits outclassed it; Brutal Crits stays +15% chance +30% dmg). Passive, no look. Generator + assets, exported, fixtures re-recorded, 83/83. Precision (test 85, changed early, user): +10% crit chance (was 5%), attacks still can't be dodged; exported, fixtures re-recorded, 83/83. Test 81 Evasion: kept, wording now '+12% dodge chance'. Tests 82 Fortify, 83 Iron Skin, 84 Last Stand: kept (user; Last Stand shows nothing when it kicks in below 30%, a later idea). Test 85 Precision: look kept (numbers changed earlier). **Test 86 Regeneration (user, 2026-12-31): RULE CHANGED:** heals 12% max HP each round end (was 4%); look kept. Generator + assets, exported, fixtures re-recorded, 83/83. **Test 87 Second Wind (user, 2026-12-31): RULE CHANGED:** heals to FULL HP (100%, was 60%), still once per match below 30%; look kept (green OutlineGlow; the generator's light burst removed to match the asset). Exported, fixtures re-recorded, 83/83. Test 88 Shared Burden: bench gave the hero no teammates (nothing to share); `ForSkill` needsAllies now also counts a ShareDamageComponent effect (2 allies + 3 enemies). Look kept (user). Tests 89 Spirit Ward, 90 Steady Guard, 91 Thorns: kept. Test 92 Unshakable: kept; bench now gives the opponent Stunning Bash for ControlResistComponent skills (there was nothing to resist). **Test 93 Vampiric Aura (user, 2026-12-31): RULE CHANGED:** lifesteal 50% of damage dealt (was 15%); look kept (green heal numbers). Generator + assets, exported, fixtures re-recorded, 83/83. Test 94 Ambush: user wants shadow strikes in place of the red Shockwave ring; bench look picker LookOptions["56_Ambush"] A-D (slash, slash + blood hit, 7-cut flurry, slash + old explosion), waiting for the pick. **Picked 2027-01-01: A** = one red slash on every enemy (SkillVfxStyle.Slash #e0503a, no impact prefab, no shake); asset + EquipSkillGenerator updated, visual only, UNCOMMITTED. **Test 95 Battle Banner (user, 2027-01-01): RULE CHANGED:** +8% ATK to all allies at the start of the battle and one more +8% stack at the start of every 10-round cycle, kept all fight (effect lastsWholeFight + survivesCycles, maxStacks 10; 50 rounds max = 5 stacks); the skill still fires on round 1 of each cycle. Generator + assets (the generator wipes icons: restored by hand), exported, fixtures re-recorded, 83/83. No fixture reaches a 2nd stack yet. World servers need a rebuild. UNCOMMITTED. **Test 96 Clear Mind (user, 2027-01-01): RULE CHANGED:** 25% chance (was 15%); look kept. Exported, fixtures re-recorded, 83/83. EquipSkillGenerator no longer wipes skill/effect icons on overwrite (it set icon = null). **Test 97 Curse of Frailty (user, 2027-01-01): RULE CHANGED:** -40% healing received (was -20%) AND all the target's buffs 50% weaker for 3 rounds; look kept. New effect part `BuffPowerComponent` ('Weaken Buffs', BuffPowerPercent hook) + `StatusEffectInstance.Power` (= Stacks, times HeroStatusEffects.BuffPower on buffs); every buff number in StatusEffectComponents.cs now scales by Power instead of Stacks (shields and max-HP buffs keep full strength: TimedShield doesn't use stacks, MaxHealthPercent left on Stacks). Shared file, so Unity + battle-sim both; sim JSON loader + exporter know the part; new test battle-sim-tests/BuffPowerTests.cs. Exported, fixtures re-recorded, 84/84. World servers need a rebuild. Tests 98 Healing Rain, 99 Holy Ground: kept. **Test 100 Shield Wall (user, 2027-01-01):** the ShieldWall effect's leaf-swirl apply burst (CFXR3 Shield Leaves A) removed, shield look G alone (asset + generator; visual only; Cedar Guardian keeps its leaves). Test 101 Twilight Hex: kept. **Test 102 Vengeful Spirits (user, 2027-01-01):** the skull burst (CFXR2 Souls Escape) removed from the VengefulSpirits effect, buff aura only (asset + generator; visual only). **SKILL VFX PASS DONE (102/102).** Everything from 2027-01-01 is UNCOMMITTED (commits on hold until the user says); world servers need a rebuild for Battle Banner, Clear Mind and Curse of Frailty. **2026-12-31 end of day:** everything committed (c27f804) and pushed on feature/world-map; hosted DEV server redeployed with today's rules (Actions > Server deploy, target Dev, healthy); Android build started with stage Dev (hosted Dev, not sent to testers: download the APK from the Actions run). Staging server NOT redeployed (still yesterday's fight rules). Tomorrow: Ambush pick (A-D), then tests 95-102 (Battle Banner, Clear Mind, Curse of Frailty, Healing Rain, Holy Ground, Shield Wall, Twilight Hex, Vengeful Spirits).
- **2026-12-30 later (same pass):** cropped sheets are fixed from the ORIGINAL Gemini images (D:\God-Autobatter New Art\Heroes\<Hero>, or git `88b783a~1` for Loki/Thoth/Odin) with `tools/art/fix_crops.py <Hero> Anim,Anim` (re-cut wider cells via recut_sheet.py, RIFE, merge timing, keeps hand-set scale/firePoint). Importer: new `<Anim>.anchor = ground` (each frame on its own feet AND ground, for standing clips on a RIFE'd sheet; used on Artemis/Ra RangedAttack). Fixed or redone: Ganesha, Brahma, Heimdall, Baldur, Gilgamesh, ChangE, Aphrodite, Odin, Loki, Thoth, Hades, Ares, Artemis, Freya, Anubis, Ra, Set (see the chat summary in memory). User-checked OK: Durga, Hanuman, Lakshmi, Guanyin, Zeus. Open: Loki Cast may crop; Walk/Run of most heroes still the old two-step art.
- **2026-12-30, animation fix pass (one character at a time, user generates with Gemini, UNCOMMITTED):** audit of all 912 animations (`.ai-game-dev/snippets/AnimAudit.cs`: still loops, cut edges, seams). **Walk = ONE Gemini step looped** (frames that make one step + RIFE, ~0.4 s), **Run = `Run.source = Walk` sped up (~0.25 s), no Run images** (user's choice: Gemini never draws two alternating steps, a leg-guide image failed too). Two-armed heroes: only ask for moves where the weapon arm stays on its own side (raise, chop, lift); cross-body swings/thrusts make Gemini swap hands or grow a third arm. Per sheet: copy into a scratch `<Hero>/` folder with a small import.txt, `smooth_hero.py <Hero> --root <scratch> --out <scratch out>`, copy the sheet + merge its lines into the hero's import.txt, `ProductionSpriteImporter.Import("<Hero>_vN")`. Done: **Shiva** (all 10, two hands), **Vishnu** (redesigned to 2 arms: sword + discus on a finger, no conch; Attack is a salvaged overhead chop, frames 1-4 + 7-8). FightTest no longer lists seasonal heroes. Next: Zeus Idle (prompt given), then the other still idles (list in the audit).
- **2026-12-25: UGS environments.** The Dev stage (Resources/GameEnvironment) signs in to the UGS environment
  `development` (made by the user in the Unity dashboard); Staging and Production use the project's default,
  `production`. The world server takes only its own environment's tokens (`Ugs:Environment`: `development` in
  appsettings.Development.json, `production` otherwise; the token's `envName:` audience), so a dev build can't reach the
  live server. Player ids are the same in both environments (UGS players belong to the project).
- **2026-12-27, performance (profiled every screen, events played, World Map stressed with 150 marches):** allocation-free hot lookups (PlayerBuildings.Get/CanUpgrade, Research.Level/Factor, YagnaBlessings.ExtraOutput, World.TryTile, MarchOf), Samudra troops keep their views and own canvas, Tower floors culled outside the view, battle sounds and damage numbers preloaded. Profiler helper for csharp-exec: `.ai-game-dev/snippets/Prof.cs` (Record / Summary / Spikes; include "Prof.cs"). Also: camps have no time limit (WorldRules.CampDays), squads leave/return at a castle's gate and layer by feet (castle art's bottom outline), Samudra squads walk as hero figures and its clock never runs back.
- **2026-12-26, uncommitted:** Hero XP from every fight, 25 a win / 10 a loss (`EventFights.HeroXpWin/Loss`, `EventFights.HeroXp`: owned heroes only, 5 at most): every `EventFights.Fight` (Arena, Labyrinth, Brawl, Draft, Tower, event bosses, Dragon Feast; PvP pays its own), Barbarian Siege waves (added up, given once a hero), Caravans, Kingdom Knockout, Samudra Manthan, alliance boss/expedition/war reports (the device sends `heroes`, its lineup). No result shows before its fight: Labyrinth/Brawl/Draft redraw only after the battle, Arena and PvP take the state once `SceneTransition` is done. Relic Labyrinth: every room cleared, free walking along the paths, a start node, the campaign's marker (Docs/Events.md 5.1).
- **NEXT (2026-12-25): hero art, one character at a time (Gemini, `Docs/Art/PlaceholderPrompts.md`). Done: Zeus, Athena, Thor, Isis, Loki, Odin, Thoth, Amaterasu, Anubis, Ares, Artemis, Freya, Hades, Quetzalcoatl, Ra, Set, SunWukong, Susanoo, Baldur, Gilgamesh, Heimdall, Poseidon, Apollo, ChangE, Guanyin, Osiris, Aphrodite, Hera, Hermes (2026-12-27/28, all imported + FightTest-checked, UNCOMMITTED: commits on hold). Maui skipped (Gemini refuses: film IP). Ra's beam leaves his sun disc (`RangedAttack.firePoint`). Hero queue DONE (Hermes last, bare hands, no caduceus). RIFE touch-up DONE 2026-12-28 on all 39 playable heroes with art (tools/art/smooth_hero.py -> new <Hero>_vN folders; delete one and reimport to undo). Villains: no skills; Hiranyakashipu, Kumbhakarna, Mahishasura, Raktabija, Ravana (redone) imported from Assets/SpriteSheets/Villains; Bhasmasura too; Humbaba, Narakasura, Sekhmet, Surtr, Thrym too (all 10 melee done); BabaYaga, Circe, Echidna, Eris, Hel, Kronos, Medusa, Pazuzu too: ALL 19 VILLAINS DONE 2026-12-29 (own art, every animation, no skill; sources in D:\God-Autobatter New Art\Villains). RIFE done on villains, beasts (not magenta Ammit/Naga) and High Beasts 2026-12-29; old art versions deleted (un-smoothed originals: git history or D:\God-Autobatter New Art\Heroes|Villains). **2026-12-29 RIFE REDO: the first pass cut Death/Stunned last frames (corner "star" wipe), erased dropped weapons and ghosted weapons on swings; smooth_hero.py fixed (wipe_star, SLIVER, ACTION_SNAP) and all 71 redone from the originals into the same folders + reimported (check: .ai-game-dev/snippets/AnimAudit.cs). Art issues still open (Gemini): Shiva idle still + extra hand, Durga ranged == cast, Vishnu weak attack, still idles, loop seams.** Optional later: leg redo of melee Runs. Next for heroes: Walk/Run batch redo. After every import: overlay each animation on Idle (Death/crouched first frames often need `<Anim>.scale`), drop frames with a 2nd Gemini mark, merged frames need `.frames` + `.rest`. RIFE smoothing (tools/art/smooth_sheet.py) runs on ALL heroes in one batch after the last hero. Fixed 2026-12-27, uncommitted: FightTest Victory preview played one frame (`HeroSpriteAnimator.TryStateTime` read a disabled Animator).** User may move to the Claude desktop app with computer use so Claude drives Gemini itself (as for the villains). Check each skill before its Cast prompt. Walk/Run of all heroes lead with one leg only: batch redo later. Digging dust on the World Map (`MarchSquadView` Mode.Dig) is in but uncommitted until seen on the real map.
- **2026-12-29 (uncommitted):** server reset no longer races a sync (`GameSave.ServerResetPending` guards SaveSync); /debug/reset-me also clears dig_scout, moksha, brawl, draft_team, draft_run, labyrinth_run. Tutorial: coin pill held at the Shrine tap, arrow kept clear of the callout (`OnboardingOverlay.KeepBubbleOffPointer`), Shiva and Cleave cards lit (`HeroesScreen.Tile`, `SkillsScreen.Tile`, skills intro before Combine). Local admin data (not in git): Dev dev_1.0 startCoins 200, 02_Cleave live + in pool (it was off, so the tutorial skill pull was random). Enemies all at hero size (LaunchRoster no longer scales). World Map: a march shows one figure (own: highest level), builds and research finish on the map too.
- **NEXT (2026-12-24): build the UI canvas changes in Unity, checklist `Docs/CanvasChanges.md`** (canvas first, then Unity; the user checks in Unity).
- **NEXT (2026-12-24): Oracle server setup, whiteboard https://claude.ai/artifact/YERKWhQyscHwtpxMtTGQj9** (6 phases; orange = doing now, gray = done).
  The user knows nothing about servers: decide for them, give click-by-click steps for what only they can do. Decided: DuckDNS (free) `godsautobattler.duckdns.org` (api. and admin. in front of it resolve too; its IP is still the user's home one: set it to the server's on duckdns.org), start fresh (no data copy).
  **2026-12-25: account upgraded to Pay As You Go, and the VM exists: `gods-server`, 2 OCPU / 12 GB, public IP 140.245.200.16, SSH `ssh -i ~/.ssh/gods_oracle ubuntu@140.245.200.16` works. DuckDNS points at it. LIVE: https://api.godsautobattler.duckdns.org/health (Postgres) and https://admin.godsautobattler.duckdns.org (Caddy HTTPS), Docker on boot, `/debug` 404.
  On the server: sparse clone in `~/gods` (feature/world-map), secrets in `~/gods/deploy/.env` (admin login copy on the PC: `~/.oci/server_admin_login.txt`). Update = `cd ~/gods && git pull && sudo docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build`.
  The hosted admin started with only Production v7 (repo blueprint); ran make-dev-default there (Development/Dev_Default) and made Staging `dev_1.0` a copy of Dev_Default (user: use Dev_Default; it is what Staging builds ask for). GameEnvironment Staging = the two URLs; build testers' APKs with Tools > Environment > Staging. Backups: `~/backup.sh` nightly 21:00 UTC (cron) = pg_dump + the gamedata volume, 14 nights in `~/backups`, uploaded to Object Storage bucket `gods-backups` (write-only link `~/.backup_url`; copy `~/.oci/backup_upload_url.txt` on the PC, expires 2036). Restore: `docker exec -i gods-db-1 pg_restore -U gods -d gods_world --clean < db_X.dump`. Android CI forces stage Staging. Not yet: a phone build tried against it; the server updates only by hand: Actions > Server deploy (`.github/workflows/server-deploy.yml`, secrets SERVER_SSH_KEY = a key whose authorized_keys line forces `~/deploy.sh`, SERVER_KNOWN_HOSTS); main fast-forwarded to feature/world-map 2026-12-25 for the button. Server `SelfReset=true` (compose): Staging "clear all data" wipes the caller on the server too (set false before public launch). Cheat menu INFO tab (`DebugInfo.cs`): values + last 25 warnings/errors, COPY. Android reinstall restores PlayerPrefs (Auto Backup), so an old save can come back and seed the server. Fixed: the start popup was tutorial gifts given on the device before sign-in finished (`Account.Ready`). Reset restarts from Boot. Profile (name, avatar, lineup, loadouts, tutorial steps) in `player_progress.profile_json` (`SaveSync.Profile.cs`). Hosted `FreshAccounts` (default off only in Development): a new account ignores the device save and starts fresh (name/avatar kept, tutorials again); the device drops queued changes at the first visit. Tests: test_profile.py, test_fresh_accounts.py. Tutorial end = server paid finish_gift (starts the new-player run; the device "start" only for older accounts). Activity is counted where the server acts; the device may only report scout. Admin Players page (`server/public/players.html` -> /players-api -> World `/admin/players`, key `WORLD_ADMIN_KEY` = `AdminKey`). Lineup tutorial: blueprints without onboarding.lineupHints read all-zero (fixed in code + data). Event letters hold their prize until Claim (`EventBoards.MailHeld`, `event_mail.held`, `/events/mail/claim`; game `PlayerMail.EventClaimPrefix`); test players auto-claim them (harness `auto_claim`), test_held_mail.py checks the holding. Chat read positions in memory (ShardChatSync), server returns the newest 50 from scratch. test_signin "made-up time zone" fails in the UTC evening (+14h is tomorrow): a test-timing bug, not fixed. Hosted Dev server (2026-12-26): compose service `world-dev` (Development mode, database `gods_dev`, reads the admin's `Development/dev_1.0.json`), https://dev-api.godsautobattler.duckdns.org; one admin page for all; Players page has a Testers/Dev switch (`?env=dev`, `WORLD_DEV_ADMIN_URL`). Unity Tools > Environment: Dev (local servers) / Dev (hosted server) / Staging / Production (`GameEnvironment.devEditorUsesLocal`); Android build input `stage` Dev or Staging (Dev builds skip Firebase: download the artifact). Staging (2026-12-26): staging-api. (api. also answers until testers update), no cheats (SelfReset off, game cheats 0), no test purchases (Staging data gameRules.purchases.mock=false, game mockPurchases 0), NoBots (no map bot castles: cleared on the first map request; no Arena/PvP bots), reads the admin's Staging/dev_1.0.json. AllEventsOpen still on. Server deploy input target Dev/Staging/Both (deploy/server-deploy.sh = the server's ~/deploy.sh). Production (api.) far later. Nightly backup also dumps gods_dev. Still trusted from the device (documented shortcuts): alliance boss damage / expedition win / war stars, castle power (caps boss damage), scouting.**
  Oracle account `tonoychan`, India South (Hyderabad), MFA on. SSH key on the PC: `~/.ssh/gods_oracle` (public half also on the Desktop). Doing: 2.1. The $1 budget alert (1% of actual spend) is done. The VM form is filled in (gods-server, A1.Flex, Ubuntu 24.04, new VCN + public subnet, our key, no public IP yet: add an ephemeral one after) but Hyderabad is "Out of capacity"; the auto-retry script `~/.oci/get_server.py` (venv `~/.oci/venv`, API key + config in `~/.oci`, log `get_server.log`, IP lands in `server_ip.txt`; Desktop "Get Oracle server.bat" restarts it) asks every minute for 2/12 then 1/6 and never makes a second machine. It made `gods-vcn` + igw + public subnet `gods-public`. A new API key is refused now and then (401) for its first minutes. Never use another region: Always Free is home-region only.
  **1.1 done, uncommitted:** the server had never run on Postgres. `SetParam` rewrites `$name` to `@name` for Npgsql (set CommandText BEFORE its params),
  `shard_chat` uses BIGSERIAL / `RETURNING id`, `Bootstrap`'s upsert says `players.wallet_seeded`. No migrations table: the `ADD COLUMN IF NOT EXISTS` checks
  are enough (a second start leaves the schema identical). Tests on Postgres: set `WORLD_TEST_PG_BIN` to a Postgres `bin` folder (server on localhost:5432,
  user gods / gods_dev); each test gets its own database; `harness.pg_dialect` rewrites the tests' `json_set` / `PRAGMA`. All 48 pass on Postgres and SQLite.
  A portable Postgres 16 is in the agent's scratchpad (not installed; may be gone after a reboot).
  **1.2-1.4 done, uncommitted:** the admin tool writes only to `GODS_DATA_DIR` (`server/lib/dataDir.js`; unset = `server/data` + `server/blueprint.json`
  as before; an empty folder is seeded from the repo's blueprint.json), the world server reads `Gacha__BlueprintPath=<that>/blueprint.json` and re-reads
  it on change. Hosted (`NODE_ENV=production`) the admin tool refuses to start without `ADMIN_BOOTSTRAP_EMAIL` / `ADMIN_BOOTSTRAP_PASSWORD` (12+).
  Stack: `deploy/docker-compose.yml` + `deploy/Caddyfile` + `deploy/.env.example` (`deploy/.env` is gitignored), `server/Dockerfile`; only Caddy has ports.
  Fixed: `world-server/Dockerfile` left out skill-combat.json (fights without skills); the world server now trusts the Caddy container's X-Forwarded-*.
  Not run yet: Docker isn't on the PC, first start is step 4.2 on Oracle.
  **Review 2026-12-24 (uncommitted):** fixed for hosting: battle-sim compiles 6 files from `Assets/Scripts/Battle` + `Skills`, so the
  Dockerfile copies those two folders and the server's sparse checkout needs them; `appsettings.json` "Urls" beats `ASPNETCORE_URLS`, so
  the containers set `Urls` (else the world server listens on localhost only). Every route needs a UGS token, every `/debug/*` is
  Development only (so no cheats on the hosted server). **Open before a public launch:** `/wallet/grant`, `/heroes/grant*`, `/skills/grant*`,
  `/heroes/add-xp` let any signed-in player give themselves anything (the device decides campaign, quest and mail rewards), and
  `/gacha/summon` honoured any `forcedHero`. Fine for trusted testers. **Being fixed: `Docs/ServerRewards.md`** (user: fights move to
  the server, the mock store stays on for testers). Step 0 done (584a1d0): forced pulls tutorial-only, purchases labelled + admin switch, grants logged. Step 1: claim ledger +
  sign-in on the server done (443dd5e); tutorial gifts on the server done (79ea996); producer collects on the server done (83e19e4); Town Hall gems, Kubera market, gems-to-coins on the server done (3a1496a); Gurukul + Tirtha on the server done (690eaa7): step 1 done. Step 2 (campaign fights on the server) done (48acffb): server fights, pays, keeps stars + cleared level; the device plays the record. Step 3a, the Arena on the server, done (server b2df9e5, device f0c5262). 3b PvP on the server done (server 04fe98e, device 505b751): step 3 done. Step 4 (quests on the server) built, uncommitted: tests pass; Play mode checked (server counted 4 collects + 2,000 coins spent, Claim on the screen, Divine Path +20 a claim, the first daily chest paid the dev blueprint's 1,000 coins + Shiva, Story 1-1 paid 200). Not seen: a day turning over with the screen open. Step 5 mail done (Welcome letter + starting resources paid by the server, Play mode checked); real store receipts wait for a Play Console account. Step 6 first part done: the Store and Deals sell and pay on the server (Play mode checked, no grants sent). Step 6 done: the grant routes are refused outside Development (hosted = Production). Docs/ServerRewards.md is finished except store receipts (needs a Play Console account).
  the 6 shared Unity files), game code 45 -> 0, old CFXR meshes re-saved. `WorldMapCamera` no longer turns touch off unless it turned it on
  (hundreds of "EnhancedTouch API is not enabled" while the map loaded). Admin: `Development/Dev_Default` = the committed blueprint
  (`npm run make-dev-default`). Seen in Play: a 3-hero squad (power 1,079) lost to a level-1 Minotaur, likely balance, not checked.
- **2026-12-24: new orders for a camping squad (user), uncommitted:** tap your squad camping on empty ground: the tile card shows Attack, Guard, March, Return.
  The first three ask for a tap on the map; the squad marches from its camp, then walks home to the castle (`returnSeconds` / `March.returnTicks`, `March.HomeFrom`).
  Server `POST /world/march/order` (`WorldMarchService.Order`), game `WorldMapController.Orders.cs`, offline `LocalWorldService.Order`. Allies may guard a caravan now (`Caravans.Friendly`).
  Tests: `test_march_order.py`, `test_caravans.py` (updated for ally guards), `test_camp_march.py`, `test_building_window.py` pass. Checked in Play mode at 2800x1272 (card, March from the camp, Return). Not checked: Attack and Guard taps in Play mode, 1920x1080, a phone.
- **2026-12-24: every line of `Docs/CanvasChanges.md` is built** (Town Hall gem claims, Research one panel, short amounts, Lineup, Battle result / Defeat,
  Find panel, Beast card, Honor Shop, Loading). Waiting for the user to check them in Unity; new canvas comments go on that list. Town Hall claims are kept
  on the device (`townhall.claimed`, like the quests'). `Tools > UI > Parchment > Rebuild World Map HUD only` rebuilds the map HUD without the scene.
  Agent helper `.ai-game-dev/snippets/Rebuild.cs`. Not checked: a phone, 1920x1080 for these screens, a Town Hall save high enough to see Claim.
- **Before: NEXT (started 2026-12-22): 19 events, one at a time. Plan, status and decisions: `Docs/Events.md`.** Design board first for every screen.
- **2026-12-22: fixed, a castle burned after a defence that held** (bot attacks, `LocalWorldService.BotAttack`): only a beaten castle takes a hit now, as on the server.
- **Testing in Play mode on a copied `game.db`:** back up the save, pair it with a FRESH copy each time (the save's unsent wallet changes are sent again otherwise: "out of step"),
  and after restoring the save run `EditorUtility.RequestScriptReload()`: the editor keeps the game's state in memory between Plays.
- **2026-12-22: fixed, guard and demon camp fights couldn't be replayed:** `QuickBattleSim` recorded a villain whose skill came from the catalog without it. Replays saved
  before stay refused. Server tests that fight must run a build INSIDE the repo (`world-server/bin`): one built elsewhere finds no skill data and fights without skills, silently.
- **2026-12-22: fixed, event cards and the token Shop on the World Map** did nothing or threw: `EventLook.open` points at the Town's screens. The map now goes through
  `TownController.OpenEvent(type)`, which loads the Town and opens the screen there. A new event with a Town screen needs nothing extra.
- **2026-12-22: events 3.1 Battle Honors, 3.2 Asura Invasion, 3.3 Treasure Hunt, 3.4 Alliance Duel and 3.5 Moksha Patam are built: phase 3 is done. So are 4.1 Mirror Brawl (and a Reroll in the Arena) and 4.2 Kurukshetra Draft: phase 4 is done. 5.1 Relic Labyrinth is built. 5.2 Samudra Manthan is built too, its battlefield is a small World Map (5.2b in Docs/Events.md). 6.1 the summon festival is built (2026-12-23). 6.2 the Barbarian Siege, 6.3 the Dragon Feast and 6.4 the Kingdom Knockout (bets with laurels, a coin that must never be sold) are built. 5.3 several kingdoms and 5.4 the Kingdom War are built: all 19 events are done. Open: merging quiet kingdoms (5.3b), titles (champion, prophet, siege, dragon), the live schedule** (Docs/Events.md). Details: Docs/Events.md. Not checked: a phone, two real games
  at once. To rebuild only the map HUD prefab without touching the open scene: `MakeWorldMapHud` + `SaveAsPrefabAsset` (the menu item also rebuilds the map scene).
- **2026-12-23: caravans and the daily depot limit are built (approved by the user).** 9 won raids a day on Coin / Food / Wood / Stone Points, all four together; a loss is free, squads on their way count, beasts have no
  limit. A win sends a caravan with 30% more, 5 to 15 minutes on the way: a squad meets it where it will be (`Caravans.Meet`), the first raid takes all, own alliance can't, 5 Honor or 10 + guard power / 1,000, losers rest
  15 minutes; the owner's squad can guard it and is home with it. Bots (4 caravans, 35% raids on players') only in Development. Server: `Caravans.cs`, `GameDatabase.Caravans.cs`, march targets start with `v`; test
  `test_caravans.py`, also with `CARAVAN_BOTS=true`. Game: `Caravans.cs`, `WorldMapController.Caravans.cs`, the strip on `SiteCardView`. Debug menu: DEPOT RAIDS: TODAY AGAIN, CARAVAN: SEND ONE. The squad is picked in the
  Squads panel, not on the card as drawn.  Known limit: a raider whose game is closed on the way can come too late (fought when their game asks, like a castle attack).
  Checked in Play mode at 2800x1272. Not checked: 1920x1080, a phone, two real games, Postgres.
- **2026-12-23 (evening): placeholder art in progress.** Map/event lot 1 is FINAL and saved (green-screen sources, not imported yet) in
  `Assets/Art/MapSource/`: CampSmall, CampBig, BarbarianCamp, DigSite, DigRich (slab repaired by hand to match DigSite), Caravan (isometric,
  drawn facing bottom-LEFT: mirror on import), GovardhanHill, KrishnaLifting (finger recoloured). Import still to do: key the green, replace
  `Resources/Map/*`, wire `BarbarianCamp` (now `CampBig`), Krishna and the hill (move Krishna ~90 px left in `HyperCasualKit.LiftGovardhan` so the
  fingertip is under the hill's centre). Icon-sheet name files `Assets/UI/IconSheets/Relics1-4.txt`, `Skills1-9.txt` are written.
  Villains are made by the agent driving the Gemini desktop app (computer use), saved in `D:\God-Autobatter New Art\Villains\<Name>\`:
  11 animations each (Idle, Walk, Run, Attack, RangedAttack, Cast, Hit, Stunned, Death, Victory, MenuAction; MenuAction is NOT in
  `HeroAnimation` yet), facing LEFT, ~60% of the cell, blue weapons. Done: Hiranyakashipu, Kumbhakarna, Mahishasura, Ravana (all 11);
  Raktabija has Idle, Walk, Run, the other 8 wait (Gemini stopped making images 2026-12-23). 14 villains not started. Every sheet: start and
  end in the Idle pose, checked against the Idle sheet (size, feet line, edges, weapon hand).
- **2026-12-23: art for every placeholder: `Docs/Art/PlaceholderPrompts.md`** (map and event pictures, 30 heroes, 19 villains, relics, skill icons; the user makes them with Gemini). To do with the first batch: the importer must read
  `Assets/SpriteSheets/Villains` into `Assets/Heroes/Enemies`, the icon sheets `Relics1-4` and `Skills1-9` with their names files. **Part 1 (map, Krishna and the hill) is in:** sources in `Assets/Art/MapSource`,
  cut by Tools > UI > Import Map Pictures into `Resources/Map` and `Art/Events`. The caravan's picture faces LEFT.
- **2026-12-23: admin, Live ops > Game rules** (blueprint `gameRules`; what is missing = built in, so old versions need no change): switches and numbers for the depot limit, caravans, alliance research (daily limit, coins per
  level, coins per alliance coin) and the 3-2-1 countdown. Server: `GameRules.cs`, read live. Game: depots and caravans come with every `/world/tick`; research and countdown from the blueprint it loads (`BlueprintLiveOps`), so
  they need `ServerBlueprintSettings.fetchOnPlay`. A new feature's switch: a line in `GAME_RULES` (`server/public/liveOpsAdmin.js`) and in `GameRules.cs`.
- **2026-12-23: four changes (user):** a mail counts as read as soon as it shows (no NEW tag kept until a tap), and the World Map's badges follow at once (`WorldMapHudView` listens to `PlayerMail`, `PlayerInventory`,
  `PlayerQuests`, `LiveEvents`). Every fight in the Battle scene starts with 3, 2, 1, Fight! in real seconds at any speed (`LevelBattleController.Countdown`, in the BattleHeader prefab; a tap starts at once, pause holds it).
  Alliance research is paid with coins: 20,000 x level (was 1,000 alliance coins x level), 1 alliance coin back for every 100, at most 20,000 coins a day a player in whatever alliance (`FundResearch`, the same numbers in `AllianceService.cs`; user, 2026-12-23). The World Map's header shows Food, Wood
  and Stone (from the Quarry on) beside the coins; the coordinates moved next to the player.
- **2026-12-23: events open with the Town Hall** (`EventLevels.cs`), locked ones are "Coming soon" cards. The event plan runs in rounds of four weeks (`weeks` in the schedule, live too) and Kubera's Wheel is built, see Docs/Events.md. The user will redo the home screen's layout (button places) later: don't start it unasked.
- **2026-12-23: every screen checked** at 2800x1272 and 1920x1080 with `.ai-game-dev/snippets/UiAudit.cs` (include it in csharp-exec in Play mode: `UiAudit.Screen(name, TownController field)`
  opens a screen, saves a picture in `Temp/UiAudit` and lists cut, overflowing and overlapping texts). Conventions now the same everywhere: panels end 24 above the bottom edge; buttons, tabs and titles
  are never all capitals; HUD pills over the town and the map are `Pill_DarkSolid`. An event screen opened for the first time is empty until the server answers (`ScreenWait`: `Wait` in Open, `Ready` in
  Fill): a new one must do the same. Check new screens at 1920x1080 too: five overlaps showed only there. Stand-ins until Kartikeya exists: Athena (Duel), Ares (Knockout), Thor (Kingdom War).
- **2026-12-23: fixed, the admin couldn't save** (the page refused the tutorial's enemies) **and would have removed newer events:** it opens `<version>.draft.json` when there is one,
  and an old draft hid what was added to the saved file by hand. A save leaves no draft now; before editing a blueprint file by hand, look for a draft beside it.
- **2026-12-23: the debug menu has tabs** (`DebugMenu.Tab`, then `Add`), and a GAME DATE cheat: `GameClock`, see "Testing events" in Docs/Events.md. A server restart brings today back.
- **2026-12-22: real alliance members join rallies, in every environment; bots only in Development** (user's decision). `POST /world/march/start` with `rallyOf` = the
  leader's march: the squad gets its own `world_march` row (`rally_of`), goes with the rally and walks home to its own castle. Five squads; a member takes a bot's place.
  The first of its players to tick has it fought (`WorldRallyFightService.Fight`, under `Gate`), pays all at once and keeps each one's report in `result_json` until they ask.
  `WorldRallyRules.Bots` (server: Development, setting `RallyBots`) / `RallyRules.Bots` (game: stage Dev); without bots the gather is 5 minutes, with them 1. Starting one
  posts in alliance chat. UI: the rally pill on the map shows an ally's rally, its tap opens the boss card with Join rally. Test: `test_rally_join.py`, also with `RALLY_BOTS=0`.
  Not checked: two real games at once, Postgres. A far ally's walk isn't waited for (shortcut in `StartMarch`).
- **2026-12-22: castle battle mails show every gain and loss:** a won raid lists all its loot on the mail row; "Lost in the raid" also shows for one resource, and for raids by
  real players (read from the notice's "Lost: ..." text, `OnlineWorldService.Notice`). Nobody home = no replay = still a System mail with the text only.
- **2026-12-22: one alliance per player in every alliance activity** (user's rule): `alliance_tie`, see Docs/Events.md 3.0.
- **2026-12-22: fixed, the Town broke when the blueprint server (port 3000) was off:** `PlayerInventory.ShardsPerUnit` and
  `BlueprintLiveOps.ShardsPerUnit` called each other forever without a blueprint. A fallback must use the `Legacy...` constant.
- **2026-12-22: fixed, the admin refused every save** since the launch roster: the tutorial's enemies (Draugr, Rakshasa) aren't heroes;
  `validate.js` now takes anyone in `hero-combat.json` there.
- **2026-12-22: villains outside the campaign (user's request).** They replace heroes in alliance expeditions, Coin / Food / Wood / Stone
  Points, the first guards of Neutral-Buildings, beside beasts, and two stand behind each High Beast (level 5 a tier). Bot castles, alliance
  members' building lineups and rally allies keep heroes: they are players. `BeastTypes.Villains(key, count)` picks them, the same code and
  list order in Unity and world-server, so a scout report shows who will fight; keep the two in step. No equipped skills, their own
  innate skill on. In a rally only the High Beast's HP carries over (`record.rightHp[0]`: it must stay first in its team). High Beast HP
  now 2,800 x2.47 a tier (T5 still ~104,000), as the villains slow low rallies. Measured old against new: beasts and points need at most
  ~4 hero levels more, expeditions at most 4; rally length about the same. 25 of 25 server fights end the same in Unity.
- **2026-12-22: the campaign is fought against the 19 villains only (user's decision).** No beasts or high beasts in X-1 to X-10; the user
  will make boss levels with beasts later (X-11, e.g. 1-11): NOT built, don't add them unasked. The "...Foe" assets stay for that. Nobody
  appears twice in a level; X-5 / X-8 have their lead villain, X-10 its boss, and a boss is an everyday enemy only in later areas
  (`CampaignLevelGenerator.Areas`). Strength lowered (AreaStart 1.14, was 1.23) as villains hit harder than beasts. Villains still
  borrow beast or hero pictures until their art is made, so many still LOOK like beasts.
- **2026-12-22: "Spend coins" quests count online summons** and founding an alliance: the server takes those coins, so
  `PlayerInventory.SpendCoins` (which reports the quest) never ran. Any new purchase paid on the server must report `Quests.Spend` itself.
- **2026-12-22: no bot on the World Map is stronger than a player could ever be (user's rule).** Bot squads (castles, building
  guards, rally allies) are at most five level 60 Mythic heroes (`TeamOfPower`, both copies: no more boost past that), with a rarity
  that allows their level. Building guards on the server come from the attacker's five best heroes (were sized from the whole
  account: up to 69,000 a squad for a 46,000 account; a squad tops out near 9,100). Castles stop at `MaxBotPower` 500,000 (a maxed
  account is ~525,000: raise it when heroes, skills or building levels are added). Test: `test_bot_limits.py`. Beasts and
  rally bosses are monsters, not covered.
- **2026-12-22: bot castles follow each player's progress.** Every player sees them at 70-130% of their own power
  (`WorldCastleRules.BotPower`; the stored power, 300-2,500, is only a rank), also in the alliance lists. Defenders = that share of the
  player's five strongest heroes (`BestFivePower`, Unity `SquadShare`), whatever squad is sent; no equipped or signature skills on
  either side (`CastleTeam` had both, so scouted and attacking bots were stronger than fought ones). Loot rate now 10 Food, 10 Wood,
  8 Stone per power (5% of it); Honor from the defenders' power. Offline maps: `LocalWorldService.Refresh` scales them.
  Measured with the user's five best heroes: wins nearly all up to 1.0, about 2 in 3 at 1.15, rarely at 1.3. Bots attacking the
  player are this strong too. Alliance wars against bot clans still use the stored power.
- **2026-12-22: castle loot in scout reports, bot castles give resources, NEW tag in Mail.** A castle's scout report shows
  "Loot if you win" (`ScoutReport.loot`, `LootView`). Real players: the server counts it with the same rule the fight uses
  (`WorldCastleRules.PlayerLoot`: 3% of coins, max 15,000; 5% of Food / Wood / Stone above the Storehouse's raid-safe amount, max
  50,000 each). Bots: `BotLoot`, now also resources (rate: see above; same numbers in Unity
  `WorldRules.BotLoot`). A beaten castle burns on the winner's map at once; a server notice (raided, scouted) makes the
  defender's game refresh castle and wallet. Test: `test_castle_loot.py`. Mail rows: a red NEW tag instead of the dot, until
  tapped; the mail the screen opens by itself keeps it while open. Badge = NEW mails + unclaimed rewards.
  Not checked: the defender's screen with two real games running.
- **2026-12-22: the launch roster (user's workbook "Hindu Gods & Goddesses 2.xlsx"; every hero, enemy and skill: `Docs/Roster.md`).**
  - **40 heroes**, 30 of them new. `HeroDefinition` has `role` (Tank / Healer / Support / Attacker), attack style, `magicalMelee`,
    `artFrom` (placeholder pictures; importing a hero's own art clears it) and `seasonal` = switched off. The 20 old heroes not
    in the 40 are seasonal: `GameCatalog.seasonal`, found by name only; players keep the ones they own, hidden
    (`PlayerInventory.OwnsHero` is false). To bring one back: untick `seasonal`, Refresh Game Catalog, export both combat JSONs,
    `node server/scripts/launch-40-heroes.js`. Old innate skills keep their assets, unused.
  - Data: `Assets/Editor/Heroes/LaunchRoster.cs` (Tools > Heroes > Build Launch Roster resets heroes, enemies and skills to it).
  - **34 campaign enemies** in `Assets/Heroes/Enemies` (`GameCatalog.enemies`), campaign only; "...Foe" = a beast that also
    lives on the World Map. All 100 levels come from `CampaignLevelGenerator` (Area 1 too). Difficulty before / after is within a
    few hero levels: Tools > Levels > Measure Difficulty.
  - New skill parts, same code in Unity and battle-sim: Revive, Steal Buff, Pull Forward, Intercept, Rage, Skill Chance, actions
    that go "elsewhere", passives for the team. 24 parity fights cover all 74 innate skills.
  - Server: `playable` in hero-combat.json; bots, summons and squads use only those. World beasts and rally bosses keep their old
    strength (`BeastTypes.UseMonsterStats`). Rally boss HP raised to match what the new heroes
    deal in a five-squad rally (measured against the old version: +4% at T1 to +18% at T5): 3,700 x2.303 a tier, T5 ~104,000.
  - UI: `RoleBadgeView` (hero cards, hero page, Lineup), team tags one under the other on hero cards (campaign, Arena, PvP,
    Ranked, squads), Auto = 2 tanks, 1 healer / support, 2 attackers (`LineupController.PickTeam`).
  - OPEN: art for 30 heroes and 19 villains; own skill icons (borrowed now); the user's review of the enemy skills.
- **2026-12-22: Battles tab in the Profile popup** (approved design: https://claude.ai/artifact/NWHNL7g8ALTphTSBkriP8u):
  the last 100 fights of every mode, both teams with damage, the battle log and Watch replay. Data: `BattleHistory`
  (`battles.json` beside the replays, this device only), filled by `PlayerMail.SendReport` (Arena, PvP, World Map, defences)
  and `LevelBattleController.Remember` (campaign, alliance fights: shown under All only). UI: `BattlesPage` + `BattlesView`,
  built by `HyperCasualKit.Battles.cs` (Rebuild Profile). The log and damage aren't stored: opening a fight runs it again
  unseen (~0.1 s in the editor). Mail reports have Watch replay, rally squads a Watch each. A real player's attack on a
  castle or building now reaches the defender (`world_notice.replay_id` -> `OnlineWorldService.Notice` -> a battle report;
  `MailReport.mineRight`: the player stands on the right). Arena / Ranked defences are decided by numbers: no replay.
  Not checked: that notice inside the running game (only by `test_replay.py`), a phone build.
- **2026-12-22: skip and replay.** The Skip button sits beside the speed button in every Battle scene fight (hidden in the
  tutorial and once the fight is over). No skip on the tournament bracket, by the user's choice: players may change their
  lineup between rounds. Skip:
  `LevelBattleController.Current.CanSkip` / `.Skip()` fights the same seed again at once, same result as watching. Replay:
  every fight makes a `MatchRecord` (teams with final numbers, seed, ending). `Replays.Watch(id)` plays it in the Battle
  scene and returns to the scene it came from (no rewards), or returns the message to show; `Replays.Last` = the last fight
  on this device. Ids: `MailReport.replay` and `RallySquad.replay` (one per squad); "d..." = a file on the device (100
  kept), else the server's `fight_replay` table (30 days, `GET /world/replay/{id}`). It is fought unseen first and refused
  if the ending differs, so a change of combat rules, skills or summons can retire older replays. Server fights now use
  the player's own formation (`Formation.cs`). Two editor / server differences fixed: a hit of exactly x.5 rounded either
  way (all fight rounding goes through `CombatFormulas.Round`, both copies), and server burns / heals over time ignored the
  caster's buffs. Tests: `test_replay.py`; with `REPLAY_DUMP=<dir>` its records can go through `Replays.Check` in Play mode
  (129 of 129 end the same). `WORLD_TEST_PORT` lets server tests run side by side. Not checked: a phone (IL2CPP) build.
- **2026-12-22: rally bosses.** T1 has 3,500 HP (was 20,000) growing x2.24 a tier to the same ~88,000 at T5; bosses saved
  before keep their share of HP. Bosses don't use Bloodthirst (its 15% heal per fallen hero undid whole squads: Cerberus,
  Jormungandr, Orochi, Vritra). Their power on the card and in scout reports counts their HP (`Pvp.UnitPower`). Test:
  `test_rally.py`. Fights read the skill data from the repo: a server build outside it fights without skills. Rally
  results are battle reports in Mail (`RallyReport`, squads with avatar + damage); other march letters show their rewards
  as tiles (`PlayerMail.SendReceived`). March tracker: a rally can be called off while it gathers
  (`/world/march/cancel-rally`), its arrow lists the squads, and the march rows scroll. A rally has at most
  5 squads, the leader's included (`RallyRules.MaxSquads`); after a lost one only heroes that died go down. Rally
  joiners are still bots made up by the game (`BuildRallyJoinedJson`); real members can't join a rally yet.
- **2026-12-22: the admin page's Town systems and Gacha numbers work.** The game reads `townSystems` (`BlueprintLiveOps.Or`:
  0 = built-in) and the world server reads the same blueprint (`world-server/Blueprint.cs`, read again when the file
  changes): summon price and odds, shards per unit, Yagna, Town Hall features. In Development it follows
  `server/data/workspaces/Development/dev_1.0.json` (`appsettings.Development.json`), the version
  `ServerBlueprintSettings` loads: **change both when the game moves to another version.** Hosted: `server/blueprint.json`.
  Test: `test_blueprint.py`. Not wired: the Town buildings tab's "Global tuning" (costs, times, max level) is still code.
- **2026-12-22: audit of every bonus** (Yagna, Workshop, Storehouse, all research lines, alliance research, held
  Neutral-Buildings, Gurukul / Tirtha / Market levels, beast twists). Fixed: held buildings' hero stats follow the
  server's alliance state every poll (`mine.held` -> `WorldBonus.SetHeld`; before only when the map opened); their hourly
  coins lost the fraction every minute; a lost beast fight gives 25% XP on the server too.
- **2026-12-22: Yagna blessings on the server** (`/town/bless`, `Town.Bless`): before, the server's full build / research
  time replaced the blessed one. The blessing travels in the buildings JSON; `YagnaBlessings.ApplyServer` takes it.
- **2026-12-22: Coin / Food / Wood / Stone Points can be scouted.** They open the beasts' card (`SiteData`: Scout, rewards,
  Raid, Share). A scout report reaches Mail in every scene (`WorldPoller` ticks the Hamsa away from the map).
- **2026-12-22: attack reports list every reward** as tiles ("Rewards received", `MailReport.rewards`) with Honor, XP and
  heroes down as text (`MailReport.info`). Mails sent before have neither.
- **2026-12-22: march results reach Mail at once, in every scene.** `WorldPoller` (made at launch, never destroyed) does all
  `/world/tick` polling; the open World Map takes its reports through `WorldPoller.OnMap`. Away from the map it asks only
  once a march is due. Rewards panel: only on the World Map with nothing open (`WorldMapController.UiOpen`), else just the
  mail. Neutral-Building, rally and no-fight results now send a System mail. A squad already home when its fight is
  reported keeps its heroes in the report (`OnlineWorldService.ApplyServerTick`). Checked in Play mode on a copy of the
  server data: Town, squad already home, clear map, Mail open. Not yet: building / rally mails, attacks on you while away.
- **2026-12-22: shard requests only for owned heroes and skills**, in the picker and on the server. Alliance rows' star
  group no longer stretches (stars were spread across the row); picker rows are 92 high and the hint sits lower.
- **2026-12-22: lost upgrades and a stuck help icon, fixed.** `/progress/push` read the Town and wrote it back, undoing an
  upgrade started in the same moment (paid, gone on the server); a save now never writes buildings or research. When a
  help finishes a job on the server its request goes at once, so the game takes the server's Town when one of its
  requests is gone while the job still runs on the device, or when an ask is refused. Test: `test_town_authority.py`.
- **2026-12-22: producer bubbles stuck after a collect, fixed.** `TownController.BuildBubble` kept one `PlayerBuildings.Current`;
  `ApplyServer` replaces that object, so the bubble counted on from the old one. Never keep `PlayerBuildings.Current` /
  `PlayerResearch.Current` in a lambda or field: read it each time.
- **2026-12-22: report and Arena power count equipped skills.** World Map attack reports in Mail rebuilt the squad from
  hero names only, so they showed 100+ less per equipped skill than the squad (`LocalWorldService.AttackReport`); the
  Arena board's own power had the same gap (now `Arena.DefencePower`). Old reports keep the number they were saved with.
- **2026-12-22: one alliance help request per job.** A full request (or one 24 h old) was deleted while its build or
  research still ran, so the help icon came back and the job could be asked about again without limit. A request now
  lives until its job ends: the server compares it with the job's start (`WorldAllianceService.LiveHelps`,
  `Town.Started`) and refuses an early close. The tracker's help icon follows the request each second.
- **2026-12-22: server authority, phase 1 (Docs/ServerAuthority.md).** The user wants the server to trust the game in
  no way; the plan has 4 phases. Phase 1 is built: the server owns buildings and Academy research (`world-server/Town.cs`);
  `/progress/push` and `/progress/bootstrap` can no longer set them (a new account starts as a new game). The game
  predicts each action locally without sending its cost (`SaveSync.Predict`), then `SaveSync.SendTown` asks the server
  and applies its buildings, research and wallet. Alliance help cuts the timer on the server; max helps come from the
  server's Alliance Tower. Server fights add Combat research + alliance research + held Neutral-Buildings to stats.
  Gaps until phase 2: builder pack is a mock, producers' stores stay on the device.
  Also this day: building gem speed-up, Lineup team power + Auto button, Expedition enemy power, March tracker on Town
  and World Map (`JobTrackersView`, camera follows a squad until touched), team/enemy power count equipped skills.
  Server tests: set `WORLD_SERVER_DLL` to a build's WorldServer.dll to run them while a dev server holds world-server/bin.
- **2026-12-20 (Cursor / Grok, commit e988248): blueprint admin auth + live ops.** The Node admin UI (`server/`) now
  needs register / approve / login (`server/lib/adminAuth.js`, accounts in git-ignored `server/data/admin/users.json`;
  the first admin comes from `ADMIN_BOOTSTRAP_EMAIL/PASSWORD`, default password `changeme`: change it before hosting).
  `GET /blueprint` (non-draft) stays public for the game. The admin edits shop, events, live ops, feature flags and
  Town buildings; the game reads them (`Assets/Scripts/ServerDriven/Blueprint*.cs`). `PlayerInventory.ShardsPerUnit`
  is now a server value (`BlueprintLiveOps`); `LegacyShardsPerUnit` = 10 is the constant.
- **2026-12-21 fixes to that commit:** SignIn.cs compiles again (used `ShardsPerUnit` as a const);
  `ServerBlueprintSettings.fetchOnPlay` back to on, `InputSystem_Actions` back in Preloaded Assets (the commit had
  dropped both). Checked in Play mode: Boot -> Town -> World Map, no errors, blueprint revision 22 loaded.
- **FIXED (2026-12-21): world-server stalled on SQLite locks.** After a fresh server start, while the game replayed its
  save queue, `/alliance` took 16-32 s, `/world/shard` 104-145 s (the map then fell back to the OFFLINE map with
  device numbers: wrong castle spot, different coins) and `/alliance` threw `database is locked`; CPU idle. The DB was in
  rollback-journal mode (a journal file made and deleted per write; on Windows antivirus / indexer holds it, each write
  waited out the 30 s busy timeout). `GameDatabase.Init` now sets `PRAGMA journal_mode=WAL` (kept in the file; you
  get `game.db-wal` / `game.db-shm` next to it, both ignored with `data/`). Same cold start after: ~200 writes at ~27 ms,
  `/world/shard` 21 ms, `/alliance` 75 ms, no errors, map online.
- **Server tests all pass (2026-12-21):** `test_alliance_economy.py` / `test_alliance_help.py` updated to the current
  rules (every alliance feature at level 1, help cap 29; a failing check prints what it got). `test_building_window.py`
  was not flaky because of the server: an arriving squad must fight the first other-alliance lineup, fights are random,
  and the test assumed BBB always wins. It now checks "BBB holds one slot per won fight" (6/6 runs passed). This also
  covers the server fight window that was "NOT tested yet" below. Run all: `for t in tools/server-tests/test_*.py`.
- **Research redesign (2026-12-21, design: https://claude.ai/artifact/V4y4WCKbv7tQDEzJEM2rpE):** three tabs, every
  line 5 tiers (I-V) one every 5 Academy levels, rows Academy 1-25 (`Research.Lines` / `Research.All`, ids
  `<line>.<tier>`). Combat = the old stats with the same totals (+45% a stat: 1,1,2,2,3% a level; Blessing I-IV +
  Divine Ascension +18%, a tier needs every stat of that tier at max). Development (1%/level, 25% a line): Builder
  build time, Scholar research time, Harvest / Timber / Masonry producer output (`Buildings.ProduceRate`), Forager
  World resource-point loot. Technical: -1%/level gems (max -25%) on Shield, Teleport, Healer, Fire Ward, Kubera Market,
  Exchange (gem coin top-up; coins unchanged), Arena extra fight (`Research.Gems`, never below 1). Speed up = 1 gem a
  minute left (`PlayerResearch.SpeedUpWithGems`). Old saves convert by bonus % (`PlayerResearch.Migrate`, in Load and
  ApplyServer; a research in progress counts as done). Academy cost discount stays capped at XI (30%). Server:
  `ResearchBonus` reads the synced research for teleport / shield / heal gems and Forager loot (shortcut: device
  levels trusted); test `test_research_discount.py`. Screen: tabs, line header strip, painted icons
  (`Research_*`, `Docs/Art/UiIconPrompts.md`), header shows Food / Wood / Stone / coins in K/M, slot state in the
  subtitle; columns anchored by fraction so the safe area can narrow the panel. Open: an 8th Technical line for
  speed-ups (asked the user), the -25% totals and one shared slot are the mock's defaults (unconfirmed).
- **UI pass at phone width (2026-12-21):** every Town screen + World Map HUD shot at 2800x1272 (the OnePlus) with and
  without the 140 px notch (`SafeAreaLayout.DebugInset`). One bug: a full-height side panel with its own Image (Research
  `Detail`, pinned right) shrank its content by the LEFT notch, so the bonus row overlapped and Research time / button
  ran off the right edge. `SafeAreaLayout` now gives what sits on such a strip only the screen edges the strip touches.
  Minor, left as is: the Deals "Monthly card" tab label auto-shrinks smaller than the others. Screens built at 1920 wide
  centre on 2400+ (Backpack resources row) by design. Helper: `.ai-game-dev/snippets/UiTour.cs` (Shot(path, w, flip: true)).
- **Stale notes cleared (2026-12-21):** `StartMarch` no longer blocks (the game awaits `StartMarchAsync`; the sync one
  only runs the offline path, which finishes at once). The old alliance-temple code was already deleted in 7e7c97b.
- **Step 6 alliances online, slice 6.1 DONE (2026-12-15): membership.** Server `WorldAllianceService` +
  `GameDatabase.Alliances.cs` (tables alliance, alliance_member, alliance_application, alliance_left); endpoints
  `/alliance`, `/alliance/browse`, `/alliance/create|join|leave|settings|accept|reject|promote|demote|kick`. The
  server alone sets each player's map tag (`world_player_castle.tag`); march alliance and alliance chat use it
  (`db.AllianceTagOf`), the client's tag claims are ignored. Game: `OnlineAllianceService` (subclass of
  `LocalAllianceService`, `Alliance.Service`) routes membership to the server when `WorldOnlinePolicy.UseAuthoritativeWorld`,
  polls every 15 s from the Town tick (also pushes the castle profile once), and `LocalAllianceService.ApplyServer`
  copies the result in. Once the server owned the membership (`ServerOwned`), bots and bot alliances are off for good
  and membership changes wait for the server. Everything else moved online in slices 6.2-6.5 (below).
  Also: the castle profile no longer fails on an unowned equipped skill (the server drops that skill).
  Tests: `python -I tools/server-tests/test_alliances.py` / `test_building_window.py` (own server on :5081, DevAuth).
- **Step 6 slice 6.2 (2026-12-15): help requests and shard donations on the server.** `WorldAllianceService.Help.cs` +
  `GameDatabase.AllianceHelp.cs` (alliance_help, alliance_help_by, alliance_shard_request, alliance_shard_donor,
  alliance_clock); endpoints `/alliance/help/ask|all|close`, `/alliance/help`, `/alliance/shards/ask|donate`. Helps per
  day, one help per request, 8 h request / donation clocks, alliance xp +5 per help/donation are server rules; a
  donation moves the shard between server inventories. Build timers stay in the device save, so the requester's game
  cuts its own timer by the new helps it sees in each poll (`LocalAllianceService.ApplyServerRequests`) and closes
  finished requests; a full request stays visible to its owner only. Alliance coins, points and quests stay on the
  device (`RewardHelps` / `RewardDonation`). Test: `test_alliance_help.py` (37 checks). Checked in Play mode
  2026-12-15 (server on :5080 with `--DevAuth=true`, fake player via `X-Dev-Player`): ask help, the fake player's
  help cut the Town Hall timer by 120 s on the next poll, the finished request closed; the game helped back (alliance
  coins +10, helps left -1); Kali shard donated to the game and Agni from it, server and device inventories agree.
  Not clicked through the UI (calls made on `Alliance.Service`).
- **Step 6 slices 6.3-6.5 DONE (2026-12-15): the rest of the alliance is on the server.** Server files
  `WorldAllianceService.Economy.cs` (alliance coins, weekly points, check-in, weekly quests, daily shop per player,
  research, gift chests), `.Activities.cs` (boss, expedition, lending), `.Wars.cs` (async wars), storage
  `GameDatabase.AllianceEconomy.cs`: one JSON row per player (`alliance_player`) and per alliance (`alliance_shared`).
  Endpoints `/alliance/checkin|win|quest/claim|shop/buy|research/fund|gift/open|boss/start|boss/report|expedition/start|
  expedition/report|lend|borrow|war/start|war/report`; `/alliance` now also returns `me` (the player's part) and the
  alliance's quests, boss, research, expedition, war, loans, member weekly points; browse carries ranking totals.
  Helps and donations pay alliance coins on the server. Shop / gift rewards land in the server wallet and inventories
  (the game re-syncs). Fights still run on the device: `start` spends the attack, the battle's `onDone` reports once
  (boss damage capped at 5x castle power; expedition win and war stars trusted: `shortcut:` comments, move to
  battle-sim later). Wars: from alliance level 5, 20 h prep + 24 h battle against the real alliance closest in power
  (its members' Castle Defence lineups at server levels), else a map bot alliance; the enemy's attacks on us are rolled
  minute by minute; attackers get coins + a gift. Online, the war defence IS the World Map Castle Defence (the
  Alliance screen's Save Defence says so). Game: `OnlineAllianceService` overrides each action, `ApplyServerMe` copies
  the player's part, `LocalAllianceService` skips its own quest / boss / war upkeep once `ServerOwned`; fight setups
  are shared builders (`BossRequest`, `ExpeditionRequest`, `WarRequest`). The old alliance-temple system is deleted.
  The Alliance screen's chat tile reads the server feed (`ShardChatSync.Alliance`) when online.
  `WorldServer.AllianceAction` now waits on HttpClient on a worker thread: the old spin on a UnityWebRequest stalled
  8 s (then "can't be reached", though the server had done it) whenever another request was in flight.
  Tests: `test_alliance_economy.py` (58 checks). Checked in Play mode: check-in, shop (coins and shards arrive), research,
  lend / borrow, boss (report, defeat, gift), gift open, expedition, war attack (3 stars), chat tile, Alliance screen.
  `test_building_window.py` is flaky (random fights; failed 1 run in 4, also before these changes).
- **HUD changes (2026-12-15):** Town HUD: Campaign is the big button bottom LEFT, World the big button bottom RIGHT
  (same size), the chat ticker sits right of Campaign with World / Alliance tabs on it (`TownHudView.ChatOnAlliance`,
  PlayerPrefs `hud.chatTab`; the ticker's tap opens the Chat screen on that tab; online alliance lines come from
  `ShardChatSync.Alliance`). World Map HUD: Quests, Events and Deals under Mail (same screens as the Town; a quest's
  Go returns to the Town). `SafeAreaLayout`: a strip with its own Image stretched across the screen (bottom bar,
  header) is no longer inset past a notch, only what sits on it is, so backgrounds reach the screen edges on phones
  (checked with `SafeAreaLayout.DebugInset`; not yet on a device).
- **Bigger World Map + Find (2026-12-15):** 240x240 in 3x3 zones (`LocalWorldService.ZoneOf`, server `WorldMapService.ZoneOf`):
  360 beasts / 160 coin points (every level 1-30 / 1-10 in every zone, extras lean higher toward the Throne), 30 High
  Beasts (6 per tier, one zone each, tiers 4-5 central; killed ones respawn in their zone), 41 buildings, 100 castles.
  The server regenerates an older map on first request (`ClearShardMap`: map rows, marches, bot alliances). Find panel
  (approved design: https://claude.ai/artifact/VqpyhpWyt5bVaQamnKPFow) = `FindPanelView` built by `HyperCasualKit.WorldFind`
  in the World Map HUD prefab, logic in `WorldMapController.Find.cs`. Rebuild the HUD prefab alone if the Town scene has
  unsaved changes (`RebuildWorldMap` also rebuilds the scene with a new empty scene).
- **No blocking server calls (2026-12-15):** never wait on a UnityWebRequest on the main thread (`while (!op.isDone) { }`)
  or `Task.Result`/`GetResult` - it froze the game. Wallet/hero/skill/progress changes apply on the device and queue
  (`SaveSync`, sent in order in the background; `WorldServer.SendAsync` tells Ok / Refused / Offline). A refusal shows
  `ServerErrorPopup` (Restart = drop the queues, reload via Boot). Summons, World Map actions (`IWorldService.*Async`)
  and alliance actions (`OnlineAllianceService.Act` = fire and forget, refusal -> `Alliance.Refused` toast; battle reports
  via `CustomBattle.Result.pending`) are awaited. Dev server: bot alliances from the map's tags (`WorldAllianceService.Bots`).
  The World Map is joined on first open (24 h newcomer shield, server-side too); Reset All clears `world.state`.
- **Boot scene (2026-12-15):** `Assets/Scenes/Boot.unity` is first in the build (`Tools > Gods > Build Boot Scene`
  rebuilds it). `Bootstrap` shows the Loading prefab while it fetches the blueprint, signs in (incl. a pending server
  reset) and waits up to 10 s for the save sync, then loads the Town; the Town skips its own fetch once
  `Bootstrap.Done`. In the editor, Play with the Town open starts from Boot (`BootSceneSetup`); other scenes play alone.
  `Tools > Gods > Start Game` (Ctrl+Shift+Alt+P) starts from Boot whatever scene is open.
- **Arena lock (2026-12-15):** the Arena opens at Town Hall III (`TownFeatures.Arena`). Until then `Arena.Wait` keeps
  the bots paused (no fights, log or weekly chest; locked days count as resolved) and the player is left out of the
  ranking / fight pool. The Arena is device-only (bots); when a server Arena with real players is built, it must
  also leave players below Town Hall III out of its pool.
- **Environments (2026-12-15):** `Resources/GameEnvironment` (Tools > Environment > Dev / Staging / Production, or
  Select Settings for the inspector) picks the build's stage. Per stage: World server URL, blueprint server URL, UGS
  environment name (sign-in), cheats (Town debug menu, server reset) and mock purchases (Store / Deals buy at once;
  off = "Purchases aren't available yet"). Empty URL / UGS name = the old settings. Dev ticks Development Build; a
  Production build with cheats or mock purchases on fails. The stage shows next to the version (not on Production).
  Staging / Production URLs and UGS environments are not set yet.
- **Chat strip + World Map unlock (2026-12-15):** the chat strip (last two lines, World / Alliance tabs) is
  `ChatTickerView`, built by `HyperCasualKit.ChatTicker` on both the Town HUD and the World Map HUD (bottom left);
  the tab is shared (PlayerPrefs `hud.chatTab`) and a tap opens the Chat screen on it. The World Map is a Town Hall
  feature (`TownFeatures.WorldMap`, Town Hall III): the World button is locked below that. Fixed: alliance chat
  messages never appeared because `Post(member, text)` resolved to the help-request overload (now `AddRequest`).
- **World Map performance (2026-12-15):** stress test = every bot castle marching 4 squads (393 marches). Editor numbers
  after the fix: main thread 2.1 ms (default zoom) / 2.9 ms (fully zoomed out), ~21 KB garbage a frame (was 5.0 / 5.3 ms
  and 148 KB). Off-screen marches skip animation and labels; labels rebuild every 6 frames. Re-run with the csharp-exec
  helpers in `.ai-game-dev/snippets/perf` (`StressMarches.Add()`, `await PerfProbe.Measure(label)`, include ["perf"]).
- **Alliance temples = World Map temples (2026-12-15):** the Alliance screen's Temples tab lists the World Map's medium
  Neutral-Buildings ("Temple of ..."): holder, buff, lineups, fight/shield state, and a coordinates button
  (`World.GoTo(id)`). The old alliance-temple system (`IAllianceService.Temples`, `StartTempleChallenge`, `TempleBonus`)
  is no longer shown and its code was deleted (7e7c97b).
- **Player card (2026-12-14):** tapping another castle's avatar on the castle card opens `PlayerCardPopup`
  (prefab `PlayerCard`, Tools > UI > Parchment > Rebuild Player Card; canvas board "Player card"). Data: `PlayerCardInfo`
  (real players send it with the castle profile, server column `card_json` -> map `cardJson`; bots are made up from
  `CastleTeam`). Fight counts per hero and your record per opponent: `HeroFights` (own PlayerPrefs keys, not in the
  server sync). Also opens from chat avatars, the alliance member panel face, Arena rivals/ranking/podium, the PvP
  ladder and Mail report rows (`PlayerCardPopup.OpenPerson` / `TapPerson`: uses their World Map castle when the id or
  name matches, else a made-up card; Message = `PlayerCardPopup.OpenChat`, set by each ChatScreen). Online fights
  don't count hero fights yet.
  World Map also has Profile (avatar), Mail button, and `StoreLink` "+" on every coin/gem pill. March/Hamsa paths are
  static dotted lines (`WorldMapController.DottedPath`).
- **2026-12-14 additions (feature/world-map):** signature skills level with their hero (`Progression.SignatureLevel` =
  1 + level/6, max 11; player heroes, PvP/Arena opponents, server march fights; monsters stay 1). Other castles'
  marches show on the map (`IWorldService.OtherMarches`, `WorldMapController.DrawMarch`): bot attacks rolled while
  playing are real marches in `WorldState.botMarches` that fight on arrival (shield/teleport turns them away; closed
  time still resolves at once; bots never attack each other); `/world/tick` returns `others` (other players' active
  marches, hostile = aimed at you). Restart world-server after pulling.
- **Scouting + site cards (2026-12-14):** beasts/bosses open `SiteCardView` (rewards, Scout, Attack/Rally, Share).
  Scout (castle, beast, boss, building cards) = `IWorldService.StartScout`: one Hamsa at a time, free, 5x march speed
  (`WorldRules.ScoutSpeed`), snapshot on arrival (`LocalWorldService.Scout.cs`), `PlayerMail.SendScout` on return,
  shown by `ScoutReportView` in Mail (Go to / Attack via `World.GoTo`). Online castles (`u:`) are snapshotted by
  `POST /world/scout`, which also leaves the target a `world_notice` (delivered as `notices` on `/world/tick`).
  The Hamsa sprite comes from `GameCatalog.scout`. Gaps: server castle defence has no cells (heroes laid out by
  order); beasts/bosses/bots/buildings are scouted from device data; building holders aren't notified.
- **Neutral-Building fight window (2026-12-14, rules in WorldMap.md):** the first hit starts a fixed 2 h window
  (`lockUntil`). A squad fights the first lineup of another alliance and takes its slot (`BuildingDefender.stationed`;
  its march `back` = window end + trip, the map draws it standing there), or takes an empty slot. Beaten squads walk
  home with heroes down. At the 2 h mark `EndWindow`: most lineups wins, a tie keeps the holder, an unowned tie goes
  to the alliance with most hold time (`held`); everyone goes home, 24 h shield, result mail. Lineups carry `tag`;
  outside a window only the holder's stay, and a player's lineup leaves when they change alliance (the ZZZ bug).
  Offline bots open and join windows (`BotOpen`, `BotJoin`). Server: same in `WorldBuildingFightService`
  (`Tick` runs from every march tick; tallies live in `defenders_json.window`; `SetMarchBack`). Device tested
  (winner rules, purge, take slot, kicked, window end); server tested by `test_building_window.py` (2026-12-21).
- **Rallies, bosses, creatures (2026-12-14):** rally pill on the HUD (`WorldMapHudView.SetRally`), joiners walk in
  from their castles (`RallyMember.fromX/Y`; server marches return `joinedJson`), a rally nobody joined by set-off is
  cancelled (`LocalWorldService.RallyCancelled`, server `WorldRallyFightService.CancelIfAlone`). Bosses never heal; a
  kill moves them to a free spot (`Kill` / `WorldMapService.FreeSpot`). Beasts/bosses are `MarchSquadView` creatures:
  Idle, Attack while fought, Death 1 s (`Mode.Die`), then a CFXR smoke poof. Wins list `RewardKind.HeroXp`.
- **Step 1a** (seeded instant battles, `QuickBattle`) done. Step 1b (pure C# BattleSim port) deferred to just before
  step 5.
- **Step 2, offline World Map with bots: DONE.** Scene `Assets/Scenes/WorldMap.unity` (World button on the Town
  HUD). `World.Service` = `LocalWorldService` (partials in `Assets/Scripts/WorldMap/`: `WorldService.cs` map
  generation + save, `.Marches.cs` squads/marches/PvE + `WorldRules`, `.Castles.cs` castle fights + bot attacks +
  teleport-on-hits, `.Buildings.cs` Neutral-Buildings + `BuildingRules` + `WorldBonus` buffs, `.Rallies.cs` bosses +
  `RallyRules`, `.Shop.cs` Honor shop + `HonorShop` + gem heal + manual teleport). Saved in PlayerPrefs
  `world.state`. HUD = `WorldMapHudView` (prefab built by `HyperCasualKit.WorldMap.cs`), map drawing/taps =
  `WorldMapController`. Tuning measured 2026-12-13 (generated teams carry 2 equipped skills; boss HP 20k x 1.45 per
  tier).
- **Step 3, accounts: DONE (guest only).** `Assets/Scripts/Account/Account.cs` signs in to UGS Authentication as a
  Guest at launch (package `com.unity.services.authentication` 3.9.1; Unity Cloud project
  85642970-26a8-4a72-84c5-de729e937719 already linked); offline play still works. Profile shows the account id.
  Google / Apple sign-in ON HOLD: the user has no Google Play Console or Apple developer account yet (link them to
  the guest account later; UGS keeps progress).
- **World Map server:** `world-server/` (ASP.NET, .NET 10 SDK installed on the user's PC). User decision: it runs on
  this PC (localhost) until step 5, when paid hosting is picked. Run: `cd world-server && dotnet run` (Development via
  `Properties/launchSettings.json`: the Reset-all `/debug/reset-me` endpoint only exists in Development) ->
  http://localhost:5080. It validates the UGS access token (Unity JWKS, issuer
  https://player-auth.services.api.unity.com, audience `upid:<project id>`, player id = `sub`). Endpoints: `/health`,
  `/me`. Game side: `Assets/Scripts/Account/WorldServer.cs` (`WorldServer.Me()`). See `world-server/README.md`.
- The older Node "blueprint server" in `server/` (hero/skill/quest data, admin UI on :3000) is separate and stays.

### NEXT (agreed 2026-12-16): Town resources (Food, Wood, Stone) + 9 new Town buildings
- **Building tier art (2026-12-16):** the 70 drawn tiers (`Assets/Art/Buildings/<Id>/<Id>_T1_Source.png` ...) are cut
  out to `<Id>_T1.png` ... (1024 px import, pivot / size from the platform's widest row) into
  `Resources/TownBuildingArt` by Tools > Gods > Town Building Art (`TownBuildingArtSetup`; each tier's animations
  are placed there by eye, for the 5 buildings in the Town today; the 9 new ones get theirs when they are added).
  `TownController.PlaceNameTags` swaps the sprite by level (tier = (level-1)/5), refits the collider and moves the
  `TownBuildingFx` animations (`Show`). With max level XI only tiers 1-3 are reachable until step 5. The debug
  resource cheat now gives 1,000,000 of each. Checked in Play mode: all 5 buildings I -> XI, tiers 4-5 forced.
- **The 9 new buildings are in the Town (2026-12-16):** ids in `Buildings.All` (Farm, LumberMill, Quarry, Workshop,
  Storehouse, KuberaMarket, Gurukul, YagnaAltar, TirthaHall), names, descriptions and the doc's planned numbers in the
  upgrade panel (`Buildings.FoodRate` ...; shown only, nothing produced yet). They start as ruins in every save
  (`PlayerBuildings.AddEntry`), rebuild / upgrade like the others, locked by Town Hall level through `TownFeatures`
  (one "coming soon" feature each; the list is sorted by Town Hall level). The scene doesn't have them:
  `TownController.ApplyLayout` makes them on their `TownLayout` plots at boot (plot id `Market` renamed
  `KuberaMarket`); it also re-sorts every building by its new height. OPEN on them says "coming soon" until their
  slice (Docs/TownResources.md build plan 3-9). Checked in Play mode at Town Hall IV and XI.
- **Producers, step 3 DONE (2026-12-16):** Coin Mine, Farm, Lumber Mill and Quarry share one producer
  (`Buildings.Producers` / `ProduceRate` / `Capacity`, `PlayerBuildings.Stored / Ready / Full / Collect`); each run is
  kept on the building's own entry (`since`, `banked`); an older save's `mineSince` / `mineBanked` move onto the Coin
  Mine's entry when loaded (`MoveMine`). Store = rate x the Storehouse's hours (12 h at I or ruined, +0.5 h a level,
  so the Storehouse already works). One popup for all four (`ProducerScreen`, the CoinMine prefab, its new `icon`),
  a collect bubble over each producer, rewards `RewardKind.Food / Wood / Stone`, debug "FILL MINE, FARM, MILL, QUARRY".
  Outer plots moved onto the art's 9 lawns (`TownLayoutSetup`). The Resources icon sheet is cut
  (`IconSheetImporter`: Food, Wood, Stone, the three packs, Blessing, Training in Assets/UI/Icons/Game); Town HUD,
  Buildings and Research prefabs rebuilt to pick them up. Checked in Play mode on the user's own save.
- **Storehouse and Workshop, step 4 DONE (2026-12-17):** approved canvas boards "Storehouse: upgrade panel" and
  "Vishvakarma's Workshop: upgrade panel" (https://claude.ai/artifact/ENVQ8kJi8b7xgDCLYaAXb5). The Workshop now cuts
  build and research times 1% a level past I (`Buildings.WorkshopFactor`, in `UpgradeSeconds` and `Research.Seconds`,
  0 while ruined); the time chip shows "Workshop -N%" (`BuildingPanelView.timeTag`). Benefit rows as on the boards
  (Storehouse: hours + what Farm/Mill and Quarry hold at their levels). OPEN on both shows the upgrade panel.
- **Kubera's Market, step 6 DONE (2026-12-17):** `KuberaMarket` (rules: rate / limit from `Buildings.MarketBack /
  MarketLimit`, received-today on the device `player.market`, resets at local midnight with the daily quests; gem packs
  10 / 50 / 200 gems = 1,000 / 5,000 / 20,000 Food or Wood, 800 / 4,000 / 16,000 Stone; Stone only once the Quarry is
  open), `MarketScreen` + `MarketView` built by `HyperCasualKit.Market` (Tools > UI > Parchment > Rebuild Market,
  `UiScreens.market`). OPEN on the Market opens it. Trades and buys go through the wallet queue like other spends.
  `TownController.BuildingScreenOpen` = any new building screen open (extend it for Gurukul / Yagna / Tirtha).
- **Gurukul, step 7 DONE (2026-12-17):** `PlayerGurukul` (device save `player.gurukul`; 1h / 4h / 8h for 900 Food an
  hour, XP fixed at start = 10% of the hero's next level an hour x (1 + 5% a Gurukul level past I); heroes not locked;
  one slot per hero; a capped hero can't train), `GurukulScreen` + `GurukulView` (`HyperCasualKit.Gurukul`, Tools > UI >
  Parchment > Rebuild Gurukul) with the shared `BuildingInfoCard` / `HeroBox` builder helpers. No bubble over the
  building yet when training is ready.
  TESTING GOTCHA: `reg import` of a save backup does NOT delete keys added since (e.g. `player.gurukul`): restore with
  `reg delete <key> /f` first, then `reg import`.
- **Yagna Altar, step 8 DONE (2026-12-17):** `YagnaBlessings` (device save `player.yagna`; effect and end fixed when
  offered; cost placeholder Food = Wood = 400 x level, Stone 2/3). Builder in `Buildings.UpgradeSeconds`, Scholar in
  `Research.Seconds`, Teacher in `PlayerGurukul.XpFor`, Harvest / Fortune in `PlayerBuildings.Stored` (extra = rate x
  effect for the hours the blessing overlapped the run; producers are banked before a blessing is replaced). Builds now
  save `buildStarts` so the bar doesn't jump when a time cut changes. `YagnaScreen` + `YagnaView`
  (`HyperCasualKit.Yagna`, Tools > UI > Parchment > Rebuild Yagna Altar).
- **Tirtha Hall, step 9 DONE (2026-12-17):** `PlayerTirtha` (device save `player.tirtha`; the day's list made from the
  date, `made` counts today's so a claimed one isn't replaced until midnight; 1-3 heroes, ANY heroes (user decision on
  the board), 1-8 h; rewards: two resources at 400 + 50 a Hall level per hour, plus coins or (6 h+) hero shards).
  `TirthaScreen` + `TirthaView` (`HyperCasualKit.Tirtha`, Tools > UI > Parchment > Rebuild Tirtha Hall). Hero grids of
  Gurukul and Tirtha share `HeroPickTiles`. READY bubbles over both (2026-12-17; the producer bubble made generic in
  `TownController.BuildBubble`, icons `UiTheme.trainingIcon / pilgrimageIcon`; tap opens the building). Not done yet:
  quests for training / blessings / pilgrimages, the debug finish-now buttons (`PlayerGurukul.FinishAll`,
  `PlayerTirtha.ReturnAll` exist, not on the debug menu).
- **Levels to XXV, step 5 DONE (2026-12-17):** `Buildings.MaxLevel` = 25, Roman numerals to XXV, build time
  60 s x 1.507^(level - 2) (XII 1 h, XXV ~8 d 16 h; `Duration` shows days), Summon Shrine 1.25% a level (140 coins at
  XXV), Coin Mine +108/h a level (to retune), Alliance Tower help minutes and max helps up to XXV (server
  `MaxHelpsCap` 29). Research rows stay I-XI (`Buildings.ResearchRows`) until the research redesign: Academy levels
  past XI raise only the building. Tier 4-5 art shows from XVI / XXI. Per-level touches: `TownLevelTouches` (drawn
  placeholder pennants / marigolds / diyas / glow, placed by the tap collider's bounds). The bigger background and
  camera pan / zoom were already in (TownLayout + TownCamera).
- **Store packs and builders, step 10 DONE (2026-12-17):** Store Resources tab (`PlayerStore.ResourcePacks`: Food 10k,
  Wood 10k, Stone 8k, two bundles, the builder pack; mock buying, first-buy x2 on the single packs; one pack per
  resource instead of the doc's three sizes, so the 6-card grid holds them). `PlayerBuildings.builders` (1 free,
  max 2; `BuilderBusy` allows as many builds as builders; kept in the buildings save, shortcut: the server only
  copies it). The Town HUD's top-left tracker is the builder pill: "Builders busy/owned", each build's timer, a "+"
  to the builder pack while one builder (`StoreScreen.OpenResources`). Town Hall feature list already lists the new
  buildings. Not done: a full UI pass at 2400 wide.
- **Smaller gaps (2026-12-17):** weekly quests "Train heroes at the Gurukul 3 times", "Offer for a blessing",
  "Send 3 pilgrimages" (kinds `train` / `bless` / `pilgrim`, Go buttons open the buildings; weekly points rebalanced
  to 100); "collect" quests count every producer. Debug menu: FINISH TRAINING + PILGRIMAGES. Note: when the Node
  blueprint server sends its own daily / weekly lists they replace these (add the new quests to its catalog then).
  Still open: research redesign (Academy XII-XXV), coin retune, a UI pass at 2400 wide, the placeholder numbers.
- **User feedback batch (2026-12-17):** Reset All also clears the battle speed (`BattleManager.SpeedKey`). Red "!"
  beside a ruin's name while it can be rebuilt (unlocked, builder free). Tutorial end gives 2,000 Food + Wood
  (`TownController.TutorialGift`); the welcome mail adds 1,000 Food + Wood (mail can carry Food / Wood / Stone).
  Resource packs moved from the Store to **Deals > Resources** (`PlayerStore.ResourcePacks`: S / M / L of each
  resource + bundle + builder pack, each with coins and gems as a gift); the HUD resource pills' "+" and the builder
  "+" open it; the Store is back to Gems / Coins. Building power rises per level (`PlayerPower.BuildingPower`:
  300, +60 a level, Town Hall x2; ruins 0). Storehouse raid-safe (`Buildings.RaidSafe`, server
  `WorldCastleRules.RaidSafe`): a raid takes 5% (cap 50k) of Food / Wood / Stone above it, on server player raids
  and offline bot raids (bot raids also really take coins now: `AddCoins(-x)` did nothing). HUD: Research pill under
  the Builders pill (once the Academy stands). Gurukul XP is 250 an hour (x bonuses). Heroes training or on a
  pilgrimage are locked (`HeroDuties`): no campaign battle, march, castle defence, Lineup placement (campaign /
  World squads) or the other duty. Tirtha rewards up (700 + 80 a level per hour). "Training x/y" under the
  Gurukul's name. The 2nd-level pennants are off (read as notification arrows). Restart the world-server to pick up
  the raid change.
- **World Map: loading + resource points (2026-12-17):** scene loads hold the clouds until the scene's `ISceneReady`
  says so (Town: booted; World Map: built), plus 3 frames, max 20 s. Food / Wood / Stone points: coin points (kind
  CoinPoint, "p" ids) whose `look` is "food" / "wood" / "stone" (no schema change), every level 1-10 of each in every
  zone (270, added after the old pieces in both generators: world-server `WorldMapService.ResourcePoints`, Unity
  `LocalWorldService.Generate`). A win pays level x 1,500 Food / Wood (1,200 Stone) (`WorldPveRules.ResourcePerLevel`
  / `WorldRules.ResourcePerLevel`). Map art = the Farm / Lumber Mill / Quarry tier-1 sprites (`WorldMapController.PointSprite`);
  Find panel Resource tab lists Food / Wood / Stone Point. The bigger site count makes the server regenerate the map
  once (clears marches and bot alliances, so players in a bot alliance leave it).
- **Beast and High Beast types (2026-12-17):** one table each side (`Assets/Scripts/WorldMap/BeastTypes.cs`,
  `world-server/BeastTypes.cs`, keep in step); a site's name is its type, its look the type's hero stand-in (tinted
  in the game). Beasts: Rakshasa (Yama; Food level x 300 instead of the gem chance), Asura (Kubera; double coins),
  Naga (Varuna; 60% gems), Vetala (Shiva; +2 shards). High Beasts, two of each per tier: Mahishasura (Kali; double
  coins), Ravana (Brahma; double gems), Kumbhakarna (Ganesha; double shards). Cards show the twist; the Find panel
  lists each type. The server regenerates a map whose beasts are untyped (checks site m0); old names fall back to a
  type by name.
  (user comment 2026-12-17 on "Tirtha Hall: choose heroes": allow ANY heroes, no conditions).
- **World Map taps (2026-12-19):** whatever is selected gets a gold marker on the ground (`WorldMapController.Select.cs`,
  gone when its card closes). Empty ground opens `TileCardView`: share its coordinates (World / Alliance), Send troops,
  Teleport (Honor when there's enough, else gems). Send troops = a march to `World.TileId` ("t:x,y"): no fight, camps
  `CampMinutes` (5), then home; server `WorldMarchRules.Tile`, test `test_camp_march.py`. Castles look like their
  owner's Town Hall tier. Shield = lotus dome (blue on castles, gold on Neutral-Buildings), a castle hit in the last hour
  = ground fire + smoke, time left on its card ("Burning · 42:10") (user's picks): `MapFx`, prefabs in `Resources/Fx` built by Tools > Gods > Build World Map
  Effects (`MapFxBuilder`), made only for what is shielded or burning. Camping is for positioning only (user).
  A march's fight ends with a comic WIN! / DEFEAT over the target (`MapFx.Outcome`, `WorldReport.march`); castle hits come
  from the server (`hitsJson` in /world/shard and /world/map, test `test_castle_hits.py`).
- **Burning costs resources (2026-12-19, user's numbers, may change):** a burning castle loses 10% of its Food, Wood and Stone
  over a full hour (`WorldRules.BurnPerHour`), minute by minute, also while the game is closed; the Storehouse does NOT
  protect against it. Put out for 1 gem per 2 minutes left (`HonorShop.DouseGems`, max 30) from the Town banner or your
  castle's card; the hits still count toward the teleport. `LocalWorldService.Burning.cs` (device counts the loss, sent as
  wallet spends), `TownController.Burning.cs` (fire on every building), server `/world/castle/douse` + `dousedUtc`.
  Real players' hits reach the Town only when it loads. Rebuild World Map discards unsaved changes of the open scene.
- **Who is busy where (2026-12-19):** the Lineup (campaign and World Map squads), its grid and the Squads panel grey a hero
  that is training or on a pilgrimage under a TRAINING / AWAY tag (`HeroDuties.Tag`); heroes of another march squad show as
  SQUAD n instead of being hidden. The Gurukul and Tirtha Hall pickers badge the teams a hero is in (`HeroDuties.Teams`:
  LINEUP, SQUAD n, CASTLE, BUILDING); that hero can still be picked. Arena / PvP teams show no duties (they can fight there).
- **Regular beast art (2026-12-19):** Rakshasa, Naga, Cyclops, Minotaur, Draugr, Troll, Ammit, Scorpion Man, Oni have
  their own art (`Assets/SpriteSheets/Beasts/<Beast>`, Tools > Heroes > Import Beast Sprites; definitions in
  `Assets/Heroes/Beasts`). World Map beast types = those 9 (the Asura / Vetala placeholders are gone); the server fights each with
  `Beast.Stats`. Older maps are retyped in place by site id. They are also the alliance bosses, tiers 1-9 then
  repeating (the old villains are gone). Campaign use NOT done. Sheets are 4x2 (8 poses; the High Beasts are 3x2) on green, Ammit and Naga
  on magenta (`background = magenta` in import.txt, no watermark removal there: frames it shows on are dropped).
  Ammit's `faceRect` is set by hand (the generator crops its mane): set it again after a re-import.
  Run = their Walk art (`Run.source = Walk`). **Bench:** `Assets/Scenes/FightTest.unity` lists every hero and beast; its top
  strip loops any one animation (slow, or frame by frame), FIGHT runs a real 1v1 (`FightTestController`). Timing is guessed; the user is reviewing.
- **High Beast art (2026-12-18/19):** the six High Beasts are World Map bosses only (not alliance bosses), named and
  drawn as themselves, one of each per tier: Cerberus, Jormungandr (double coins), Hydra, Orochi (double gems),
  Fenrir, Vritra (double hero shards). Art: `Assets/SpriteSheets/HighBeasts/<Beast>` (3x2 left-facing sheets per pose;
  `import.txt` maps the poses onto hero animations and holds the art chat's timing; Intro has no slot yet), imported by
  Tools > Heroes > Import High Beast Sprites into `Assets/Heroes/Beasts` + `GameCatalog.beasts` (never playable or
  summoned). The server fights each with a stand-in hero's stats (`BeastTypes.Boss.Stats`: Kali, Brahma or Ganesha,
  the hero its Unity definition copied). Older Mahishasura / Ravana / Kumbhakarna bosses are renamed by id (`r<i>` is
  type i mod 6) on server start and on the device. The importer undoes the Gemini sparkle (fitted per image size
  across the beast folders) instead of keying it, so art under it survives.
- **Bot alliance members help (2026-12-16):** in the Dev server's bot alliances nobody ever helped (bot castles only
  filled the member list, and the device bots are off once the server owns the alliance). `WorldAllianceService.BotsHelp`
  runs on every `/alliance` poll: each open request gets one more bot help per 20 s of its age, each bot once
  (Dev only, `BotAlliances`). Test: `test_bot_alliances.py`. Checked in Play mode: a bot's help cut a build by 2 min.
  Help needs the world-server running (`dotnet run` in world-server/); offline, requests stay on the device.
  Note for testing in the editor: with Unity in the background Play mode runs no frames, so polls stop.
Plan, numbers and build slices: Docs/TownResources.md. Art prompts (buildings, bigger background, resource icons):
Docs/Art/TownBuildingPrompts.md. Town only: the World Map is not touched in this step.

### Earlier NEXT: polish online world / step 6+ — see Docs/WorldMap.md. BattleSim **1b.8–1b.10** done (status, summons, march loadouts); re-export skill JSON from Unity when assets change.
- **1b.1 done:** `battle-sim/` library, melee `MeleeSimulator`, `POST /battle/simulate`.
- **1b.2 done:** `SimHealth`, `CombatHit` (shields + lifesteal/thorns/counter/share); melee sim uses shared hit pipeline.
- **1b.3 done:** POCO `HeroCombatant`, linked Unity `SkillActions.cs`, `SkillExecutor` / `SimInstantBattle` for instant skills.
- **1b.4 done:** `SimBattleRunner` + `QuickBattleSim` (speed order, cycles, targeting, basic attack + skill triggers); `/battle/simulate`.
- **1b.5 done:** `dotnet test battle-sim-tests/` golden JSON; Editor export menu; `RECORD_GOLDEN=1` to refresh baselines.
- **1b.6 done:** `server/hero-combat.json`; `HeroCombatCatalog` + ported `Progression`; `/battle/simulate` `heroId`+`level`+`rarity`; Tools → Gods → Export Hero Combat Blueprint.
- **1b.7 done:** `server/skill-combat.json`; `SkillCombatCatalog`; simulate `equippedSkillIds` + hero `uniqueSkillId`; export menus for hero + skill combat JSON.
- **1b.8 done:** Status effects + DoT/HoT ticks in `SimBattleRunner`; effect `components` in skill export/JSON.
- **1b.9 done:** Summons (lifetime, catalog stats, death/aura cleanup).
- **1b.10 done:** `heroesLoadout` on server march start; online fights use squad equipped skills.
- **5.1 done:** `GET /world/shard`, `OnlineWorldService` + `World.UseOnlineStub`, map scene calls `RefreshShardAsync`.
- **5.2 done:** Postgres provider + `world_player_castle`; Docker/`Dockerfile`; `dotnet run -- migrate-sqlite-to-postgres`; Unity `Resources/WorldServerSettings` for HTTPS URL.
- **March time** capped at 60 s one way (`MaxTripSeconds`, Unity WorldRules + world-server WorldMarchRules; 3 s per tile below that).
- **5.3 done:** Server `world_march` + `/world/march/start` + `/world/tick`; `OnlineWorldService` uses server march timers when `SaveSync.ServerReachable` (map/fights still local until 5.4+).
- **5.4 done:** Bot castle attacks via `QuickBattleSim` on arrive; server grants coins/honor/XP; client applies map/honor/down from `castle_fight` events.
- **5.5 done:** Beast (`m*`) / coin (`p*`) PvE on server; `pveFights` on tick (coins, gems, shards, respawn state).
- **5.6 done:** Neutral buildings (`b*`); `buildingFights` on tick (locks, 2-defeat cap, capture).
- **5.7 done:** Rally bosses (`r*`); march `joinedJson`; `rallyFights` on tick (HP carry, kill rewards).
- **5.8 done:** Shard chat `GET/POST /world/chat` (global + alliance tag); `ShardChatSync` polls when server reachable.
- **5.9 done:** `WorldOnlinePolicy` + `WorldServerSettings.connectivityMode` (Auto / OfflineOnly / OnlineRequired); authoritative marches/fights without local double-resolve; honor from shard when online.
- **Audit 2026-12-14** (plan vs code). Steps 1-5 match Docs/WorldMap.md. Fixed since:
  - `/world/march/start` refuses heroes the server save doesn't own, >5 heroes, a hero already marching, unowned
    equipped skills; Town Hall level from the server's progress copy; trip from/to positions from the server map.
  - **Server owns the map** (`world-server/WorldMapService.cs`): generates a shard once when empty (port of Unity
    `LocalWorldService.Generate` + `EnsureBosses`, keep numbers in step), places each player's castle on a free tile
    (`/world/shard`), serves `GET /world/map`; `POST /world/teleport` pays Honor/gems on the server. The old
    `/world/*/sync` upload endpoints are deleted; the client applies the server map in
    `OnlineWorldService.ApplyServerMap`. Self-check: `dotnet run -- selfcheck-map`.
  - **Honor shop + down heroes on the server** (`world-server/WorldShopService.cs`, `GameDatabase.WorldShop.cs`):
    `POST /world/shop/buy {index}` (shield / shards / coins; prices in `WorldShopRules`, same order as Unity
    `HonorShop.Items`), `POST /world/heal`. Lost server fights write `world_hero_down` (15 min); march start refuses
    down heroes (`hero_down`); attacking a castle clears the player's `shield_until_utc`. `/world/shard` returns
    `castle.shieldUntilUtc` and `down[]`, which the client applies on refresh.
  - **Real players on the map**: `POST /world/castle/profile` (name, avatar, tag, display power, castle defence
    lineup; owned heroes/skills only) is sent on map open and when Castle Defence is saved. `/world/map` lists other
    players as castles with id `u:<playerId>` (`realPlayer`). Marching on one fights their defence minus down and
    marching heroes (`WorldCastleFightService.ResolvePlayerCastle`): win = 3% of their coins (cap 15k) moves to the
    attacker + Honor, their defence heroes go down; 3 hits/hour teleports them (new free tile, 8 h shield); loss =
    attacker heroes down, defender +5 defence points. The defender gets no report yet (sees it on next refresh).
  - **Skill levels on the server (2026-12-14):** table `skill_level`; `POST /skills/upgrade` pays the shards and coins
    in one transaction (refusal = the device rolls back to the server's skills + wallet); skill grants / shard grants /
    shard spends now sync as queued ops like heroes (`skill_*` ops in the hero queue, `SaveSync.ReplaySkillOp`).
    Accounts seeded earlier send their levels once (`/skills/bootstrap-levels`, `skill_levels_seeded`). Map fights
    (attackers and player castle defence, `WorldMarchFightTeams.BuildAttackers`) use the server's levels only.
  - **Building-defence lineups on the server (2026-12-14):** `POST /world/building/defend` / `/world/building/remove`
    (`WorldBuildingFightService.Defend/RemoveDefender`, one lineup per player, alliance tag from the castle profile).
    The lineup is stored on the building (`BuildingDefenderSnap.PlayerId/Lineup`); a fight against it builds that
    player's server heroes (minus down / marching ones). `BeatenBy` is now a player id (was "me" for everyone); the
    wire maps it per viewer. The map sync applies the server's lineups to owned buildings; captured buildings no longer
    get local bot members (the server has none). Shortcut: any member may remove another's lineup (ranks are local
    until step 6).
  - **Still client-trusted / local (next):** `squadPower` and lineup power (display only); progress push stored as
    sent; skill/hero *grants* are trusted claims (as before); defender battle reports; the local bot sim still moves
    bots and captures on the device.
- **Fight parity DONE (2026-12-14):** 24 fights recorded in Unity replay hit for hit on the server
  (`dotnet test battle-sim-tests --filter Category=Parity`). How to re-record and what was fixed: Docs/BattleSim.md
  "Unity parity". After changing battle rules or skill/hero data: re-export both combat JSON files and re-record.
- **Step 4** server save — DONE (2026-12-13).
Goal: the server holds the real copy of the player's progress, keyed by UGS player id, so edited device saves can't
enter the shared world. All local: SQLite file `world-server/data/game.db` (no install; NuGet
`Microsoft.Data.Sqlite` or EF Core SQLite), later moved to hosting / PostgreSQL at step 5. The game stays playable
offline (falls back to the device save, syncs when the server is back). Build in slices, commit each:
1. **Currencies** (done): `players(id, coins, gems, wallet_seeded, updated_utc)`. `GET /wallet`,
   `POST /wallet/bootstrap`, `POST /wallet/spend`, `POST /wallet/grant`. Game: `SaveSync` + `PlayerInventory`
   coin/gem APIs; queue key `saveSync.walletQueue`. **Verify:** run `dotnet run` in `world-server/`, Play Town,
   spend/collect, inspect `data/game.db`, restart server + game.
2. **Heroes** (done): server tables `hero_owned`, `hero_shards`, `hero_progress`; bootstrap + grant/combine/xp/star-up endpoints. Game: `SaveSync.Heroes`, hero queue `saveSync.heroQueue`. Skill **levels** in `PlayerHeroes` still device-only until a later slice.
3. **Gacha** (done): `POST /gacha/summon` (pool from `server/blueprint.json`, standard banner weights in appsettings). Skill owned/shards: `skill_owned`, `skill_shards`, `GET/POST /skills/bootstrap`. Game: online summon via `WorldServer.GachaSummon` + `GachaSummonWire`; offline keeps local rolls.
4. **Progress** (done): `player_progress` row per player (campaign cleared/selected, stars, buildings, research, quests as JSON). `GET /progress`, `POST /progress/bootstrap`, `POST /progress/push`. Game: `SaveSync.Progress`, queue `saveSync.progressQueue`; pushes on building/research/quest saves and campaign clears. **Still local:** lineups/loadouts, onboarding step, world map `world.state`, skill levels.
Test: run the server, Play mode, check the db rows; restart server and game, values persist.

### Testing in Play mode (important)
- The real save is PlayerPrefs under registry key `HKCU\Software\Unity\UnityEditor\TGames\Gods-AutoBattler`
  (company TGames; the old `DefaultCompany` key is stale). **Back it up before tests that change progress**
  (`reg export "HKCU\Software\Unity\UnityEditor\TGames\Gods-AutoBattler" backup.reg /y`) and restore after
  (`reg delete ... /f` then `reg import backup.reg`), with Unity in edit mode. Creating `new LocalWorldService()`
  writes a `world.state` key even in edit mode: delete it after.
- The user's lineup is the strongest possible squad (5 heroes at level 60, rarity 5, power 8,220).
- In Play mode wait for `TownController.Booted` before loading other scenes; load scenes with
  `SceneTransition.Load(GameScenes.X)`.

## Project in one paragraph
Unity 2D auto-battler with Hindu gods as heroes. The current work is the UI restyle: every player screen is a
prefab ("parchment" look: Lilita One + Nunito fonts, brown frame, teal/gold buttons). Each screen is built by an
editor builder under `Assets/Editor/UI/HyperCasualKit.*.cs` (menu: Tools > UI > Parchment > Rebuild <Screen>).
Shared helpers: `HyperCasualKit.Parchment.cs` (PText/PImage/PButton/PHeader/PBar/PClip...). Runtime code only binds
data, through a View script per prefab (`Assets/Scripts/UI/Views`).

## How the user works
- One screen at a time: build it, screenshot it in Play mode, the user looks, fix, then go to the next screen.
- Follow the design boards closely (Claude artifact canvas ENVQ8kJi8b7xgDCLYaAXb5).
- Animate every change in the UI: bars fill and slide (UiProgressBar), claims fly and count up, ready items shake.
- Lists that refresh every second reuse their rows and never destroy and recreate them.
- Icons stay the same across the game: coin = Icons/Game/Coin.png, alliance coin = Icons/Game/AllianceCoin.png.
- Callouts use the Speech Bubble pack (CalloutView / PCallout).
- Edit scenes through SerializedObject in the Editor, not sed (sed makes Unity show a "modified externally" dialog).

## Current state
- DONE (uncommitted, compiles clean): Alliance rows no longer flicker and their bars no longer refill every second.
  `AllianceRowView.Reset` no longer hides every part. Each part a refresh shows goes through `row.Use(go)`, and
  `LateUpdate` hides the parts that refresh didn't use. `UiButtonFx.OnEnable` resets `bornAt` so a re-enabled
  button doesn't replay its hover grow or sound. NEEDS: the user tests it in Play mode (Alliance panels: hover a
  button and watch the bars for a few seconds). APPROVED by the user 2026-12-11.
- Screens done: Heroes, Town HUD, Summon, Campaign, Battle + Level End, Rewards popup, Quests, Events/Calendar,
  Alliance.
- **Chat** (Tools > UI > Parchment > Rebuild Chat Screen; Scripts/Chat/ChatScreen.cs + GameChat.cs): built, and
  every tab checked in Play mode on 2026-12-11. Fixed that day: bubbles fit their text; names show above the
  bubbles (the name row was 30 px, Nunito 22 needs ~30.1, and the Ellipsis overflow hid the whole line, so the row
  is now 34); the Private badge no longer counts the open conversation; the duplicate empty hint in the side
  column is gone; the Notice heading is placed inside its card. APPROVED by the user 2026-12-11.
  Watch item: the chat closed itself once in an earlier session and that never happened again (probably Esc while
  the editor had focus).
  Known: boss and war lines posted before the rally cards existed stay as plain system lines.
- **Skills** (Tools > UI > Parchment > Rebuild Skills Screen; builder Assets/Editor/UI/HyperCasualKit.SkillsScreen.cs,
  code Assets/Scripts/Heroes/SkillsScreen.cs): rebuilt 2026-12-11 in the Heroes style (no design board exists, so
  it follows the Heroes board). Grid of skill tiles (icon edge to edge, type chip, carrier's face, Lv / shards,
  Locked tag), details on the right (type chip, trigger, animated level bar, or shard progress when locked, effect
  box, "Equipped on" with the face, Move/Equip teal, Unequip brown, Upgrade gold with coin cost), and a parchment
  "Equip X on…" hero chooser popup. Messages use the speech-bubble callout. Cards and chooser rows are reused,
  never rebuilt. APPROVED by the user 2026-12-11.
- **Skill popup + skill picker** (Tools > UI > Parchment > Rebuild Skill Popup + Picker; builder
  Assets/Editor/UI/HyperCasualKit.SkillPopups.cs; code Heroes/SkillPopup.cs, UI/SkillPicker.cs): parchment
  2026-12-11. Popup: icon, type chip, trigger, "Equip slot 2 on Agni", level bar (slides on upgrade) + bonus, or
  the signature note; Effect box; Change teal / Unequip brown / Upgrade gold with coin cost (PUpgradeButton,
  shared with the Skills screen); its messages use its own callout. Picker: hint line, filter chips with counts,
  pooled skill cards (icon, name, coloured type + dark owner note), details card, Unequip + wide Equip; opens
  scrolled to the skill already in the slot. OwnerOf notes are plain text now ("On Agni", "Used by X"): the
  picker colours them. Checked in Play mode (popup, upgrade, signature, picker filters, equip). Waiting for the
  user's look.
- **Profile** (Tools > UI > Parchment > Rebuild Profile; builder Assets/Editor/UI/HyperCasualKit.Profile.cs; code
  Town/ProfileScreen.cs): parchment 2026-12-11, two tabs as the user chose. Profile: face, name, power pill,
  stats (heroes owned, campaign levels cleared, alliance), gold Change Name button with coin cost (free "Set
  name" when unnamed), avatar face grid. Settings: Sound effects slider, Music slider (stored for later, no
  music yet), Button sounds switch (UiToggle, slides), version + player ID line. New GameSettings
  (PlayerPrefs settings.sfxVolume / settings.musicVolume / settings.buttonSounds / player.id); BattleSfx scales
  every sound by SfxVolume and skips UI ticks when ButtonSounds is off. Checked in Play mode (both tabs, slider
  saves 40 %, switch saves off). Waiting for the user's look.
  The Town HUD's face (top left) now nests the same AvatarIcon prefab as the Profile (user saw them differ:
  the HUD had its own gold frame with a zoomed portrait). Rebuild Town HUD after touching it.
- **Lineup** (Tools > UI > Parchment > Rebuild Lineup; builder Assets/Editor/UI/HyperCasualKit.Lineup.cs; code
  Levels/LineupController.cs): parchment 2026-12-11, no design board (Heroes style). Formation panel (4x4 grid,
  "Front line" arrow; cells are Card_Outlined with the shared AvatarIcon filling the cell, no name (user asked 2026-12-11), gold Card_Highlight when selected, teal
  tint on empty cells only where a tap would place/move), details panel (avatar, name, "Level 6 · Mythic", cell
  line, real levelled stats via PlayerHeroes.StatsOf in reused StatItems, signature + 2 equip slots as reused
  Heroes SkillRows; slot rows open the parchment SkillPicker, the signature row shows its description in the
  callout; brown Remove), roster strip of avatar cards (strongest first, gold when picked, dark cell tag). All
  messages use the callout. New UiPunch: the face pops when a hero lands on a cell. Checked in Play mode (select,
  move, picker, full-team callout). Waiting for the user's look.
- **Backpack** (Tools > UI > Parchment > Rebuild Backpack; builder Assets/Editor/UI/HyperCasualKit.Backpack.cs; code
  Gacha/BackpackScreen.cs): parchment 2026-12-11, no design board (Skills style). Tab chips (Resources / Hero
  shards / Skill shards, red Badge dot when something can be combined), dark coin pill (PCoinPill), filter chips
  (All / Collecting / Ready / Spare) + caption, left-aligned grid of pooled ShardCards (no shard mark: user removed it; hero face via AvatarIcon or skill icon
  square, name, coloured type line; bottom slot = green shard bar "5/10", gold Combine, or green "x8 spare" chip;
  ready cards use Card_Highlight). Bars slide only when the same stack changes. Combine message = callout on the
  tab. The old CoinPill helper moved into HyperCasualKit.Buildings.cs until those screens are redone. Checked in
  Play mode (all tabs, combine). Waiting for the user's look.
  Tapping a card (user request 2026-12-11) opens its details: hero -> HeroesScreen.OpenHero (straight to the
  details page; its back arrow / Esc close the whole screen, back to the Backpack), skill -> SkillsScreen.OpenSkill
  (filter All, selected, scrolled into view). Wired in TownController (backpack.OnHero / OnSkill).
- **Name prompt** (built by Tools > UI > Parchment > Rebuild Profile, prefab Screens/NamePrompt, registered as
  UiScreens.namePrompt; code Town/PlayerNamePrompt.cs): parchment 2026-12-11. PModal "Welcome, traveller" (first
  launch: no X, no Cancel, gold Begin) or "Change name" (X, brown Cancel, gold Change name with the 500-coin cost
  via PUpgradeButton). Big Input field, rule line; errors (too short, not enough coins) in the callout over the
  field. Checked in Play mode (rename charges 500 and updates the HUD; first-launch look).
- **Building popups** (Tools > UI > Parchment > Rebuild Buildings, file HyperCasualKit.BuildingPopups.cs; code
  Town/BuildingPanel.cs, BuildingMenu.cs, BuildingScreens.cs): parchment 2026-12-11.
  - Menu over a tapped building: square teal Open / gold Upgrade (grey when locked / max), Pill_Dark labels,
    red dot when an upgrade is possible. Sprites live on BuildingMenuView (ParchmentKit is editor-only).
  - Upgrade panel: PModal titled with the building's name; left card with the next look, glow, "Next look" chip,
    IV -> V chips; right: teal level chip, description, benefit table (rows pooled), requirement + time chips,
    gold Upgrade button with the coin cost (Button_Disabled face when it can't upgrade; tapping still explains why
    in the callout). While building: green bar + time left (no success bubble, the label says it).
  - Town Hall: PModal, subtitle, feature rows (teal TH chip, name, description, Unlocked / Town Hall N).
  - Coin Mine: PModal, rate card, Stored + gold bar, Full in, gold Collect; "+N coins" in the callout.
  - Checked in Play mode: panel, upgrade start, menu, Town Hall, Coin Mine collect.
- **Research** (Tools > UI > Parchment > Rebuild Research, file HyperCasualKit.ResearchScreen.cs; code
  Town/ResearchScreen.cs, views ResearchView / ResearchNodeView / ReqRowView): parchment 2026-12-11. Full screen like
  Skills: header (subtitle, dark slot pill, coins), tree on the Panel (rows, lines and round nodes placed by
  ResearchScreen; columns spread over the panel width; node colours teal/gold ring = ready, green ring = researching,
  gold = maxed, beige + lock = locked), details panel (icon circle, name, tag chip, level pips and requirement rows
  pooled from hidden templates, Bonus now -> next, Research time, gold Research button with cost, Button_Disabled face
  when blocked: tapping explains why in the callout; green bar while running).
  Checked in Play mode (open, locked explanation, start research). Header overlap fixed after: subtitle shortened to
  "Academy N · one research at a time", slot pill 460 wide (rebuilt, not yet seen on screen).
- ALL SCREENS ARE NOW PARCHMENT (2026-12-11). The user commits when they've looked.
- **PvP screens (2026-12-11): BUILT as parchment.** Arena / Unranked / Ranked are pages of the Events screen
  (HyperCasualKit.PvpScreens.cs: MakeArenaPage, MakePvpPage(ranked); rebuilt by Rebuild Events Screen) and the
  tournament Bracket is its own prefab (Tools > UI > Parchment > Rebuild Bracket, registry UiScreens.bracket).
  Code: ArenaBoard.cs, PvpBoard.cs, PvpBracket.cs fill views ArenaPageView / PvpPageView / BracketView (+ row
  views PvpRowView, RivalCardView, LogRowView, BracketSeatView); shared helpers in Pvp/PvpUi.cs (pooling, log
  tags WIN/LOSS/DRAW/DEF/INFO, faces). Layout numbers are for the real 1920-wide canvas (NOT 2400): side columns
  ~480, text boxes >= 1.45x font size (PvLabel enforces it), PvSpan stretches a child across its card.
  All four checked in Play mode. Designs on the canvas, row "PvP" (Arena/Unranked/Ranked/Bracket.dc.html).
- **Canvas "As built in Unity" row (2026-12-11):** under the PvP row, 11 screenshot boards (Built*.dc.html:
  Heroes, Skills, Lineup, Backpack, Profile, Alliance, Chat, Arena, Unranked, Ranked, Bracket). Source PNGs in
  Screenshots/asbuilt (+ small/ JPGs). Added after: Town HUD + building buttons, Research, Town Hall, upgrade
  panel, Coin Mine, then Quests, Events calendar, Summon, Campaign areas + area map, Battle, Level End (23 boards).
- GEMS (added 2026-12-11 by another agent, undocumented until now): premium currency PlayerInventory.gems,
  Gacha/Gems.cs (1 gem = 500 coins), UI/CurrencyRefillPrompt.cs ("not enough coins" popup), HUD gem pill whose "+" is
  the Store button, RewardKind.Gems, GameSave.ResetAll (debug "RESET ALL GAME DATA"). User decision 2026-12-11: the
  Store sells BOTH gem packs and coin packs (mock real money); Deals rewards mix gems, coins and shards.
- DEALS BUILT (2026-12-11), waiting for the user's look. Data Assets/Scripts/Deals/PlayerDeals.cs (PlayerPrefs
  "player.deals"; offers, prices and amounts are placeholders defined at the top), screen Deals/DealsScreen.cs, views
  DealsView / DealBundleView / DealDayView / DealGrowthRowView / DealCardView, builder HyperCasualKit.Deals.cs
  (Tools/UI/Parchment/Rebuild Deals), UiScreens.deals. HUD Deals button red dot = gift ready or a monthly payout to
  collect (dealsDot). Tabs: Bundles (3 limited offers, stock resets each period: Durga 3 days, Warrior and Arena
  weekly from Monday), Daily gift (7-day streak, a missed day restarts at 1), Growth (TH III / TH V / Lv 20 / TH VII /
  Lv 40, bought once), Monthly card (Small / Medium / Big, 30 days, collect once a day; missed days are lost).
  Summon tickets don't exist, so the design's "summon ticket" / "free summon" extras became gems (weekly 100 on
  Medium; 20 gems + 2 skill shards a day on Big). Buying is MOCKED (gives contents at once). Verified in Play mode:
  gift claim, bundle buy (stock 2 -> 1), Growth lock by Town Hall, monthly buy + collect. Not seen after the last
  rebuild: taller streak cards. Login streak is a 4 + 3 grid (user asked 2026-12-11): days 1-4, then 5-6 and day 7
  two cells wide with a bigger icon and text (the final prize).
  DEALS v2 (2026-12-11, user request): 6 tabs (Bundles, Daily gift, Growth, Monthly card, Hero Packs, Skill Packs).
  Bundles scroll sideways; Growth, Hero Packs and Skill Packs scroll down. All four are pooled from ONE hidden
  template each (DealsView.bundleTemplate / growthTemplate / heroPackTemplate / skillPackTemplate, filled by
  DealsScreen.Fill -> PvpUi.Pool), so adding offers to PlayerDeals.Bundles / Growth just works. Hero and skill packs
  are generated from GameCatalog (PlayerDeals.HeroPacks / SkillPacks: one per hero / equip skill, placeholder
  $4.99 = 20 shards + 5,000 coins + 50 gems, $2.99 = 15 skill shards + 3,000 coins, no buy limit). Daily gift has a
  "Gift hero" row: Change opens a chooser of all heroes (Random button too); PlayerDeals.giftHero (saved) is the hero
  Day 5 and Day 7 pay shards of, and the labels show its name. Verified in Play mode: every tab, 30 hero packs,
  60 skill packs, chooser pick updates Day 5/7 + saves.
  Then (user request): a 4th bundle "Scholar's Chest" (Saraswati, weekly, 3 per week, skill shards) to exercise the
  sideways scroll; Hero / Skill Packs are a grid two rows tall that SCROLLS LEFT TO RIGHT (user corrected
  2026-12-11), filled column by column (top, then bottom); DealsScreen.FitTwoRows sizes the cells from the viewport
  at runtime so three columns x two rows fill the view on any screen shape. Builder: HorizontalScroll(twoRowGrid).
- STORE BUILT (2026-12-11), waiting for the user's look. Data Assets/Scripts/Store/PlayerStore.cs (PlayerPrefs
  "player.store": which packs used their first-buy x2; pack amounts/prices are placeholders at the top), screen
  Store/StoreScreen.cs, views StoreView / StorePackView, builder HyperCasualKit.Store.cs (Tools/UI/Parchment/Rebuild
  Store), UiScreens.store. Follows the "Store" board: tabs Gems / Coins, six cards each in a 3 x 2 grid (user asked 2026-12-11; wide cards: icon left,
  amount / bonus / price right) (red FIRST BUY x2 ribbon, green
  +% tag, BEST card gold-edged, icon grows with the pack, gold price button), test-price note, Restore purchases
  (callout: packs are consumables, nothing to restore). HUD gem "+" opens Gems, coin "+" opens Coins
  (TownHudView.Actions.coinStore; gemStore is the pill's "More" button: it used to be the pill itself, which takes no taps). Buying is MOCKED and shows the Rewards popup. Reset in GameSave.ResetAll.
  Deals builder's pill is now the shared CurrencyPill helper. Verified in Play mode: both tabs, first buy gave x2
  (60 -> 120 gems) and its ribbon went away, coin "+" opens Coins.
  NOTE: gem pack sizes (60 gems for $0.99) don't fit Gems.CoinsPerGem = 500 (1 gem = 500 coins, so $0.99 of gems =
  30,000 coins vs 1,000 from the coin pack). One of the two needs retuning.
- PvpPageView / ArenaPageView: another agent's runtime restyle of Set Lineup (which did not compile) was reverted.
- MAIL BUILT (2026-12-11), committed by the user in ee8aace. Designs approved; build order Mail -> Deals -> Store.
  Data: Assets/Scripts/Mail/PlayerMail.cs (PlayerPrefs "player.mail", kept 30 days, max 50 reports, Changed event,
  Send / SendReport / Welcome (1,000 coins once) / Claim / ClaimAll / Delete / DeleteRead / ResetAll in debug reset).
  Screen: MailScreen.cs + MailView / MailRowView / MailHeroRowView, builder HyperCasualKit.Mail.cs
  (Tools/UI/Parchment/Rebuild Mail), UiScreens.mail. HUD Mail button has a red count (mailDot/mailCount).
  Hooks: Arena weekly chest is now MAILED (System tab) instead of a popup; Arena.Finish and bot defence hits file
  reports; Pvp.Finish and HitPlayer file Ranked/Unranked/Tournament reports; alliance mail on join, member joins,
  war declared, war settled, boss defeated (info only: rewards still go to gift chests). CustomBattle.Result now
  carries per-hero mine/theirs (damage, fell, level) filled in LevelBattleController.FillReport for the Details popup.
  Verified in Play mode with sample mail (claim, tabs, report, Details). NOT yet seen live: a real Arena/PvP fight or
  alliance event producing mail. Then build Deals, then Store.
- Earlier: Store, Deals, Mail designed on the canvas (row "Store, Deals, Mail", y 17880+), approved by the user. Decisions in memory store-deals-mail: mock real-money coin packs with first-buy x2;
  Deals tabs Bundles / Daily gift (7-day streak) / Growth / Monthly card (small, medium, big); Mail tabs System /
  Alliance / Reports with Claim / Claim all. One canvas board per tab. Re-read canvas files before publishing:
  the canvas assistant edits them too.
- Seen in the Level End shot: world-space HP bars of units show through the subtitle line (draw order bug, not fixed).
  TownFeatures: Unranked and Ranked PvP now built = true. Missions REMOVED (user, 2026-12-11: skip it for now;
  Daily/Weekly Quests cover tasks). The canvas "Missions" board is really the old chapter-map idea that became
  the Campaign map.
  Main.dc.html no longer shows the player level (Profile only).
- **Player XP (2026-12-11):** Progression/PlayerXp.cs, one account-wide level (PlayerPrefs "PlayerXp.Total").
  Placeholder amounts: fight win 40 / loss 15 (every fight: campaign + custom battles in LevelBattleController,
  PvP through Pvp.Grant), building level-up 60 x level, research 40 x level, hero star-up 120, skill upgrade
  15 x level; curve ToNext(level) = 100 + 60(l-1) + 6(l-1)^2. Shown ONLY on the Profile (blue Star_Blue.png star
  with the level, green XP bar, "160 / 166 XP"). The user asked to keep it OFF the Town HUD and off the PvP
  screens. HUD top-left is "Name · Town Hall N", then power.
- C# is version 9 here: no `(a.b, var c) = ...` mixed deconstruction. Unity's console keeps old compile errors
  around; check Logs/Editor.log line order before believing them.

- **Progress bars (2026-12-11, user request):** bars no longer fill up when a window opens; they slide only
  when the value changes on screen (UiProgressBar: snap on enable + 0.25 s settle window; SetInstant when the
  panel switches to another hero/skill; SlideBetween(before, after) for Level End XP gains).
- **Hero art (2026-12-11):** last v2 batch imported (Rukmini, Varuna, Vayu, Vishnu, Vishvakarma, Yama, Yamuna,
  Hamsa), so every hero has production art. Fixes are in each folder's import.txt (Tools > Heroes > Import
  Production Sprites; see Docs/Art/HeroSpritePrompts.md). Yama's Death/Stunned/Victory were redrawn and
  re-imported (gold crown throughout). Old sheets, Hamsa's placeholder and the misspelled duplicate folders are
  deleted; every hero prefab points at Assets/SpriteSheets/Heroes/<Hero>.png.
- **Callout bubble fix (2026-12-11, user report on Skills):** the bubble drew as a flat box with a floating
  pointer and hung past the details panel. PCallout now uses corner 48 (the Speech Bubble sprite has ~1/3 empty
  border, so small corner values shrink the rounding/outline to nothing), a solid diamond pointer (outline behind
  the bubble, fill over its outline so they join), and CalloutView keeps the bubble inside the span of the
  tapped button's row. HeroesScreen now uses CalloutView too (its copy of the placement code is gone).
  Rebuilt: Skills, Heroes, Quests, Events, Campaign. Checked in Play mode (above a button, flipped below a chip).

## Testing in Play mode
Back up the save first: `reg export "HKCU\Software\Unity\UnityEditor\TGames\Gods-AutoBattler" <file> /y`.
The company name is **TGames**: the old `DefaultCompany` key is stale and backing it up protects nothing (found 2026-12-13).
After stopping: `reg delete` that key `/f`, then `reg import <file>`, and check a value through `PlayerPrefs` in edit mode.

## Next step
**TOP PRIORITY (user, 2026-12-13): the World Map.** Full design + build plan in `Docs/WorldMap.md`. Step 1a (seeded,
instant battles: `BattleRandom`, `BattleManager.RunInstant`, `QuickBattle`, `BattleSetup`) is done and checked. Next:
step 2, the offline World Map with bots, built in slices: 2.1 done (WorldMap scene via Tools > UI > Parchment > Rebuild World Map; `World.Service` = `LocalWorldService`, saved in PlayerPrefs `world.state`; pan/zoom `WorldMapCamera`; `WorldMapHudView`; World button on the Town HUD). 2.2 done (squads edited in the Lineup scene via `World.EditingSquad`, marches + QuickBattle fights in `LocalWorldService.Marches.cs`, numbers in `WorldRules`). 2.3 done (castle fights, bot attacks caught up offline, teleport after 3 hits, `LocalWorldService.Castles.cs`). 2.4 done (`LocalWorldService.Buildings.cs`, numbers in `BuildingRules`): the castle defends with its own Castle Defence lineup (Lineup scene id `WorldRules.CastleDefence` = 10, user decision: separate from campaign/Unranked; down or marching heroes sit out), and one Building Defence lineup (id 11) can be placed on one building of your alliance. Neutral-Buildings start with a 5-lineup bot garrison; you must be in an alliance to attack; the first hit locks them 2 h, each march fights the next standing lineup, beaten ones stay beaten until the lock ends; beat all 5 = capture, 24 h shield, gems for members who beat a lineup, coins to all by Mail, hourly coins and a hero stat buff (`WorldBonus`, PlayerPrefs `world.buffs`, read by `AllianceBonus.StatPercent`). Bot alliances capture buildings and assault yours over time (`QuickBattle.Run(units, units)` bot-vs-bot). 2.5 done (`LocalWorldService.Rallies.cs`, numbers in `RallyRules`): 6 rally bosses (tier by distance to the middle, shared HP that heals after 6 h); Rally from the boss card with one squad, 1 min gather at your castle while 2-5 bot allies join, then squads fight it 1v1 strongest first with HP carrying over (`QuickBattle.Result.rightHp`); a kill pays everyone the same with no down, a fail puts your heroes down; other alliances chip at bosses. Also the user-confirmed anti-whale cap: one player beats at most 2 lineups per building lock (`BuildingRules.MaxDefeatsPerLock`, bots too); bot allies hit buildings your alliance has locked so a capture can finish. The map now refreshes the player castle (alliance, power) whenever the scene opens, and alliance members who joined later move into loner castles. 2.6 done (`LocalWorldService.Shop.cs`, items in `HonorShop.Items`): Honor shop opened by tapping the Honor pill (8 h shield for 60 Honor or 200 gems, stacking; teleport for 40 Honor or 120 gems; 5 shards of an owned hero for 30 Honor; 10,000 coins for 25 Honor); manual teleport = pick a tile on the map (faded castle + confirm card, refused while any squad is out, shield kept); "Heal all down" in the Squads panel costs 1 gem per minute left per hero. STEP 2 IS DONE and on every branch. Tuning pass done (generated teams carry 2 equipped skills + an attack boost past level 60; boss HP 20k x 1.45 per tier). Step 3 started: `Account` (Assets/Scripts/Account) signs in to UGS Authentication as a Guest at launch (package com.unity.services.authentication, cloud project already linked); Profile shows the account id; offline play still works. Server skeleton done in `world-server/` (ASP.NET, .NET 10 SDK installed via winget; `dotnet run`, http://localhost:5080): checks the UGS token (JWKS, issuer, audience `upid:<project>`), `/health` and `/me`; the game's `WorldServer.Me()` gets its own player id back. User decision: the server runs on this PC until step 5, when paid hosting is picked. STEP 3 IS DONE (guest sign-in + server skeleton) and on every branch. Google / Apple sign-in is ON HOLD: the user has no Play Console or Apple developer account yet; UGS links them to the existing guest account later without losing progress. Next: step 4 (server-owned save). The user leaves all server work to the agent. The VFX review restarts later (hero
art upgrade coming). World Map work goes on branch `feature/world-map` (commit + push there). Only when a build-plan
step is finished and checked do `main` and the other branches move to it.

The user looks at the skill popup + picker and Profile; fix what they report. Then the old-style screens listed above, one at a time. The user commits when they're all done (do not commit unasked).

Performance pass, not started: `Docs/Performance.md`.

**Old font removed (2026-12-11):** UiTheme title/body fonts are now LilitaOne (Outlined) / Nunito Black, so every
code-built text (town toasts, map labels, debug menu) matches the parchment screens; HyperCasualKit.SetUpTheme writes
the same. BoldPixels is no longer used by any scene or prefab in use (Battle.unity battle-log/speed texts and Hero.prefab
switched to Nunito Black; only the unused Kit/ prefabs still have it). Lineup "Copy campaign" is now a prefab button
(LineupView.copyCampaign, teal), shown for Arena/PvP teams only. Profile "Change name" no longer shows the coin price
(the name prompt shows it).
**Chest facing (2026-12-11):** Chest_Divine, Chest_Rare_Open, Chest_Epic_Open and Chest_Divine_Open PNGs were drawn
facing left; they are now flipped on disk so every chest picture faces right (closed and open match in Quests,
Campaign area chest, Alliance). QuestsView.mirroredChests is now empty; don't add runtime mirroring back.

**Optimization pass (branch feature/optimization, 2026-12-11):**
- Build scenes are Town, Lineup, Battle only (SampleScene and FightTest stay in the project as editor test benches).
- Deleted the three Vefects Demo/Resources folders (~127 MB that Unity always shipped; the game used none of it).
- 2026-12-23: deleted the store packs that only work in a 3D / built-in pipeline project (Hovl Studio, Travis Game
  Assets, Magic Pig Games HOVL projectiles, GabrielAguiarProductions installers) and the 3D packages ProBuilder, AI
  Navigation, the terrain/terrainphysics/cloth/vehicles/wind modules and the MCP probuilder/navigation/terrain extensions.
- Block compression needs sizes in multiples of 4: 79 used pictures (campaign backgrounds, hero portraits, ...) were
  padded by 1-3 px at top/right (edge-copied for opaque art, transparent otherwise) so they compress (MountKailash
  27 MB -> 3 MB). 9-sliced panels were skipped. Rule for new art: make sizes multiples of 4 (8 if Unity downscales it).
- Hero sprite sheets (Assets/SpriteSheets) capped at max size 2048 and padded to multiples of 8 (transparent top/right,
  frame rects unchanged) so the halved sheets still compress: hero sheets 231 MB -> 59 MB; all textures the game uses
  432 MB -> 260 MB. Battle looks the same (Screenshots/heroes_4096.png vs heroes_2048_compressed.png).
- HeroDefinition.faceRect is in the IMPORTED battle-sheet pixels (FacePortraitGenerator writes it that way, and
  HeroMenuArt.Face / HeroDefinition.FaceSprite read it that way). The 2048 cap halved the sheets, so all 30 heroes'
  faceRects were scaled by 0.5 on 2026-12-11. If a sheet's max size changes again, rescale faceRect too (or rerun
  Tools > Heroes face generation), or avatars crop the wrong spot.

## Tournament time limit + bracket power (2026-12-11, branch feature/optimization)
- `Pvp.TournamentMinutes = 15`: entering a tournament sets `State.tourneyDeadline` (UTC ticks). `Pvp.Ensure` auto-forfeits
  once it passes ("Time ran out: you forfeited the tournament." in Recent fights), but never while a fight is under way
  (`pendingId` set): that fight still counts and the forfeit lands after it. Old saves with an open bracket get 15 min from load.
- Countdown: the Tournament card chip and the bracket status show "mm:ss left"; EventsScreen.UpdateTimer refreshes an open bracket each second.
- Bracket seats show "Power N" (team power) instead of the first hero's name (`BracketCard.power`).
- Skip button NOT built: battle damage lands on animation events / VFX timings in BattleManager coroutines, so there is no
  instant headless result yet. Options given to the user: fast-forward the real battle, power-odds roll, or a headless sim refactor.
- Ranking podium (Arena right column, Ranked season ladder): `PvPodium` in HyperCasualKit.PvpScreens.cs builds three
  PvpRowView seats (index 0 = 1st; 2nd left, 1st middle with the trophy, 3rd right; `background` = the medal stand).
  `PvpUi.FillPodium` fills them and returns how many it took; the pooled list below starts at 4th. Your face gets the gold frame.
- Unranked "See the season skills" now swaps the roster card to a 5 x 6 grid of the season skills (greyed if not owned; `Pvp.SeasonSkills()`), title "Season skills", button "See the season heroes" toggles back. The old callout list is gone.
- Town scene: `TownController > Skip Blueprint Fetch` starts straight away on built-in data (no wait for the blueprint server). Off = fetch as set in ServerBlueprintSettings (Fetch On Play).
- **Skill upgrade alerts:** a skill card shows the green Badge_Up arrow (top-right of the icon) when `PlayerHeroes.CanUpgradeSkill` is true, and the Town Skills tab gets a red dot (`TownHudView.skillsDot`) when any skill can be upgraded.
- **Calendar fit:** `EventsScreen.FitGrid` shrinks each reward tile to fit its cell, since up to 31 days means 5 shorter rows.
- **TownController `booted` flag:** `Update` does nothing until `BootTown` has built the screens (it waits on the blueprint fetch first).
- **Story quests:** the Story tab lists every unclaimed story quest (all campaign levels), not just 5 ahead; `StoryLookAhead` is gone.
- **Review pages (2026-12-12):** UI review https://claude.ai/artifact/V53dXDsgd3h7nMQc7fexUF (87 screens) and VFX review https://claude.ai/artifact/1fjhRjPXm8Sp6u5DxayaGY (93 looping clips from the SampleScene VFX bench). Both save marks/notes to their db collection `reviews` (UI: doc id = screen id; VFX: `vfxNN`); read them with db_list. Captured with `.ai-game-dev/snippets/UiTour.cs` (Shot / Grab / Sheet helpers).
- **Found while capturing:** the coin refill popup never opens (UiScreens.currencyRefill not assigned: run Tools > UI > Parchment > Rebuild Currency Refill); the Defeat screen still prints "First clear bonus included" under 0 rewards.
- **Loading screen (2026-12-12):** `Screens/Loading.prefab` (LoadingView, Tools > UI > Parchment > Rebuild Loading Screen) covers the Town while `BootTown` fetches the blueprint (black, title, green bar easing to 90% over the timeout, at least 0.5 s); only shown when a fetch actually runs. First-launch name window now sits on a black backdrop (rename keeps the dim one). Rebuilding Profile also created the missing `CurrencyRefill.prefab`, so the coin refill popup opens now.
- **Scene transition (2026-12-12):** every scene load goes through `SceneTransition.Load(GameScenes.X)` (never `SceneManager.LoadScene` directly): `Screens/SceneTransition.prefab` (own overlay canvas, sort 1000, DontDestroyOnLoad; Tools > UI > Parchment > Rebuild Scene Transition) slides the `Assets/UI/Loading/CloudBank.png` banks in from both sides, loads async with "Loading...." + a random hero's Run frames bottom-right, waits for `TownController.Booted` (blueprint fetch) and slides them out. Unscaled time. The black Loading screen now only shows on a cold start.

## Onboarding v1 (2026-12-12)
- **New game = ruins**: `PlayerBuildings.Entry.ruined`; a save with no building data starts with every building but the Town Hall ruined (old saves keep theirs). Ruins show `Assets/Art/Town/Ruins.png` (`UiScreens.ruinedBuilding`) in place of the art, no level plaque. Tapping a ruin offers only **Rebuild** (`PlayerBuildings.RebuildCost` = Lv II upgrade cost, 300 coins, instant; placeholder). A ruined Coin Mine mines nothing; mining starts on rebuild.
- **Tutorial** (`Onboarding` step in PlayerPrefs `onboarding.step`, cleared by Reset All; constants in `Onboarding.cs`). Steps 0-18, then 19 = waiting for the lineup/first-battle steps (not built yet):
  0 rebuild shrine ruin (free, +200 coins) · 1 enter shrine · 2 Summon x1 = Hanuman (`GachaBanner.ForcedHero`) · 3 "first hero" · 4 Back · 5 Heroes tab unlocks, tap it · 6 intro, +2x Summon x10 coins · 7 Summon Heroes · 8 Summon x10 = 10 Ganesha shards (`ForcedHeroShards`) · 9 Summon x10 again = 10 War Cry shards (`ForcedSkillShards`) · 10 Back · 11 Skills + Backpack unlock, tap Skills (opens on War Cry) · 12 Combine (the Skills screen can now combine 10 shards) · 13 Back · 14 Backpack · 15 Hero shards tab · 16 Combine Ganesha · 17 Back · 18 Lineup unlocks, tap it → Lineup scene, step 19.
  Steps resume after a restart (each one reopens the screen it needs). Events/Deals/Summon/Mail stay locked until step 99 (`Done`).
  - **Lineup scene** (`LineupController.RunOnboarding`, steps 19-34; opening the Lineup mid-tutorial clears the team and restarts at 19): pick Hanuman → front-line cell (0,1) → pick Ganesha → front (0,2) → attack-order note (campaign battles use `TargetRule.FrontLine`) → select Ganesha → move to second line (1,2) → signature-skill note → 2-equip-slots note → select Hanuman → slot 1 → pick War Cry → Equip → experiment note → max 5 note → Back (the lineup saves itself; there is no Save button).
  - **Level 0** (step 35): the Town's Campaign button reads "Level 0" and starts `Onboarding.StartLevel0()` (a `CustomBattle` of kind "tutorial": Kubera + Kamadeva, level 1, no skills, half HP, half power, 50 rounds) until it's won. **Battle scene** (`LevelBattleController.RunOnboarding`, 36-43): the fight waits for 3 notes (auto battle / skill chances / most HP wins after 50 rounds), the speed button starts it; a win shows the Rewards popup (Agni + 500 coins; +100 XP per team hero on the result), then Battle Log → log note → Back to Town. A loss or leaving early goes back to step 35. Town step 44: closing message → Done.
  - Overlay: each step appears after `OnboardingView.stepDelay` (0.3 s, on the Onboarding prefab; taps blocked meanwhile) and animates itself in any scene (`OnboardingView.Update`). `OnboardingOverlay.Block()` = invisible tap blocker (used for the whole Level 0 fight).
  - Combining shards: Backpack (heroes + skills), Skills screen (Combine on the detail button; ready cards sort first and say "10/10 · Combine"), Heroes screen (the Star Up button reads Combine for a locked hero with 10 shards; roster card says COMBINE).
  - After each tutorial summon the results stay up with a "Tap Done" step before Back. The Backpack always opens on Resources (first tab).
  - Town HUD right column: Quests, Events, Deals, Mail (no Summon: the shrine is on the map). Locked buttons are hidden, not covered, and the rest close up from the top (`TownHudView.LayoutSide`). Events/Deals/Mail appear when the tutorial ends; Quests at Town Hall 2.
  - Rebuilding a ruin takes `PlayerBuildings.RebuildSeconds` (5 s): the building stays ruined with buildEnds set, and `Complete` clears `ruined` (level stays I). The tutorial's Shrine rebuild waits for it (`TownController.AfterRebuild`). Rebuild/upgrade VFX (`BuildFx`, added to each building by `TownController.AddNameTag`): while building, shake + hammer (`Resources/Fx/Hammer.png`, pivot on the grip, left of the building) + hit-star + dust + bricks; `Finish()` on completion = flash, gold ring, `TownBuilding.Celebrate()` bounce, sparkles; the level plaque pops when its number changes.
  - The HUD chat ticker stays hidden while the Alliance Tower is a ruin. Hero/Skill packs in Deals list only owned heroes/skills (`PlayerDeals.OwnedHeroPacks/OwnedSkillPacks`).
  - Test helper: `.ai-game-dev/snippets/OnbRun.cs` taps through the overlay (and closes Rewards popups) until a step. Driven by `TownController.RunOnboarding`; overlay is `OnboardingOverlay` + prefab Screens/Onboarding (Tools > UI > Parchment > Rebuild Onboarding): dim with a runtime hole texture, pulsing ring, bobbing arrow, Vishvakarma + bubble; a blocker swallows every tap except the catcher over the target.
- **HUD locks** (TownHud `*Lock` covers, `TownController.Gate(step, action)`): Quests until Town Hall II, Alliance until III; Heroes from step 5, Skills/Backpack from 11, Lineup from 18; Events/Deals/Summon/Mail until Done.
- `SceneTransition.Load` while the clouds are still moving now queues the scene (it used to be dropped).
- Gotcha: the editor keeps `PlayerX.Current` statics between Play sessions, so after restoring a save from the registry, Play can still show the previous session's data.

### 2026-12-12: unlock levels, one builder, rank rewards panel, Ranked season
- TownFeatures: Research TH3, Ranked PvP TH4 (Alliances TH3, Unranked TH4). Unranked/Ranked pages show a dark "unlocks at Town Hall IV" cover (`PvpPageView.lockedCover`).
- Alliance tab stays locked while the Alliance Tower is a ruin. Ruins can't be rebuilt before the Town Hall unlocks their feature (`PlayerBuildings.LockedOrBusy`).
- One builder: `PlayerBuildings.BuilderBusy` blocks any upgrade/rebuild while another build runs.
- `TierRewards.Show` + Screens/TierRewards prefab (Tools > UI > Parchment > Rebuild Tier Rewards): rewards-by-rank panel (Design board ArenaRewards). Arena Rewards button uses `Arena.RewardTiers`; Ranked uses `Pvp.SeasonTiers`.
- Ranked: ladder = `Pvp.LadderPlayers` (1000). Past the 49 fighting bots the rest are made up from the month seed (`Pvp.Crowd`, not saved; shortcut until a server). The ladder list only builds ~16 rows (`PvpBoard.FillLadder`). Season rewards are mailed on the 1st if the player played ranked (`Pvp.MailSeason`). "Season heroes" button opens the roster popup.

## Blueprint server admin (2026-12-12)
- `server/` — `npm run dev`, UI at http://localhost:3000. Environments (Production / Staging / Development) + named versions; draft until **Save Blueprint**. Unity: `ServerBlueprintSettings` + optional `TownController.skipBlueprintFetch`.
- Tabs: heroes, skills, quest catalog + daily/weekly boards + chests, reward catalog, sign-in calendar (1–31 days, add/remove), feature flags.
- **Sync hero/skill list from Unity** (Heroes / Skills tabs) or CLI `npm run ensure-heroes` / `ensure-skills` — scans `Assets/Heroes/Definitions` and `Assets/Heroes/Skills/Equip`, merges ids into draft (or all json on disk).
- Next admin expansions: deals packs, gacha banners, store — see `server/README.md`.
- Unranked/Ranked season skills show a lock badge when not owned. Arena card says "Lineup", used for attack and defence.

### 2026-12-12 (later): review fixes
- Summon x10 results heading is a dark plate with gold lettering (no longer looks like a gold button).
- Coin refill popup: gems pill above the text, plain gold "Get N coins · G gems" button.
- Heroes grid starts from the left; "Locked" on hero and skill cards is outlined text with no dark pill.
- Every first clear gives gems: `Gems.LevelFirstClearGems` (5), area boss levels 10 + 5 x area. Stage panel shows coin, gem, XP tiles; the result screen has a gem tile.
- Result screen: Replay removed; Town (and Back to Town) clears `CampaignScreen.ReopenArea`, so the Town opens on its plain view.
- `CalloutView.Say(msg, at, rewards)` shows reward icons after the text (area chest, Coin Mine collect).

### 2026-12-12: Android build + CI
- Package `com.TGames.GodsAutoBattler`, ARM64 IL2CPP, ASTC textures (art 1024 px and up has an Android override to ASTC 6x6; small icons stay 4x4). APK about 113 MB.
- App icon: `Assets/Art/AppIcon/AppIcon.png` (Hanuman), adaptive background layer; foreground layer is empty.
- Signing: `Keystore/godsautobattler.keystore` (git-ignored, alias `godsautobattler`). Unity forgets the passwords on restart: re-enter them in Publishing Settings before a local build.
- `Assets/Editor/Build/AndroidVersionBump.cs` raises the version code on every local build; CI uses the run number.
- `.github/workflows/android-build.yml`: GameCI build, APK artifact, Firebase App Distribution to group `testers`. Runs from the Actions tab or on push to main. Secrets: UNITY_LICENSE/EMAIL/PASSWORD, ANDROID_KEYSTORE_BASE64/PASS, ANDROID_KEYALIAS_PASS, FIREBASE_APP_ID, FIREBASE_SERVICE_ACCOUNT.
- Builds keep the blueprint fetch off (`fetchOnPlay: 0`); a live server must be HTTPS.
