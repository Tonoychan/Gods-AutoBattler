"""A scout report shows what a castle raid takes, and winning takes exactly that and sets the castle on fire.
Run from the repo root:  python -I tools/server-tests/test_castle_loot.py"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import STRONG, Player, check, run

KINDS = ["coins", "food", "wood", "stone"]


def test(server):
    a, b = Player("raider").setup(), Player("victim").setup()
    b.town(server, levels={"Storehouse": 1})
    server.sql("UPDATE players SET coins = 100000, food = 110000, wood = 10000, stone = 28000 WHERE id = ?", (b.id,))
    server.sql("UPDATE world_player_castle SET shield_until_utc = NULL, defence_json = '[]', x = ?, y = ? WHERE player_id = ?", (a.x + 1, a.y, b.id))
    purse = lambda p: {k: p.get("/wallet")[k] for k in KINDS}

    want = {"coins": 3000, "food": 5000, "wood": 0, "stone": 1000}   # 3% of coins; 5% above the raid-safe 10,000 / 8,000
    loot = a.post("/world/scout", {"targetId": "u:" + b.id})["loot"]
    check(loot == want, f"the scout sees the loot: {loot}")
    a0, b0 = purse(a), purse(b)
    fight, _ = a.wait_fight(a.march({"id": "u:" + b.id, "x": a.x + 1, "y": a.y}, heroes=STRONG[:1])["id"], "castleFights")
    got = {r["kind"]: r["amount"] for r in fight["rewards"]}
    check(fight["won"] and got == {k: v for k, v in want.items() if v}, f"the raid takes what the scout saw: {got}")
    a1, b1 = purse(a), purse(b)
    check(all(a1[k] - a0[k] == want[k] == b0[k] - b1[k] for k in KINDS), f"it moves from one wallet to the other: {a1} {b1}")
    castle = lambda i: next(c for c in a.get("/world/map")["castles"] if c["id"] == i)
    check(len(json.loads(castle("u:" + b.id)["hitsJson"])) == 1, "the beaten castle burns")

    bot = min((c for c in a.get("/world/map")["castles"] if c["id"].startswith("c")), key=lambda c: c["power"])
    server.sql("UPDATE world_map_castle SET shield_until_utc = NULL, power = 1000, x = ?, y = ? WHERE castle_id = ?", (a.x + 2, a.y, bot["id"]))
    fight, _ = a.wait_fight(a.march({"id": bot["id"], "x": a.x + 2, "y": a.y}, squad=1, heroes=STRONG[1:])["id"], "castleFights")
    got = {r["kind"]: r["amount"] for r in fight["rewards"]}
    want = {"coins": 150, "food": 1500, "wood": 1500, "stone": 1200}
    check(fight["won"] and got == want, f"a bot castle of power 1,000 gives coins and resources: {got}")
    a2 = purse(a)
    check(all(a2[k] - a1[k] == want[k] for k in KINDS), "they reach the wallet")
    check(len(json.loads(castle(bot["id"])["hitsJson"])) == 1, "the bot castle burns")


run(test)
