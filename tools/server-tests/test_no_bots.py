"""Testers' server (NoBots): no bot castles on the World Map and only real players on the Arena board (Dev keeps the bots)."""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
os.environ["NO_BOTS"] = "true"
from harness import Player, check, run

lineup = lambda heroes: json.dumps({"entries": [{"hero": h, "equipped": ["", ""], "x": i % 2, "y": i // 2} for i, h in enumerate(heroes)]})


def test(server):
    a, b = Player("realone").setup(), Player("realtwo").setup()
    check(server.sql("SELECT COUNT(*) FROM world_map_castle")[0][0] == 0, "no bot castles on the map")
    check(server.sql("SELECT COUNT(*) FROM world_map_site")[0][0] > 0, "the map's beasts and points are there")
    for p in (a, b):
        p.town(server, {"TownHall": 5}, cleared=10)
        p.post("/arena/lineup", {"heroesLoadout": lineup(["Athena", "Durga"])})
    board = a.get("/arena")["board"]
    check(all(r["real"] for r in board) and len(board) == 2, f"the Arena board has only the two real players ({len(board)} rows)")


if __name__ == "__main__":
    run(test)
