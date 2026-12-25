"""The player's profile (name, avatar, lineups, tutorial steps) rides in the progress snapshot: stored as sent,
returned by /progress, kept when an older game pushes without one, and gone after a reset."""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run

SNAP = {"highestCleared": -1, "selectedLevel": 0, "stars": '{"levels":[],"chests":[]}', "buildings": "{}", "research": "{}", "quests": "{}"}


def test(server):
    p = Player("profiler").setup()
    profile = json.dumps({"name": "wee", "avatar": "Zeus", "lineup": "{}", "loadouts": "{}", "onboarding": 5, "questsTutorial": -1, "townHall3Tutorial": 1})
    p.post("/progress/bootstrap", dict(SNAP, profile=profile))
    check(json.loads(p.get("/progress")["profile"])["name"] == "wee", "the bootstrap stores the profile")

    p.post("/progress/push", dict(SNAP, profile=profile.replace("wee", "Tonn")))
    check(json.loads(p.get("/progress")["profile"])["name"] == "Tonn", "a push replaces it")

    p.post("/progress/push", SNAP)   # an older game: no profile field
    check(json.loads(p.get("/progress")["profile"])["name"] == "Tonn", "a push without a profile keeps the stored one")

    p.post("/progress/push", dict(SNAP, profile="x" * (40 * 1024)))
    check(json.loads(p.get("/progress")["profile"])["name"] == "Tonn", "an oversized profile is ignored")

    old = Player("oldsave").setup()
    old.post("/progress/bootstrap", SNAP)
    check(old.get("/progress")["profile"] == "{}", "a save from before profiles has an empty one")

    p.post("/debug/reset-me")
    check(server.sql("SELECT COUNT(*) FROM player_progress WHERE player_id = ?", (p.id,))[0][0] == 0, "a reset forgets the profile with the progress")


if __name__ == "__main__":
    run(test)
