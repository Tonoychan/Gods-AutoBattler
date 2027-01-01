"""The 7-day beginner login (Docs/RetentionPlan.md step 4): one reward a day for the first seven days of play, one claim
per local day, a missed day loses nothing, over after seven; day 2 gives a whole hero (10 shards)."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    a = Player("begina").setup()
    a.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})   # as the game does at sign-in
    state = lambda: a.get("/rewards/beginner?tzMinutes=0")
    claim = lambda ok=True: a.post("/rewards/beginner", {"day": 0, "tzMinutes": 0}, ok=ok)
    next_day = lambda: a.post("/debug/events", {"action": "nextDay"}, ok=False)

    s = state()
    check(s["days"] == 7 and s["claimed"] == 0 and s["canClaim"] and not s["done"], "a new player: 7 days, day 1 ready")
    coins = a.get("/wallet")["coins"]
    r = claim()
    check(r["claim"]["wallet"]["coins"] == coins + 2000 and r["state"]["claimed"] == 1, "day 1: 2000 coins")
    check(claim(ok=False)[0] == 400 and not state()["canClaim"], "a second claim the same day: no")

    heroes = len(a.get("/heroes")["owned"])
    status, _ = next_day()
    if status >= 300:
        print("  (skipped the day walk: /debug/events not on in this server)")
        return
    r = claim()
    check(len(r["claim"]["heroes"]["owned"]) == heroes + 1 or any(x.get("kind", "").lower().startswith("hero") for x in r["claim"].get("results", [])),
          "day 2: a whole hero")
    next_day(); next_day()   # missed a day: nothing lost, the next claim is day 3
    r = claim()
    check(r["state"]["claimed"] == 3, "after a missed day the next claim is day 3")
    for _ in range(4):
        next_day(); claim()
    s = state()
    check(s["done"] and s["claimed"] == 7 and not s["canClaim"], "over after seven")
    next_day()
    check(claim(ok=False)[0] == 400, "nothing more after day 7")


if __name__ == "__main__":
    run(test)
