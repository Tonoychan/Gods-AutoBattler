"""Caravans (Docs/WorldMap.md): nine won raids a day on Coin, Food, Wood and Stone Points together, a lost one is free, beasts have no limit;
each win sends a caravan with 30% more, others raid it, the owner's squad can guard it, and the bots' caravans.
Run from the repo root:  python -I tools/server-tests/test_caravans.py"""
import json, os, sys, tempfile, time
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
os.environ["CaravanBots"] = os.environ.get("CARAVAN_BOTS", "false")   # the server reads it as a setting
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
def save(**rules):
    """The admin saves Live ops > Game rules."""
    data["gameRules"] = rules
    with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
    save.n += 1
    os.utime(FILE, (time.time() + save.n,) * 2)   # a new time stamp even when saved twice in one tick
save.n = 0
save()
SQUAD = ["Shiva", "Durga", "Vishnu", "Isis", "Lakshmi"]
now = lambda: datetime.now(timezone.utc)
iso = lambda t: t.strftime("%Y-%m-%dT%H:%M:%S.%f0Z")
when = lambda s: datetime.fromisoformat(s[:26].rstrip("Z") + "+00:00")


def test(server):
    a, b, weak, ally = Player("a").setup("AAA", SQUAD), Player("b").setup(heroes=SQUAD), Player("weak").setup(heroes=SQUAD, level=1, rarity=0), Player("ally").setup("AAA", SQUAD)
    tick = lambda p: p.post("/world/tick")
    on_map = lambda p: tick(p)["caravans"]
    wallet = lambda p: p.get("/wallet")
    honor = lambda p: p.get("/world/shard")["castle"]["honor"]
    def home(): server.sql("DELETE FROM world_march"); server.sql("DELETE FROM world_hero_down"); server.sql("UPDATE world_map_site SET respawn_until_utc = NULL")
    def send(p, target, ok=True, squad=0, heroes=SQUAD):
        r = p.post("/world/march/start", {"squad": squad, "targetId": target, "townHallLevel": 25, "squadPower": 8000, "heroes": heroes}, ok=ok)
        return r if ok else r[1].get("error")
    def arrive(m): server.sql("UPDATE world_march SET start_utc = ?, arrive_utc = ? WHERE id = ?", (iso(now() - timedelta(seconds=20)), iso(now() - timedelta(seconds=1)), m["id"]))
    def fight(p, target, **kw):
        m = send(p, target, **kw)
        arrive(m)
        return next((f for f in tick(p)["pveFights"] if f["marchId"] == m["id"]), None)

    sites = a.get("/world/map"); sites = sites.get("map", sites)["sites"]
    points = [s for s in sites if s["kind"] == 1]
    weakest = lambda look: min((s for s in points if s.get("look", "") == look), key=lambda s: s["level"])
    food, coin, beast = weakest("food"), weakest(""), min((s for s in sites if s["kind"] == 0), key=lambda s: s["level"])
    strong = max(points, key=lambda s: s["level"])

    # a win and its caravan
    s = on_map(a)
    check(s["used"] == 0 and s["perDay"] == 9 and s["list"] == [], "no raid used of 9, no caravan")
    f = fight(a, food["id"])
    loot = f["rewards"][0]["amount"]
    s = on_map(a)
    v = s["list"][0]
    check(f["won"] and s["used"] == 1 and v["mine"] and v["kind"] == "food" and v["amount"] == round(loot * 0.3), f"a win uses one; a caravan brings {v['amount']} more of {loot}")
    minutes = (when(v["homeUtc"]) - when(v["startUtc"])).total_seconds() / 60
    check(5 <= minutes <= 15 and any("caravan" in x for x in f["lines"]), f"it takes {minutes:.1f} minutes, and the report says so")
    home()
    f = fight(weak, strong["id"])
    check(not f["won"] and on_map(weak)["used"] == 0, "a lost raid uses none and sends no caravan")

    # home
    had = wallet(a)["food"]
    server.sql("UPDATE caravan SET home_utc = ?", (iso(now() - timedelta(seconds=1)),))
    t = tick(a)
    check(len(t["pveFights"]) == 1 and t["pveFights"][0]["rewards"][0]["amount"] == v["amount"] and wallet(a)["food"] == had + v["amount"], "home: it is paid, with a report")
    check(tick(a)["pveFights"] == [] and wallet(a)["food"] == had + v["amount"], "once")

    # raids
    def caravan():
        home(); server.sql("DELETE FROM caravan")
        a.post("/debug/caravan", {"action": "mine"})
        server.sql("UPDATE caravan SET home_utc = ?", (iso(now() + timedelta(minutes=10)),))   # long enough for every squad to meet it
        return on_map(b)["list"][0]
    v = caravan()
    check(not v["mine"] and v["honor"] == 5 and v["guardPower"] == 0, "others see it, unguarded")
    g = send(ally, v["id"])   # an ally's squad guards it (user, 2026-12-24)
    check(when(g["back"]) == when(v["homeUtc"]) and server.sql("SELECT guard_power FROM caravan WHERE id = ?", (v["id"],))[0][0] > 0, "an ally's squad guards it, home with it")
    server.sql("DELETE FROM world_march WHERE id = ?", (g["id"],)); server.sql("UPDATE caravan SET guard_utc = '', guard_power = 0")
    m = send(b, v["id"])
    check(when(m["arrive"]) < when(v["homeUtc"]), "a squad meets it on the way")
    arrive(m)
    had, rank = wallet(b)["food"], honor(b)
    f = tick(b)["pveFights"][0]
    note = tick(a)["notices"]
    check(f["won"] and f["noFight"] and wallet(b)["food"] == had + v["amount"] and honor(b) == rank + 5, "nobody guards it: no fight, all of it, 5 Honor")
    check(any("raided your caravan" in n["title"] and f"{v['amount']:,} food" in n["body"] for n in note) and on_map(a)["list"] == [], "its owner hears of it, and it is gone")
    home()
    check(send(b, v["id"], ok=False) == "caravan_gone", "once")

    # guards
    v = caravan()
    g = send(a, v["id"])
    check(abs((when(g["back"]) - when(server.sql("SELECT home_utc FROM caravan")[0][0])).total_seconds()) < 1, "a guard is home when the caravan is")
    check(on_map(b)["list"][0]["guardPower"] == 0, "nobody else sees a guard that is still on its way")
    check(send(a, v["id"], ok=False, squad=1, heroes=["Athena"]) in ("caravan_guarded", "hero_not_owned"), "one guard only")
    server.sql("UPDATE caravan SET guard_utc = ?", (iso(now() - timedelta(seconds=5)),)); arrive(g)
    tick(a)
    seen = on_map(b)["list"][0]
    check(seen["guardPower"] > 1000 and seen["honor"] == 10 + seen["guardPower"] // 1000, f"then they do: power {seen['guardPower']}, {seen['honor']} Honor")
    f = fight(weak, v["id"])
    check(not f["won"] and not f["noFight"] and len(f["downHeroes"]) == 5 and f["replayId"], "a weak raider loses and rests")
    check(any("tried to raid" in n["title"] and n["replayId"] for n in tick(a)["notices"]) and len(on_map(a)["list"]) == 1, "the owner hears of it, nothing is lost")
    server.sql("UPDATE hero_progress SET level = 1, rarity = 0 WHERE player_id = ?", (a.id,))   # now the guard is the weak one
    rank = honor(b)
    f = fight(b, v["id"])
    check(f["won"] and not f["noFight"] and honor(b) > rank + 9 and f["foes"], "a strong one beats the guard")
    t = tick(a)
    check(any(n["replayId"] and "raided" in n["title"] for n in t["notices"]) and len(a.get("/world/shard")["down"]) == 5, "the guard rests")
    check(not t["marches"] or when(t["marches"][0]["back"]) < now() + timedelta(seconds=62), "and is home soon")
    server.sql("UPDATE hero_progress SET level = 60, rarity = 5 WHERE player_id = ?", (a.id,))

    # the day's limit
    home()
    server.sql("UPDATE activity_day SET amount = 8 WHERE player_id = ? AND kind = 'depotWin'", (a.id,))
    m = send(a, coin["id"])
    others = [p for p in points if p["id"] != coin["id"]]
    server.sql("INSERT INTO hero_owned (player_id, hero_id) VALUES (?, 'Athena')", (a.id,))
    check(send(a, others[0]["id"], ok=False, squad=1, heroes=["Athena"]) == "depot_limit", "a squad on its way counts")
    arrive(m)
    f = tick(a)["pveFights"][0]
    check(f["won"] and f["rewards"][0]["kind"] == "coins" and on_map(a)["used"] == 9, "the ninth, of another kind")
    home()
    check(send(a, others[0]["id"], ok=False) == "depot_limit", "no tenth")
    check(fight(a, beast["id"])["won"], "beasts have no limit")

    # the admin's switches
    home(); server.sql("DELETE FROM caravan")
    save(depots={"limitOn": False}, caravans={"live": False})
    f = fight(a, coin["id"])
    s = on_map(a)
    check(f["won"] and s["perDay"] == 0 and s["used"] == 10 and s["list"] == [], "limit off: a tenth win; caravans off: none sets off")
    home()
    save(depots={"limitOn": True, "raidsPerDay": 11}, caravans={"live": True, "loadPercent": 50, "minMinutes": 2, "maxMinutes": 2})
    f = fight(a, coin["id"])
    s = on_map(a)
    v = s["list"][0]
    check(s["perDay"] == 11 and s["used"] == 11 and v["amount"] == round(f["rewards"][0]["amount"] * 0.5), "other numbers: 11 a day, half the loot")
    check(abs((when(v["homeUtc"]) - when(v["startUtc"])).total_seconds() - 120) < 1, "in 2 minutes")

    # alliance research
    a.post("/wallet/grant", {"kind": "coins", "amount": 90000, "reason": "test"})
    fund = lambda coins: a.post("/alliance/research/fund", {"id": "might", "coins": coins}, ok=False)
    check(fund(25000)[0] >= 400, "25,000 coins are too many for a day")
    save(allianceResearch={"limitOn": False})
    check(fund(25000)[0] == 200, "not without the limit")


def test_bots(server):
    a = Player("a").setup("AAA", SQUAD)
    vs = a.post("/world/tick")["caravans"]["list"]
    check(len(vs) == 4 and all(not v["mine"] and v["amount"] > 0 and v["name"] for v in vs), f"four bots' caravans: {[(v['name'], v['amount'], v['kind'], v['guardPower']) for v in vs]}")
    check([v["id"] for v in a.post("/world/tick")["caravans"]["list"]] == [v["id"] for v in vs], "they stay")
    def raided(guard):
        server.sql("DELETE FROM caravan WHERE player_id <> ''"); server.sql("DELETE FROM world_march")
        a.post("/debug/caravan", {"action": "mine"})
        if guard:
            mine = next(v for v in a.post("/world/tick")["caravans"]["list"] if v["mine"])
            a.post("/world/march/start", {"squad": 0, "targetId": mine["id"], "townHallLevel": 25, "heroes": SQUAD})
            server.sql("UPDATE caravan SET guard_utc = ? WHERE player_id <> ''", (iso(now() - timedelta(seconds=9)),))
        server.sql("UPDATE caravan SET bot_raid_utc = ? WHERE player_id <> ''", (iso(now() - timedelta(seconds=1)),))
        t = a.post("/world/tick")
        return t["notices"], [v for v in t["caravans"]["list"] if v["mine"]]
    notes, left = raided(False)
    check(any("raided your caravan" in n["title"] for n in notes) and left == [], "a bot takes one without a guard")
    notes, left = raided(True)
    check(len([n for n in notes if n["replayId"]]) == 1 and len(left) == (1 if "tried" in notes[0]["title"] else 0), f"a guard fights for it: {notes[0]['title']}")


run(test_bots if os.environ["CaravanBots"] == "true" else test, FILE)
