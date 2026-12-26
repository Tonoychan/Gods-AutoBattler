---
name: playtest-report
description: Turn playtest notes (the user's own sessions or tester feedback, chats, voice-note text) into a structured report with findings sorted into design, balance, bug and polish. "new" gives a blank template for a tester. Use when the user shares playtest feedback or plans a test session. Adapted from donchitos/claude-code-game-studios /playtest-report.
---

# Playtest report

## new: a template to hand to a tester
Give this (plain words, the testers are players, not developers):
- Who / device / build / date / how long played
- First 5 minutes: what was clear, what was confusing
- What did you want to do next and couldn't find?
- Best moment, most boring moment
- Anything that felt unfair, too slow or too fast (summons, upgrades, fights, World Map)
- Bugs: what you did, what you expected, what happened (a screenshot helps)
- Would you play again tomorrow? Why / why not?

## analyze: from raw notes
1. Read the notes the user gives; keep the tester's words for quotes.
2. Sort every point into one bucket:
   - **Bug** (it's broken): file it with the bug-triage skill, Docs/Bugs/.
   - **Balance** (numbers feel off): note for the balance-check skill.
   - **Design** (the flow or rule confuses or bores): check against the design docs (Docs/WorldMap.md, Events.md...).
   - **Polish** (works but feels flat: feedback, motion, sound, text): note for the ux-review skill.
3. Count how many testers said the same thing; 2+ testers = a pattern, rank it higher.
4. Write Docs/Playtests/Playtest-<yyyy-mm-dd>.md: summary (3 lines), top 5 problems ranked, the four buckets as tables
   (Finding | Testers | Quote | Suggested action), and what went well (keep it).
Ask before changing the game. Don't treat one tester's taste as a rule.
