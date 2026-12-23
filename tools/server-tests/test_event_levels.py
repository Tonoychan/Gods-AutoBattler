"""Events open with the Town Hall (EventLevels.cs, Docs/Events.md): coming soon below their level, refused, nothing counted.
Run from the repo root:  python -I tools/server-tests/test_event_levels.py"""
import json, os, sys, tempfile
from datetime import datetime, timedelta, timezone
os.environ["EVENT_LEVELS"] = "true"
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

NOW = datetime.now(timezone.utc)
at = lambda **d: (NOW + timedelta(**d)).strftime("%Y-%m-%dT%H:%M:%SZ")
NEEDS = {"mythQuiz": 1, "summonFestival": 1, "powerSurge": 2, "liftGovardhan": 2, "divinePath": 2, "mokshaPatam": 2, "kuberasWheel": 2, "bossRush": 3, "tandava": 3, "battleHonors": 3,
         "treasureHunt": 3, "allianceDuel": 3, "asuraInvasion": 3, "tower": 3, "mirrorBrawl": 4, "kurukshetraDraft": 4, "barbarianSiege": 4, "dragonFeast": 5,
         "relicLabyrinth": 5, "samudraManthan": 5, "kingdomKnockout": 5}
ROUTE = {"powerSurge": "power-surge", "liftGovardhan": "govardhan", "mythQuiz": "quiz"}

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
data["events"]["schedule"] = [{"id": t, "type": t, "name": t, "startUtc": at(hours=-1), "endUtc": at(days=2)} for t in NEEDS if t != "tower"]
data["events"]["levels"] = {"dragonFeast": 5}   # built in: 4
json.dump(data, open(FILE, "w", encoding="utf-8"))


def test(server):
    p = Player("levels").setup()
    cards = lambda: {e["type"]: e for e in p.get("/events/active")["events"]}
    for hall in range(1, 6):
        p.town(server, {"TownHall": hall})
        c = cards()
        check(set(NEEDS) <= set(c) and all(c[t]["townHall"] == n for t, n in NEEDS.items() if not (t == "tower" and hall >= n)), f"Town Hall {hall}: every event is listed with its level")
        said = {t: p.post("/events/" + ROUTE.get(t, t), ok=False) for t in NEEDS if t != "treasureHunt"}
        why = lambda t: said[t][0] == 400 and said[t][1].get("error") == f"Opens at Town Hall {NEEDS[t]}"
        check(all(why(t) == (hall < NEEDS[t]) for t in said), f"Town Hall {hall}: the locked ones are refused, the others not " + str([t for t in said if why(t) != (hall < NEEDS[t])]))
        check((p.post("/events/treasureHunt")["state"] is None) == (hall < 3), f"Town Hall {hall}: the map's hunt")
        tick = p.post("/world/tick")
        check((tick.get("dragon") is None) == (hall < 5), f"Town Hall {hall}: the dragon on the map")

    q = Player("counts").setup().town(server, {"TownHall": 1})
    report = lambda: q.post("/activity/report", {"kind": "questDaily", "amount": 1})
    report()
    check(server.sql("select count(*) from event_score where owner_id = ? and board_key not like 'newplayer%'", (q.id,))[0][0] == 0, "nothing counts for a locked event")
    q.get("/events/active")
    check(not server.sql("select 1 from event_mail where player_id = ?", (q.id,)), "and nothing comes by mail")
    q.town(server, {"TownHall": 2}); report()
    check(server.sql("select count(*) from event_score where owner_id = ? and board_key not like 'newplayer%'", (q.id,))[0][0] > 0, "from its level on it does")

    r = Player("builder").setup().town(server, {"TownHall": 1}, building="TownHall", build_secs=-1)
    check(r.post("/events/power-surge", ok=False)[0] == 200, "a Town Hall that is due by now opens it at once")


run(test, FILE)
