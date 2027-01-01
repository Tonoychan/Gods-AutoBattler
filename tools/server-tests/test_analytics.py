"""Analytics coverage (Docs/Analytics.md): currency, resource and shard changes are logged where the database makes them,
tagged with the request that caused them; /admin/analytics sums each currency's sources and sinks; a category switched
off in the blueprint (gameRules.analytics) stops logging at once.
Run from the repo root:  python -I tools/server-tests/test_analytics.py"""
import datetime, json, os, sys, tempfile, time, urllib.error, urllib.request
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
KEY = "test-admin-key-0123456789abcdef"
os.environ["ADMIN_KEY"] = KEY
from harness import BASE, ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8-sig"))


def save():
    with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
    save.n += 1
    os.utime(FILE, (time.time() + save.n,) * 2)   # a new time stamp even when saved twice in one tick
save.n = 0
save()


def admin(path):
    req = urllib.request.Request(BASE + path, headers={"X-Admin-Key": KEY})
    with urllib.request.urlopen(req, timeout=30) as r: return json.loads(r.read().decode())


def test(server):
    p = Player("counted").setup(heroes=["Hanuman", "Ganesha"])
    p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    server.sql("UPDATE players SET coins = 100000 WHERE id = ?", (p.id,))
    events = lambda kind: [d for (d,) in server.sql("SELECT data FROM player_event WHERE player_id = ? AND kind = ?", (p.id, kind))]

    p.post("/gacha/summon", {"pulls": 10, "coinCost": 2000, "shrineLevel": 1})
    spent = events("spend")
    check(any(d.startswith("coins:-2000") and d.endswith("@/gacha/summon") for d in spent), f"the summon's coins are logged with their source ({spent[:2]})")
    earned = events("earn") + events("unlock")
    check(len(earned) >= 10 and all("@/gacha/summon" in d for d in earned), f"each pull's shards / unlocks too ({len(earned)})")

    p.get("/idle")
    ago = (datetime.datetime.now(datetime.timezone.utc) - datetime.timedelta(hours=3)).isoformat()
    server.sql("UPDATE idle_chest SET since_utc = ? WHERE player_id = ?", (ago, p.id))
    p.post("/idle/claim", {})
    check(any(d.startswith("food:+") and d.endswith("@/idle/claim") for d in events("earn")), "the idle chest's food")

    eco = admin("/admin/analytics?days=1")["economy"]
    row = next((r for r in eco if r["currency"] == "coins" and r["source"] == "/gacha/summon"), None)
    check(row is not None and row["spent"] == 2000, f"/admin/analytics: 2,000 coins spent on /gacha/summon ({row})")
    check(any(e["kind"] == "earn" for e in admin("/admin/analytics")["events"]), "and the events by kind")

    # switch currency off in the admin tool: no more coin events; resources still logged
    data.setdefault("gameRules", {})["analytics"] = {"on": True, "currency": False}
    save()
    time.sleep(2.5)   # the server reloads a changed blueprint file
    before = len(events("spend"))
    p.post("/gacha/summon", {"pulls": 1, "coinCost": 200, "shrineLevel": 1})
    check(len([d for d in events("spend") if d.startswith("coins")]) == len([d for d in events("spend")[:before] if d.startswith("coins")]), "currency off: the coin spend isn't logged")
    check(len(events("earn")) + len(events("unlock")) > len(earned), "shards still are (their own switch)")


run(test, blueprint=FILE)
