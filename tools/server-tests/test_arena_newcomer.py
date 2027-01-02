"""A player who opens the Arena partway through a week isn't attacked for the days before they joined (user 2027-01-02:
"I just completed the Arena tutorial, how am I already 2 losses?"): the days that ended are settled without them.
Run from the repo root:  python -I tools/server-tests/test_arena_newcomer.py"""
import datetime, json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    first = Player("regular").setup(heroes=["Athena", "Zeus"], level=5, rarity=0)
    first.town(server, levels={"TownHall": 4}, cleared=10)
    first.post("/skills/bootstrap", {"Owned": [], "Shards": [], "Levels": []})
    first.get("/arena")   # the week's ladder exists (bots fill it)
    key, season = server.sql("select state_key, json from arena_state where state_key like 'season:%'")[0]
    season = json.loads(season)
    season["simulatedDay"] = (datetime.datetime.utcnow().date() - datetime.timedelta(days=3)).isoformat()
    server.sql("update arena_state set json = ? where state_key = ?", (json.dumps(season), key))

    late = Player("latecomer").setup(heroes=["Hanuman"], level=1, rarity=0)
    late.town(server, levels={"TownHall": 4}, cleared=10)
    late.post("/skills/bootstrap", {"Owned": [], "Shards": [], "Levels": []})
    late.get("/arena")
    log = json.loads(server.sql("select json from arena_state where state_key = ?", ("player:" + late.id,))[0][0]).get("log", [])
    check(not any("defence" in line for line in log), f"a newcomer has no defence fights from before they joined: {log}")
    check(json.loads(server.sql("select json from arena_state where state_key = ?", (key,))[0][0])["simulatedDay"] ==
          (datetime.datetime.utcnow().date() - datetime.timedelta(days=1)).isoformat(), "the past days were still settled (up to yesterday)")


run(test)
