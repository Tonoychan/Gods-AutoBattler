"""Kubera's Wheel (Docs/Events.md, event 31): one free spin a day, ten more for tokens, every slice pays what it shows, chances as shown, chests for spins, by Mail at the end.
Run from the repo root:  python -I tools/server-tests/test_kuberas_wheel.py"""
import json, os, sys, tempfile
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
START = datetime.now(timezone.utc) - timedelta(hours=1)
data["events"]["schedule"] = [{"id": "wheel", "type": "kuberasWheel", "name": "Kubera's Wheel", "startUtc": z(START), "endUtc": z(START + timedelta(days=5))}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
CHESTS = {"common": {"coins": 3000, "heroShards": 2}, "rare": {"coins": 5000, "heroShards": 4, "skillShards": 3}, "divine": {"coins": 15000, "heroShards": 15, "skillShards": 10, "gems": 80}}


def test(server):
    a, b, c = Player("a").setup(), Player("b").setup(), Player("c").setup()
    for p in (a, b, c): p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    W = "/events/kuberasWheel"
    state = lambda p: p.post(W)["state"]
    spin = lambda p, n=1: p.post(W + "/spin", {"count": n}, ok=False)[1]
    tokens = lambda p: p.get("/events/active")["tokens"]
    give = lambda p, n: p.post("/debug/tokens", {"points": n})

    s = state(a)
    check(s["free"] and s["paidLeft"] == 10 and s["spins"] == 0 and len(s["prizes"]) == 8 and abs(sum(x["chance"] for x in s["prizes"]) - 100) < 0.01, "a free spin, ten for tokens, eight prizes, 100 percent together")
    r = spin(a)
    check(len(r["spins"]) == 1 and r["state"]["spins"] == 1 and not r["state"]["free"] and r["state"]["paidLeft"] == 10, "the free one")
    left = tokens(a)
    server.sql("UPDATE players SET event_tokens = 0 WHERE id = ?", (a.id,))
    check(spin(a)["error"] == "Not enough tokens" and spin(a, 5)["error"] == "Not enough tokens" and state(a)["spins"] == 1, "then tokens, or nothing")
    check(spin(a, 2)["error"] == "One spin or five" and spin(a, -5)["error"] == "One spin or five", "no other number")

    give(a, 1000); before = tokens(a); r = spin(a, 5)
    won = sum(x["amount"] for q in r["spins"] for x in q["rewards"] if x["kind"] == "tokens")
    check(len(r["spins"]) == 5 and before - tokens(a) == 150 - won and r["state"]["paidLeft"] == 5, "five for 150")
    spin(a); r = spin(a, 5)
    check(r["error"] == "Only 4 more today", "not more than the day has")
    for _ in range(4): spin(a)
    check(spin(a)["error"] == "No more spins today" and state(a)["spins"] == 11, "ten a day")

    claim = lambda p, n: p.post(W + "/claim", {"points": n}, ok=False)
    check(claim(a, 15)[1]["error"] == "Not enough points yet" and claim(a, 3)[0] == 200 and claim(a, 3)[1]["error"] == "Already claimed", "chests by spins, once")
    a.post("/debug/events", {"action": "nextDay"}); s = state(a)
    check(s["free"] and s["paidLeft"] == 10 and s["spins"] == 11, "a new day: free again, the spins stay")

    # at once
    give(b, 60)
    with ThreadPoolExecutor(8) as pool: got = list(pool.map(lambda _: spin(b), range(8)))
    ok = [g for g in got if "spins" in g]; extra = sum(x["amount"] for g in ok for q in g["spins"] for x in q["rewards"] if x["kind"] == "tokens")
    check(3 <= len(ok) <= 3 + extra // 30 + 1 and state(b)["spins"] == len(ok) and tokens(b) == 60 + extra - 30 * (len(ok) - 1), f"eight at once: one free, the others paid ({len(ok)} spins)")

    # what it shows is what it does
    prizes, count, wrong = s["prizes"], Counter(), 0
    for _ in range(150):
        give(c, 400); c.post("/debug/wheel", {"action": "again"})
        for r in (spin(c, 5), spin(c, 5)):
            for q in r["spins"]:
                count[q["slice"]] += 1; p = prizes[q["slice"]]; got = Counter()
                for x in q["rewards"]: got[x["kind"]] += x["amount"]
                want = [Counter()] if not p["oneOf"] else [Counter({x["kind"]: x["amount"]}) for x in p["rewards"]]
                if not p["oneOf"]:
                    for x in p["rewards"]: want[0].update(CHESTS[x["id"]] if x["kind"] == "chest" else {x["kind"]: x["amount"]})
                wrong += got not in want
    n = sum(count.values())
    off = [(prizes[i]["name"], count[i]) for i in range(8) if abs(count[i] - n * prizes[i]["chance"] / 100) > 5 * (n * prizes[i]["chance"] / 100) ** 0.5 + 3]
    check(n == 1500 and wrong == 0 and not off, f"{n} spins pay what the slice shows, as often as it says {off}")

    a.post("/debug/events", {"action": "endAll"})
    mails = a.get("/events/active")["mails"]
    check(any("wheel" in m["title"].lower() and any(x["kind"] == "coins" and x["amount"] == 5000 for x in m["rewards"]) for m in mails), "the rare chest a had not opened comes by Mail")
    check(a.post(W, ok=False)[1]["error"] == "The wheel has stopped" and spin(a)["error"] == "The wheel has stopped", "over")


run(test, FILE)
