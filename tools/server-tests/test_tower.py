"""Trial of the Trimurti (Docs/Events.md 2.4): fixed floors, free tries, first-win rewards, weekly chests.
Run from the repo root:  python -I tools/server-tests/test_tower.py"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import STRONG, Player, check, run

LINEUP = json.dumps({"entries": [{"hero": h, "x": i // 2, "y": i, "equipped": []} for i, h in enumerate(STRONG[:4])] + [{"hero": STRONG[4], "x": 2, "y": 1, "equipped": []}]})


def test(server):
    a, b, low = Player("climber").setup(), Player("weak").setup(level=5, rarity=0), Player("low").setup()
    a.town(server, {"TownHall": 5}); b.town(server, {"TownHall": 3}); low.town(server, {"TownHall": 2})
    state = lambda p: p.post("/events/tower")["state"]
    fight = lambda p: p.post("/events/tower/fight", {"heroesLoadout": LINEUP}, ok=False)
    card = lambda p: next((e for e in p.get("/events/active")["events"] if e["type"] == "tower"), None)
    check(low.post("/events/tower", ok=False)[0] == 400 and fight(low)[0] == 400 and card(low) is None, "locked below Town Hall III")
    s = state(a)
    check((s["next"], s["all"], [f["floor"] for f in s["floors"]]) == (1, 90, list(range(1, 91))) and s["floors"] == state(b)["floors"], "all 90 floors (the list scrolls), the same teams for everybody")
    first = s["floors"][:7]
    check(all(len(f["enemies"]) == 4 for f in first) and [f["floor"] for f in first if f["boss"]] == [5] and s["bossFloor"] == 5, "Brahma: one more enemy; a boss on floor 5")
    g0 = a.get("/wallet")["coins"]
    st, r = fight(a)
    check(st == 200 and r["fight"]["won"] and r["state"]["top"] == 1 and a.get("/wallet")["coins"] - g0 == 2000, "a win moves up and pays the first win")
    check([u["hero"] for u in r["fight"]["record"]["right"]] == s["floors"][0]["enemies"], "the team that was shown is the one that fought")
    st, r = fight(b)
    check(st == 200 and not r["fight"]["won"] and r["state"]["top"] == 0 and not r["fight"].get("rewards"), "a loss costs nothing")
    for _ in range(4):
        r = fight(a)[1]
    kinds = {x["kind"] for x in r["fight"]["rewards"]}
    check(r["state"]["top"] == 5 and {x["kind"]: x["amount"] for x in r["fight"]["rewards"]}["gems"] == 80 and "heroShards" in kinds and "chest" not in kinds, "the boss floor's chest opens at once")
    boss = r["fight"]["record"]["right"][0]
    check(boss["scale"] > 1 and boss["rules"][0] == 15, "its lead is bigger and hits harder")
    s = state(a)
    check(s["climbed"] == 5 and card(a)["claimable"] == 1 and a.post("/events/tower/claim", {"points": 3}, ok=False)[0] == 200 and a.post("/events/tower/claim", {"points": 10}, ok=False)[0] == 400, "3 floors this week: a chest")
    server.sql("UPDATE event_score SET board_key = 'tower@20260101' WHERE board_key LIKE 'tower@%'")
    check(state(a)["climbed"] == 0 and state(a)["top"] == 5, "a new week: the chests start again, the floor stays")
    seen = {}
    for jump in (10, 16, 30, 20):
        a.post("/debug/tower", {"points": jump})
        s = state(a); f = next(f for f in s["floors"] if f["floor"] == s["next"])
        seen[s["next"]] = (f["level"], len(f["enemies"]), fight(a)[1]["fight"]["record"]["right"][-1]["rules"][:5], s["twist"])
    print("      ", seen)
    check([v[2] for v in seen.values()] == [[], [0, 0, 0, 0, 50], [20, 20, 0, 0, 0], [20, 20, 0, 0, 0]], "Vishnu's floors heal more, Shiva's hit harder")
    a.post("/debug/tower", {"points": 90})
    check(state(a)["done"] and fight(a)[0] == 400, "90 is the top")


run(test)
