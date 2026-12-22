"""Alliance Duel (Docs/Events.md 3.4): alliances of like strength are paired, one left over gets a made-up rival, Power Surge's themes give
points, a cap a day each, chests, day wins and the week's result by Mail, one alliance a week, newcomers score from the next day.
Run from the repo root:  python -I tools/server-tests/test_alliance_duel.py"""
import json, os, sys, tempfile
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
now = lambda: datetime.now(timezone.utc)
START = now() - timedelta(hours=1)
data["events"]["schedule"] = [{"id": "duel", "type": "allianceDuel", "name": "Alliance Duel", "startUtc": z(START), "endUtc": z(START + timedelta(days=7))}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)


def test(server):
    weak = Player("weak").setup(tag="WWW", level=5, rarity=0)
    a1, a2 = Player("a1").setup(tag="AAA"), Player("a2").setup(tag="AAA")
    b1, lone = Player("b1").setup(tag="BBB"), Player("lone").setup()
    state = lambda p: p.post("/events/allianceDuel")["state"]
    add = lambda p, n: p.post("/debug/alliance-duel", {"points": n})
    mail = lambda p: [m for m in p.get("/events/active")["mails"] if m["title"].startswith("Alliance Duel")]
    next_day = lambda: a1.post("/debug/events", {"action": "nextDay"})
    old = lambda: server.sql("UPDATE alliance_member SET joined_utc = '2026-01-01T00:00:00.0000000Z'")

    # pairs
    s = state(a1)
    check(s["foe"]["tag"] == "BBB" and state(b1)["foe"]["tag"] == "AAA", "the two strong alliances meet")
    w = state(weak)
    check(server.sql("SELECT foe_id FROM alliance_duel WHERE foe_tag = ?", (w["foe"]["tag"],))[0][0].startswith("bot:") and w["foe"]["name"], f"the one left over gets a made-up rival: {w['foe']['name']}")
    check(state(weak)["foe"] == w["foe"] and len(server.sql("SELECT * FROM alliance_duel")) == 3, "and keeps it")
    check(not state(lone)["inAlliance"] and state(lone)["note"].startswith("Join an alliance"), "no alliance: the screen says so")
    check([d["tab"] for d in s["days"]] == ["Build", "Summon", "Train", "Battle", "Skills", "Map"] and s["items"][0]["kind"] == "build", "Power Surge's six themes")

    # newcomers
    check("count from tomorrow" in s["note"], "who joined today is told")
    add(a1, 100); check(state(a1)["score"] == 0, "and doesn't score yet")
    old()

    # points
    a1.town(server, levels={"TownHall": 5, "Farm": 2})
    server.sql("UPDATE players SET coins = 500000, food = 500000, wood = 500000, stone = 500000 WHERE id = ?", (a1.id,))
    a1.post("/town/upgrade", {"id": "Farm"})
    s = state(a1)
    check(s["score"] == 120 and s["mine"]["score"] == 120, f"a building to level 3 on the building day: {s['score']}")
    a1.post("/activity/report", {"kind": "campaignWin", "amount": 1})
    check(state(a1)["score"] == 120, "another day's activity gives nothing")
    add(a2, 1000); add(b1, 900)
    s = state(b1)
    check(s["mine"]["score"] == 900 and s["foe"]["score"] == 1120, "both sides see both scores")
    add(a2, 9000)
    check(state(a2)["score"] == 5000 and state(a1)["mine"]["score"] == 5120, "at most 5,000 a day each")
    r = a2.post("/events/allianceDuel/claim", {"points": 500})
    check(len(r["rewards"]) == 2 and a2.post("/events/allianceDuel/claim", {"points": 500}, ok=False)[1]["error"] == "Already claimed" and b1.post("/events/allianceDuel/claim", {"points": 1500}, ok=False)[0] == 400, "chests, once, when reached")
    card = next(e for e in a2.get("/events/active")["events"] if e["type"] == "allianceDuel")
    check("Team BBB" in card["note"] and card["claimable"] == 2, f"its card: {card['note']}")

    # one alliance a week
    bbb, aaa = b1.get("/alliance")["mine"]["id"], a1.get("/alliance")["mine"]["id"]
    def move(p, to): p.post("/alliance/leave"); server.sql("DELETE FROM alliance_left WHERE player_id = ?", (p.id,)); p.post("/alliance/join", {"allianceId": to}); old()
    move(a2, bbb); add(a2, 100)
    check("[AAA]" in state(a2)["note"] and state(b1)["mine"]["score"] == 900, "in another alliance their points don't count")

    # the day is over
    next_day()
    m = mail(a2)
    check([x["title"] for x in m] == ["Alliance Duel, Building and research: your chests", "Alliance Duel: day 1 won!"] or {x["title"] for x in m} == {"Alliance Duel, Building and research: your chests", "Alliance Duel: day 1 won!"}, f"unopened chests and the day's win, wherever they are now: {[x['title'] for x in m]}")
    check({r["kind"]: r["amount"] for r in next(x for x in m if "won" in x["title"])["rewards"]} == {"tokens": 20, "coins": 3000}, "20 tokens and 3,000 coins")
    check(not any("won" in x["title"] for x in mail(b1)) and not any("won" in x["title"] for x in mail(a2)), "nothing for the losers, nothing twice")
    s = state(b1)
    check(s["day"] == 1 and s["wins"] == 0 and s["foeWins"] == 1 and s["mine"]["score"] == 0 and s["days"][0]["foe"] == 5120, "a new day, 0 : 1")
    move(a2, aaa)

    # the made-up rival
    foe = [state(weak)["days"][0]["foe"]]
    for d in range(1, 6):
        if d < 4: add(b1, 500)     # days 2-4 for BBB, 5 for AAA, 6 for nobody
        if d == 4: add(a1, 10)
        add(weak, 5000)
        next_day(); foe.append(state(weak)["days"][d]["foe"])
    check(all(100 <= f <= 1000 for f in foe) and len(set(foe)) > 2, f"its days differ and one weak player can beat it: {foe}")

    # the result
    s = state(b1)
    check(s["results"] and s["wins"] == 3 and s["foeWins"] == 2 and s["weekWon"] and not state(a1)["weekWon"], f"the week: {s['wins']} : {s['foeWins']}")
    check(add_refused(a1), "no points on the last day")
    won, lost = [x for x in mail(b1) if "week" in x["title"]], [x for x in mail(a2) if "week" in x["title"]]
    check(len(won) == 1 and "you won the week" in won[0]["title"] and {r["kind"]: r["amount"] for r in won[0]["rewards"]}["tokens"] == 150, f"the winners' letter: {won[0]['body'] if won else None}")
    check(len(lost) == 1 and "week is over" in lost[0]["title"] and {r["kind"]: r["amount"] for r in lost[0]["rewards"]}["tokens"] == 50, "the losers get something too")
    check(mail(lone) == [], "nothing without a part in it")
    check(any("won the week" in x["title"] for x in mail(weak)), "five days against the made-up rival win the week")
    next_day()
    check(b1.post("/events/allianceDuel", ok=False)[0] == 400, "over")


def add_refused(p): return p.post("/debug/alliance-duel", {"points": 5}, ok=False)[0] == 400


run(test, FILE)
