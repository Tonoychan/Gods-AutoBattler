"""Moksha Patam (Docs/Events.md 3.5): dice from quests, event chests, tokens and gems, fair rolls by the server, every square pays what it
shows, virtues and vices, lap chests that get better, one roll at a time, dice left at the end become tokens.
Run from the repo root:  python -I tools/server-tests/test_moksha_patam.py"""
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
data["events"]["schedule"] = [{"id": "moksha", "type": "mokshaPatam", "name": "Moksha Patam", "startUtc": z(START), "endUtc": z(START + timedelta(days=2))},
                              {"id": "surge", "type": "powerSurge", "name": "Power Surge", "startUtc": z(START), "endUtc": z(START + timedelta(days=7))}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
WALLET = ("coins", "gems", "food", "wood", "stone")
CHESTS = {"common": {"coins": 3000, "heroShards": 2}, "rare": {"coins": 5000, "heroShards": 4, "skillShards": 3}}


def test(server):
    a, b, c = Player("a").setup(), Player("b").setup(), Player("c").setup()
    a.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    state = lambda p: p.post("/events/mokshaPatam")["state"]
    buy = lambda p, w: p.post("/events/mokshaPatam/buy", {"with": w}, ok=False)[1]
    dice = lambda p, n: p.post("/debug/moksha", {"points": n})
    tokens = lambda p: p.get("/events/active")["tokens"]

    # dice
    s = state(a)
    check((s["place"], s["lap"], s["dice"]) == (0, 1, 0) and len(s["squares"]) == 30, "on Start, no dice, thirty squares")
    check(a.post("/events/mokshaPatam/roll", ok=False)[1]["error"] == "No dice left", "no dice, no roll")
    for _ in range(5): a.post("/debug/activity", {"kind": "questDaily", "amount": 1})
    s = state(a)
    check(s["dice"] == 3 and s["questDice"] == 3, "three daily quests a day give dice")
    a.post("/debug/event-points", {"points": 200}); a.post("/events/power-surge/claim", {"points": 200})
    check(state(a)["dice"] == 4, "an event chest gives one")
    server.sql("UPDATE players SET gems = 65 WHERE id = ?", (a.id,))
    buy(a, "gems"); buy(a, "gems")
    check(state(a)["dice"] == 6 and a.get("/wallet")["gems"] == 5 and buy(a, "gems")["error"] == "Not enough gems", "30 gems each, while they last")
    check(buy(a, "tokens").get("error") == "Not enough tokens", "tokens: ten are not enough")
    a.post("/debug/tokens", {"points": 40}); buy(a, "tokens")
    check(state(a)["dice"] == 7 and tokens(a) == 10, "40 tokens")

    # rolls
    squares, faces, laps, wrong = s["squares"], Counter(), 0, []
    dice(a, 393); s = state(a); before = {**{k: a.get("/wallet")[k] for k in WALLET}, "tokens": tokens(a)}
    gained, virtues, vices = Counter(), 0, 0
    for n in range(400):
        r = a.post("/events/mokshaPatam/roll"); m, t = r["roll"], r["state"]
        faces[m["die"]] += 1
        land = (s["place"] + m["die"]) % 30; lap = s["place"] + m["die"] >= 30; sq = squares[land]; to = land + sq["move"]
        got = Counter()
        for x in m["rewards"]: got[x["kind"]] += x["amount"]
        if sq["move"] < 0: want, vices = {"coins": 1000}, vices + 1
        else:
            w = squares[to]["reward"]; virtues += sq["move"] > 0
            want = {} if w is None else CHESTS[w["id"]] if w["kind"] == "chest" else {w["kind"]: w["amount"]}
        chest = {x["kind"]: x["amount"] for x in m["lap"]}
        k = min(s["lap"], 4); wantlap = {"heroShards": 4 + 2 * k, "gems": 20 + 20 * k, "tokens": 40 + 20 * k} if lap else {}
        if (m["from"], m["land"], m["to"], t["place"], t["lap"], t["dice"]) != (s["place"], land, to, to, s["lap"] + lap, s["dice"] - 1) or dict(got) != want or chest != wantlap: wrong.append((n, m, want, wantlap))
        for x in m["rewards"] + m["lap"]: gained[x["kind"]] += x["amount"]
        laps += lap; s = t
    check(not wrong, f"400 rolls: every move and reward as the board shows ({laps} laps, {virtues} virtues, {vices} vices) {wrong[:1]}")
    check(s["lap"] == laps + 1 and laps > 30 and virtues > 10 and vices > 10 and s["dice"] == 0, "laps count on")
    check(all(35 <= faces[i] <= 105 for i in range(1, 7)), f"each face about 67 times: {[faces[i] for i in range(1, 7)]}")
    after = {**{k: a.get("/wallet")[k] for k in WALLET}, "tokens": tokens(a)}
    check(all(after[k] - before[k] == gained[k] for k in before), f"all of it is in the account: {dict(gained)}")

    # one at a time
    dice(b, 5)
    with ThreadPoolExecutor(12) as pool: out = list(pool.map(lambda _: b.post("/events/mokshaPatam/roll", ok=False)[0], range(12)))
    check(out.count(200) + state(b)["dice"] == 5, f"twelve at once never use more than there are ({out.count(200)} rolled)")

    # the end
    dice(b, 7 - state(b)["dice"]); had = tokens(b)
    check(next(e for e in b.get("/events/active")["events"] if e["type"] == "mokshaPatam")["note"] == "You have 7 dice to roll", "its card")
    for _ in range(2): b.post("/debug/events", {"action": "nextDay"})
    r = b.get("/events/active"); mail = [m for m in r["mails"] if "dice became tokens" in m["title"]]
    check(len(mail) == 1 and mail[0]["rewards"][0] == {"kind": "tokens", "amount": 140, "id": ""} and tokens(b) - had == 140, "7 dice left: 140 tokens by Mail (claimed from the letter)")
    check(not any("dice" in m["title"] for m in b.get("/events/active")["mails"]) and b.post("/events/mokshaPatam", ok=False)[0] == 400, "once; the board is closed")
    check(buy(b, "gems")["error"] == "Moksha Patam is over", "nothing to buy any more")


run(test, FILE)
