"""Divine Path (Docs/Events.md 2.5): quests fill it, two rows, one purchase, the rest by Mail when the season ends.
Run from the repo root:  python -I tools/server-tests/test_divine_path.py"""
import json, os, sys, tempfile, time
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda **d: (datetime.now(timezone.utc) + timedelta(**d)).strftime("%Y-%m-%dT%H:%M:%SZ")
season = {"id": "path", "type": "divinePath", "name": "Divine Path", "startUtc": z(days=-1), "endUtc": z(days=20)}
data["events"]["schedule"] = [season, {"id": "hunt", "type": "powerSurge", "name": "Power Surge", "startUtc": z(days=-1), "endUtc": z(days=6),
    "config": {"themes": [{"name": "A", "tab": "A", "items": [{"kind": "campaignWin", "points": 100}]}] * 6, "dailyTiers": [{"points": 100, "rewards": [{"kind": "coins", "amount": 1}]}]}}]
def save():
    with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
    save.n += 1; os.utime(FILE, (time.time() + save.n, time.time() + save.n))
save.n = 0
save()


def test(server):
    a, b = Player("walker").setup(), Player("free").setup()
    state = lambda p: p.post("/events/divinePath")["state"]
    claim = lambda p, level, divine=False, hero=None: p.post("/events/divinePath/claim", {"level": level, "divine": divine, "hero": hero}, ok=False)
    quest = lambda p, kind, n=1: p.post("/activity/report", {"kind": kind, "amount": n})
    s = state(a)
    check((s["level"], s["levels"], s["owned"], len(s["free"]), len(s["divine"])) == (0, 40, False, 40, 40), "40 levels, two rows, nothing owned")
    check(s["divine"][29]["reward"]["kind"] == "heroChoice" and s["divine"][39]["reward"]["kind"] == "frame" and s["price"] == "₹399", "the hero choice at 30, the frame at 40, the price")
    quest(a, "questDaily", 3); quest(a, "questWeekly")
    s = state(a)
    check((s["level"], s["points"]) == (1, 60), "3 daily quests and a weekly one: 160 points")
    quest(a, "questDaily", 50)
    check(state(a)["level"] == 2 and state(a)["points"] == 60, "what the game reports is capped: 8 daily quests a day")
    a.post("/activity/report", {"kind": "campaignWin", "amount": 1})
    a.post("/events/power-surge/claim", {"points": 100})
    check(state(a)["points"] == 85, "an event chest adds 25")
    g0 = a.get("/wallet")["coins"]
    check(claim(a, 1)[0] == 200 and a.get("/wallet")["coins"] - g0 == 2000 and claim(a, 1)[0] == 400 and claim(a, 9)[0] == 400, "a level is claimed once, and not before it")
    check(claim(a, 1, True)[1]["error"] == "Unlock the Divine row first", "the Divine row is locked")
    check(a.post("/events/divinePath/buy")["state"]["owned"] and a.post("/events/divinePath/buy", ok=False)[0] == 400, "one purchase a season")
    st, r = claim(a, 0)
    check(st == 200 and {x["kind"] for x in r["rewards"]} >= {"food", "gems", "heroShards"} and all(x["claimed"] for x in r["state"]["divine"][:2]), "claim all: both rows, the levels made before buying too")
    a.post("/debug/divine-path", {"points": 3000})
    claim(a, 0)
    s = state(a)
    check(s["level"] == 32 and not s["divine"][29]["claimed"], "claim all leaves the hero choice open")
    check(claim(a, 30, True, "Zeus")[0] == 400 and claim(a, 30, True)[0] == 400, "only one of the three")
    st, r = claim(a, 30, True, "Shiva")
    check(st == 200 and r["rewards"] == [{"kind": "hero", "amount": 1, "id": "Shiva"}] and "Shiva" in [h["id"] for h in r["state"]["choice"] if h["owned"]], "the chosen hero is owned")
    a.post("/debug/divine-path", {"points": 1000})
    s = state(a)
    check(s["level"] == 40 and s["extraReady"] == 2, "after level 40 a chest for every 100 points")
    claim(a, 0)
    check(a.get("/events/active")["frames"] == ["golden"] and b.get("/events/active")["frames"] == [], "the golden frame is kept")
    b.post("/debug/divine-path", {"points": 250})
    card = next(e for e in b.get("/events/active")["events"] if e["type"] == "divinePath")
    check((card["note"], card["score"], card["goal"], card["claimable"]) == ("Level 2 of 40", 50, 100, 2), "the card")
    data["events"]["schedule"] = []
    save()
    server.sql("UPDATE event_board SET ends_utc = '2026-01-01T00:00:00.0000000Z'")
    m = [m for m in b.get("/events/active")["mails"] if m["title"].startswith("Divine Path")]
    check(len(m) == 1 and {x["kind"] for x in m[0]["rewards"]} == {"coins", "food"}, "the season ends: what wasn't claimed comes by Mail")
    check(b.post("/events/divinePath", ok=False)[0] == 400, "closed until the next season")
    data["events"]["schedule"] = [{**season, "startUtc": z(hours=-1)}]
    save()
    s = state(a)
    check(s["level"] == 0 and not s["owned"], "a new season starts from nothing, unpaid")


run(test, FILE)
