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

    # the milestone gifts (RetentionPlan 5c), skipping ahead to each goal
    def skip_to(i):
        for k in range(i): server.sql("INSERT OR IGNORE INTO event_claim (board_key, owner_id, claim) VALUES ('mainquest', ?, ?)", (p.id, f"goal:{k}"))
    owned = lambda: set(p.get("/heroes")["owned"])
    skip_to(14)
    server.sql("UPDATE player_progress SET highest_cleared = 9 WHERE player_id = ?", (p.id,))
    had = owned()
    r = claim(14)
    new = [x for x in r[1]["rewards"] if x["kind"] == "hero"]
    check(r[0] == 200 and len(new) == 1 and new[0]["id"] not in had and new[0]["id"] in owned(), f"stage 1-10: a hero they didn't have ({new})")

    skip_to(21)
    server.sql("UPDATE hero_progress SET level = 10 WHERE player_id = ? AND hero_id = 'Hanuman'", (p.id,))
    r = claim(21)
    check(r[0] == 200 and r[1]["rewards"] == [{"kind": "heroShards", "amount": 25, "id": "Hanuman"}], f"hero level 10: 25 shards for the best hero ({r[1].get('rewards')})")

    skip_to(23)
    server.sql("UPDATE player_progress SET highest_cleared = 17 WHERE player_id = ?", (p.id,))
    r = claim(23)
    check(r[0] == 200 and len(r[1]["rewards"]) == 10 and all(x["kind"] in ("hero", "heroShards", "skill", "skillShards") for x in r[1]["rewards"]), "stage 2-8: a free 10-summon, each pull listed")

    # finish now for gems (user 2027-01-02): the price by what's left, paid once, the goal's rewards given
    st = state()
    check(not st["ready"] and st["skipGems"] >= 5, f"an unfinished goal has a gem price: {st.get('skipGems')}")
    server.sql("UPDATE players SET gems = 0 WHERE id = ?", (p.id,))
    check(p.post("/quests/main/skip", {"index": st["index"]}, ok=False)[1].get("error") == "Not enough gems", "no gems: refused")
    server.sql("UPDATE players SET gems = 500 WHERE id = ?", (p.id,))
    r = p.post("/quests/main/skip", {"index": st["index"]}, ok=False)
    check(r[0] == 200 and p.get("/wallet")["gems"] == 500 - st["skipGems"] + sum(x["amount"] for x in r[1]["rewards"] if x["kind"] == "gems") and state()["index"] == st["index"] + 1,
          f"skipped for {st['skipGems']} gems: paid, on to the next goal")
    check(p.post("/quests/main/skip", {"index": st["index"]}, ok=False)[1].get("error") == "That goal has changed", "the same goal can't be skipped twice")


run(test)
