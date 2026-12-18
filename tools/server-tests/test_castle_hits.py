"""A castle's latest hits (it burns for an hour) reach its owner and the other players.
Run from the repo root:  python -I tools/server-tests/test_castle_hits.py"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    a, b = Player("burning").setup(), Player("watcher").setup()
    check(json.loads(a.get("/world/shard")["castle"]["hitsJson"]) == [], "no hits yet")
    hits = ["2026-01-01T10:00:00Z"]
    server.sql("UPDATE world_player_castle SET hits_json = ? WHERE player_id = ?", (json.dumps(hits), a.id))
    check(json.loads(a.get("/world/shard")["castle"]["hitsJson"]) == hits, "the owner sees them")
    seen = next(c for c in b.get("/world/map")["castles"] if c["id"] == "u:" + a.id)
    check(json.loads(seen["hitsJson"]) == hits, "another player sees them")
    check(seen["dousedUtc"] == "", "not put out yet")
    a.post("/world/castle/douse")
    doused = a.get("/world/shard")["castle"]["dousedUtc"]
    seen = next(c for c in b.get("/world/map")["castles"] if c["id"] == "u:" + a.id)
    check(doused > hits[0] and seen["dousedUtc"] == doused, "putting the fire out reaches the owner and another player")
    check(json.loads(seen["hitsJson"]) == hits, "the hits still count toward the teleport")


run(test)
