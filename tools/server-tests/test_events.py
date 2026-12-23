"""The event schedule (Docs/Events.md F1): fixed, weekly and monthly events from the blueprint, and the debug switches.
Run from the repo root:  python -I tools/server-tests/test_events.py"""
import json, os, sys, tempfile
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

NOW = datetime.now(timezone.utc)
DAYS = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"]
at = lambda **d: (NOW + timedelta(**d)).strftime("%Y-%m-%dT%H:%M:%SZ")
utc = lambda s: datetime.fromisoformat(s[:19] + "+00:00")
yesterday, tomorrow = NOW - timedelta(days=1), NOW + timedelta(days=1)

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
data["events"]["schedule"] = [
    {"id": "now", "type": "quiz", "name": "Now", "startUtc": at(hours=-1), "endUtc": at(hours=1)},
    {"id": "past", "type": "quiz", "startUtc": at(days=-3), "endUtc": at(days=-1)},
    {"id": "soon", "type": "quiz", "startUtc": at(days=3), "endUtc": at(days=4)},
    {"id": "far", "type": "quiz", "startUtc": at(days=9), "endUtc": at(days=10)},
    {"id": "week", "type": "surge", "repeat": "weekly", "startDay": DAYS[yesterday.weekday()], "startTime": "00:00", "days": 6},
    {"id": "weekend", "type": "surge", "repeat": "weekly", "startDay": DAYS[tomorrow.weekday()], "startTime": "12:30", "days": 1},
    {"id": "allweek", "type": "surge", "repeat": "weekly", "startDay": DAYS[NOW.weekday()], "startTime": "00:00", "days": 7},
    {"id": "month", "type": "kvk", "repeat": "monthly", "startDay": 1, "startTime": "00:00", "days": 28},
    {"id": "badday", "type": "x", "repeat": "weekly", "startDay": "Funday", "days": 1},
    {"id": "backwards", "type": "x", "startUtc": at(days=1), "endUtc": at(days=-1)},
    {"type": "noid"},
    {"id": "odd", "type": "o", "repeat": "weekly", "startDay": "Mon", "days": 7, "weeks": [1, 3]},
    {"id": "even", "type": "e", "repeat": "weekly", "startDay": "Mon", "days": 7, "weeks": [2, 4]},
    {"id": "fourth", "type": "f", "repeat": "weekly", "startDay": "Mon", "days": 7, "weeks": [4]},
    {"id": "season", "type": "s", "repeat": "weekly", "startDay": "Mon", "days": 28, "weeks": [1]},
    {"id": "badweek", "type": "x", "repeat": "weekly", "startDay": "Mon", "days": 7, "weeks": [5]},
]
ROUND = datetime(2026, 12, 28, tzinfo=timezone.utc)   # EventSchedule.Round
json.dump(data, open(FILE, "w", encoding="utf-8"))


def test(server):
    p = Player("events").setup()
    def runs(i): return [e for e in p.get("/events/active")["events"] if e["id"] == i]
    check(len(runs("now")) == 1 and runs("now")[0]["active"] and runs("now")[0]["name"] == "Now", "an event between its dates is on")
    check(not runs("past") and not runs("far"), "one that is over or more than 7 days away isn't listed")
    check(runs("soon") and not runs("soon")[0]["active"], "one in 3 days is listed as coming")
    w = runs("week")
    check(w[0]["active"] and utc(w[0]["startUtc"]).date() == yesterday.date() and utc(w[0]["endUtc"]) - utc(w[0]["startUtc"]) == timedelta(days=6), "a weekly event started yesterday is on for 6 days")
    check(len(w) == 2 and utc(w[1]["startUtc"]) - utc(w[0]["startUtc"]) == timedelta(days=7) and w[0]["key"] != w[1]["key"], "next week's run is listed under another key")
    s = runs("weekend")
    check(len(s) == 1 and not s[0]["active"] and utc(s[0]["startUtc"]).strftime("%H:%M") == "12:30", "a weekly event tomorrow at 12:30 is coming, last week's is gone")
    check([e["active"] for e in runs("allweek")][:1] == [True] and sum(e["active"] for e in runs("allweek")) == 1, "a 7-day weekly event is always on, once")
    m = [e for e in runs("month") if utc(e["startUtc"]).month == NOW.month]
    check(all(e["active"] == (NOW.day <= 28) and utc(e["startUtc"]).day == 1 for e in m) and (m or NOW.day > 28), "a monthly event starts on the 1st")
    check(not runs("badday") and not runs("backwards"), "entries that can't be read are left out, the others still run")

    check(p.post("/debug/event", {"id": "soon", "action": "start", "days": 2}, ok=False)[0] == 200 and runs("soon")[0]["active"], "debug: start it now")
    p.call("POST", "/debug/event", {"id": "soon", "action": "end"}, ok=False)
    check(not runs("soon"), "debug: end it now")
    p.call("POST", "/debug/event", {"id": "soon", "action": "reset"}, ok=False)
    check(runs("soon") and not runs("soon")[0]["active"], "debug: back to the schedule")
    check(p.post("/debug/event", {"id": "nope", "action": "start"}, ok=False)[1]["error"] == "unknown_event", "an unknown event can't be started")

    # the four weeks that go round
    good, seasons, d = True, set(), datetime.now(timezone.utc)
    for k in range(9):
        week = (d + timedelta(days=7 * k) - ROUND).days // 7 % 4 + 1
        on = {e["id"]: e for e in p.get("/events/active")["events"] if e["active"]}
        good &= ("odd" in on, "even" in on, "fourth" in on, "season" in on) == (week in (1, 3), week in (2, 4), week == 4, True)
        seasons.add(on["season"]["key"]); mon = utc(on["season"]["startUtc"])
        good &= mon.weekday() == 0 and (mon - ROUND).days % 28 == 0
        p.post("/debug/events", {"action": "nextWeek"})
    p.post("/debug/events", {"action": "today"})
    check(good and len(seasons) == 3, "nine weeks: 1 and 3, 2 and 4, only 4, and a season of 28 days")
    check(not runs("badweek"), "there is no week 5")


run(test, FILE)
