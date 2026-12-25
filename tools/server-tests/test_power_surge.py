"""Activity counting, event boards and Power Surge (Docs/Events.md 1.3, 1.4, 1.6).
Run from the repo root:  python -I tools/server-tests/test_power_surge.py"""
import json, os, sys, tempfile, time
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))


def on_day(day, config=None):
    """Power Surge started `day` days (and an hour) ago."""
    start = datetime.now(timezone.utc) - timedelta(days=day, hours=1)
    z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
    data["events"]["schedule"] = [{"id": f"surge{day}", "type": "powerSurge", "name": "Power Surge", "startUtc": z(start), "endUtc": z(start + timedelta(days=7)), "config": config or {}}]
    with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
    t = time.time() + on_day.n; on_day.n += 1
    os.utime(FILE, (t, t))
on_day.n = 0
on_day(1)

state = lambda p: p.post("/events/power-surge")["state"]
points = lambda p: state(p)["today"]["score"]


def test(server):
    a, b = Player("surge").setup(), Player("rival").setup()
    for p in (a, b):
        p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
        p.town(server, levels={"TownHall": 5, "Farm": 2, "Academy": 1})
        server.sql("UPDATE players SET coins = 500000, gems = 1000, food = 500000, wood = 500000, stone = 500000 WHERE id = ?", (p.id,))

    s = state(a)
    check(s["day"] == 1 and s["days"][1]["tab"] == "Summon" and len(s["days"]) == 6 and len(s["tiers"]) == 5, "day 2 is summons and heroes; six themes, five chests")
    r = a.post("/gacha/summon", {"pulls": 10, "coinCost": 2000, "shrineLevel": 1})
    check("results" in r and points(a) == 500, f"ten summons give 500 points: {points(a)}")
    a.post("/town/upgrade", {"id": "Farm"})
    check(points(a) == 500, "a building doesn't score on the summon day")
    before = points(b)
    server.sql("UPDATE hero_progress SET level = 1, xp = 0, rarity = 0 WHERE player_id = ? AND hero_id = 'Athena'", (b.id,))
    b.post("/heroes/add-xp", {"heroId": "Athena", "amount": 130})   # 50 + 75: two levels
    lv = server.sql("SELECT level FROM hero_progress WHERE player_id = ? AND hero_id = 'Athena'", (b.id,))[0][0]
    check(lv == 3 and points(b) - before == 40, f"two hero levels give 40: level {lv}, {points(b) - before}")

    w0 = a.get("/wallet")
    check(a.post("/events/power-surge/claim", {"points": 1000}, ok=False)[1]["error"] == "Not enough points yet", "a chest above the points stays shut")
    got = a.post("/events/power-surge/claim", {"points": 200})
    check({x["kind"]: x["amount"] for x in got["rewards"]} == {"tokens": 10, "coins": 1000} and a.get("/wallet")["coins"] - w0["coins"] == 1000, "the 200 chest pays 1,000 coins")
    check(a.post("/events/power-surge/claim", {"points": 200}, ok=False)[1]["error"] == "Already claimed" and got["state"]["tiers"][0]["claimed"], "only once")
    check(a.post("/events/power-surge/claim", {"points": 333}, ok=False)[0] == 400, "a made-up chest is refused")
    card = next(e for e in a.get("/events/active")["events"] if e["type"] == "powerSurge")
    check((card["note"], card["score"], card["goal"], card["claimable"]) == ("Today: Summons and heroes", 500, 1000, 1), f"the card: {card['note']}, {card['score']}/{card['goal']}, {card['claimable']} to claim")
    t = state(b)["today"]
    check([x["rank"] for x in t["rows"]] == [1, 2] and t["rows"][0]["name"] == "surge" and t["rank"] == 2 and t["rows"][1]["me"], "the board: surge first, rival second")

    # the day ends: unopened chests and ranks by letter, once
    server.sql("UPDATE event_board SET ends_utc = ? WHERE board_key LIKE '%#d1'", ("2026-01-01T00:00:00.0000000Z",))
    w0 = a.get("/wallet")
    mail = a.get("/events/active")["mails"]
    w1 = a.get("/wallet")
    pay = {x["kind"]: x["amount"] for x in mail[0]["rewards"]}
    check(len(mail) == 1 and "rank #1" in mail[0]["title"] and pay == {"tokens": 120, "coins": 12000, "food": 2000, "gems": 100}, f"rank 1 plus the unopened 500 chest: {mail[0]['title']} {pay}")
    check(w1["coins"] - w0["coins"] == 12000 and w1["gems"] - w0["gems"] == 100 and w1["food"] - w0["food"] == 2000, "it is in the wallet")
    check(a.get("/events/active")["mails"] == [], "the letter comes once")
    mb = b.get("/events/active")["mails"]
    check(len(mb) == 1 and "rank #2" in mb[0]["title"], "the rival gets rank 2")
    server.sql("UPDATE event_board SET settled = 0")
    w0 = a.get("/wallet"); again = a.get("/events/active")["mails"]
    check(again == [] and a.get("/wallet")["coins"] == w0["coins"], "settling twice pays nothing twice")

    # each action on its own day
    def day(n, what, do, want, who=a):
        on_day(n)
        had = points(who); do(); now = points(who)
        check(now - had == want, f"day {n + 1}, {what}: +{now - had} (want {want})")
    server.sql("UPDATE players SET food = 900000, wood = 900000, stone = 900000 WHERE id = ?", (a.id,))
    a.post("/town/speedup", {"kind": "build", "id": "Farm"})   # frees the one builder
    day(0, "Lumber Mill to II (40 x 2)", lambda: a.post("/town/upgrade", {"id": "LumberMill"}), 80)
    day(0, "research, tier 1 (60 x 1)", lambda: a.post("/research/start", {"id": "vitality.1"}), 60)
    day(2, "8 hours of training", lambda: a.post("/debug/activity", {"kind": "trainHours", "amount": 8}), 320)
    day(2, "training told by the game counts nothing (the server counts its own Gurukul)", lambda: a.post("/activity/report", {"kind": "trainHours", "amount": 1000000}, ok=False), 0)
    day(2, "a summon on the training day", lambda: a.post("/gacha/summon", {"pulls": 1, "coinCost": 200, "shrineLevel": 1}), 0)
    day(3, "a campaign win", lambda: a.post("/debug/activity", {"kind": "campaignWin", "amount": 1}), 40)
    check(a.post("/activity/report", {"kind": "castleWin", "amount": 5}, ok=False)[1]["error"] == "unknown_kind", "the game can't report what the server counts itself")
    server.sql("INSERT INTO skill_shards (player_id, skill_id, count) VALUES (?, '02_Cleave', 500) ON CONFLICT (player_id, skill_id) DO UPDATE SET count = 500", (a.id,))
    day(4, "a skill upgrade", lambda: a.post("/skills/upgrade", {"skillId": "02_Cleave"}), 100)

    on_day(5)
    spot = next(c for c in a.get("/world/map")["castles"] if c["id"].startswith("c"))
    server.sql("UPDATE world_map_castle SET shield_until_utc = NULL, power = 300, x = ?, y = ? WHERE castle_id = ?", (a.x + 1, a.y, spot["id"]))
    had = points(a)
    f, _ = a.wait_fight(a.march({"id": spot["id"], "x": a.x + 1, "y": a.y})["id"], "castleFights")
    check(f["won"] and points(a) - had == 150, f"day 6, a castle beaten: +{points(a) - had}")
    server.sql("UPDATE world_player_castle SET shield_until_utc = NULL, x = ?, y = ? WHERE player_id = ?", (a.x + 2, a.y, a.id))
    on_day(6)
    s = state(a)
    check(s["results"] and a.post("/events/power-surge/claim", {"points": 200}, ok=False)[1]["error"] == "Today only shows the results", "day 7 only shows the results")

    on_day(1, {"themes": [{"name": "X", "tab": "X", "items": []}, {"name": "Cheap", "tab": "C", "items": [{"kind": "summon", "points": 7}]}], "dailyTiers": [{"points": 5, "rewards": [{"kind": "gems", "amount": 3}]}]})
    had = points(b); b.post("/gacha/summon", {"pulls": 1, "coinCost": 200, "shrineLevel": 1})
    s = state(b)
    check(points(b) - had == 7 and [x["points"] for x in s["tiers"]] == [5] and len(s["dailyRanks"]) == 4, "the blueprint's own numbers count; parts it leaves out are the built-in ones")
    check(b.post("/debug/event-points", {"points": 100}, ok=False)[0] == 200 and points(b) - had == 107, "debug: add points")
    data["events"]["schedule"] = []
    with open(FILE, "w", encoding="utf-8") as fh: json.dump(data, fh)
    os.utime(FILE, (time.time() + 99, time.time() + 99))
    check(b.post("/events/power-surge", ok=False)[0] == 400 and "results" in b.post("/gacha/summon", {"pulls": 1, "coinCost": 200, "shrineLevel": 1}), "no event: summons still work, nothing is counted")


run(test, FILE)
