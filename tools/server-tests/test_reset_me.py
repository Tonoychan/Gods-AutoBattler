"""Development "Reset all game data": /debug/reset-me forgets the player on the server (alliance, castle, heroes),
and the alliance passes to the next member."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    lead = Player("resetlead").setup(tag="RST")
    mate = Player("resetmate").setup(tag="RST")
    check(lead.get("/alliance").get("mine") is not None, "leader is in the alliance")
    lead.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    check(lead.post("/rewards/tutorial", {"gift": "start_coins"}, ok=False)[0] == 200, "the tutorial's start coins once")
    lead.post("/store/gift", {"tzMinutes": 0}, ok=False)
    lead.post("/debug/reset-me")
    check(lead.get("/alliance").get("mine") is None, "after reset: in no alliance")
    check(server.sql("SELECT COUNT(*) FROM hero_owned WHERE player_id = ?", (lead.id,))[0][0] == 0, "after reset: no heroes on the server")
    check(server.sql("SELECT COUNT(*) FROM world_player_castle WHERE x >= 0 AND player_id = ?", (lead.id,))[0][0] == 0, "after reset: no castle on the map")
    left = sum(server.sql(f"SELECT COUNT(*) FROM {t} WHERE player_id = ?", (lead.id,))[0][0] for t in ("reward_claim", "quest_count", "store_state"))
    check(left == 0, "after reset: no claimed rewards, quest counts or Store state (a new tutorial pays again)")
    lead.setup(); lead.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    check(lead.post("/rewards/tutorial", {"gift": "start_coins"}, ok=False)[0] == 200, "the start coins pay again after the reset")
    mine = mate.get("/alliance")["mine"]
    check(mine is not None and len(mine["members"]) == 1, "the alliance lives on with the other member")
    check(next(m for m in mine["members"] if m["id"] == mate.id)["rank"] == 2, "and they lead it now")


if __name__ == "__main__":
    run(test)
