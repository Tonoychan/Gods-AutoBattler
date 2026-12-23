"""Barbarian Siege (Docs/Events.md 6.2): the leader picks the time, the camp stands for that alliance only, a wave a minute hits every member at
once with the Castle Defence they have then, a loss is the end for that member, chests, alliance coins, ranks, and it goes on without anybody online.
Run from the repo root:  python -I tools/server-tests/test_barbarian_siege.py"""
import json, os, sys, tempfile, time
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
now = lambda: datetime.now(timezone.utc)
T0 = now().replace(minute=0, second=0, microsecond=0)
data["events"]["schedule"] = [{"id": "siege", "type": "barbarianSiege", "name": "Barbarian Siege", "startUtc": z(T0 - timedelta(hours=1)), "endUtc": z(T0 + timedelta(hours=23))}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
SQUAD = ["Shiva", "Durga", "Vishnu", "Isis", "Lakshmi"]
E = "/events/barbarianSiege"


def test(server):
    lead = Player("lead").setup(tag="AAA", heroes=SQUAD)
    weak = Player("weak").setup(tag="AAA", heroes=SQUAD, level=12, rarity=1)
    away = Player("away").setup(tag="AAA", heroes=SQUAD, level=40, rarity=4)   # stands past wave 40 in every hour: the seeds change with the start
    foe, lone = Player("foe").setup(tag="BBB", heroes=SQUAD, level=40, rarity=4), Player("lone").setup(heroes=SQUAD)
    state = lambda p: p.post(E)["state"]
    debug = lambda p, what: p.post("/debug/siege", {"action": what})
    live = lambda p: p.post("/world/tick")["siege"]
    def choose(p, at, day=None): return p.post(E + "/choose", {"day": day or state(p)["days"][0]["key"], "startUtc": z(at)}, ok=False)[1].get("error")
    def on(seconds): server.sql("UPDATE siege SET start_utc = ? WHERE alliance_id = (SELECT alliance_id FROM alliance_member WHERE player_id = ?)",
                                ((now() - timedelta(seconds=seconds)).strftime("%Y-%m-%dT%H:%M:%S.%f0Z"), lead.id))

    # ---- the time
    s = state(lead)
    check(s["canChoose"] and not state(weak)["canChoose"] and s["waves"] == 60 and s["minutes"] == 60 and s["last"] == -1 and s["live"] is None, "60 waves in an hour; the leader can choose, a member can't")
    check(state(lone)["note"].startswith("Join an alliance") and choose(lone, T0 + timedelta(hours=5)) == "Join an alliance first", "nothing without an alliance")
    check(choose(weak, T0 + timedelta(hours=5)) == "Only the leader and officers can choose", "a member is refused")
    check(choose(lead, now().replace(minute=0, second=0, microsecond=0) + timedelta(hours=1)) == "It has to be at least one hour ahead", "less than an hour ahead")
    check(choose(lead, T0 + timedelta(hours=22, minutes=15)) == "That is not on the event day", "its last wave has to be on the day")
    check(choose(lead, T0 + timedelta(hours=5)) is None and choose(lead, T0 + timedelta(hours=6)) == "The time is already chosen", "once a day")
    t = weak.post("/world/tick")
    check(t["notices"][0]["title"] == "Barbarian Siege: the time is set" and list(t["siege"]) == ["startsUtc"], "a Mail to the members, the map counts down")

    # ---- the camp
    debug(lead, "camp")
    c = live(lead)
    check(c["x"] >= 0 and not c["on"] and c["wave"] == 0 and c["standing"] == 3 and min(max(abs(c["x"] - p.x), abs(c["y"] - p.y)) for p in (lead, weak, away)) <= 25, "the camp stands near the members' castles")
    check(any("barbarians are here" in n["title"] for n in weak.post("/world/tick")["notices"]) and live(foe) is None and live(lone) is None, "a Mail to all of them; nobody else sees it")

    # ---- waves
    on(1)
    c = live(lead)
    check(c["on"] and c["wave"] == 1 and c["standing"] == 3 and c["held"] == 1 and c["total"] == 3, "the first wave hits everybody at once, and all hold")
    check(len(c["defence"]) == 5 and c["defencePower"] > c["nextPower"] > 0 and c["nextHeroes"], f"my defence ({c['defencePower']}) and what comes next ({c['nextPower']})")
    check(live(lead)["wave"] == 1, "no second wave before its minute")
    on(61); check(live(weak)["wave"] == 2, "then the next one")
    before = time.time(); on(60 * 34 + 1); c = live(lead); took = time.time() - before
    m = {x["name"]: x for x in c["members"]}
    print("      ", {n: (x["held"], x["fallen"]) for n, x in m.items()}, f"33 waves in {took:.2f}s")
    check(c["wave"] == 35 and m["weak"]["fallen"] and 0 < m["weak"]["held"] < m["away"]["held"] and not m["lead"]["fallen"], "the weakest is out first; who was never online fights too")
    fell = m["weak"]["held"]

    # ---- a new defence counts from the next wave on, not for those before
    server.sql("UPDATE hero_progress SET level = 60, rarity = 5 WHERE player_id = ?", (weak.id,))
    on(60 * 35 + 1); m = {x["name"]: x for x in live(lead)["members"]}
    check(m["weak"]["fallen"] and m["weak"]["held"] == fell, "out is out, also with a stronger team")
    on(60 * 38 + 1)
    lead.post("/world/castle/profile", {"name": "lead", "avatar": "", "tag": "", "power": 8000, "defence": [{"Hero": "Lakshmi", "Equipped": []}]})
    check(server.sql("SELECT wave, held FROM siege JOIN siege_member USING (run_key) WHERE player_id = ?", (lead.id,))[0] == (39, 39), "the waves until then met the old defence")
    on(60 * 39 + 1); c = live(lead)
    check(c["defence"] == ["Lakshmi"] and c["fallen"] and c["held"] == 39, "one hero alone falls at the next wave")

    # ---- the end
    debug(lead, "end")
    s = state(lead)
    check(s["live"] is None and s["days"][0]["over"] and s["held"] == 39 and s["last"] == 39, "it is over")
    held = {r["name"].split(" ")[0]: r["text"] for r in s["board"]["rows"]}
    check(held["lead"] == "39" and int(held["weak"]) == fell and list(held) == ["away", "lead", "weak"], f"the kingdom's board, the furthest first: {held}")
    mails = lead.get("/events/active")["mails"]
    total = sum(int(v) for v in held.values())
    check(len(mails) == 1 and mails[0]["rewards"] == [{"kind": "allianceCoins", "amount": total, "id": ""}] and "fell at wave 40" in mails[0]["body"], f"a Mail with {total} alliance coins: {mails[0]['title']}")
    check(lead.get("/events/active")["mails"] == [], "once")

    # ---- chests
    claim = lambda p, w: p.post(E + "/claim", {"points": w}, ok=False)
    check(claim(lead, 40)[1]["error"] == "Not enough points yet", "wave 40 wasn't held")
    r = claim(lead, 30)
    check(r[0] == 200 and any(x["kind"] == "gems" for x in r[1]["rewards"]) and claim(lead, 30)[1]["error"] == "Already claimed", "the chest of wave 30, once")
    card = next(e for e in lead.get("/events/active")["events"] if e["type"] == "barbarianSiege")
    check(card["claimable"] == 3 and "you held 39" in card["note"], f"its card: {card['note']}")

    # ---- another alliance the same day: the same waves
    top = server.sql("SELECT top_power FROM siege")[0][0]
    debug(foe, "start"); debug(foe, "waves")
    check(server.sql("SELECT DISTINCT top_power FROM siege") == [(top,)] and live(foe)["wave"] >= 10, f"as strong as for the first ({top} at the end)")
    weak.post("/alliance/leave"); server.sql("DELETE FROM alliance_left"); foe_id = foe.get("/alliance")["mine"]["id"]; weak.post("/alliance/join", {"allianceId": foe_id})
    check(state(weak)["note"].startswith("You took part with [AAA]"), "who changes alliances has had their siege")

    # ---- the day ends while nobody looks: the open siege is played out, then ranks and chests are paid
    server.sql("UPDATE siege SET start_utc = ? WHERE state < 3", ((now() - timedelta(minutes=70)).strftime("%Y-%m-%dT%H:%M:%S.%f0Z"),))
    b = time.time(); foe.post("/debug/events", {"action": "nextDay"}); mails = foe.get("/events/active")["mails"]; print(f"       the rest and the prizes in {time.time() - b:.2f}s")
    check([m["title"] for m in mails if "you held" in m["title"]] and any("rank #" in m["title"] for m in mails), f"{[m['title'] for m in mails]}")
    check(any(f"held {held['away']} waves" in m["body"] and "rank #" in m["title"] for m in away.get("/events/active")["mails"]), "a letter for the rank")

    # ---- a full alliance: a hundred members, all sixty waves at once (nobody asked for an hour)
    server.sql("DELETE FROM siege"); server.sql("DELETE FROM siege_member"); server.sql("DELETE FROM alliance_tie")
    aid = away.get("/alliance")["mine"]["id"]
    for table in ("players", "world_player_castle", "hero_owned", "hero_progress", "alliance_member"):
        cols = [c[1] for c in server.sql(f"PRAGMA table_info({table})")]
        key = "id" if table == "players" else "player_id"
        rows = server.sql(f"SELECT {', '.join(cols)} FROM {table} WHERE {key} = ?", (away.id,))
        for n in range(97):
            for row in rows: server.sql(f"INSERT INTO {table} ({', '.join(cols)}) VALUES ({', '.join('?' * len(cols))})", [f"dev-m{n}" if c == key else v for c, v in zip(cols, row)])
    away.post("/debug/events", {"action": "today"})
    debug(lead, "start"); check(live(lead)["standing"] == 99, f"{live(lead)['standing']} members take part")
    b = time.time(); debug(lead, "end"); took = time.time() - b
    fights = server.sql("SELECT SUM(held) FROM siege_member")[0][0]
    check(state(lead)["live"] is None and took < 20, f"{fights} fights and the letters in {took:.1f}s")


run(test, FILE)
