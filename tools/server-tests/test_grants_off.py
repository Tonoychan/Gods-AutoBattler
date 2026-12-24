"""Step 6 of Docs/ServerRewards.md: outside Development the server answers no grant (the game can't give itself
anything); what the server pays itself goes on. Run from the repo root:  python -I tools/server-tests/test_grants_off.py"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
os.environ["Rewards__Grants"] = "false"   # as on a hosted (Production) server
from harness import Player, check, run


def test(server):
    p = Player("honest").setup(heroes=["Hanuman", "Ganesha"], level=1, rarity=0)
    p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    before = p.get("/wallet")
    for path, body in [("/wallet/grant", {"kind": "gems", "amount": 999, "reason": "gems"}),
                       ("/heroes/grant", {"heroId": "Zeus"}), ("/heroes/grant-shards", {"heroId": "Hanuman", "count": 99}),
                       ("/heroes/add-xp", {"heroId": "Hanuman", "amount": 99999}),
                       ("/skills/grant", {"skillId": "30_MeteorFall"}), ("/skills/grant-shards", {"skillId": "02_Cleave", "count": 99})]:
        status, r = p.post(path, body, ok=False)
        check(status == 400 and r.get("error") == "grants_off", f"{path} refused")
    after = p.get("/wallet")
    check(after["gems"] == before["gems"] and "Zeus" not in p.get("/heroes")["owned"], "nothing was given")

    # what the server decides still pays
    check(p.post("/store/gift", {"tzMinutes": 0}, ok=False)[0] == 200 and p.get("/wallet")["coins"] == after["coins"] + 500, "the daily gift pays")
    check(p.post("/wallet/spend", {"kind": "coins", "amount": 100, "reason": "test"}, ok=False)[0] == 200, "spending still works")


run(test)
