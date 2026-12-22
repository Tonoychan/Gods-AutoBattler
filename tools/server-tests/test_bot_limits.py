"""No bot is stronger than a player could ever be: castles stop at 500,000, building guards at the best squad there is.
Run from the repo root:  python -I tools/server-tests/test_bot_limits.py"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    maxed, small = Player("maxed").setup(tag="MAX"), Player("small").setup(tag="SML", level=5, rarity=0)
    maxed.post("/world/castle/profile", {"name": "maxed", "avatar": "", "power": 525000, "defence": []})
    seen = [c["power"] for c in maxed.get("/world/map")["castles"] if c["id"].startswith("c")]
    check(max(seen) == 500000, f"castles stop at 500,000: {max(seen)}")
    throne, shrine = [next(b for b in maxed.get("/world/map")["buildings"] if b["size"] == size) for size in (3, 0)]
    fights = []
    for p, b in ((maxed, throne), (small, shrine)):
        server.sql("UPDATE world_map_building SET x = ?, y = ? WHERE building_id = ?", (p.x + 1, p.y, b["id"]))
        m = p.march({"id": b["id"], "x": p.x + 1, "y": p.y}, tag=p.get("/alliance")["mine"]["tag"], accountPower=525000)
        fights.append((p, b, m["id"]))
    for p, b, m in fights:
        fight, _ = p.wait_fight(m, "buildingFights")
        now = next(x for x in p.get("/world/map")["buildings"] if x["id"] == b["id"])
        guards = [d["power"] for d in json.loads(now["defendersJson"])["defenders"] if d["name"].startswith("Guard")]
        top = 9500 if p is maxed else 2000   # five level 60 Mythics; about 0.6 x five level 5 Commons (at least 0.6 x 1,000)
        check(not fight["noFight"] and guards and max(guards) <= top, f"{p.name}: guards of {b['name']} within reach: {guards}")


run(test)
