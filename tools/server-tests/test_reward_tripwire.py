"""Step 0 of Docs/ServerRewards.md: a tutorial summon can force only the tutorial's own heroes, and mock store purchases
(grants with reason "mock_purchase:...") follow the admin's Live ops > Game rules > Store purchases switch.
Run from the repo root:  python -I tools/server-tests/test_reward_tripwire.py"""
import json, os, sys, tempfile, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
def save(**rules):
    """The admin saves Live ops > Game rules."""
    data["gameRules"] = rules
    with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
    save.n += 1
    os.utime(FILE, (time.time() + save.n,) * 2)   # a new time stamp even when saved twice in one tick
save.n = 0
save()


def test(server):
    def newbie(name):
        p = Player(name).setup(heroes=["Hanuman", "Ganesha"], level=1, rarity=0)
        p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
        server.sql("UPDATE players SET coins = 100000 WHERE id = ?", (p.id,))
        return p
    summon = lambda p, **forced: p.post("/gacha/summon", {"pulls": 1, "coinCost": 200, "shrineLevel": 1, **forced})["results"][0]
    owned = lambda p: set(p.get("/heroes")["owned"])

    # a legendary that isn't the tutorial's: the pull is an ordinary one (a random hero is rare, so ask a few times)
    p = newbie("cheater")
    got = [summon(p, forcedHero="Zeus") for _ in range(3)]
    check(not any(r.get("kind") == "Hero" and r.get("heroId") == "Zeus" for r in got) and "Zeus" not in owned(p), "a new player can't force Zeus")
    # the tutorial's third hero still comes as the tutorial says
    p = newbie("tutorial")
    r = summon(p, forcedHero="Vishnu")
    check(r.get("kind") == "Hero" and r.get("heroId") == "Vishnu" and "Vishnu" in owned(p), f"the tutorial's Vishnu still comes: {r}")

    # mock purchases: on as built in, refused once the admin turns them off; other grants go on
    grant = lambda p, reason: p.post("/wallet/grant", {"kind": "gems", "amount": 50, "reason": reason}, ok=False)
    check(grant(p, "mock_purchase:gems_small")[0] == 200, "a mock store purchase goes through while mock purchases are on")
    save(purchases={"mock": False})
    status, body = grant(p, "mock_purchase:gems_small")
    check(status == 400 and body.get("error") == "purchases_off", f"refused when turned off: {status} {body}")
    check(grant(p, "gems")[0] == 200, "a grant that isn't a purchase still goes through (for now)")


run(test, FILE)
