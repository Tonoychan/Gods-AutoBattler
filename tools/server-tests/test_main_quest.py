"""The main quest line (Docs/RetentionPlan.md 5b): one goal at a time, in order; a goal pays once it's reached; account
states (campaign) and counted actions (summons, all account long) both move it.
Run from the repo root:  python -I tools/server-tests/test_main_quest.py"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    p = Player("quester").setup(heroes=["Hanuman", "Ganesha"], level=1, rarity=0)
    p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    p.town(server)
    server.sql("UPDATE players SET coins = 100000 WHERE id = ?", (p.id,))
    state = lambda: p.post("/quests/main")
    claim = lambda i: p.post("/quests/main/claim", {"index": i}, ok=False)
    coins = lambda: p.get("/wallet")["coins"]

    s = state()
    check(s["index"] == 0 and s["total"] == 30 and s["kind"] == "campaign" and s["goal"] == 2, "30 goals, the first: clear campaign 1-2")
    check(s["progress"] == 1 and not s["ready"], "town() cleared 1-1: halfway")
    check(claim(0)[1].get("error") == "Not finished yet", "not paid before it's reached")

    server.sql("UPDATE player_progress SET highest_cleared = 1 WHERE player_id = ?", (p.id,))
    check(state()["ready"], "1-2 cleared: ready")
    check(claim(1)[1].get("error") == "That goal has changed", "only the current goal")
    before = coins()
    r = claim(0)
    check(r[0] == 200 and coins() == before + 500 and r[1]["rewards"][0]["kind"] == "coins", "the claim pays 500 coins")
    check(claim(0)[1].get("error") == "That goal has changed", "once")
    s = r[1]["state"]
    check(s["index"] == 1 and s["kind"] == "summon" and s["progress"] == 0, "the next goal: summon 3 times, from 0")

    p.post("/gacha/summon", {"pulls": 1, "coinCost": 200, "shrineLevel": 1})
    check(state()["progress"] == 1, "a summon counts")
    p.post("/gacha/summon", {"pulls": 10, "coinCost": 2000, "shrineLevel": 1})
    check(state()["progress"] == 3 and state()["ready"], "capped at the goal, ready")
    check(claim(1)[0] == 200 and state()["index"] == 2, "claimed, on to goal 3")


run(test)
