# Agent instructions

Read `Docs/HANDOFF.md` first, starting with its **START HERE** section: current state, the rules (branches, commit
after every verified change, what never to commit), and the next task (step 4, server-owned save).

- Design and build plan of the main feature: `Docs/WorldMap.md`.
- Unity 6000.6 project, 2D URP, mobile landscape. Game code: `Assets/Scripts`; UI prefab builders: `Assets/Editor/UI`.
- World Map server: `world-server/` (.NET 10, `dotnet run`, http://localhost:5080). Blueprint data server: `server/` (Node).
- Back up the PlayerPrefs save (registry key in HANDOFF.md) before any test that changes progress, and restore it after.
