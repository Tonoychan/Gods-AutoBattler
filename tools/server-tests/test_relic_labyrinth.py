"""Relic Labyrinth (Docs/Events.md 5.1): one run a day, the week's map, rooms in order, wounds and falls that stay on both sides, relics
that work in fights, the merchant, floors paid once, a run survives, the week's end pays by Mail.
Run from the repo root:  python -I tools/server-tests/test_relic_labyrinth.py"""
import json, os, sys, tempfile
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
START = datetime.now(timezone.utc) - timedelta(hours=1)
data["events"]["schedule"] = [{"id": "lab", "type": "relicLabyrinth", "name": "Relic Labyrinth", "startUtc": z(START), "endUtc": z(START + timedelta(days=3))}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
URL = "/events/relicLabyrinth"
TEN = ["Hanuman", "Ganesha", "Lakshmi", "Shiva", "Rama", "Durga", "Krishna", "Kali", "Vishnu", "Brahma"]
pack = lambda names: json.dumps({"entries": [{"hero": h, "x": -1, "y": -1, "equipped": []} for h in names]})


def test(server):
    a, b, weak = Player("a").setup(heroes=TEN + ["Zeus"], level=40, rarity=3), Player("b").setup(heroes=TEN, level=40, rarity=3), Player("weak").setup(heroes=TEN, level=5, rarity=0)
    for p in (a, b, weak): p.post("/skills/bootstrap", {"Owned": [], "Shards": [], "Levels": []})
    state = lambda p: p.post(URL)["state"]
    def do(p, step, **body): s, r = p.post(URL + "/" + step, body, ok=False); return r["state"] if s == 200 else r["error"]
    debug = lambda p, what: p.post("/debug/labyrinth", {"action": what})
    raw = lambda p: json.loads(server.sql("SELECT state_json FROM labyrinth_run WHERE player_id = ?", (p.id,))[0][0])
    def put(p, **change):   # the stored run, changed
        s = raw(p); s.update(change); server.sql("UPDATE labyrinth_run SET state_json = ? WHERE player_id = ?", (json.dumps(s), p.id)); return state(p)

    # the start
    s = state(a)
    check(s["stage"] == "none" and s["canStart"], "no run yet")
    check(do(a, "start", heroes=TEN + ["Zeus"]) == "At most 10 heroes" and do(a, "start", heroes=["Loki"]) == "You don't own one of these heroes" and do(a, "start") == "Choose your heroes first", "ten owned heroes at most")
    s = do(a, "start", heroes=TEN)
    check(s["stage"] == "map" and len(s["heroes"]) == 10 and all(h["hp"] == 1 and h["power"] > 0 for h in s["heroes"]), "ten healthy heroes")
    floor = [x["rooms"] for x in s["steps"][1:12]]
    check(s["steps"][0]["rooms"] == ["start"] and s["path"] == [0], "the team stands at the start")
    check(len(s["steps"]) == 34 and all(sum(len(x["rooms"]) for x in s["steps"][1 + f * 11:12 + f * 11]) == 21 and s["steps"][11 + f * 11]["rooms"] == ["boss"] for f in range(3)), "21 rooms on each of three floors, the last one its boss")
    check(all(k in ("fight", "elite") for i in (0, 2, 4, 6) for k in floor[i]), "four steps are fights whichever way one goes")
    check(do(a, "start", heroes=TEN) == "You already have a run" and do(a, "enter", index=5) == "Choose one of the bright rooms" and do(a, "relic", index=0) == "The run has moved on. Look again.", "in order")

    def rooms(kind):   # a and its run, standing before a room of this kind: path and index
        for step, x in enumerate(s0["steps"]):
            if kind in x["rooms"]: return [0] + [st * 2 + i for st in range(1, step) for i in range(len(s0["steps"][st]["rooms"]))], step * 2 + x["rooms"].index(kind)   # every room before it cleared
    s0 = s
    def at(p, kind, **more): path, i = rooms(kind); put(p, stage="map", path=path, **more); return do(p, "enter", index=i)

    # rooms are step * 2 + room; the team walks the paths both ways, cleared rooms only walked through
    floor1 = [st * 2 + i for st in range(1, 11) for i in range(2)]
    check(s["open"] == [2, 3], "from the start: both rooms of the first step")
    check(put(a, path=[0, 2])["open"] == [0, 4, 5], "back to the start, or on to the next step (no way straight down)")
    check(put(a, path=[0, 2, 4])["open"] == [2, 3, 6, 7], "back to either room behind, or ahead")
    check(put(a, path=[0, 2, 4, 3])["open"] == [0, 4, 5], "the other room of the first step: there by the second")
    check(put(a, path=[0] + floor1[:-1])["open"] == [18, 19], "the boss waits for every room of the floor")
    check(put(a, path=[0] + floor1)["open"] == [18, 19, 22], "then it is open")
    check(put(a, path=[0] + floor1 + [22])["open"] == [24, 25], "past the boss: no way back")
    put(a, path=[0, 2, 4]); s = do(a, "enter", index=2); check(s["stage"] == "map" and s["path"][-1] == 2, "a cleared room: only walked through")
    check(do(a, "enter", index=8) == "Choose one of the bright rooms", "not off the paths")
    put(a, path=[0])

    # a fight: health carries over, on both sides
    s = at(a, "elite")
    check(s["stage"] == "fight" and len(s["foes"]) == 5 and s["winGold"] == 60, "an elite fight: five villains")
    full = sum(f["power"] for f in s["foes"])
    check(a.post(URL + "/fight", {"heroesLoadout": pack(["Zeus"])}, ok=False)[1]["error"] == "Only heroes of this run who still stand can fight", "only the ten")
    r = a.post(URL + "/fight", {"heroesLoadout": pack(["Lakshmi"])})   # one alone loses
    s = r["state"]; hp = {h["hero"]: h["hp"] for h in s["heroes"]}
    check(not r["fight"]["won"] and s["stage"] == "fight" and hp["Lakshmi"] == 0 and hp["Rama"] == 1, "lost: she is out, the others can try")
    wounded = sum(f["power"] * f["hp"] for f in s["foes"])
    check(wounded < full, f"the enemies keep their wounds: power {full} -> {wounded:.0f}")
    check(a.post(URL + "/fight", {"heroesLoadout": pack(["Lakshmi"])}, ok=False)[0] == 400, "the fallen can't fight")
    before = {f["hero"]: f["hp"] for f in s["foes"]}
    r = a.post(URL + "/fight", {"heroesLoadout": pack(["Hanuman", "Ganesha", "Shiva", "Durga", "Kali"])}); rec = r["fight"]["record"]
    check([u["hero"] for u in rec["right"]] == [h for h in before if before[h] > 0] and all(abs((u["rules"] + [0] * 8)[5] - (1 - before[u["hero"]]) * 100) < 0.01 for u in rec["right"]), "the next try meets them as they were")
    s = r["state"]
    check(all(abs({h["hero"]: h["hp"] for h in s["heroes"]}[u["hero"]] - hp / u["hp"]) < 0.001 for u, hp in zip(rec["left"], rec["leftHp"])), "and what it leaves of mine stays")
    put(a, stage="fight", foes=[{"hero": h, "hp": 0.01} for h in before], heroes=[{"hero": h, "hp": 1} for h in TEN], gold=0)
    s = a.post(URL + "/fight", {"heroesLoadout": pack(TEN[:5])})["state"]
    check(s["stage"] == "relic" and s["gold"] == 60 and len(s["offer"]) == 3, "won: 60 run gold and three relics to choose from")

    # relics
    check(do(a, "relic", index=3) == "Choose one of the three", "only what is offered")
    take = s["offer"][1]; s = do(a, "relic", index=1)
    check([x["id"] for x in s["relics"]] == [take["id"]] and s["stage"] == "map", "one relic")
    s = at(a, "fight", relics=["Trishula", "Kamandalu", "Sudarshan"], heroes=[{"hero": h, "hp": 0.5} for h in TEN])
    r = a.post(URL + "/fight", {"heroesLoadout": pack(TEN[:5])}); u = r["fight"]["record"]["left"]
    check(all(x["rules"][5] == 50 and x["rules"][6] == 5 and x["rules"][7] == 100 for x in u) and all(x["rules"][0] == (15 if x["x"] == 0 else 0) for x in u), "relics and wounds are in the fight")
    check(len(set(x["id"] for x in at(a, "relic", relics=[])["offer"])) == 3, "a relic shrine")

    # shrine and merchant
    s = at(a, "heal", heroes=[{"hero": h, "hp": x} for h, x in zip(TEN, [0, 0.5, 0.9] + [1] * 7)])
    check([round(h["hp"], 2) for h in s["heroes"][:3]] == [0, 0.8, 1] and s["stage"] == "map", "the shrine heals 30%, not the fallen")
    s = at(a, "shop", gold=400, relics=[], heroes=[{"hero": h, "hp": x} for h, x in zip(TEN, [0, 0.5, 0.3] + [1] * 7)])
    price = s["shop"][0]["price"]; s = do(a, "buy", index=0)
    check(s["gold"] == 400 - price and s["shop"][0]["sold"] and len(s["relics"]) == 1 and do(a, "buy", index=0) == "That is sold", "a relic is bought once")
    s = do(a, "buy", index=3, hero=TEN[2]); check(s["heroes"][2]["hp"] == 1 and s["gold"] == 400 - price - 40, "one hero healed")
    check(do(a, "buy", index=3, hero=TEN[0]) == "Choose a hero who still stands" and do(a, "buy", index=3, hero=TEN[5]) == "They are at full health", "not the fallen, not the healthy")
    s = do(a, "buy", index=4); check(abs(s["heroes"][1]["hp"] - 0.7) < 0.001, "everyone healed 20%")
    put(a, gold=10); check(do(a, "buy", index=4) == "Not enough run gold", "gold runs out")
    check(do(a, "leave")["stage"] == "map", "and on")

    # the enemies follow the player, not the heroes sent in
    do(weak, "start", heroes=TEN); do(b, "start", heroes=TEN[5:])

    # every fight gives Hero XP: 25 a win, 10 a loss, the heroes in it only
    xp = lambda p, h: next(x for x in p.get("/heroes")["progress"] if x["hero"] == h)
    x0, other = xp(weak, "Hanuman"), xp(weak, "Rama")
    at(weak, "fight"); won = weak.post(URL + "/fight", {"heroesLoadout": pack(["Hanuman"])})["fight"]["won"]
    x1 = xp(weak, "Hanuman")
    check(x1["level"] > x0["level"] or x1["xp"] - x0["xp"] == (25 if won else 10), f"Hero XP for the fight: {'won' if won else 'lost'} ({x0['level']}/{x0['xp']} -> {x1['level']}/{x1['xp']})")
    check(xp(weak, "Rama") == other, "not for those who stayed home")
    put(weak, stage="map", path=[0], foes=[], heroes=[{"hero": h, "hp": 1} for h in TEN])
    check(state(weak)["steps"] == state(a)["steps"], "the same map for everybody")
    check(raw(weak)["power"] < raw(b)["power"] / 2 and raw(b)["power"] > raw(a)["power"] * 0.9, "as strong as the account, whoever goes in")

    # all fall
    s = at(b, "fight", heroes=[{"hero": "Rama", "hp": 0.01}])
    s = b.post(URL + "/fight", {"heroesLoadout": pack(["Rama"])})["state"]
    check(s["stage"] == "over" and s["prize"] == [], "everybody fell: over")
    check(b.post(URL + "/reward")["rewards"] == [] and do(b, "start", heroes=TEN) == "One run a day. The next one is ready tomorrow.", "nothing cleared, nothing paid; one run a day")

    # the rewards
    path, i = rooms("boss"); put(a, stage="map", path=path, floors=0, heroes=[{"hero": h, "hp": 1} for h in TEN]); do(a, "enter", index=i); debug(a, "win"); s = state(a)
    check(s["cleared"] == 1 and s["stage"] == "relic" and s["best"] == 1, "a floor cleared")
    s = do(a, "stop"); check(s["stage"] == "over" and [(x["kind"], x["amount"]) for x in s["prize"]] == [("tokens", 80), ("chest", 1)], "ended early: the first floor's reward")
    before = a.get("/events/active")["tokens"]
    with ThreadPoolExecutor(6) as pool: out = [x[0] for x in pool.map(lambda _: a.post(URL + "/reward", ok=False), range(6))]
    check(out.count(200) == 1 and a.get("/events/active")["tokens"] - before == 80, "paid once")
    debug(a, "finish"); s = state(a)
    check(s["stage"] == "over" and s["cleared"] == 3 and s["prize"][0]["amount"] == 560, "all three floors: 560 tokens")

    # a run from before runs kept their map
    debug(b, "again"); do(b, "start", heroes=TEN)
    check(put(b, steps=raw(b)["steps"][1:])["stage"] == "over", "a run from before every room was cleared is over")
    s = put(b, steps=[], floors=1); check(s["stage"] == "over" and s["cleared"] == 1 and {"kind": "tokens", "amount": 80, "id": ""} in b.post(URL + "/reward")["rewards"], "it is over, and paid")

    # another day the same run; the week's end pays it
    put(weak, floors=2); weak.post("/debug/events", {"action": "nextDay"})
    check(state(weak)["stage"] == "map" and do(weak, "start", heroes=TEN) == "You already have a run", "the run waits")
    for _ in range(2): weak.post("/debug/events", {"action": "nextDay"})
    mails = [m for m in weak.get("/events/active")["mails"] if "your last run" in m["title"]]
    check(len(mails) == 1 and mails[0]["rewards"][0] == {"kind": "tokens", "amount": 240, "id": ""} and not weak.get("/events/active")["mails"], "the map changes: two floors paid by Mail, once")


run(test, FILE)
