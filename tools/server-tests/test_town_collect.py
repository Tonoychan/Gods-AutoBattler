"""Producers collected on the server (Docs/ServerRewards.md step 1): what a Coin Mine / Farm / Quarry made since its last
collect, at the game's rates (research included), capped by its store; nothing twice; a level-up keeps what was made.
Run from the repo root:  python -I tools/server-tests/test_town_collect.py"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run, ticks

HOUR = 3600 * 10**7
span = lambda level, a, b: round(a + (b - a) * (max(1, level) - 1) / 24)


def test(server):
    p = Player("miner").setup(heroes=["Hanuman", "Ganesha"])
    p.town(server, levels={"TownHall": 10, "CoinMine": 1, "Farm": 5, "Quarry": 3, "Storehouse": 1}, ruined=["LumberMill"], researched=[("harvest.1", 2), ("harvest.2", 1)])
    def ago(**hours):
        b = json.loads(server.sql("select buildings_json from player_progress where player_id = ?", (p.id,))[0][0])
        for e in b["entries"]:
            if e["id"] in hours: e["since"], e["banked"] = ticks() - int(hours[e["id"]] * HOUR), 0
        server.sql("update player_progress set buildings_json = ? where player_id = ?", (json.dumps(b), p.id))
    collect = lambda bid: p.post("/town/collect", {"id": bid})
    wallet = lambda: p.get("/wallet")

    ago(CoinMine=2)
    before = wallet()["coins"]
    r = collect("CoinMine")
    check(r["error"] is None and abs(r["amount"] - 240) <= 1 and wallet()["coins"] == before + r["amount"], f"2 hours of a level I Coin Mine: 120 an hour -> {r['amount']}")
    check(collect("CoinMine")["amount"] == 0, "nothing twice")

    ago(CoinMine=100)
    check(collect("CoinMine")["amount"] == 120 * 12, "a full store holds 12 hours (Storehouse I)")

    ago(Farm=1)
    rate = round(span(5, 300, 10000) * 1.03)   # Harvest research: 1% a level, 2 + 1 levels
    food = wallet()["food"]
    r = collect("Farm")
    check(abs(r["amount"] - rate) <= 1 and r["kind"] == "food" and wallet()["food"] == food + r["amount"], f"an hour of a level V Farm with 3 Harvest levels: {rate} -> {r['amount']}")

    check(collect("LumberMill")["error"] == "Rebuild it first" and collect("TownHall")["error"] == "Not a producer", "a ruin and a non-producer pay nothing")

    # a level-up banks what was made at the old rate
    ago(Quarry=2)
    b = json.loads(server.sql("select buildings_json from player_progress where player_id = ?", (p.id,))[0][0])
    q = next(e for e in b["entries"] if e["id"] == "Quarry")
    q["buildStarts"], q["buildEnds"] = ticks() - 2 * HOUR, ticks() - 1
    server.sql("update player_progress set buildings_json = ? where player_id = ?", (json.dumps(b), p.id))
    r = collect("Quarry")
    check(abs(r["amount"] - 2 * span(3, 200, 8000)) <= 2, f"2 hours at level III kept through the upgrade to IV: {2 * span(3, 200, 8000)} -> {r['amount']}")


run(test)
