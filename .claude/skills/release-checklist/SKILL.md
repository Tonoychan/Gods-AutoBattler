---
name: release-checklist
description: Go/no-go check before a tester phone build, an Oracle server deploy, or a store release. Scans for leftover debug code and TODOs, checks the build, servers, content and store readiness, and gives NOT READY / READY with reasons. Use when the user asks to ship, build for testers, deploy, or "are we ready". Checks only: never builds, deploys or publishes without the user's go. Adapted from donchitos/claude-code-game-studios /release-checklist.
---

# Release checklist

First ask (never assume) which release: **tester build** (Android to testers + testers api.), **server deploy only**
(dev-api. / api. / staging-api.), or **store release** (Production, far later). Read Docs/HANDOFF.md and memory
deploy-cadence, oracle-hosting, server-rewards, commit-policy.

## Code and content
- `git status` clean or everything wanted is committed (commit only when the user says, see commit-policy).
- Grep Assets/Scripts, world-server, server for TODO, FIXME, HACK, Debug-only cheats, test tokens, hard-coded localhost / dev URLs.
- Debug tools hidden in release (debug tokens, event cheats, FightTest bench not in the build).
- Unity compiles with no errors; EditMode/PlayMode tests pass (tests-run); world-server `dotnet test` if present.
- No placeholder art showing on launch heroes that are enabled (Docs/Roster.md, memory launch-roster).

## Build
- Player Settings: version and build number raised, landscape only, package name, icons, splash.
- Build points at the right server for this release; mock store on for testers, real IAP off unless intended.
- Phone smoke test: install, fresh account, tutorial, a fight, summon, World Map opens, restart keeps progress.

## Server
- Server-decided rewards in place for everything players can farm (Docs/ServerRewards.md).
- Backup taken before deploy (nightly backups exist; take one now too); migration of existing saves checked.
- Deploy steps from world-server/DEPLOY.md; publishing needs the user's explicit go.

## Store release only
- Privacy policy, age rating, data safety form, store listing text and screenshots (2400x1080), real IAP products tested.

## Verdict
NOT READY (list blockers, smallest first) / READY. Any check not done is NOT CHECKED and blocks READY.
Write Docs/Release-<yyyy-mm-dd>.md with the list. Then stop and ask; the build/deploy itself happens only on the user's word.
