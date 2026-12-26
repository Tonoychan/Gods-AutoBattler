"""Dragon Feast (Docs/Events.md 6.3): a dragon for the whole kingdom, marches 20 times as fast, five attacks and no sixth, only the best one counts,
no rest for the heroes, everything paid by Mail when it flies away.  Run from the repo root:  python -I tools/server-tests/test_dragon_feast.py"""
import json, os, sys, tempfile
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
now = lambda: datetime.now(timezone.utc)
iso = lambda t: t.strftime("%Y-%m-%dT%H:%M:%S.%f0Z")
def plan(start, minutes=60):
    data["events"]["schedule"] = [{"id": "dragon", "type": "dragonFeast", "name": "Dragon Feast", "startUtc": z(start), "endUtc": z(start + timedelta(minutes=minutes)), "config": {"dragons": ["VritraFoe"]}}]
    with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
START = now() + timedelta(minutes=5)
plan(START)
SQUAD = ["Shiva", "Durga", "Vishnu", "Isis", "Lakshmi"]
E = "/events/dragonFeast"


def test(server):
    a = Player("a").setup(tag="AAA", heroes=SQUAD); mid = Player("mid").setup(heroes=SQUAD, level=30, rarity=3); new = Player("new").setup(heroes=SQUAD, level=8, rarity=0)
    dragon = lambda p: p.post("/world/tick")["dragon"]
    state = lambda p: p.post(E)["state"]
    def send(p, ok=True, **kw):
        r = p.post("/world/march/start", {"squad": 0, "targetId": "wdragon", "townHallLevel": 25, "squadPower": 8000, "heroes": SQUAD, "heroesLoadout": json.dumps({"entries": [{"hero": h, "equipped": ["", ""]} for h in SQUAD]}), **kw}, ok=ok)
        return r if ok else r[1].get("error")
    def hit(p, **kw):
        m = send(p, **kw)
        server.sql("UPDATE world_march SET arrive_utc = ? WHERE id = ?", (iso(now() - timedelta(seconds=1)), m["id"]))
        f = p.post("/world/tick")["pveFights"][0]
        server.sql("DELETE FROM world_march")
        return m, f

    # ---- the warning
    t = a.post("/world/tick"); d = t["dragon"]
    check(not d["on"] and d["name"] == "Vritra" and max(abs(d["x"] - 120), abs(d["y"] - 120)) <= 44, f"ten minutes before, near the middle of the map: {d['x']},{d['y']}")
    warned = lambda tick: [n["title"] for n in tick["notices"]].count("Vritra is coming!")
    check(warned(t) == 1 and warned(new.post("/world/tick")) == 1 and warned(a.post("/world/tick")) == 0, "one Mail to the whole kingdom")
    check(send(a, ok=False) == "invalid_target" and not state(a)["on"], "nobody can attack it yet")

    # ---- it is there
    plan(now() - timedelta(minutes=10)); key = state(a)["startsUtc"]
    d = dragon(a); check(d["on"] and d["left"] == 5 and d["best"] == 0, "it stands there, five attacks")
    check(send(a, ok=False, rally=True) == "invalid_target" and dragon(a)["left"] == 5, "no rallies, and a refused march uses up nothing")
    m, f = hit(a)
    trip = (datetime.fromisoformat(m["arrive"][:19]) - datetime.fromisoformat(m["start"][:19])).total_seconds()
    x = f["dragon"]
    check(trip <= 10 and f["downHeroes"] == [] and server.sql("SELECT COUNT(*) FROM world_hero_down")[0][0] == 0, f"{trip:.0f} seconds away, and nobody has to rest")
    home = (datetime.fromisoformat(m["back"][:19]) - datetime.fromisoformat(m["arrive"][:19])).total_seconds()
    check(abs(home - trip) <= 1, f"home as fast as it came ({home:.0f} s), no standing at the dragon")
    check(x["damage"] > 0 and x["best"] and x["rank"] == 1 and x["left"] == 4 and f["replayId"], f"{x['damage']:,} damage by a full squad")
    dm = {"a": [x["damage"]], "mid": [], "new": []}
    for n in range(4): dm["a"].append(hit(a)[1]["dragon"]["damage"])
    check(send(a, ok=False) == "dragon_no_attacks" and dragon(a)["left"] == 0, "the sixth attack is refused")
    s = state(a)
    check([y["damage"] for y in s["made"]] == dm["a"] and s["best"] == max(dm["a"]) == s["board"]["score"] and sum(y["best"] for y in s["made"]) >= 1, "only the best one counts")
    for p, n in ((mid, "mid"), (new, "new")):
        for _ in range(5): dm[n].append(hit(p)[1]["dragon"]["damage"])
    print("       damage: ", {k: (min(v), max(v)) for k, v in dm.items()})
    check(max(dm["new"]) < max(dm["mid"]) < max(dm["a"]), "stronger squads hit harder")
    check(state(new)["board"]["rank"] == 3 and len(state(new)["board"]["rows"]) == 3, "one board for the kingdom")
    x = None
    new.post("/debug/dragon", {"action": "again"}); x = hit(new)[1]["dragon"]
    check(x["aboveName"].startswith("mid") and x["aboveBy"] == max(dm["mid"]) - max(dm["new"] + [x["damage"]]) + 1, "and how much is missing to pass the next one")

    # ---- somebody attacks at the last moment, then it is gone
    new.post("/debug/dragon", {"action": "again"}); late = send(new)
    before = a.get("/wallet")["gems"]
    a.post("/debug/events", {"action": "nextDay"})
    check(dragon(a) is None, "it flew away")
    server.sql("UPDATE world_march SET arrive_utc = ? WHERE id = ?", (iso(now() - timedelta(seconds=1)), late["id"]))
    f = new.post("/world/tick")["pveFights"][0]; check(f["noFight"] and "gone" in f["title"], "a squad on its way comes back")
    mails = {p.name: p.get("/events/active")["mails"] for p in (a, mid, new)}
    print("      ", {k: (v[0]["title"], [(r["kind"], r["amount"]) for r in v[0]["rewards"]]) for k, v in mails.items()})
    check(all(len(v) == 1 for v in mails.values()) and "rank #1" in mails["a"][0]["title"] and "best attack" in mails["a"][0]["body"] and a.get("/wallet")["gems"] > before, "chests and ranks by Mail")


run(test, FILE)
