"""Samudra Manthan on a Development server: bots stand in for the missing alliance and the empty seats, play the whole fight by the rules, and
the cheats. Run from the repo root:  python -I tools/server-tests/test_manthan_bots.py"""
import json, os, sys, tempfile, time
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
now = datetime.now(timezone.utc)
data["events"]["schedule"] = [{"id": "manthan", "type": "samudraManthan", "name": "Samudra Manthan", "startUtc": z(now - timedelta(hours=1)), "endUtc": z(now + timedelta(days=6))}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
E = "/events/samudraManthan"


def test(server):
    p = Player("p").setup(tag="AAA"); p.town(server, levels={"TownHall": 10})
    cheat = lambda a: p.post("/debug/manthan", {"action": a})
    fight = lambda: p.post(E)["state"]["battles"][0]["fight"]
    cheat("lobby"); s = fight(); field = lambda what="": p.post(E + "/field" + what, {"id": s["id"]})["field"]
    check(not s["started"] and not s["came"] and s["players"] == 10 and s["foes"] == 10 and s["foe"]["name"], f"ten a side against {s['foe']['name']}")
    f = field("/enter")
    check(-300 <= f["t"] < -280 and len(f["players"]) == 20, "in the five minutes before the start")
    cheat("skip"); t0 = time.time(); steps = []
    for i in range(6):
        f = field(); steps.append((f["t"] // 60, f["score"], len(f["pots"]), sum(q["stage"] == "in" for q in f["squads"]))); cheat("skip")
    f = field(); took = time.time() - t0
    print("       minute, score, pots, slots held:", steps)
    raw = json.loads(server.sql("SELECT state_json FROM war_battle")[0][0]); bots = [x for x in raw["players"] if x["bot"]]
    total = lambda k: sum(x[k] for x in bots)
    print("       ", {k: total(k) for k in ("points", "fromPots", "held", "beaten", "pots", "castles")}, f"{took:.1f} s, one poll {len(json.dumps(f)) // 1024} KB")
    check(f["over"] and took < 20, "the whole fight is played out")
    check(all(total(k) > 0 for k in ("fromPots", "held", "beaten", "pots", "castles")), "bots take pots, hold temples and beat castles")
    check(sum(f["score"]) == sum(x["points"] for x in raw["players"]), "every point of a side belongs to a player")
    check(all(x["points"] >= x["fromPots"] >= 0 for x in raw["players"]) and all(v <= 2 for x in raw["players"] for v in x["wins"].values()), "nobody below zero, at most two wins a temple")
    s = fight(); check(s["over"] and [r["kind"] for r in s["rewards"]] == ["tokens"], "a player who did nothing gets the small reward")
    first = s["id"]; cheat("start"); s = fight(); f = field("/enter")
    check(s["id"] != first and 0 <= f["t"] < 20, "a battle at once")
    cheat("points"); cheat("finish"); got = p.post(E + "/reward", {"id": s["id"]})["rewards"]
    check({r["kind"]: r["amount"] for r in got}["tokens"] in (300, 120), "1,000 points, its end, its reward")
    card = next(e for e in p.get("/events/active")["events"] if e["type"] == "samudraManthan")
    check(card["claimable"] >= 1, f"its card: {card['note']}")


run(test, FILE)
