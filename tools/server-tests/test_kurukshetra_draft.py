"""Kurukshetra Draft (Docs/Events.md 4.2): a free run and paid ones, offers that always allow a tank and a healer, every pick checked, teams
of the same record, bots by the same rules, upgrades after a win, 7 wins or 3 losses, rewards once, a run survives, the event's end pays.
Run from the repo root:  python -I tools/server-tests/test_kurukshetra_draft.py"""
import json, os, sys, tempfile
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
ROLE = {h["id"]: h["role"] for h in json.load(open(os.path.join(ROOT, "server", "hero-combat.json"), encoding="utf-8-sig"))["heroes"] if h["playable"]}
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
START = datetime.now(timezone.utc) - timedelta(hours=1)
data["events"]["schedule"] = [{"id": "draft", "type": "kurukshetraDraft", "name": "Kurukshetra Draft", "startUtc": z(START), "endUtc": z(START + timedelta(days=3))}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
URL = "/events/kurukshetraDraft"


def test(server):
    a, b, c = Player("a").setup(heroes=["Loki"], level=1, rarity=0), Player("b").setup(), Player("c").setup()
    for p in (a, b, c): p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    state = lambda p: p.post(URL)["state"]
    def do(p, step, **body): s, r = p.post(URL + "/" + step, body, ok=False); return r["state"] if s == 200 else r["error"]
    debug = lambda p, what: p.post("/debug/draft", {"action": what})
    def draft(p, choose=lambda s: 0):
        s = do(p, "start")
        while s["stage"] == "pick": s = do(p, "pick", index=choose(s))
        return s
    def shop(p, s):   # the star for whoever has room
        return do(p, "upgrade", index=[u["kind"] for u in s["shop"]].index("star"), hero=min(s["team"], key=lambda t: t["star"])["hero"])

    # the draft
    s = state(a)
    check(s["stage"] == "none" and s["free"] and s["runsLeft"] == 3 and do(a, "pick", index=0) == "Start a run first", "no run yet, one is free")
    s = do(a, "start")
    check(s["stage"] == "pick" and len(set(s["offer"])) == 3 and all(h in ROLE for h in s["offer"]), "three heroes of the forty, owned or not")
    check(do(a, "start") == "You already have a run" and do(a, "pick", index=3) == "Choose one of the three" and do(a, "fight") == "The run has moved on. Look again.", "one run; only what is offered; in order")
    check(state(a)["offer"] == s["offer"], "looking again doesn't change the offer")
    first = s["offer"][1]; s = do(a, "pick", index=1)
    check([t["hero"] for t in s["team"]] == [first] and first not in s["offer"], "picked, and not offered again")
    while s["stage"] == "pick": s = do(a, "pick", index=0)
    places = {(t["x"], t["y"]) for t in s["team"]}
    check(s["stage"] == "run" and len(places) == 5 and all(t["star"] == 3 and t["skills"] == [] for t in s["team"]) and s["foeName"], "five heroes with 3 stars on the grid, and an opponent")

    # always a tank and a healer to be had, for somebody who takes the first attacker as long as there is one
    lacking = 0
    for n in range(40):
        server.sql("DELETE FROM draft_run WHERE player_id = ?", (c.id,)); c.post("/debug/events", {"action": "tries"})
        def choose(s):
            r = [ROLE[h] for h in s["offer"]]; mine = [ROLE[t["hero"]] for t in s["team"]]
            if len(mine) >= 1 and "Tank" not in mine and "Tank" not in r: choose.bad += 1
            if len(mine) >= 2 and not {"Healer", "Support"} & set(mine) and not {"Healer", "Support"} & set(r): choose.bad += 1
            return r.index("Attacker") if "Attacker" in r else 0
        choose.bad = 0; draft(c, choose); lacking += choose.bad
    check(lacking == 0, "40 drafts: a tank from the second pick, a healer or supporter from the third, until the team has one")

    # places
    pack = lambda t: json.dumps({"entries": [{"hero": h["hero"], "x": x, "y": y, "equipped": []} for h, (x, y) in t]})
    check(do(a, "place", heroesLoadout=pack([(t, (3, i % 4)) for i, t in enumerate(s["team"])])) == "Each hero needs a place of its own", "two on one place")
    s = do(a, "place", heroesLoadout=pack([(t, (i % 4, i // 4)) for i, t in enumerate(s["team"])]))
    check([(t["x"], t["y"]) for t in s["team"]] == [(0, 0), (1, 0), (2, 0), (3, 0), (0, 1)], "moved")

    # somebody else's team of the same record
    f = a.post(URL + "/fight"); r = f["fight"]["record"]
    check(all(u["level"] == 30 and u["rarity"] == 3 for u in r["left"] + r["right"]) and [u["hero"] for u in r["left"]] == [t["hero"] for t in s["team"]], "both at level 30, 3 stars, whatever the account has")
    draft(b); d = state(b)
    check(d["foeName"] == "a", f"the next player meets that team: {d['foeName']}")
    rb = b.post(URL + "/fight")["fight"]["record"]
    check([(u["hero"], u["x"], u["y"]) for u in rb["right"]] == [(t["hero"], t["x"], t["y"]) for t in s["team"]], "as it stood")

    # after a win
    server.sql("DELETE FROM draft_run WHERE player_id = ?", (a.id,)); a.post("/debug/events", {"action": "tries"}); draft(a)
    debug(a, "win"); s = state(a)
    check(s["stage"] == "shop" and [u["kind"] for u in s["shop"]] == ["hero", "skill", "star"] and s["shop"][0]["id"] not in [t["hero"] for t in s["team"]], "a hero, a skill or a star")
    t0, t1 = s["team"][0], s["team"][1]
    check(do(a, "upgrade", index=1, hero="Nobody") == "Choose a hero of your team", "only for one of the five")
    s2 = do(a, "upgrade", index=1, hero=t0["hero"])
    check(s2["stage"] == "run" and s2["team"][0]["skills"] == [s["shop"][1]["id"]] and do(a, "upgrade", index=0, hero=t1["hero"]) == "The run has moved on. Look again.", "a skill, and only one upgrade")
    debug(a, "win"); s = state(a); new = s["shop"][0]["id"]; s = do(a, "upgrade", index=0, hero=t0["hero"])
    check((s["team"][0]["hero"], s["team"][0]["x"], s["team"][0]["y"], s["team"][0]["skills"]) == (new, t0["x"], t0["y"], []), "a new hero stands where the other stood, without their skill")
    debug(a, "win"); s = do(a, "upgrade", index=2, hero=t1["hero"])
    check(s["team"][1]["star"] == 4 and s["wins"] == 3, "a star")
    r = a.post(URL + "/fight")["fight"]["record"]
    check(r["left"][1]["rarity"] == 4, "that counts in the fight")

    # seven wins
    s = state(a)
    while s["stage"] != "over":
        if s["stage"] == "shop": s = shop(a, s)
        else: debug(a, "win"); s = state(a)
    check(s["wins"] == 7 and s["heroPrize"] and s["best"] == 7, "over at seven wins")
    mine = s["team"][2]["hero"]
    before = a.get("/events/active")["tokens"]
    check(a.post(URL + "/reward", {"hero": "Nobody"}, ok=False)[1]["error"] == "Choose one of your five heroes", "one of the five")
    with ThreadPoolExecutor(6) as pool: out = [x for x in pool.map(lambda _: a.post(URL + "/reward", {"hero": mine}, ok=False), range(6))]
    paid = [x[1]["rewards"] for x in out if x[0] == 200]
    check(len(paid) == 1 and {(r["kind"], r["id"]) for r in paid[0]} == {("tokens", ""), ("hero", mine)} and mine in a.get("/heroes")["owned"], f"800 tokens and the hero, once: {paid[:1]}")
    check(a.get("/events/active")["tokens"] - before == 800 and state(a)["stage"] == "none", "and the way is clear for another run")

    # paid runs
    server.sql("DELETE FROM draft_run WHERE player_id = ?", (b.id,)); b.post("/debug/events", {"action": "tries"})
    draft(b); do(b, "stop"); r = b.post(URL + "/reward", {})["rewards"]
    check([(x["kind"], x["amount"]) for x in r] == [("tokens", 50)], "stopped without a win: 50 tokens")
    check(not state(b)["free"] and do(b, "start") == "Not enough tokens", "the second run costs 100 tokens")
    b.post("/debug/tokens", {"points": 150}); draft(b)
    check(b.get("/events/active")["tokens"] == 100, "paid")
    for n in range(3): debug(b, "lose")
    check(state(b)["stage"] == "over" and state(b)["losses"] == 3, "over at three losses")
    b.post(URL + "/reward", {}); draft(b); do(b, "stop"); b.post(URL + "/reward", {})
    check(do(b, "start") == "No more runs today", "three runs a day")

    # against bots only: how a run usually ends (random picks and upgrades)
    ends = Counter()
    def whole(i):
        p = Player(f"bot{i}"); p.setup()
        s = draft(p); server.sql("DELETE FROM draft_team WHERE player_id <> ''")
        while s["stage"] != "over": s = shop(p, s) if s["stage"] == "shop" else p.post(URL + "/fight")["state"]
        return s["wins"], s["losses"]
    for w, l in map(whole, range(14)): ends[w] += 1; check.failed += not (w == 7 or l == 3)
    avg = sum(w * n for w, n in ends.items()) / 14
    check(1 <= avg <= 6, f"14 whole runs against bots end at 7 wins or 3 losses, on average {avg:.1f} wins: {dict(sorted(ends.items()))}")

    # the event ends first
    c.post("/debug/events", {"action": "tries"}); server.sql("DELETE FROM draft_run WHERE player_id = ?", (c.id,)); draft(c); debug(c, "win"); s = shop(c, state(c)); debug(c, "win")
    for _ in range(3): c.post("/debug/events", {"action": "nextDay"})
    mails = [m for m in c.get("/events/active")["mails"] if "your last run" in m["title"]]
    check(len(mails) == 1 and [(r["kind"], r["amount"]) for r in mails[0]["rewards"]] == [("tokens", 150), ("coins", 5000)], "an unfinished run is paid by Mail when the event ends")
    check(c.post(URL, ok=False)[0] == 400 and not c.get("/events/active")["mails"], "over, and once")


run(test, FILE)
