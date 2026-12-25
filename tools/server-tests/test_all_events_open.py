"""Testers' server (AllEventsOpen): every event of the blueprint's schedule is on now, all week, and none is locked
behind a Town Hall level, even for a brand-new Town Hall 1 player."""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
os.environ["ALL_EVENTS_OPEN"] = "true"
from harness import ROOT, Player, check, run


def test(server):
    ids = {e["id"] for e in json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8-sig"))["events"]["schedule"]}
    p = Player("tester").setup()
    p.town(server, {"TownHall": 1})
    events = p.get("/events/active")["events"]
    on = {e["id"] for e in events}
    ids.discard("kingdom_war")   # pairs two kingdoms: a server with one kingdom has no war to show
    check(ids <= on, f"every scheduled event is listed ({len(ids)}): missing {sorted(ids - on)}")
    check(all(e.get("townHall", 1) <= 1 for e in events), "none waits for a Town Hall level")


if __name__ == "__main__":
    run(test)
