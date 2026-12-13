# World Server Dev Panel (Windows)

One-click **start / stop** for `world-server` plus a scrolling log of **every HTTP request and response** (when `DevHttpTrace` is on).

## Launch

Double-click:

`tools/StartWorldServerPanel.bat`

Or:

```powershell
cd tools\WorldServerDevPanel
dotnet run
```

Unity should point at `http://localhost:5080` (`Assets/Resources/WorldServerSettings` → base URL).

## Local test playbook (matches your checklist)

| Step | What you do | What to expect |
|------|-------------|----------------|
| **1** | Run this panel → **Start server**. Play the game in the Unity Editor (guest sign-in). | Panel shows `GET /me`, wallet bootstrap, world `/world/tick`, marches, fights, etc. |
| **2** | Play normally; watch the panel | Each line: method, path, status, player id (`sub`), JSON bodies (tokens redacted). |
| **3** | **Stop server** (or kill process) while playing | Game sets `SaveSync.ServerReachable = false`; world fights fall back per `WorldOnlinePolicy`; wallet **spends** fail online; **grants** queue locally. |
| **4** | **Start server** again; keep playing or re-enter Town | `SyncAllAsync` runs: wallet/heroes/skills/progress pull server truth; queued wallet ops replay if still valid. Inspect `world-server/data/game.db`. |
| **5** | Cheat test | Edit PlayerPrefs coins locally → on next successful `GET /wallet`, server values **overwrite** device. Fake spend while online → server rejects if balance too low. World fight rewards while online come from server events, not client totals. |

**Still mostly on device (easy to edit, server doesn’t own yet):** campaign lineups, skill **levels**, full `world.state` blob, onboarding step. March **equipped skills** are sent per march and used in server sim when online.

## Buttons

- **Start server** — `dotnet run` with `ASPNETCORE_ENVIRONMENT=Development` (enables `appsettings.Development.json` → `DevHttpTrace`).
- **Stop server** — ends the process tree.
- **Clear log** — UI only.
- **Build server** — rebuilds `world-server` after code changes.
- **Open data\\** — SQLite folder (`game.db`).
- **List players** — ids in `players` table (fills the text box with the latest).
- **Backup DB** — copies `data/game.db` → `data/backups/game_YYYYMMDD_HHmmss.db` (**stop server first**).
- **Delete player** — removes that UGS `sub` from all player tables (wallet, heroes, progress, marches, castle row). Use after Unity **RESET ALL** for a true fresh server bootstrap.
- **Wipe all players** — clears every account; shard map tables (bot castles, beasts, etc.) stay.

Player id: copy from the HTTP trace line `player=...` on `GET /me`, or Town → play online once → **List players**.

## Without the panel

```powershell
cd world-server
$env:ASPNETCORE_ENVIRONMENT="Development"
dotnet run
```

Logs print in that console with the same HTTP trace format.