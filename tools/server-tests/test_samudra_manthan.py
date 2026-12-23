"""Samudra Manthan as in production, without bots (Docs/Events.md 5.2b): sign-up, votes, the leader's time, pairs, an alliance without an
opponent, seats first come first served, the five minutes before the start, pots, temples, castles, teleports, the chat, the result.
Bots: test_manthan_bots.py. Run from the repo root:  python -I tools/server-tests/test_samudra_manthan.py"""
import json, os, sys, tempfile
from datetime import datetime, timedelta, timezone
os.environ["ManthanBots"] = "false"
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, STRONG, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
now = lambda: datetime.now(timezone.utc)
START = now() - timedelta(hours=1)
data["events"]["schedule"] = [{"id": "manthan", "type": "samudraManthan", "name": "Samudra Manthan", "startUtc": z(START), "endUtc": z(START + timedelta(days=7)), "config": {"maxPlayers": 4}}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
E = "/events/samudraManthan"
OTHER = ["Hanuman", "Vishnu", "Shiva", "Lakshmi", "Krishna"]


def test(server):
    make = lambda n, tag, **kw: Player(n).setup(tag=tag, heroes=STRONG + OTHER, **kw)
    a = [make(f"a{i}", "AAA") for i in range(1, 6)]
    b = [make(f"b{i}", "BBB") for i in range(1, 4)]
    c = [make(f"c{i}", "CCC", level=20, rarity=1) for i in range(1, 3)]
    d = [make(f"d{i}", "DDD", level=20, rarity=1) for i in range(1, 4)]
    lone = Player("lone").setup()
    for p in a[:2] + b[:1]: p.town(server, levels={"TownHall": 5})   # two squads
    state = lambda p: p.post(E)["state"]
    refused = lambda p, path, body: p.post(E + path, body, ok=False)[1].get("error", "")
    lineup = lambda heroes: json.dumps([{"hero": h, "equipped": []} for h in heroes])
    mail = lambda p: [m for m in p.get("/events/active")["mails"] if m["title"].startswith("Samudra")]
    kinds = lambda rs: {r["kind"]: r["amount"] for r in rs}

    # ---- sign-up
    s = state(a[1])
    check(s["open"] and len(s["battles"]) == 2 and len(s["battles"][0]["slots"]) == 3 and s["min"] == 3 and s["minutes"] == 30, "two battles of 30 minutes, three times, three players needed")
    check("Join an alliance" in refused(lone, "/join", {"battle": 0}), "only with an alliance")
    for p in a + b + c + d: p.post(E + "/join", {"battle": 0})
    a[1].post(E + "/vote", {"battle": 0, "slot": 0}); a[1].post(E + "/vote", {"battle": 0, "slot": 2})
    for p in b[:2]: p.post(E + "/vote", {"battle": 0, "slot": 0})
    b[2].post(E + "/vote", {"battle": 0, "slot": 1}); d[0].post(E + "/vote", {"battle": 0, "slot": 2})
    check([x["votes"] for x in state(a[2])["battles"][0]["slots"]] == [0, 0, 1], "a vote can be moved")
    check("Only the leader" in refused(a[1], "/time", {"battle": 0, "slot": 0}), "a member can't set the time")
    a[0].post(E + "/time", {"battle": 0, "slot": 0})

    # ---- pairs
    a[0].post("/debug/events", {"action": "nextDay"}); a[0].post("/debug/events", {"action": "nextDay"})
    check("closed" in refused(a[0], "/join", {"battle": 1}), "sign-up closes")
    fa, fb = (state(x)["battles"][0]["fight"] for x in (a[0], b[0]))
    check(fa["id"] == fb["id"] and fa["foe"]["tag"] == "BBB" and fa["startsUtc"][11:16] == "07:00", "the leader's time and the most votes: the same time, so they meet")
    check(fa["players"] == 5 and fa["foes"] == 3 and fa["seats"] == 4 and len(server.sql("SELECT * FROM war_battle")) == 1, "no bots: only who joined")
    check(state(c[0])["battles"][0]["missed"], "too few players: no battle")
    m = mail(d[0])
    check(state(d[0])["battles"][0]["missed"] and len(m) == 1 and "no opponent" in m[0]["title"] and kinds(m[0]["rewards"])["tokens"] == 120 and mail(d[0]) == [] and mail(c[0]) == [], "no opponent: the losers' reward by Mail, once")

    # ---- the door
    war = fa["id"]
    def at(sec): server.sql("UPDATE war_battle SET starts_utc = ? WHERE id = ?", ((now() + timedelta(days=2) - timedelta(seconds=sec)).strftime("%Y-%m-%dT%H:%M:%S.%f0Z"), war))
    def do(p, what="", **kw): return p.post(E + "/field" + ("/" + what if what else ""), {"id": war, **kw}, ok=False)
    def ok(p, what="", **kw):
        code, r = do(p, what, **kw)
        if code != 200: raise AssertionError(f"{p.name} {what} {kw}: {r}")
        return r["field"]
    why = lambda p, what="", **kw: do(p, what, **kw)[1].get("error", "")
    def edit(change):
        raw = json.loads(server.sql("SELECT state_json FROM war_battle WHERE id = ?", (war,))[0][0]); change(raw)
        server.sql("UPDATE war_battle SET state_json = ? WHERE id = ?", (json.dumps(raw), war))
    send = lambda p, target, squad=0, heroes=STRONG: do(p, "send", squad=squad, target=target, heroesLoadout=lineup(heroes))
    mine = lambda f, n=0: next(x for x in f["squads"] if x["me"] and x["n"] == n)
    who = lambda f, p: next(x for x in f["players"] if x["id"] == p.id)
    temple = lambda f, i: next(x for x in f["temples"] if x["id"] == i)

    at(-400)
    check("opens 5 minutes" in why(a[0], "enter"), "closed until five minutes before the start")
    at(-200)
    check("Enter the battlefield" in why(a[0]) and "didn't join" in why(lone, "enter"), "a seat first, and only for who joined")
    for p in a[:4]: ok(p, "enter")
    check("full: 4 players" in why(a[4], "enter") and ok(a[0])["t"] < 0, "first come, first served: the fifth stays out")
    for p in b: ok(p, "enter")
    f = ok(a[0])
    zone = lambda p: (p["y"] - p["x"] if p["side"] == 0 else p["x"] - p["y"]) >= 84
    check(len(f["players"]) == 7 and all(zone(p) for p in f["players"]) and f["map"] == 120, "everybody's castle stands in their side's zone")
    check([t["size"] for t in f["temples"]].count("small") == 6 and [t["size"] for t in f["temples"]].count("medium") == 4 and len(f["temples"]) == 11 and f["pots"] == [], "six small temples, four medium, one big; no pots yet")
    check("when the fight starts" in send(a[0], "s1")[1]["error"], "no marches yet")
    check("inside your own zone" in why(a[0], "teleport", x=60, y=30), "teleports only inside the zone")
    spot = next((x, y) for x in range(4, 30) for y in range(100, 116) if y - x >= 84 and all(max(abs(p["x"] - x), abs(p["y"] - y)) > 3 for p in f["players"]))
    f = ok(a[0], "teleport", x=spot[0], y=spot[1])
    check((who(f, a[0])["x"], who(f, a[0])["y"]) == spot and "again in" in why(a[0], "teleport", x=spot[0], y=spot[1] - 1), "moved for free, then a minute's wait")

    # ---- the chat
    ok(a[0], "chat", text=" Take the\nupper temples "); ok(a[1], "chat", text="Meet here", x=50, y=61); ok(b[0], "chat", text="secret")
    chat = ok(a[2])["chat"]
    check([(l["name"], l["text"], l["x"]) for l in chat] == [("a1", "Take theupper temples", -1), ("a2", "Meet here", 50)], f"one side reads its own chat, with shared places: {chat}")
    check("too long" in why(a[0], "chat", text="x" * 121) and "too long" in why(a[0], "chat", text="x" * 81, x=1, y=1) and "something" in why(a[0], "chat", text="  "), "neither empty nor too long")

    # ---- pots
    at(1)
    f = ok(a[0])
    check(len(f["pots"]) == 24 and all(p["size"] == "small" and 20 <= p["value"] <= 60 for p in f["pots"]) and all(abs(p["x"] - p["y"]) < 84 for p in f["pots"]), "24 small pots at the start, none in the zones")
    check("opens in" in send(a[0], "m1")[1]["error"] and "opens in" in send(a[0], "big")[1]["error"], "medium and big temples are closed")
    me = who(f, a[0])
    pot = min(f["pots"], key=lambda p: (p["x"] - me["x"]) ** 2 + (p["y"] - me["y"]) ** 2)
    check(send(a[0], f"pot:{pot['id']}")[0] == 200 and "with another squad" in send(a[0], "s1", 1)[1]["error"] and "own" in send(a[1], "s1", heroes=["Rama"])[1]["error"], "a squad goes for a pot; a hero is in one squad; only owned heroes")
    at(70)
    f = ok(a[0])
    check(f["took"] == 1 and f["points"] == f["fromPots"] == pot["value"] == f["score"][0] and len(f["pots"]) == 24 and all(p["id"] != pot["id"] for p in f["pots"]), f"who comes first has it at once: +{pot['value']}, another appears")

    # ---- temples
    at(130)
    send(a[1], "s2"); at(200); f = ok(a[1])
    check(mine(f)["stage"] == "in" and f["points"] == 0, "an empty temple is entered, that alone pays nothing")
    at(mine(f)["since"] + 61); f = ok(a[1])
    check(f["points"] == f["held"] == 120, f"a slot of a small one pays 120 a minute: {f['points']}")
    send(a[1], "s1", 1, OTHER); at(330); f = ok(a[1])
    check(mine(f, 1)["stage"] != "in" and mine(f)["stage"] == "in", "a player holds one temple only")
    check(len(f["pots"]) == 48 and all(100 <= p["value"] <= 300 for p in f["pots"] if p["size"] == "medium"), "after five minutes the medium pots")
    send(b[0], "s2"); at(400); f = ok(b[0])
    def beaten(raw):   # the outcome of a fight between equals is luck: put them where the next checks need them
        for q in raw["squads"]:
            if q["player"] in (a[1].id, b[0].id): q.update(stage="home", at="", heroes=[])
        for p in raw["players"]:
            if p["id"] in (a[1].id, b[0].id): p["wins"] = {}
    won = mine(f)["stage"] == "in"
    check(f["beaten"] + ok(a[1])["beaten"] == 1 and (temple(f, "s2")["wins"] == 1) == won, "one of the two is thrown out, a win is counted")
    edit(beaten)
    weak = lambda raw: [q.update(stage="in", at="s5", since=400, heroes=[{"hero": h, "hp": 0.01} for h in STRONG], loadout=lineup(STRONG)) for q in raw["squads"] if q["player"] in (b[0].id, b[1].id, b[2].id) and q["n"] == 0]
    edit(weak)
    near = lambda raw: next(p for p in raw["players"] if p["id"] == a[1].id).update(x=80, y=36)
    edit(near)
    send(a[1], "s5"); at(440); f = ok(a[1])
    check(mine(f)["stage"] == "in" and temple(f, "s5")["wins"] == 1 and sum(q["at"] == "s5" and q["stage"] == "in" for q in f["squads"]) == 3, "a march beats one squad and takes its slot; both sides are inside")
    send(a[1], "s5", 1, OTHER); at(480); f = ok(a[1])
    check(temple(f, "s5")["wins"] == 2 and mine(f, 1)["stage"] != "in" and sum(q["at"] == "s5" and q["stage"] == "in" for q in f["squads"]) == 2, "the second squad throws one out and walks home: the slot is free")
    at(520); send(a[1], "s5", 1, OTHER); at(560); f = ok(a[1])
    check(temple(f, "s5")["wins"] == 2 and f["beaten"] >= 2 and sum(q["at"] == "s5" and q["stage"] == "in" for q in f["squads"]) == 2, "two wins in a temple are the most")
    ok(a[1], "recall", squad=0); check(mine(ok(a[1]))["at"] == "home", "a squad can leave")

    # ---- castles
    at(601); f = ok(a[0])
    check(len(f["pots"]) == 72 and all(500 <= p["value"] <= 2000 for p in f["pots"] if p["size"] == "large"), f"after ten minutes the large pots: {sorted(p['value'] for p in f['pots'] if p['size'] == 'large')}")
    def rich(raw):
        for p in raw["players"]:
            if p["id"] == b[1].id: p.update(fromPots=2000, points=2500, x=60, y=20, hits=0)
            if p["id"] == a[2].id: p.update(x=60, y=26, points=0, fromPots=0)
        for q in raw["squads"]:
            q.update(stage="home", at="", heroes=[], loadout="")
        raw["score"] = [1000, 3000]
    edit(rich)
    check("your side" in send(a[2], f"castle:{a[0].id}")[1]["error"], "not a friend's castle")
    send(a[2], f"castle:{b[1].id}"); at(630)
    f = ok(a[2])
    check(f["castles"] == 1 and f["fromPots"] == 500 and f["points"] == 500 and f["score"] == [1500, 2500], f"nobody at home: 25% of the points from pots change sides: {f['score']}")
    v = who(f, b[1])
    check(v["fromPots"] == 1500 and v["points"] == 2000 and v["hits"] == 1 and v["burns"], "it burns, one hit of three")
    ok(b[1], "squads", loadouts=[lineup(STRONG)])
    check(who(ok(a[2]), b[1])["home"] == 1, "a lineup at home defends")
    at(660); send(a[2], f"castle:{b[1].id}"); at(690); f, g = ok(a[2]), ok(b[1])
    check(f["beaten"] + g["beaten"] == 1 and (f["castles"] == 2) == (f["beaten"] == 1), "it fights the attacker")
    def third(raw):
        for p in raw["players"]:
            if p["id"] == b[1].id: p.update(hits=2)
        for q in raw["squads"]:
            if q["player"] in (b[1].id, a[2].id): q.update(stage="home", at="", heroes=[], loadout="")
    edit(third); at(800); send(a[2], f"castle:{b[1].id}"); at(830); v = who(ok(a[2]), b[1])
    check(v["hits"] == 0 and v["x"] - v["y"] >= 84, "the third hit sends it back to its zone")
    check(server.sql("SELECT COUNT(*) FROM world_hero_down")[0][0] == 0, "nobody's heroes are down on the World Map")
    def empty(raw): raw["pots"] = [p for p in raw["pots"] if not (42 <= p["x"] <= 75 and p["y"] <= 30)]
    edit(empty); f = ok(b[1], "teleport", x=62, y=22)
    check((who(f, b[1])["x"], who(f, b[1])["y"]) == (62, 22), "in the fight a castle may stand anywhere")
    check("no room" in why(a[3], "teleport", x=60, y=60) and "no room" in why(a[3], "teleport", x=61, y=23), "but not on a temple or another castle")
    at(900); send(a[2], f"castle:{b[1].id}"); 
    edit(lambda raw: next(p for p in raw["players"] if p["id"] == b[1].id).update(movedAt=0)); edit(empty); ok(b[1], "teleport", x=50, y=8); before = ok(a[2])["castles"]; at(930)
    check(ok(a[2])["castles"] == before, "who moves away in time isn't hit")
    ok(a[3], "send", squad=0, target="t:40,70", heroesLoadout=lineup(STRONG)); at(1000)
    check(mine(ok(a[3]))["stage"] == "camp", "troops wait on an empty field")

    # ---- double points and the end
    at(1505)
    f = ok(a[3]); home = who(f, a[3])
    pot = min((p for p in f["pots"]), key=lambda p: (p["x"] - 40) ** 2 + (p["y"] - 70) ** 2); had = f["points"]
    ok(a[3], "send", squad=0, target=f"pot:{pot['id']}"); at(1567)
    check(ok(a[3])["points"] == had + 2 * pot["value"], "double points at the end")
    edit(lambda raw: (raw.update(score=[9000, 8000]), next(p for p in raw["players"] if p["id"] == a[0].id).update(points=3000), next(p for p in raw["players"] if p["id"] == b[0].id).update(points=1200), next(p for p in raw["players"] if p["id"] == a[3].id).update(points=999)))
    at(1799); ok(a[0]); at(1801)
    s = state(a[0])["battles"][0]["fight"]
    check(s["over"] and s["won"] and s["came"] and kinds(s["rewards"])["tokens"] == 300 and kinds(s["rewards"])["gems"] == 100 and s["place"] == 1, "won: an epic chest, 300, 300 and gems for the best")
    check(kinds(state(b[0])["battles"][0]["fight"]["rewards"])["tokens"] == 120 and [(r["kind"], r["amount"]) for r in state(a[3])["battles"][0]["fight"]["rewards"]] == [("tokens", 30)], "less for the losers, 30 tokens under 1,000 points")
    check(state(a[4])["battles"][0]["fight"]["rewards"] == [] and "over" in send(a[0], "s1")[1]["error"], "nothing without a seat, nobody moves any more")
    r = a[0].post(E + "/reward", {"id": war})
    check(kinds(r["rewards"])["tokens"] == 300 and refused(a[0], "/reward", {"id": war}) == "Already taken", "taken, once")
    xp = dict(server.sql("SELECT tag, xp FROM alliance"))
    check(xp["AAA"] == 500 and xp["BBB"] == 200, "alliance XP for both")
    at(1800 + 7 * 3600); m = mail(b[0])
    check(len(m) == 1 and kinds(m[0]["rewards"])["tokens"] == 120 and mail(b[0]) == [] and mail(a[0]) == [], "a reward nobody took comes by Mail, once")


run(test, FILE)
