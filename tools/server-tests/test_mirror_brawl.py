"""Mirror Brawl (Docs/Events.md 4.1): the same heroes for everybody whatever they own, teams are checked, one hero a skill, three opponents
and a reroll, the winner gains what the loser loses, also while away, five fights a day, chests by wins, rank prizes, bots only fill in.
Run from the repo root:  python -I tools/server-tests/test_mirror_brawl.py"""
import copy, json, os, sys, tempfile
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
START = datetime.now(timezone.utc) - timedelta(hours=1)
HEROES = ["Hanuman", "Ganesha", "Lakshmi", "Shiva", "Rama"]
data["events"]["schedule"] = [{"id": "brawl", "type": "mirrorBrawl", "name": "Mirror Brawl", "startUtc": z(START), "endUtc": z(START + timedelta(days=3)), "config": {"heroes": HEROES}}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
URL = "/events/mirrorBrawl"


def test(server):
    rich, poor = Player("rich").setup(level=60, rarity=5), Player("poor").setup(heroes=["Loki"], level=1, rarity=0)
    state = lambda p: p.post(URL)["state"]
    pack = lambda team: json.dumps({"entries": [{"hero": t["hero"], "x": t["x"], "y": t["y"], "equipped": t["skills"]} for t in team]})
    save = lambda p, team: p.post(URL + "/team", {"heroesLoadout": pack(team)}, ok=False)[1].get("error")
    fight = lambda p, foe: p.post(URL + "/fight", {"foe": foe}, ok=False)[1]
    def rating(p): return state(p)["rating"]
    def again(p): p.post("/debug/events", {"action": "tries"})
    def offer(p, *ids): server.sql("UPDATE brawl SET offer_json = ? WHERE player_id = ?", (json.dumps([{"id": i, "rating": 1000} for i in ids]), p.id))

    # the same for everybody
    r, p = state(rich), state(poor)
    check(r["heroes"] == HEROES and p["team"] == r["team"] and len(r["skills"]) == 10 and r["level"] == 30, "a new player and a strong one get the same five, with a team ready")
    check((r["rating"], r["fights"], len(r["foes"])) == (1000, 5, 3), "1,000 rating, five fights, three opponents")
    rich.post(URL + "/reroll"); r = state(rich)   # the first look came before the other player was there
    check(sum(not f["id"].startswith("bot:") for f in r["foes"]) == 1 and len({f["id"] for f in r["foes"]}) == 3, "the only other player, and bots to fill in")

    # teams
    t = p["team"]; bad = lambda change: (lambda c: (change(c), save(poor, c))[1])(copy.deepcopy(t))
    check(bad(lambda c: c[0].update(hero="Loki")) == "Use this week's five heroes", "another hero is refused")
    check(bad(lambda c: c[0].update(x=c[1]["x"], y=c[1]["y"])) == "Each hero needs a place of its own", "two on one place")
    check(bad(lambda c: c[0].update(x=4)) == "Each hero needs a place of its own", "off the grid")
    check(bad(lambda c: c[0].update(skills=["59_VengefulSpirits", ""])) == "Use this week's skills, two for each hero", "a skill that isn't in the pool")
    check(bad(lambda c: c[0].update(skills=c[1]["skills"])) == "Each skill can be on one hero only", "one hero a skill")
    mine = copy.deepcopy(t); mine[0].update(x=3, y=3, skills=[t[4]["skills"][1], ""]); mine[4]["skills"] = [t[0]["skills"][0], t[4]["skills"][0]]
    check(save(poor, mine) is None and state(poor)["team"] == mine and state(rich)["team"] == t, "saved, an empty slot is fine")

    # a fight
    check(fight(rich, "dev-nobody")["error"] == "Choose one of the three opponents", "only an opponent that was offered")
    offer(rich, poor.id); f = fight(rich, poor.id)["fight"]; rec = f["record"]
    L, Rr = rec["left"], rec["right"]
    stats = lambda u: {k: u[k] for k in ("hero", "level", "rarity", "hp", "attack", "defense", "speed", "armour", "intelligence", "luck", "unique", "uniqueLevel")}
    check(sorted(map(str, map(stats, L))) == sorted(map(str, map(stats, Rr))), "both sides have identical heroes, whatever the accounts own")
    check([(u["hero"], u["x"], u["y"], u["skills"]) for u in Rr] == [(m["hero"], m["x"], m["y"], m["skills"]) for m in mine], "the opponent stands as they saved it, with their skills")
    sign = 1 if f["won"] else -1
    check((rating(rich), rating(poor)) == (1000 + 20 * sign, 1000 - 20 * sign), f"the winner gains what the loser loses, also while away ({f['text']})")
    s = state(poor)
    check((s["held"], s["lost"]) == (0, 1) if f["won"] else (s["held"], s["lost"]) == (1, 0), "their defence is counted")
    check(s["fights"] == 5 and state(rich)["fights"] == 4 and s["wins"] == 0, "it costs only the attacker a fight, and a defence is no win")

    # reroll
    many = [Player(f"p{i}") for i in range(6)]
    for m in many: m.setup(heroes=["Loki"]); state(m)
    ids = lambda p: {f["id"] for f in state(p)["foes"]}
    rich.post(URL + "/reroll"); a = ids(rich); rich.post(URL + "/reroll"); b = ids(rich)
    check(not a & b and not any(i.startswith("bot:") for i in a | b) and rich.id not in a | b, "a reroll brings three others, real ones while there are enough")
    check(state(rich)["fights"] == 4, "and costs no fight")

    # five a day, chests
    won = state(rich)["wins"]
    for n in range(4): offer(rich, many[n].id); won += fight(rich, many[n].id)["fight"]["won"]
    offer(rich, poor.id)
    check(fight(rich, poor.id)["error"] == "No fights left today" and state(rich)["wins"] == won, "five fights a day")
    total = sum(rating(p) for p in [rich, poor] + many)
    check(total == 8000, f"ratings only move from one to the other: {total}")
    while won < 3:
        again(rich); offer(rich, "bot:abc" + str(won)); x = fight(rich, "bot:abc" + str(won))["fight"]; won += x["won"]
        if not x["won"]: offer(rich, *["bot:z%d" % i for i in range(3)]); save(rich, state(rich)["team"][::-1])
    c = rich.post(URL + "/claim", {"points": 3})
    check(len(c["rewards"]) == 2 and rich.post(URL + "/claim", {"points": 3}, ok=False)[1]["error"] == "Already claimed" and rich.post(URL + "/claim", {"points": 25}, ok=False)[0] == 400, "a chest at 3 wins")
    card = next(e for e in rich.get("/events/active")["events"] if e["type"] == "mirrorBrawl")
    check(card["goal"] == 10 and "today" in card["note"], f"its card: {card['note']}")
    check(not any(r["name"] in ("Ravi",) for r in state(rich)["board"]["rows"]) and len(state(rich)["board"]["rows"]) == 8, "no bots on the board")

    # the end
    first = state(rich)["board"]["rows"][0]["name"]; top = next(p for p in [rich, poor] + many if first.startswith(p.name))
    rich.post("/debug/events", {"action": "endAll"})
    mails = top.get("/events/active")["mails"]
    check(any("rank #1" in m["title"] for m in mails), f"rank prizes by Mail: {[m['title'] for m in mails]}")
    check(rich.post(URL, ok=False)[0] == 400, "over")


run(test, FILE)
