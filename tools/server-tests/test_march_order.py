"""New orders for a camping squad (user, 2026-12-24): POST /world/march/order. "" = come home now from the camp;
a target = march on from the camp, then walk home to the castle (its own way home, not the way out).
Run from the repo root:  python -I tools/server-tests/test_march_order.py"""
import os, sys
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run

now = lambda: datetime.now(timezone.utc)
iso = lambda t: t.strftime("%Y-%m-%dT%H:%M:%S.%f0Z")
when = lambda s: datetime.fromisoformat(s[:26].rstrip("Z") + "+00:00")


def test(server):
    a = Player("orders").setup()
    d = 1 if a.x < 120 else -1   # away from the map's edge
    camp = lambda dx: a.march({"id": f"t:{a.x + d * dx},{a.y}", "x": 0, "y": 0})
    def arrive(m):   # it got there a second ago; the trip keeps its length
        trip = when(m["arrive"]) - when(m["start"])
        server.sql("UPDATE world_march SET start_utc = ?, arrive_utc = ? WHERE id = ?", (iso(now() - trip - timedelta(seconds=1)), iso(now() - timedelta(seconds=1)), m["id"]))
    order = lambda m, target, ok=True: a.post("/world/march/order", {"marchId": m["id"], "targetId": target}, ok=ok)

    m = camp(2)
    status, reply = order(m, "", ok=False)
    check(status == 400 and "not_camping" in str(reply), "still on its way: no new orders")
    check("no_march" in str(a.post("/world/march/order", {"marchId": "nope", "targetId": ""}, ok=False)[1]), "an unknown march")

    # Return: the walk home starts now
    arrive(m)
    r = order(m, "")
    trip = (when(m["arrive"]) - when(m["start"])).total_seconds()
    left = (when(r["back"]) - now()).total_seconds()
    check(r["id"] == m["id"] and abs(left - trip) < 2, f"Return: home in {left:.0f} s, the way out was {trip:.0f} s")
    server.sql("DELETE FROM world_march")

    # March on: from the camp to a tile further out (under the 60 s trip cap), then home to the castle
    m = camp(2)
    arrive(m)
    n = order(m, f"t:{a.x + d * 12},{a.y}")
    check((n["fromX"], n["fromY"]) == (a.x + d * 2, a.y) and n["squad"] == m["squad"], "it sets off from its camp")
    out = (when(n["arrive"]) - when(n["start"])).total_seconds()
    home = (when(n["back"]) - when(n["arrive"])).total_seconds() - 3650 * 86400   # it camps there too, with no time limit
    check(n["returnSeconds"] > out and abs(home - n["returnSeconds"]) < 1, f"out {out:.0f} s from the camp, home {home:.0f} s to the castle")
    ids = [x["id"] for x in a.post("/world/tick")["marches"]]
    check(ids == [n["id"]], "the camp march is gone, the new one holds the slot")

    # refused: it stays camping
    server.sql("DELETE FROM world_march")
    m = camp(2)
    arrive(m)
    status, reply = order(m, "t:-1,5", ok=False)
    check(status == 400 and [x["id"] for x in a.post("/world/tick")["marches"]] == [m["id"]], f"a bad target ({reply}): it keeps camping")


run(test)
