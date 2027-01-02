"""The tutorial's gifts on the server (Docs/ServerRewards.md step 1): each once an account, with the blueprint's amounts;
the Welcome letter and the start's resources once; a summon top-up only up to the price and only in the tutorial; Level 0's XP only for heroes the player owns.
Run from the repo root:  python -I tools/server-tests/test_tutorial_rewards.py"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

ob = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8-sig"))["onboarding"]


def test(server):
    p = Player("learner").setup(heroes=["Hanuman", "Ganesha"], level=1, rarity=0)
    p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    server.sql("UPDATE players SET coins = 0, food = 0, wood = 0 WHERE id = ?", (p.id,))
    wallet = lambda: p.get("/wallet")
    gift = lambda g, **b: p.post("/rewards/tutorial", {"gift": g, **b}, ok=False)
    paid = lambda r: r[1]["claim"]["results"] if r[0] == 200 else r[1]

    r = gift("start_coins")
    check(r[0] == 200 and wallet()["coins"] == ob["startCoins"], f"start coins: {paid(r)}")
    check(gift("start_coins")[1].get("error") == "already_claimed" and wallet()["coins"] == ob["startCoins"], "once")

    per_pull = 200   # Shrine level 1 (SummonCost)
    before = wallet()["coins"]
    r = gift("topup", step=7, pulls=10)
    check(r[0] == 200 and wallet()["coins"] == per_pull * 10, f"a top-up brings the coins to the x10 price, no more ({before} -> {wallet()['coins']})")
    check(gift("topup", step=7, pulls=10)[0] == 200 and wallet()["coins"] == per_pull * 10, "enough coins: nothing more")
    check(gift("topup", step=7, pulls=99)[1].get("error") == "not_in_tutorial", "only x1 and x10 pulls")

    before = wallet()["coins"]
    gift("summon_coins")
    check(wallet()["coins"] == before + 2 * 10 * per_pull, "the coins for two x10 summons")

    w = wallet(); gift("finish_gift")
    check(wallet()["food"] == w["food"] + 2000 and wallet()["wood"] == w["wood"] + 2000, "the end's Food and Wood")
    check(gift("finish_gift")[1].get("error") == "already_claimed", "once")

    xp_before = {h["hero"]: h["xp"] for h in p.get("/heroes")["progress"]}
    before = wallet()["coins"]
    r = gift("level0", heroes=["Hanuman", "Ganesha", "Zeus"])
    heroes = p.get("/heroes")
    xp = {h["hero"]: h["xp"] + 1000 * h["level"] for h in heroes["progress"]}
    check(ob["thirdHeroId"] in heroes["owned"] and wallet()["coins"] == before + ob["level0Coins"], f"Level 0: {ob['thirdHeroId']} and {ob['level0Coins']} coins")
    check("Zeus" not in heroes["owned"] and all(xp[h] > xp_before.get(h, 0) for h in ("Hanuman", "Ganesha")), "XP for the team's own heroes, none for one not owned")
    check(gift("level0", heroes=["Hanuman"])[1].get("error") == "already_claimed", "once")

    # out of the tutorial (three heroes now): no more top-ups
    server.sql("UPDATE players SET coins = 0 WHERE id = ?", (p.id,))
    check(gift("topup", step=9, pulls=1)[1].get("error") == "not_in_tutorial", "no top-up once the tutorial is over")
    check(gift("bogus")[1].get("error") == "invalid_gift", "an unknown gift")

    # the Welcome letter's gift and the start's resources (step 5), once each
    w = wallet(); r = gift("welcome_mail")
    check(r[0] == 200 and (wallet()["coins"], wallet()["food"], wallet()["wood"]) == (w["coins"] + 1000, w["food"] + 1000, w["wood"] + 1000), f"the Welcome letter: {paid(r)}")
    check(gift("welcome_mail")[1].get("error") == "already_claimed", "once")
    w = wallet(); r = gift("start_resources")
    check(r[0] == 200 and (wallet()["food"], wallet()["wood"], wallet()["stone"]) == (w["food"] + 5000, w["wood"] + 5000, w["stone"] + 2000), "past the tutorial: 5,000 Food and Wood, 2,000 Stone")
    check(gift("start_resources")[1].get("error") == "already_claimed", "once")
    q = Player("newcomer").setup(heroes=["Hanuman"], level=1, rarity=0)
    q.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    w = q.get("/wallet"); q.post("/rewards/tutorial", {"gift": "start_resources"})
    check(q.get("/wallet")["stone"] == w["stone"] and q.get("/wallet")["food"] == w["food"] + 5000, "in the tutorial: Food and Wood, no Stone")

    # a civilization's own third hero: a Hellas player's Level 0 gives Apollo, not the built-in Vishnu
    g = Player("hellene").setup(heroes=["Athena", "Zeus"], level=1, rarity=0)
    g.post("/skills/bootstrap", {"Owned": [], "Shards": [], "Levels": []})
    g.post("/civ/choose", {"civ": "hellas"})
    g.post("/rewards/tutorial", {"gift": "level0", "heroes": ["Athena", "Zeus"]})
    owned = g.get("/heroes")["owned"]
    check("Apollo" in owned and "Vishnu" not in owned, f"Hellas Level 0: Apollo ({owned})")


run(test)
