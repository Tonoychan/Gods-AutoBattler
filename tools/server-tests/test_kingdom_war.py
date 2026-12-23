"""Kingdom War (Docs/Events.md 5.4): two kingdoms, six days each scored by an event, the election, the King's fighters, the last battle with substitutes, all seven scores together,
rewards and the blessing. The alliances' Samudra Manthan pauses.
Run from the repo root:  python -I tools/server-tests/test_kingdom_war.py"""
import json, os, sys, tempfile
from datetime import datetime, timedelta, timezone
os.environ["KingdomSize"] = "4"
os.environ["ManthanBots"] = "false"
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
D0 = datetime.now(timezone.utc).replace(hour=0, minute=0, second=0, microsecond=0) + timedelta(days=1)   # the war begins tomorrow: the kingdoms are made older before it
HOUR = min((datetime.now(timezone.utc) + timedelta(minutes=30)).strftime("%H:%M"), "23:58") if datetime.now(timezone.utc).hour < 23 else "23:58"   # still ahead when day 7 comes, whatever the time is
data["events"]["schedule"] = [{"id": "war", "type": "kingdomWar", "name": "Kingdom War", "startUtc": z(D0), "endUtc": z(D0 + timedelta(days=7)), "config": {"minAgeDays": 5, "seats": 2, "substitutes": 1, "slots": [HOUR, "23:59"]}},
    {"id": "churn", "type": "samudraManthan", "name": "Samudra Manthan", "startUtc": z(D0), "endUtc": z(D0 + timedelta(days=4))}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
W = "/events/kingdomWar"
KEY = "war@" + D0.strftime("%Y%m%d%H%M")


def test(server):
    ann, bob, cem, dan = one = [Player(n).setup(tag=t, level=l) for n, t, l in (("ann", "AAA", 60), ("bob", "AAA", 55), ("cem", "CCC", 50), ("dan", "", 45))]
    eva, fay, gil, hal = two = [Player(n).setup(tag=t, level=l) for n, t, l in (("eva", "EEE", 58), ("fay", "EEE", 52), ("gil", "", 48), ("hal", "", 40))]
    ivy = Player("ivy").setup(tag="III")
    for p in one + two: p.town(server, {"TownHall": 5})
    state = lambda p: p.post(W)["state"]
    err = lambda r: r[1].get("error")
    post = lambda p, step, body=None: err(p.post(W + step, body or {}, ok=False))
    active = lambda p: {e["type"]: e for e in p.get("/events/active")["events"] if e["active"]}
    def nextday(): ann.post("/debug/events", {"action": "nextDay"})
    lineup = lambda p: json.dumps([{"Hero": h, "Equipped": []} for h in p.heroes])
    def score(day, p, n, kingdom=""):
        server.sql("INSERT INTO event_score (board_key, owner_id, score, updated_utc) VALUES (?, ?, ?, '2026')", (f"{KEY}#war{day}{kingdom}", p.id, n))
    server.sql("UPDATE kingdom SET opened_utc = ? WHERE number < 3", ((D0 - timedelta(days=9)).strftime("%Y-%m-%dT%H:%M:%S.0000000Z"),))
    check("kingdomWar" not in active(ann) and post(ann, "") == "There is no war now", "nothing before its first day")

    # ---- day 1
    nextday(); a, i = active(ann), active(ivy)
    check("kingdomWar" in a and "powerSurge" in a and "samudraManthan" not in a, "the war is on: its first event runs, the alliances' battle pauses")
    check("kingdomWar" not in i and "samudraManthan" in i and post(ivy, "") == "There is no war now", "a kingdom that is too young sees none of it")
    s = state(ann)
    check((s["kingdom"], s["foe"], s["day"], s["points"], s["foePoints"]) == ("Kingdom 1", "Kingdom 2", 1, 50, 50) and [d["type"] for d in s["days"]] == ["powerSurge", "bossRush", "battleHonors", "barbarianSiege", "asuraInvasion", "dragonFeast"], "Kingdom 1 against Kingdom 2, nothing scored yet")
    for p, n in ((ann, 20), (bob, 10), (eva, 10)): p.post("/activity/report", {"kind": "campaignWin", "amount": n})
    s = state(ann)
    check((s["days"][0]["mine"], s["days"][0]["foe"], s["points"], s["foePoints"]) == (1200, 400, 75, 25), f"1,200 to 400 points share the day's 100: {s['points']} to {s['foePoints']}")
    check((state(eva)["points"], state(eva)["foePoints"]) == (25, 75) and [(r["name"].split(" ")[0], r["score"]) for r in s["best"]["rows"]] == [("ann", 800), ("bob", 400)], "the other side sees it from its own; a board of the kingdom's players")
    r = ann.post(W + "/claim", {"points": 500}, ok=False)
    check(r[0] == 200 and r[1]["rewards"] and post(ann, "/claim", {"points": 500}) == "Already claimed" and post(bob, "/claim", {"points": 500}) == "Not enough points yet", "a chest of the day, once")

    # ---- the election
    aaa, ccc = ann.get("/alliance")["mine"]["id"], cem.get("/alliance")["mine"]["id"]
    check(s["electing"] and s["canVote"] and s["voteCounts"] == 2 and [c["alliance"] for c in s["candidates"]] == ["Team AAA", "Team CCC"], "the leaders of the strongest alliances; a vote counts the active members")
    check(post(bob, "/vote", {"candidate": aaa}) == "Only alliance leaders vote" and post(ann, "/vote", {"candidate": eva.get("/alliance")["mine"]["id"]}) == "That is not a candidate", "leaders only, for their own kingdom")
    check(post(cem, "/vote", {"candidate": ccc}) is None and post(ann, "/vote", {"candidate": aaa}) is None and post(ann, "/vote", {"candidate": ccc}) is None, "a vote can be changed")
    check([c["votes"] for c in state(ann)["candidates"]] == [0, 3], "cem has both alliances behind them")
    check(post(ann, "/pick") == "The King isn't elected yet", "nobody picks before that")

    # ---- day 2: Boss Rush
    nextday()
    check("bossRush" in active(ann) and "powerSurge" not in active(ann), "the next event has its day")
    check(any("Kingdom War" in m["title"] for m in bob.get("/events/active")["mails"]) is False, "bob had too few points for a chest")
    dealt = ann.post("/events/bossRush/fight", {"heroesLoadout": lineup(ann)})["state"]["best"]
    s = state(ann)
    check(s["days"][1]["mine"] == dealt and s["points"] == 175 and s["foePoints"] == 25, f"{dealt} damage against nobody's: all 100")
    ann.post("/activity/report", {"kind": "campaignWin", "amount": 5})
    check(state(ann)["days"][0]["mine"] == 1200, "yesterday's event doesn't count any more")

    # ---- day 3, day 4: the King, the siege
    nextday(); score(2, ann, 100); score(2, eva, 300, "~k2~")
    nextday(); s = state(cem)
    check(s["isKing"] and s["king"]["name"].startswith("cem") and not s["electing"] and any("You are the King" in n["title"] for n in cem.post("/world/tick")["notices"]), "cem is the King")
    check("king" in cem.get("/events/active")["frames"] and "king" not in ann.get("/events/active")["frames"], "with the King's frame")
    check(s["points"] == 75 + 100 + 25 + 50, f"three days and an open one: {s['points']}")
    ann.post("/debug/siege", {"action": "start"}); ann.post("/debug/siege", {"action": "waves"})
    held = server.sql("SELECT SUM(held) FROM siege_member")[0][0]
    check(held > 10 and state(ann)["days"][3]["mine"] == held, f"{held} waves held")

    # ---- the fighters
    for p in (ann, bob, cem, dan, eva, fay): check(post(p, "/sign") is None, f"{p.name} signs up")
    kid = gil; server.sql("UPDATE player_progress SET buildings_json = REPLACE(buildings_json, '\"level\": 5', '\"level\": 4') WHERE player_id = ?", (kid.id,))
    check(post(kid, "/sign") == "Fighters need Town Hall 5", "Town Hall V")
    check(post(ann, "/pick", {"fighters": [ann.id]}) == "Only the King picks" and post(cem, "/pick", {"fighters": [ann.id, bob.id, cem.id]}) == "At most 2 fighters", "the King only, two seats")
    check(post(cem, "/pick", {"fighters": [dan.id], "subs": [bob.id, eva.id]}) is None and {x["name"]: x["pick"] for x in state(cem)["signups"]} == {"ann": 0, "bob": 2, "cem": 0, "dan": 1}, "dan fights, bob is a substitute; nobody of the other kingdom")
    check(any("the King picked you" in n["title"] for n in dan.post("/world/tick")["notices"]) and state(dan)["picked"] == 1 and state(bob)["picked"] == 2, "they are told")
    check(post(cem, "/pick", {"fighters": [dan.id], "subs": [bob.id], "slot": 0}) == "The hour is set on the last day before the battle", "the hour later")
    nextday(); score(4, eva, 50, "~k2~")
    nextday()
    check(state(cem)["setsHour"] and not state(eva)["setsHour"] and post(cem, "/pick", {"fighters": [dan.id], "subs": [bob.id], "slot": 0}) is None and state(eva)["slots"][0]["set"], "who leads after day 5 sets the hour for both")

    # ---- day 7
    nextday(); s, t = state(ann), state(eva)
    check(s["battle"]["id"] == t["battle"]["id"] and s["battle"]["startsUtc"][:16] == (D0 + timedelta(days=6)).strftime("%Y-%m-%dT") + HOUR and s["battle"]["mine"] and state(hal)["battle"]["mine"] is False, "one battle for both kingdoms at the chosen hour")
    team = {p["id"]: p["sub"] for p in json.loads(server.sql("SELECT state_json FROM war_battle")[0][0])["players"]}
    check(team == {dan.id: False, ann.id: False, bob.id: True, eva.id: False, fay.id: False}, "the King's choice, the empty seat filled with the strongest")
    field = lambda p, step, **b: p.post("/events/samudraManthan/field" + step, {"id": s["battle"]["id"], "loadouts": [lineup(p)], **b}, ok=False)
    def at(seconds): server.sql("UPDATE war_battle SET starts_utc = ?", ((datetime.now(timezone.utc) + timedelta(days=7, seconds=-seconds)).strftime("%Y-%m-%dT%H:%M:%S.%f0Z"),))
    at(-600); check("opens 5 minutes before" in err(field(ann, "/enter")), "not yet open")
    at(-60)
    check(field(ann, "/enter")[0] == 200 and field(eva, "/enter")[0] == 200 and "Substitutes get in" in err(field(bob, "/enter")) and err(field(hal, "")) == "You didn't join this battle", "fighters get in, substitutes not yet, others never")
    at(310); r = field(bob, "/enter")
    check(r[0] == 200 and "full" in err(field(dan, "/enter")), "after five minutes bob has the seat dan didn't take")
    f = r[1]["field"]
    check(f["map"] == 140 and [x["name"] for x in f["sides"]] == ["Kingdom 1", "Kingdom 2"], "the larger field, kingdom against kingdom")
    pot = max(f["pots"], key=lambda p: p["value"])
    check(field(ann, "/send", squad=0, target=f"pot:{pot['id']}", heroesLoadout=lineup(ann))[0] == 200, "ann goes for a pot")
    at(400); score_ = field(ann, "")[1]["field"]["score"]; s = state(ann)
    check(score_[0] > 0 and s["battle"]["points"] == 300 and s["points"] == sum(d["points"] for d in s["days"]) + 300, f"{score_} in the battle, live in the war's points")

    # ---- the end
    at(1900); s, t = state(ann), state(eva)
    check(s["over"] and s["won"] and not t["won"] and s["points"] + t["points"] == 900 and s["points"] == t["foePoints"], f"the war is over: {s['points']} to {s['foePoints']}")
    check([w["name"].split(" ")[0] for w in s["week"]][0] == "ann" and s["myPlace"] == 1 and s["myWeek"] >= 40000, f"the best of the week: {[(w['name'], w['score']) for w in s['week']]}")
    r = ann.post(W + "/reward")
    check({x["kind"] for x in r["rewards"]} >= {"gems", "heroShards"} and post(ann, "/reward") == "Already taken" and r["state"]["paid"], "the winners' chest, once")
    check(ann.get("/events/active")["blessing"] == 5 and eva.get("/events/active")["blessing"] == 0, "the blessing is on Kingdom 1 only")
    nextday()
    m = {p.name: [x["title"] for x in p.get("/events/active")["mails"] if "war" in x["title"].lower()] for p in (dan, hal, ivy)}
    check("Kingdom War: we won!" in m["dan"] and "Kingdom War: the war is over" in m["hal"] and m["ivy"] == [], f"everybody else by Mail: {m}")
    check("kingdomWar" not in active(ann) and "king" in cem.get("/events/active")["frames"], "the event is gone, the King stays")
    site = next(x for x in sorted(ann.get("/world/map")["sites"], key=lambda x: -abs(x["x"] - ann.x)) if x["id"].startswith("m"))
    def trip(p, x):
        p.march(x); mm = p.post("/world/tick")["marches"][0]
        return datetime.fromisoformat(mm["arrive"][:23]) - datetime.fromisoformat(mm["start"][:23])
    check(abs(trip(ann, site).total_seconds() - 60 / 1.05) < 0.1, "their marches are 5% faster")


run(test, FILE)
