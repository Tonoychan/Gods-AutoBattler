"""Daily, weekly and story quests on the server (Docs/ServerRewards.md step 4): the server counts what it saw (a campaign
fight, a collect, coins spent), a finished quest is claimed once for its points, a chest opens once at its points and
pays its blueprint rewards, a story quest pays its coins once the level is cleared, six claims at once pay once.
Run from the repo root:  python -I tools/server-tests/test_quests.py"""
import json, os, sys, threading
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run, ticks

bp = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8-sig"))
catalog = {r["id"]: r for r in bp["rewardCatalog"]}
quests = {q["id"]: q for q in bp["questCatalog"]}
levels = json.load(open(os.path.join(ROOT, "server", "campaign-levels.json"), encoding="utf-8-sig"))["levels"]
TEAM = ["Athena", "Durga", "Ganesha", "Zeus", "Brahma"]
loadout = json.dumps({"entries": [{"hero": h, "equipped": ["", ""], "x": i % 2, "y": i // 2} for i, h in enumerate(TEAM)]})
HOUR = 3600 * 10**7


def test(server):
    p = Player("quester").setup(heroes=TEAM)
    p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    p.town(server, levels={"TownHall": 5, "CoinMine": 1})
    server.sql("update player_progress set highest_cleared = -1 where player_id = ?", (p.id,))
    state = lambda: p.get("/quests?tzMinutes=0")["state"]
    count = lambda tab, kind: next((c["count"] for c in state()[tab]["progress"] if c["id"] == kind), 0)
    claim = lambda tab, qid: p.post("/quests/claim", {"tab": tab, "id": qid, "tzMinutes": 0}, ok=False)
    chest = lambda tab, i: p.post("/quests/chest", {"tab": tab, "index": i, "tzMinutes": 0}, ok=False)
    coins = lambda: p.get("/wallet")["coins"]

    s = state()
    check(s["daily"]["progress"] == [] and s["daily"]["claimed"] == [] and s["daily"]["resetsAt"] > ticks() - 15 * HOUR, "a fresh day: nothing counted, the reset ahead")
    check(s["weekly"]["resetsAt"] >= s["daily"]["resetsAt"], "the week ends no sooner than the day")

    # what the server saw counts, for both tabs
    status, r = p.post("/campaign/fight", {"level": 0, "heroesLoadout": loadout}, ok=False)
    won = status == 200 and r["fight"]["won"]
    check(won and count("daily", "battle") == 1 and count("daily", "win") == 1 and count("weekly", "win") == 1, "a won campaign fight counts a battle and a win, daily and weekly")
    b = json.loads(server.sql("select buildings_json from player_progress where player_id = ?", (p.id,))[0][0])
    for e in b["entries"]:
        if e["id"] == "CoinMine": e["since"], e["banked"] = ticks() - HOUR, 0
    server.sql("update player_progress set buildings_json = ? where player_id = ?", (json.dumps(b), p.id))
    p.post("/town/collect", {"id": "CoinMine"})
    check(count("daily", "mine") == 1, "a collect counts")
    p.post("/wallet/grant", {"kind": "coins", "amount": 5000, "reason": "test"})
    p.post("/wallet/spend", {"kind": "coins", "amount": 2000, "reason": "test"})
    check(count("daily", "spend") == 2000, "coins spent count by the coin")

    # claims
    check(claim("daily", "d_win")[1].get("error") == "not_done", "a quest not finished is refused")
    check(claim("daily", "nope")[1].get("error") == "invalid_quest", "an unknown quest is refused")
    check(chest("daily", 0)[1].get("error") == "not_enough_points", "no points: no chest")
    status, r = claim("daily", "d_mine")
    check(status == 200 and "d_mine" in r["state"]["daily"]["claimed"] and r["claim"]["wallet"]["seeded"], "a finished quest is claimed, the state and wallet come back")
    check(claim("daily", "d_mine")[1].get("error") == "already_claimed", "a second claim is refused")
    # d_spend left the daily list (RetentionPlan step 7): an upgrade, counted straight, makes the 20 points
    server.sql("insert into quest_count (player_id, period, kind, count) select ?, period, 'upgrade', 1 from quest_count where player_id = ? and kind = 'mine'", (p.id, p.id))
    check(claim("daily", "d_upgrade")[0] == 200, "the upgrade quest too")
    points = quests["d_mine"]["points"] + quests["d_upgrade"]["points"]
    need = bp["dailyChests"][0]["pointsRequired"]
    before = coins()
    status, r = chest("daily", 0)
    want = sum(catalog[i]["amount"] for i in bp["dailyChests"][0]["rewardIds"] if catalog[i]["type"] == "coins")
    check(points >= need and status == 200 and coins() == before + want and 0 in r["state"]["daily"]["chests"], f"{points} points open the first chest: +{want} coins")
    check(chest("daily", 0)[1].get("error") == "already_claimed", "a chest opens once")
    check(chest("daily", 1)[1].get("error") == "not_enough_points", "the next chest needs more points")
    check(chest("weekly", 0)[1].get("error") == "not_enough_points", "the weekly chests count weekly claims only")

    # story: the cleared level's coins, once
    first, second = "s_" + levels[0]["id"], "s_" + levels[1]["id"]
    before = coins()
    status, r = claim("story", first)
    check(status == 200 and coins() == before + 200 and first in r["state"]["story"]["claimed"], f"{first} cleared: 200 coins")
    check(claim("story", first)[1].get("error") == "already_claimed", "a story quest pays once")
    check(claim("story", second)[1].get("error") == "not_done", "a level not cleared pays nothing")

    # six claims at once: one pays
    answers = []
    ts = [threading.Thread(target=lambda: answers.append(claim("daily", "d_level"))) for _ in range(6)]
    # level 60 heroes don't level: count it straight
    server.sql("insert into quest_count (player_id, period, kind, count) select ?, period, 'heroLevel', 1 from quest_count where player_id = ? and kind = 'mine'", (p.id, p.id))
    for t in ts: t.start()
    for t in ts: t.join()
    codes = sorted(a[0] for a in answers)
    check(codes.count(200) == 1, f"six at once, one paid: {codes} {[a[1].get('error') for a in answers]}")


    # the time zone the device tells is kept for the counts the server makes alone
    p.get("/quests?tzMinutes=600")
    check(server.sql("select tz_minutes from players where id = ?", (p.id,))[0][0] == 600, "the offset is kept")
    p.get("/quests?tzMinutes=99999")
    check(server.sql("select tz_minutes from players where id = ?", (p.id,))[0][0] == 840, "more than 14 hours isn't a time zone")
    p.get("/quests?tzMinutes=0")

run(test)
