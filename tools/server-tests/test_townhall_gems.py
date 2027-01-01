"""The Town Hall's gems for each feature it unlocks, on the server (Docs/ServerRewards.md step 1): 10 gems once a feature,
only once the Town Hall's level (or, for some, the campaign stage) opens it.
Run from the repo root:  python -I tools/server-tests/test_townhall_gems.py"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    p = Player("mayor").setup(heroes=["Hanuman", "Ganesha"])
    p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    p.town(server, levels={"TownHall": 3})
    gems = lambda: p.get("/wallet")["gems"]
    claim = lambda f: p.post("/rewards/townhall", {"id": f}, ok=False)
    before = gems()
    check(claim("Arena")[1].get("error") == "not_open", "the Arena opens at stage 1-10, not the Town Hall (RetentionPlan 5a)")
    check(claim("Research")[0] == 200 and gems() == before + 10, "Research opens at Town Hall 3: 10 gems")
    check(claim("Research")[1].get("error") == "already_claimed" and gems() == before + 10, "once")
    check(claim("Quarry")[1].get("error") == "not_open", "the Quarry needs Town Hall 4")
    check(claim("RankedPvp")[1].get("error") == "not_open", "Ranked PvP needs Town Hall 4 (it used to count as open from 1)")
    check(claim("Gold")[1].get("error") == "invalid_feature", "an id the Town Hall doesn't list")
    check(p.get("/rewards/townhall")["claimed"] == ["Research"], "the claimed list")

    # stage gates: 10 levels cleared open the Arena, the World Map needs 11 (2-1)
    c = Player("climber").setup(heroes=["Hanuman", "Ganesha"])
    c.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    c.post("/progress/bootstrap", {"highestCleared": 9, "selectedLevel": 0, "stars": '{"levels":[],"chests":[]}', "buildings": "{}", "research": "{}",
                                   "quests": "{}", "profile": "{}"})
    cc = lambda f: c.post("/rewards/townhall", {"id": f}, ok=False)
    check(cc("Arena")[0] == 200, "stage 1-10 cleared: the Arena opens at Town Hall 1")
    check(cc("DailyQuests")[0] == 200, "and Daily Quests (1-5)")
    check(cc("WorldMap")[1].get("error") == "not_open", "the World Map waits for 2-1")
    check(cc("Events")[1].get("error") == "not_open", "Events wait for 2-5")


run(test)
