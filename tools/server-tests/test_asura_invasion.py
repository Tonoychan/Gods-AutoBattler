"""Asura Invasion (Docs/Events.md 3.2): the leader picks the time, camps stand for that alliance only, small ones are for one squad and
big ones for rallies, fifteen bring the Demon Lord, points and prizes, one alliance a week, and an empty map at the end.
Run from the repo root:  python -I tools/server-tests/test_asura_invasion.py"""
import json, os, sys, tempfile
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, STRONG, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
now = lambda: datetime.now(timezone.utc)
T0 = now().replace(minute=0, second=0, microsecond=0)
data["events"]["schedule"] = [{"id": "asura_a", "type": "asuraInvasion", "name": "Asura Invasion", "startUtc": z(T0 - timedelta(hours=1)), "endUtc": z(T0 + timedelta(hours=23))},
                              {"id": "asura_b", "type": "asuraInvasion", "name": "Asura Invasion", "startUtc": z(T0 + timedelta(days=3)), "endUtc": z(T0 + timedelta(days=4))}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
iso = lambda t: t.strftime("%Y-%m-%dT%H:%M:%S.%f0Z")
SQUAD = ["Shiva", "Durga", "Vishnu", "Isis", "Lakshmi"]
LOAD = json.dumps({"entries": [{"hero": h, "equipped": ["", ""]} for h in SQUAD]})


def test(server):
    lead, mate, foe, lone = Player("lead").setup(tag="AAA", heroes=SQUAD), Player("mate").setup(tag="AAA", heroes=SQUAD), Player("foe").setup(tag="BBB", heroes=SQUAD), Player("lone").setup(heroes=SQUAD)
    state = lambda p: p.post("/events/asuraInvasion")["state"]
    def choose(p, day, at): return p.post("/events/asuraInvasion/choose", {"day": day, "startUtc": z(at)}, ok=False)[1].get("error")
    live = lambda p: p.post("/world/tick")["invasion"]
    debug = lambda p, what: p.post("/debug/invasion", {"action": what})
    alliance = lambda p: p.get("/alliance")["mine"]["id"]

    # the time
    s = state(lead)
    check(len(s["days"]) == 2 and s["canChoose"] and not state(mate)["canChoose"] and s["days"][0]["chosenUtc"] == "", "two event days; the leader can choose, a member can't")
    today, later = s["days"][0]["key"], s["days"][1]["key"]
    check(state(lone)["note"].startswith("Join an alliance"), "without an alliance the screen says so")
    check(choose(mate, today, T0 + timedelta(hours=5)) == "Only the leader and officers can choose", "a member is refused")
    check(choose(lead, today, now().replace(minute=0, second=0, microsecond=0) + timedelta(hours=1)) == "It has to be at least one hour ahead", "less than an hour ahead")
    check(choose(lead, today, T0 + timedelta(hours=22)) == "That is not on the event day", "it has to end on the day")
    check(choose(lead, today, T0 + timedelta(hours=5)) is None and choose(lead, today, T0 + timedelta(hours=6)) == "The time is already chosen", "once a day")
    check(state(mate)["days"][0]["chosenUtc"].startswith(z(T0 + timedelta(hours=5))[:16]), "the members see it")
    t = mate.post("/world/tick")
    check(t["notices"][0]["title"] == "Asura Invasion: the time is set" and list(t["invasion"]) == ["startsUtc"], "a Mail to the members; the map counts down, no camps yet")
    check(choose(lead, later, T0 + timedelta(days=3, hours=2)) is None, "the other day too")

    # the camps
    debug(lead, "start")
    t = lead.post("/world/tick")
    check(any("the demons are here" in n["title"] for n in t["notices"]), "a Mail when they come")
    i = t["invasion"]
    kinds = [c["kind"] for c in i["camps"]]
    check(kinds.count(0) == 20 and kinds.count(1) == 5 and len(kinds) == 25, "20 small and 5 big camps")
    homes = [(p.x, p.y) for p in (lead, mate)]
    check(all(min(max(abs(c["x"] - x), abs(c["y"] - y)) for x, y in homes) <= 25 for c in i["camps"]), "around the members' castles")
    spots = [(c["x"], c["y"]) for c in i["camps"]]
    check(all(max(abs(a[0] - b[0]), abs(a[1] - b[1])) > 2 for n, a in enumerate(spots) for b in spots[n + 1:]), "not on top of each other")
    check([c["id"] for c in live(mate)["camps"]] == [c["id"] for c in i["camps"]] and live(foe) is None and live(lone) is None, "the alliance sees them, nobody else")
    small = [c for c in i["camps"] if c["kind"] == 0]; big = [c for c in i["camps"] if c["kind"] == 1]

    def home(): server.sql("DELETE FROM world_march"); server.sql("DELETE FROM world_hero_down")
    def send(p, camp, ok=True, **kw):
        r = p.post("/world/march/start", {"squad": 0, "targetId": camp["id"], "townHallLevel": 25, "squadPower": 8000, "heroes": SQUAD, "heroesLoadout": LOAD, **kw}, ok=ok)
        return r if ok else r[1].get("error")
    def arrive(m): server.sql("UPDATE world_march SET start_utc = ?, arrive_utc = ?, back_utc = ? WHERE id = ? OR rally_of = ?",
                              (iso(now() - timedelta(seconds=9)), iso(now() - timedelta(seconds=1)), iso(now() + timedelta(seconds=30)), m["id"], m["id"]))
    check(send(foe, small[0], ok=False) == "invalid_target", "another alliance can't march there")
    check(send(lead, small[0], ok=False, rally=True) == "camp_no_rally" and send(lead, big[0], ok=False) == "camp_needs_rally", "small camps: one squad; big ones: a rally")

    # small ones
    won = 0
    for c in small[:8]:
        home(); m = send(lead, c); arrive(m)
        f = lead.post("/world/tick")["pveFights"][0]
        won += f["won"]
        if f["won"] and won == 1: check("+20 invasion points for you and your alliance" in f["lines"], f"the report says it: {f['lines']}")
    check(won >= 6, f"an average member beats most small camps ({won} of 8)")
    i = live(mate)
    check(i["cleared"] == won and len(i["camps"]) == 25 - won and i["top"][0]["score"] == won * 20, "cleared camps go, for everybody, and the points show")
    home(); m = send(lead, small[-1]); m2 = send(mate, small[-1]); arrive(m); arrive(m2)
    a, b = lead.post("/world/tick")["pveFights"][0], mate.post("/world/tick")["pveFights"][0]
    check(a["won"] and b["noFight"] and "ally got there first" in b["lines"][0], "two at once: the second finds it empty")
    points = won * 20 + 20

    # a big one: rallies wear it down, everybody in the winning one gets the points
    left = big[0]["maxHp"]
    for n in range(1, 7):
        home(); m = send(lead, big[0], rally=True); send(mate, {"id": ""}, rallyOf=m["id"]); arrive(m)
        f = lead.post("/world/tick")["rallyFights"][0]
        print("      ", f["title"], f["damageLines"], f["bossHp"], "of", big[0]["maxHp"])
        check(f["bossHp"] < left, "its HP stays down"); left = f["bossHp"]
        if f["won"]: break
    check(f["won"] and n <= 2, f"two members clear it in {n} rallies")
    check(any("+60 invasion points" in l for l in f["lines"]) and f["rewards"] == [], "60 points each")
    g = mate.post("/world/tick")["rallyFights"][-1]
    check(g["won"] and state(mate)["score"] == 60 and state(lead)["score"] == points + 60, f"both have them ({state(mate)['score']}, {state(lead)['score']})")
    board = state(foe)["alliances"]["rows"]
    check(board[0]["name"] == "[AAA] Team AAA" and board[0]["score"] == points + 120, f"the week's board: {board}")

    # a low-level alliance gets camps of its own strength
    new = Player("newbie").setup(tag="NEW", heroes=SQUAD, level=8, rarity=0)
    debug(new, "start"); camps = live(new)["camps"]
    wins = 0
    for c in [c for c in camps if c["kind"] == 0][:8]:
        home(); m = send(new, c); arrive(m); wins += new.post("/world/tick")["pveFights"][0]["won"]
    c = next(c for c in camps if c["kind"] == 1)
    home(); m = send(new, c, rally=True, joinedJson=json.dumps({"members": [{"name": "Bot", "power": 100, "joinAtUtc": "2026-01-01T00:00:00Z", "x": 1, "y": 1, "heroes": ["Rama"]}]})); arrive(m)
    f = new.post("/world/tick")["rallyFights"][0]
    print("       low level:", wins, "of 8 small, camps lv", sorted({c["level"] for c in camps}), f["damageLines"], "of", c["maxHp"])
    mine = next(s["damage"] for s in f["squads"] if s["me"])
    check(wins >= 5 and mine >= c["maxHp"] * 0.2, "it can beat them too")

    # one alliance a week
    aid, bid = alliance(lead), alliance(foe)
    def move(p, to): p.post("/alliance/leave"); server.sql("DELETE FROM alliance_left WHERE player_id = ?", (p.id,)); p.post("/alliance/join", {"allianceId": to})
    debug(foe, "start"); move(mate, bid)
    there = live(mate)
    home()
    check(there and "[AAA]" in state(mate)["note"] and send(mate, there["camps"][0], ok=False, rally=there["camps"][0]["kind"] == 1) == "invasion_elsewhere", "in another alliance the same week: no camp for them")
    move(mate, aid)
    check(state(mate)["note"] == "" and send(mate, next(c for c in live(mate)["camps"] if c["kind"] == 0)), "back in the first one they go on")

    # the Demon Lord
    check(not any(c["kind"] == 2 for c in live(lead)["camps"]), "no Demon Lord yet")
    debug(lead, "lord")
    i = live(lead)
    lord = [c for c in i["camps"] if c["kind"] == 2]
    check(i["late"] and len(lord) == 1 and lord[0]["name"] in ("Demon Lord Ravana", "Demon Lord Hiranyakashipu") and lord[0]["heroes"][0] in lord[0]["name"], f"enough camps: {lord[0]['name'] if lord else None}")
    before, left = state(lead)["score"], lord[0]["maxHp"]
    for n in range(1, 12):
        home(); m = send(lead, lord[0], rally=True); send(mate, {"id": ""}, rallyOf=m["id"]); arrive(m)
        f = lead.post("/world/tick")["rallyFights"][0]
        print("      ", f["title"], f["damageLines"], f["bossHp"], "of", lord[0]["maxHp"])
        if f["won"]: break
    squads = n * 2
    check(f["won"] and 4 <= squads <= 14, f"the Demon Lord takes about {squads} average squads")
    check(state(lead)["score"] == before + 100 and live(lead)["lordBeaten"], "100 points")

    # chests, the end, prizes
    r = lead.post("/events/asuraInvasion/claim", {"points": 50})
    check(len(r["rewards"]) == 2 and r["state"]["tiers"][0]["claimed"] and lead.post("/events/asuraInvasion/claim", {"points": 50}, ok=False)[1]["error"] == "Already claimed", "a chest, once")
    card = next(e for e in lead.get("/events/active")["events"] if e["type"] == "asuraInvasion" and e["active"])
    check(card["note"] == "The demons are here!" and card["goal"] == 15, f"its card: {card['note']} {card['score']}/{card['goal']}")
    home(); m = send(lead, next(c for c in live(lead)["camps"] if c["kind"] == 0))
    debug(lead, "end")
    check(live(lead) is None and server.sql("SELECT COUNT(*) FROM invasion_camp WHERE alliance_id = ?", (aid,))[0][0] == 0, "two hours over: the map is empty again")
    arrive(m); f = lead.post("/world/tick")["pveFights"][0]
    check(f["noFight"] and "The invasion is over" in f["lines"][0] and f["downHeroes"] == [], "a squad still on its way just comes back")
    check(state(lead)["days"][0]["over"], "the screen knows the day's invasion is over")
    lead.post("/debug/events", {"action": "endAll"})
    mails = [m["title"] for m in lead.get("/events/active")["mails"]]
    check("Asura Invasion: your alliance is #1" in mails and any("chests" in m for m in mails), f"the prizes by Mail: {mails}")


run(test, FILE)
