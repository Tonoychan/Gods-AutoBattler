"""The Town Hall's gems for each feature it unlocks, on the server (Docs/ServerRewards.md step 1): 10 gems once a feature,
only once the Town Hall's level opens it.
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
    check(claim("Arena")[0] == 200 and gems() == before + 10, "Arena opens at Town Hall 3: 10 gems")
    check(claim("Arena")[1].get("error") == "already_claimed" and gems() == before + 10, "once")
    check(claim("Quarry")[1].get("error") == "not_open", "the Quarry needs Town Hall 4")
    check(claim("RankedPvp")[1].get("error") == "not_open", "Ranked PvP needs Town Hall 4 (it used to count as open from 1)")
    check(claim("Gold")[1].get("error") == "invalid_feature", "an id the Town Hall doesn't list")
    check(p.get("/rewards/townhall")["claimed"] == ["Arena"], "the claimed list")


run(test)
