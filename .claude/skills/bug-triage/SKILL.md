---
name: bug-triage
description: Sort reported bugs (from testers, the user, logs) by severity and priority, spot patterns, and propose a fix order. Use when the user pastes bug reports, tester feedback with defects, or asks "what should I fix first". Adapted from donchitos/claude-code-game-studios /bug-triage.
---

# Bug triage

## Inbox
Bugs live in Docs/Bugs/ (one file per bug: Bug-<yyyy-mm-dd>-<short-name>.md, with steps, expected, actual, device/build, server: testers/dev).
If the user pastes reports, file each one there first (merge duplicates). Also look at the Unity console (rql-query console)
and the server logs if the user points to them.

## Classify
Severity (how bad):
- S1 crash, lost progress or purchases, save/server data wrong, can't continue.
- S2 a feature broken (can't claim, wrong reward, fight result wrong) with no workaround.
- S3 broken with a workaround, or wrong text/numbers that mislead.
- S4 cosmetic (overlap, alignment, typo).
Priority (when): P1 now (before the next tester build), P2 this batch, P3 later, P4 maybe never.
High severity is usually high priority; a cosmetic bug on the first screen can still be P1.

## Patterns
- 3+ bugs in one system (World Map, Alliance, Arena, summon...): flag the system, suggest a root-cause look, not single fixes.
- A bug in something already marked done in Docs/HANDOFF.md: a regression, raise its priority.
- Testers-server only vs Dev only: a deploy or data difference (see memory deploy-cadence, oracle-hosting).

## Output
Write Docs/Bugs/Triage-<yyyy-mm-dd>.md: table ID | Bug | S | P | System | Likely cause | Fix size, sorted by P then S,
then a Patterns section and a proposed fix order. Never close a bug as "won't fix" without the user saying so.
Reproduce before fixing; after a fix, mark the bug file Fixed with the commit or date.
