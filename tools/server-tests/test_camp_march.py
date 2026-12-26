"""A squad sent to empty ground ("t:x,y"): it arrives without a fight and camps until it is sent on or called home (no time limit).
Run from the repo root:  python -I tools/server-tests/test_camp_march.py"""
import os, sys, time
from datetime import datetime
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, Server

def when(s): return datetime.fromisoformat(s[:26].rstrip("Z"))

server = Server()
try:
    a = Player("camper").setup()
    x, y = a.x + 1, a.y
    m = a.march({"id": f"t:{x},{y}", "x": 0, "y": 0})
    assert (m["toX"], m["toY"]) == (x, y), m
    trip = (when(m["arrive"]) - when(m["start"])).total_seconds()
    assert (when(m["back"]) - when(m["arrive"])).days >= 3649, ("no time limit on a camp: ten years stand for it", m)
    end, arrived = time.time() + 20, None
    while time.time() < end and not arrived:
        t = a.post("/world/tick")
        assert not any(t.get(k) for k in ("castleFights", "pveFights", "buildingFights", "rallyFights")), t
        arrived = next((e for e in t["events"] if e["kind"] == "arrived"), None)
        time.sleep(0.5)
    assert arrived, "never arrived"
    assert [x["id"] for x in a.post("/world/tick")["marches"]] == [m["id"]], "it should still be camping"
    status, reply = a.post("/world/march/start", {"squad": 1, "targetId": "t:9,9", "townHallLevel": 25, "heroes": ["Zeus", "Athena"]}, ok=False)
    assert status == 400 and "hero_busy" in str(reply), ("a hero already marching can't go with another squad", status, reply)
    for bad in ("t:-1,5", "t:240,5", "t:5", "t:a,b", "t:"):
        status, _ = a.post("/world/march/start", {"squad": 1, "targetId": bad, "townHallLevel": 25, "heroes": ["Athena"]}, ok=False)
        assert status >= 400, (bad, status)
    print("camp march OK")
finally:
    server.stop()
