"""The world server follows the admin page's numbers (the blueprint), also when a new version is saved while it runs:
summon price and odds, shards per unit, Yagna blessings, Town Hall features."""
import json, os, sys, tempfile, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))


def save():
    with open(FILE, "w", encoding="utf-8") as f:
        json.dump(data, f)
    t = time.time() + save.n   # a new time stamp even when saved twice in one tick
    save.n += 1
    os.utime(FILE, (t, t))
save.n = 0


def summon(p, cost, level=1, pulls=1):
    status, r = p.post("/gacha/summon", {"pulls": pulls, "coinCost": cost, "shrineLevel": level}, ok=False)
    return r.get("error") if status >= 300 else r


def test(server):
    a = Player("summoner").setup()
    a.post("/skills/bootstrap", {"Owned": [], "Shards": [], "Levels": []})
    a.post("/wallet/grant", {"kind": "coins", "amount": 90000, "reason": "test"})
    for kind in ("food", "wood", "stone"):
        a.post("/wallet/grant", {"kind": kind, "amount": 50000, "reason": "test"})
    check("results" in summon(a, 200), "a summon costs the blueprint's 200")
    check(summon(a, 140, 25) == "cost_mismatch", "a game can't claim a higher Shrine for a lower price")
    a.town(server, levels={"SummonShrine": 25})
    check("results" in summon(a, 140, 25), "140 at Shrine XXV")
    a.town(server, levels={"SummonShrine": 1})

    data["gacha"].update(summonCostAtShrineLevel1=300, summonCostDropPerTwoShrineLevels=10,
                         heroWeight=0.0001, skillWeight=0.0001, heroShardWeight=100, skillShardWeight=0.0001, shardsMin=4, shardsMax=4)
    save()
    check(summon(a, 200) == "cost_mismatch", "after saving a new price the old one is refused")
    coins = a.get("/wallet")["coins"]
    r = summon(a, 3000, 1, 10)
    check("results" in r and coins - a.get("/wallet")["coins"] == 3000, "and x10 costs the new 3,000, without a server restart")
    check(all(x["kind"] == "HeroShards" and x["amount"] == 4 for x in r["results"]), "the new odds and shard amount count too")
    a.town(server, levels={"SummonShrine": 25})
    check("results" in summon(a, 180, 25), "a drop of 10 per 2 Shrine levels: 180 at XXV")

    a.town(server, levels={"TownHall": 5, "YagnaAltar": 3})
    data["townSystems"]["yagna"].update(foodWoodCostPerLevel=1000, stoneCostFactor=0.5, builderReduction=0.2, strengthPercentPerLevel=10, baseDurationMinutes=60, durationMinutesPerLevel=30)
    save()
    w = a.get("/wallet")
    check(a.post("/town/bless", {"kind": "Builder"})["error"] is None, "offer for a blessing with the new numbers")
    n = a.get("/wallet")
    check([w[k] - n[k] for k in ("food", "wood", "stone")] == [3000, 3000, 1500], "Altar III costs 3 x 1,000, half of it in Stone")
    b = json.loads(a.get("/progress")["buildings"])
    check(abs(b["blessingEffect"] - 0.24) < 1e-5 and b["blessingEnds"] - b["blessingStarts"] == 120 * 60 * 10**7, f"20% x 1.2 for 2 hours ({b['blessingEffect']:.3f})")

    next(f for f in data["townFeatures"]["features"] if f["id"] == "TirthaHall")["townHall"] = 9
    save()
    a.town(server, levels={"TownHall": 5}, ruined=["TirthaHall"])
    check(a.post("/town/rebuild", {"id": "TirthaHall"})["error"] == "Rebuild it at Town Hall 9", "a feature's new Town Hall level")

    with open(FILE, "w") as f:
        f.write('{"half": ')
    os.utime(FILE, (time.time() + 99, time.time() + 99))
    check("results" in summon(a, 300), "a broken file keeps the last good numbers")


if __name__ == "__main__":
    save()
    run(test, FILE)
