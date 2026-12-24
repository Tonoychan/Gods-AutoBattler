"""The sign-in calendar on the server (Docs/ServerRewards.md step 1): today's day pays once, a later day not yet, a missed
day for coins, the player's time zone within 14 hours, and two claims at once pay once.
Run from the repo root:  python -I tools/server-tests/test_signin.py"""
import json, os, sys, threading
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

bp = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8-sig"))
catalog = {r["id"]: r for r in bp["rewardCatalog"]}
day_ids = bp["signIn"]["dayRewardIds"]
cost = bp["signIn"]["makeUpCost"]


def test(server):
    p = Player("signer").setup(heroes=["Hanuman", "Ganesha"], level=1, rarity=0)
    p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    coins = lambda: p.get("/wallet")["coins"]
    claim = lambda day, tz=0: p.post("/rewards/signin", {"day": day, "tzMinutes": tz}, ok=False)
    today = datetime.now(timezone.utc).day

    state = p.get("/rewards/signin?tzMinutes=0")
    check(state["today"] == today and state["claimed"] == [], f"nothing claimed yet on day {today}")

    before = coins()
    status, r = claim(today)
    paid = r["claim"]["results"] if status == 200 else []
    want = catalog[day_ids[today - 1]]
    check(status == 200 and len(paid) == 1 and r["claimed"] == [today], f"today pays: {want['type']} {want['amount']} -> {paid}")
    if want["type"] == "coins": check(coins() == before + want["amount"] and r["claim"]["wallet"]["coins"] == coins(), "the coins are on the server and in the reply")
    check(claim(today)[1].get("error") == "already_claimed", "a second claim of the day is refused")
    if today < len(day_ids): check(claim(today + 1)[1].get("error") == "not_yet", "tomorrow isn't open")
    check(claim(today, tz=10000)[1].get("error") in ("already_claimed", "not_yet"), "a made-up time zone counts as 14 hours at most")

    if today > 1:
        server.sql("UPDATE players SET coins = ? WHERE id = ?", (cost - 1, p.id))
        check(claim(1)[1].get("error") == "insufficient_coins" and 1 not in p.get("/rewards/signin")["claimed"], "a missed day without the coins: refused, not marked")
        server.sql("UPDATE players SET coins = ? WHERE id = ?", (cost + 500, p.id))
        status, r = claim(1)
        spent_ok = status == 200 and (coins() == 500 + (catalog[day_ids[0]]["amount"] if catalog[day_ids[0]]["type"] == "coins" else 0))
        check(spent_ok and 1 in r["claimed"], f"a missed day costs {cost} coins")

    # two claims of one day at the same moment: one pays
    q = Player("racer").setup(heroes=["Hanuman", "Ganesha"], level=1, rarity=0)
    q.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    answers = []
    ts = [threading.Thread(target=lambda: answers.append(q.post("/rewards/signin", {"day": today, "tzMinutes": 0}, ok=False)[0])) for _ in range(6)]
    for t in ts: t.start()
    for t in ts: t.join()
    check(sorted(answers).count(200) == 1, f"six at once, one paid: {sorted(answers)}")


run(test)
