---
name: ux-review
description: Review one game screen (or all main screens) for mobile UI/UX problems, from real Play-mode screenshots at 2400x1080, and write a ranked fix list. Use when the user asks for a UX review, a UI check, or "is this screen good". Read-only until the user picks fixes. Adapted from donchitos/claude-code-game-studios /ux-review.
---

# UX review (mobile, landscape)

Review from what the player sees, not from the code. Read-only: report first, fix only what the user picks.

## Setup
1. Back up the PlayerPrefs save (registry key in Docs/HANDOFF.md) if the review changes progress; restore after.
2. Play mode, Game view 2400x1080 (also glance at 1920x888 and the Device Simulator for a notched phone).
3. Open the screen(s) and take screenshots with the AI Game Developer MCP (screenshot-game-view). Look at them closely.
   Earlier reviews to follow in format: Docs/UI-Check-2026-12-15.md.

## Checks for every screen
**Purpose**
- What did the player come here for? Is the next action obvious within 2 seconds?
- One primary action, visually strongest. Hick's law: no more choices than needed on first view.

**Reach and tap (Fitts's law)**
- Tap targets at least ~48 px tall at 1080p; primary buttons big and in thumb reach (bottom/right), close buttons consistent (top right).
- Nothing important under the notch or outside the safe area.

**Feedback (Doherty threshold)**
- Every tap answers within 0.4 s: press state, sound, motion. Server calls show a spinner/skeleton at once.
- Changes animate (see memory ui-motion: bars slide on change, claims fly and count up, ready items shake).

**States**
- Loading, empty ("no mail yet" with a next step), error / offline (World Map, Alliance, Arena are server-driven),
  locked (says how to unlock), timers show time left and what happens at 0.

**Data**
- The screen shows the server's/save's numbers, never its own copy; numbers match across screens (coins on HUD = coins in shop).

**Readability**
- Text readable at phone size, no overflow, no orphan words on a wrapped line, numbers fit their pills.
- Meaning never by colour alone (rarity also by frame/stars, red/green also by icon or sign); enough contrast on art backgrounds.
- Layout text has ~40% spare width for longer languages later.

**Consistency**
- Same component looks and behaves the same everywhere (buttons, tabs, popups, reward rows, currency pills).
- Popups grow from the button that opened them; Back always goes where the player expects.

## Report
Write Docs/UX-Review-<yyyy-mm-dd>.md: one table per screen, columns Screen | Issue | Why it matters | Suggested fix | Size (S/M/L),
ranked most harmful first, then "Checked, fine". Each issue testable by someone who hasn't read the design docs.
Verdict per screen: GOOD / NEEDS FIXES / REWORK. A check you couldn't do (needs the server, a phone) is NOT CHECKED, never "fine".
Then ask the user which fixes to make.
