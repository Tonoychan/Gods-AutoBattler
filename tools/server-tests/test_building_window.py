"""Neutral-Building 2 h fight window on the server: first hit opens it, squads take/hold slots, the end picks the
winner (most lineups), clears the slots, shields the building and tells everyone who fought."""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    a = Player("alpha").setup(tag="AAA")
    b = Player("bravo").setup(tag="BBB")
    c = Player("charlie").setup(tag="BBB")
    m = a.get("/world/map")
    free = [x for x in m["buildings"] if not x["ownerTag"] and not x["shieldUntilUtc"] and not x["lockUntilUtc"]]
    near = min(free, key=lambda x: abs(x["x"] - a.x) + abs(x["y"] - a.y))
    print(f"target {near['id']} {near['name']} at {near['x']},{near['y']}")

    ma = a.march(near, tag="AAA")
    fa, _ = a.wait_fight(ma["id"], "buildingFights")
    print("  alpha:", fa["title"], fa["lines"])
    lock = server.sql("select lock_until_utc from world_map_building where building_id=?", (near["id"],))[0][0]
    check(lock is not None, "first hit opens the fight window")

    mb = b.march(near, tag="BBB")
    mc = c.march(near, tag="BBB")
    fb, _ = b.wait_fight(mb["id"], "buildingFights")
    fc, _ = c.wait_fight(mc["id"], "buildingFights")
    print("  bravo:", fb["title"], "| charlie:", fc["title"])
    defs = json.loads(server.sql("select defenders_json from world_map_building where building_id=?", (near["id"],))[0][0])
    slots = defs["defenders"] if isinstance(defs, dict) else defs
    tags = [d.get("Tag", d.get("tag")) for d in slots]
    print("  inside:", tags)
    # fights are random: a BBB squad holds a slot only if it beat AAA's lineup or found an empty slot (both count as won)
    wins = sum(bool(f.get("won")) for f in (fb, fc))
    check(sum(t == "BBB" for t in tags) == wins, f"BBB holds one slot per won fight ({tags}, {wins} won)")

    # jump to the 2 h mark
    server.sql("update world_map_building set lock_until_utc=? where building_id=?", ("2000-01-01T00:00:00.0000000Z", near["id"]))
    first = a.post("/world/tick").get("notices") or []   # this tick ends the window; alpha's notices come in its reply
    row = server.sql("select owner_tag, lock_until_utc, shield_until_utc, defenders_json from world_map_building where building_id=?", (near["id"],))[0]
    counts = {t: tags.count(t) for t in set(tags)}
    expect = max(counts, key=counts.get)
    check(row[0] == expect, f"most lineups wins: owner {row[0]!r}, expected {expect!r} from {counts}")
    check(row[1] is None, "window closed")
    check(row[2] is not None, "building shielded after the fight")
    left = json.loads(row[3])
    check(len(left["defenders"] if isinstance(left, dict) else left) == 0, "every lineup went home")
    for p in (a, b, c):
        n = (first if p is a else []) + (p.post("/world/tick").get("notices") or [])
        check(any("is over" in x["title"] for x in n), f"{p.name} got the 'fight is over' notice")
    hold = b.get("/world/marches")
    print("  bravo marches after:", [(x.get("id"), x.get("backUtc")) for x in hold.get("marches", [])][:2])


run(test)
