"""Kubera's Market and the coin top-up on the server (Docs/ServerRewards.md step 1): a trade at the Market's rate within
the day's limit, a gem pack, Stone only with the Quarry, and gems for the coins still missing.
Run from the repo root:  python -I tools/server-tests/test_market.py"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    p = Player("trader").setup(heroes=["Hanuman", "Ganesha"])
    p.town(server, levels={"TownHall": 3, "KuberaMarket": 1})
    w = lambda: p.get("/wallet")
    post = lambda path, **b: p.post(path, b)
    server.sql("UPDATE players SET food = 20000, wood = 0, stone = 0, gems = 1000, coins = 100 WHERE id = ?", (p.id,))

    r = post("/town/market-trade", id="food", kind="wood", amount=4000, tzMinutes=0)
    check(r["error"] == "Kubera's Market isn't open", f"the Market opens at Town Hall 4: {r['error']}")
    p.town(server, levels={"TownHall": 4, "KuberaMarket": 1})
    server.sql("UPDATE players SET food = 20000, wood = 0, stone = 0, gems = 1000, coins = 100 WHERE id = ?", (p.id,))

    r = post("/town/market-trade", id="food", kind="wood", amount=4000, tzMinutes=0)
    check(r["error"] is None and r["amount"] == 2000 and w()["food"] == 16000 and w()["wood"] == 2000, f"level I gives 50% back: {r['amount']}")
    r = post("/town/market-trade", id="food", kind="wood", amount=8000, tzMinutes=0)
    check(r["error"] == "That's more than today's limit" and w()["food"] == 16000, "5,000 a day at level I: 2,000 + 4,000 is over")
    check(post("/town/market-trade", id="food", kind="food", amount=100)["error"] == "Pick two different resources", "the same resource")
    check(post("/town/market-trade", id="food", kind="gems", amount=100)["error"] == "Pick two resources", "gems can't be traded for")

    r = post("/town/market-buy", kind="wood", amount=0)
    check(r["error"] is None and r["amount"] == 1000 and w()["gems"] == 990, f"10 gems: 1,000 Wood ({r['amount']}, gems {w()['gems']})")
    check(post("/town/market-buy", kind="stone", amount=0)["error"] is None, "Stone is open with the Quarry (Town Hall 4)")
    check(post("/town/market-buy", kind="wood", amount=7)["error"] == "Unknown pack", "an unknown pack")

    gems = w()["gems"]
    r = post("/town/gems-to-coins", amount=1600)
    check(r["error"] is None and r["amount"] == 1500 and w()["coins"] == 1600 and w()["gems"] == gems - 3, f"1,500 coins missing: 3 gems at 500 each ({r['amount']} coins, {gems - w()['gems']} gems)")
    r = post("/town/gems-to-coins", amount=1801)
    check(r["amount"] == 500 and w()["gems"] == gems - 4, f"201 missing: a whole gem, 500 coins ({r['amount']})")
    check(post("/town/gems-to-coins", amount=1000)["amount"] == 0 and w()["gems"] == gems - 4, "enough coins: no gems taken")


run(test)
