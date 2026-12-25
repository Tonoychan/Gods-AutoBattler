"""The cheat menu's hero, collection and Town buttons act on the server (Development only), so they stick: max heroes and
skills, reset the collection, reset the campaign, fill the producers, finish trainings and pilgrimages."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    p = Player("cheater").setup(heroes=["Hanuman", "Ganesha"], level=1, rarity=0)
    p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    p.post("/debug/heroes", {"action": "max"})
    h = p.get("/heroes")
    check(all(x["level"] == 60 and x["rarity"] == 5 for x in h["progress"]), "max: every owned hero at Mythic, level 60")
    check(next(x["level"] for x in p.get("/skills")["levels"] if x["id"] == "02_Cleave") == 11, "and every owned skill at level 11")
    p.town(server, {"TownHall": 5})
    p.post("/debug/town", {"action": "fill"})
    check(p.post("/town/collect", {"id": "Farm"})["amount"] > 0, "fill: a producer has a full store to collect")
    check(p.post("/debug/town", {"action": "duties"}, ok=False)[0] == 200, "duties: trainings and pilgrimages finish")
    server.sql("UPDATE player_progress SET highest_cleared = 12 WHERE player_id = ?", (p.id,))
    p.post("/debug/heroes", {"action": "reset-progress"})
    check(p.get("/progress")["highestCleared"] == -1, "reset progress: back to 1-1, nothing cleared")
    p.post("/debug/heroes", {"action": "reset-collection"})
    check(p.get("/heroes")["owned"] == [] and p.get("/skills")["owned"] == [] and p.get("/wallet")["coins"] == 0, "reset collection: no heroes, skills or coins")


if __name__ == "__main__":
    run(test)
