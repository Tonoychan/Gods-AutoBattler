"""The new player's first 7 days (Docs/Events.md 1.7): tasks open by day, points, chests, the hero, and the end.
Run from the repo root:  python -I tools/server-tests/test_new_player.py"""
import os, sys
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    def newbie(name, **town):
        p = Player(name).setup(heroes=["Hanuman", "Ganesha"], level=1, rarity=0)
        p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
        p.town(server, **town)
        server.sql("UPDATE players SET coins = 100000, food = 100000, wood = 100000, stone = 100000 WHERE id = ?", (p.id,))
        return p
    def started(p, days): server.sql("UPDATE new_player SET start_utc = ? WHERE player_id = ?", ((datetime.now(timezone.utc) - timedelta(days=days, minutes=5)).strftime("%Y-%m-%dT%H:%M:%S.0000000Z"), p.id))
    state = lambda p: p.post("/events/new-player")["state"]
    task = lambda p, text: next(t for d in state(p)["days"] for t in d["tasks"] if t["text"] == text)
    claim = lambda p, **b: p.post("/events/new-player/claim", b, ok=False)
    take = lambda p, text: claim(p, task=task(p, text)["id"])
    card = lambda p: next((e for e in p.get("/events/active")["events"] if e["type"] == "newPlayer"), None)

    old = newbie("veteran", levels={"TownHall": 6})
    old.post("/rewards/tutorial", {"gift": "finish_gift"})
    check(old.post("/events/new-player/start", ok=False)[1]["error"] == "not_new" and card(old) is None, "an account that is already grown doesn't get it")
    early = Player("early")
    early.post("/wallet/bootstrap", {"coins": 0, "gems": 0})
    early.post("/heroes/bootstrap", {"Owned": [], "Shards": [], "Progress": []})
    check(early.post("/events/new-player/start", ok=False)[1]["error"] == "tutorial_not_done", "the device saying 'finished' doesn't end the tutorial (a stale note from an old save)")
    p = newbie("fresh", ruined=["Workshop", "Storehouse"])
    p.post("/gacha/summon", {"pulls": 1, "coinCost": 200, "shrineLevel": 1})
    check(p.post("/events/new-player", ok=False)[0] == 400, "nothing before the tutorial is finished")
    check(p.post("/events/new-player/start", ok=False)[1]["error"] == "tutorial_not_done", "not before the server paid the tutorial's finish gift")
    p.post("/rewards/tutorial", {"gift": "finish_gift"})
    check(p.post("/events/new-player/start", ok=False)[1]["error"] == "already_started", "paying the finish gift started it; it starts once per account")
    s = state(p)
    check(s["day"] == 0 and [len(d["tasks"]) for d in s["days"]] == [5, 4, 4, 4, 4, 4, 4] and [d["open"] for d in s["days"]] == [True] + [False] * 6, "seven days, only the first is open")
    check(sum(t["points"] for d in s["days"] for t in d["tasks"]) == 1100 and s["chests"][-1]["points"] == 1000, "1,100 points to get, the last chest at 1,000")
    check(s["chests"][-1]["rewards"][0]["kind"] == "hero", "the last chest holds a hero")
    check(task(p, "Summon 2 times")["progress"] == 0, "what was done before doesn't count")

    p.post("/gacha/summon", {"pulls": 10, "coinCost": 2000, "shrineLevel": 1})
    check([task(p, f"Summon {n} times")["progress"] for n in (2, 5, 20)] == [2, 5, 10], "ten summons count for every summon task, later days too")
    check(task(p, "Spend 5,000 coins")["progress"] == 2000, "their coins count as spent")
    check(take(p, "Summon 2 times")[0] == 200 and state(p)["points"] == 30, "30 points for the first task")
    check(take(p, "Summon 2 times")[1]["error"] == "Already claimed", "only once")
    check(take(p, "Summon 5 times")[1]["error"] == "Opens on day 2", "a finished task of tomorrow waits for its day")
    check(take(p, "Gain 3 hero levels")[1]["error"] == "Not finished yet", "an unfinished one pays nothing")
    check(claim(p, task="task:0:summon:999")[0] == 400 and claim(p, chest=150)[1]["error"] == "Not enough points yet", "made-up tasks and early chests are refused")

    # the rest of day 1, by doing it
    p.post("/heroes/add-xp", {"heroId": "Hanuman", "amount": 50 + 75 + 100})
    p.post("/town/upgrade", {"id": "TownHall"})
    p.post("/town/speedup", {"kind": "build", "id": "TownHall"})
    p.post("/town/rebuild", {"id": "Workshop"})   # opens at Town Hall II
    p.post("/town/speedup", {"kind": "build", "id": "Workshop"})
    p.post("/activity/report", {"kind": "collect", "amount": 3})
    server.sql("UPDATE player_progress SET highest_cleared = 2 WHERE player_id = ?", (p.id,))   # 1-3
    ready = [t["text"] for t in state(p)["days"][0]["tasks"] if t["progress"] >= t["goal"] and not t["claimed"]]
    check(len(ready) == 4 and card(p)["claimable"] == 4, f"the other four are finished, the card says so: {ready}")
    for t in ready: take(p, t)
    c0 = p.get("/wallet")["coins"]
    st, r = claim(p, chest=150)
    check(st == 200 and r["state"]["points"] == 150 and {x["kind"]: x["amount"] for x in r["rewards"]} == {"coins": 2000, "tokens": 50} and p.get("/wallet")["coins"] - c0 == 2000, "150 points open the first chest")
    c = card(p)
    check((c["note"], c["score"], c["goal"], c["claimable"]) == ("Day 1: First steps", 150, 1000, 0), "the card shows the day and the points")

    started(p, 4)
    s = state(p)
    check(s["day"] == 4 and take(p, "Summon 5 times")[0] == 200, "on day 5 the tasks of day 2 are still open")
    check(task(p, "Rebuild the Workshop or Storehouse")["progress"] == 1 and task(p, "Join an alliance")["progress"] == 0, "a rebuilt Workshop is seen, no alliance yet")
    p.post("/wallet/grant", {"kind": "coins", "amount": 5000, "reason": "test"})
    p.post("/alliance/create", {"name": "Fresh ones", "tag": "FRS"})
    p.post("/activity/report", {"kind": "arenaFight", "amount": 5})
    p.post("/activity/report", {"kind": "scout", "amount": 1})
    check(task(p, "Join an alliance")["progress"] == 1 and task(p, "Finish all tasks of days 1 to 3")["progress"] == 1, "joining an alliance is seen; one of the first three days is done")

    # the end: finished tasks and chests by letter
    pts = sum(t["points"] for d in state(p)["days"] for t in d["tasks"] if t["progress"] >= t["goal"])
    check(pts >= 350, f"enough points for a second chest: {pts}")
    started(p, 7)
    w0 = p.get("/wallet")
    a = p.get("/events/active")
    owed = [n for n in (350, 600, 800, 1000) if n <= pts]
    check(not any(e["type"] == "newPlayer" for e in a["events"]) and p.post("/events/new-player", ok=False)[0] == 400, "after day 7 it is gone")
    check((len(a["mails"]) == 1) == bool(owed) and (not owed or f"{pts:,} points" in a["mails"][0]["body"]), f"{pts} points: chests {owed} come by letter")
    check(p.get("/events/active")["mails"] == [] and p.post("/events/new-player/start", ok=False)[0] == 400, "once, and it can't start again")

    # the hero: new, or shards when owned
    for name, owns in (("lucky", False), ("owner", True)):
        q = newbie(name)
        if owns: q.post("/heroes/grant", {"heroId": "Durga"})
        q.post("/debug/new-player", {"action": "start"})
        for _ in range(6): q.post("/debug/new-player", {"action": "nextDay"})
        q.post("/debug/new-player", {"action": "finishDay"})
        check(state(q)["points"] == 1100, "all tasks: 1,100 points")
        st, r = claim(q, chest=1000)
        got = r["rewards"][0]
        has = "Durga" in q.get("/heroes")["owned"]
        check(got == ({"kind": "heroShards", "amount": 20, "id": "Durga"} if owns else {"kind": "hero", "amount": 1, "id": "Durga"}) and has, f"{'an owner gets 20 shards' if owns else 'Durga joins'}: {got}")
        check(claim(q, chest=1000)[1]["error"] == "Already claimed", "the hero comes once")


run(test)
