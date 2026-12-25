"""Lift Govardhan (Docs/Events.md 1.8): one meter for everybody, each gift by Mail once, a bonus for helpers.
Run from the repo root:  python -I tools/server-tests/test_govardhan.py"""
import json, os, sys, tempfile, time
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda **d: (datetime.now(timezone.utc) + timedelta(**d)).strftime("%Y-%m-%dT%H:%M:%SZ")
entry = {"id": "hill", "type": "liftGovardhan", "name": "Lift Govardhan", "startUtc": z(days=-1), "endUtc": z(days=2),
         "config": {"pointsPerActivePlayer": 100, "goalPlayers": 2, "helperPoints": 60, "weights": {"campaignWin": 10}}}
data["events"]["schedule"] = []
def save():
    with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
    save.n += 1; os.utime(FILE, (time.time() + save.n, time.time() + save.n))
save.n = 0
save()


def test(server):
    a, b = Player("lifter").setup(), Player("sleeper").setup()
    state = lambda p: p.post("/events/govardhan")["state"]
    active = lambda p: p.get("/events/active")
    mails = lambda p: [m["title"] for m in active(p)["mails"]]
    check(a.post("/events/govardhan", ok=False)[0] == 400, "closed while it doesn't run")
    server.sql("INSERT INTO players (id, updated_utc) VALUES ('gone', '2026-01-01T00:00:00.0000000Z')")
    data["events"]["schedule"] = [entry]
    save()
    s = state(a)
    check(s["goal"] == 200 and s["percent"] == 0, "the target: a fixed 2 players x 100 points (not how many played lately)")
    check([t["points"] for t in s["tiers"]] == [25, 50, 75, 100] and s["mine"] == 0, "four tiers, nobody helped yet")
    server.sql("DELETE FROM players WHERE id = 'gone'")
    a.post("/debug/activity", {"kind": "campaignWin", "amount": 4})
    check(state(b)["total"] == 40 and state(a)["mine"] == 40 and state(b)["mine"] == 0, "one meter for everybody, each their own part")
    check(mails(a) == [], "20%: no gift yet")
    a.post("/debug/activity", {"kind": "campaignWin", "amount": 2})
    g0 = b.get("/wallet")["coins"]
    check(mails(b) == ["Lift Govardhan: 25%"] and b.get("/wallet")["coins"] - g0 == 3000, "30%: a gift also for who did nothing")
    check(mails(b) == [], "only once")
    check(sorted(mails(a)) == ["Lift Govardhan: 25%", "Lift Govardhan: helper's bonus"], "who added 60 gets the helper's bonus")
    e = next(e for e in active(a)["events"] if e["type"] == "liftGovardhan")
    check((e["score"], e["goal"], e["note"]) == (60, 200, "The hill is 30% up"), "the card has the meter")
    entry["config"]["pointsPerActivePlayer"] = 9999
    save()
    check(state(a)["goal"] == 200, "the target stays as it was set")
    b.post("/debug/govardhan", {"points": 1000})
    check(state(a)["percent"] == 100 and mails(a) == [f"Lift Govardhan: {p}%" for p in (50, 75, 100)], "a jump gives every tier it passes; the meter stops at 100%")
    data["events"]["schedule"] = []
    save()
    server.sql("UPDATE kingdom_goal SET ends_utc = ?", ((datetime.now(timezone.utc) - timedelta(days=2)).strftime("%Y-%m-%dT%H:%M:%S.0000000Z"),))
    check(len(mails(b)) == 4, "who comes back after the end still gets the rest")
    late = Player("late").setup()
    server.sql("UPDATE kingdom_goal SET ends_utc = '2026-01-01T00:00:00.0000000Z'")
    check(mails(late) == [], "an old run pays nobody")


run(test, FILE)
