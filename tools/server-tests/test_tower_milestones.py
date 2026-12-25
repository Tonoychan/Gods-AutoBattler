"""Trimurti tower milestones: once per player at floors 30, 60 and 90 (the end of each section), by the highest floor
reached, through the tower's claim; the weekly chests keep their own numbers."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    p = Player("climber").setup()
    p.town(server, {"TownHall": 5})
    s = p.post("/events/tower")["state"]
    check([m["points"] for m in s["milestones"]] == [30, 60, 90], "three milestones: floors 30, 60, 90")
    check(p.post("/events/tower/claim", {"points": 30}, ok=False)[0] == 400, "floor 30 not reached: refused")
    p.post("/debug/tower", {"points": 30})
    gems = p.get("/wallet")["gems"]
    status, r = p.post("/events/tower/claim", {"points": 30}, ok=False)
    check(status == 200 and p.get("/wallet")["gems"] - gems == 180, "floor 30 reached: the milestone pays (150 gems, and 30 more in its epic chest)")
    check(p.post("/events/tower/claim", {"points": 30}, ok=False)[0] == 400, "only once")
    check(p.post("/events/tower/claim", {"points": 60}, ok=False)[0] == 400, "floor 60 not yet")
    check(next(m for m in p.post("/events/tower")["state"]["milestones"] if m["points"] == 30)["claimed"], "it shows as claimed")


if __name__ == "__main__":
    run(test)
