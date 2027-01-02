"""The Store and Deals on the server (Docs/ServerRewards.md step 6): the server sells from its own list and pays (mock
purchases, refused when the admin turns them off); a first buy doubles; a bundle's stock per period; a growth pack
once and only from its Town Hall; hero packs only for owned heroes; a monthly card once a day; the free daily gift's
streak, once a day; rewarded-ad rewards with their daily caps. Run from the repo root:  python -I tools/server-tests/test_store.py"""
import json, os, sys, tempfile, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
def save(**rules):
    data["gameRules"] = rules
    with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
    save.n += 1
    os.utime(FILE, (time.time() + save.n,) * 2)
save.n = 0
save()

deal_heroes = [h["id"] for h in data["heroes"] if h.get("live", True) and h.get("inDeals", True)]


def test(server):
    hero = deal_heroes[0]
    p = Player("shopper").setup(heroes=[hero, "Ganesha"], level=1, rarity=0)
    p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    p.town(server, levels={"TownHall": 4})
    w = lambda: p.get("/wallet")
    buy = lambda kind, oid, **b: p.post("/store/buy", {"kind": kind, "id": oid, "tzMinutes": 0, **b}, ok=False)
    paid = lambda r: {x["kind"]: x["amount"] for x in r[1]["claim"]["results"]} if r[0] == 200 else r[1]

    # Store packs: a first buy doubles the pack, not its gift
    g = w()["gems"]
    r = buy("store", "g1")
    check(r[0] == 200 and w()["gems"] == g + 120 and r[1]["state"]["firstBought"] == ["g1"], f"60 gems doubled on the first buy: {paid(r)}")
    g = w()["gems"]; buy("store", "g1")
    check(w()["gems"] == g + 60, "then 60")
    before = w()
    r = buy("store", "r_food_s")
    check(paid(r) == {"Food": 20000, "Coins": 500, "Gems": 10}, f"a small Food pack: 20,000 Food on the first buy, its gift once: {paid(r)}")
    check(buy("store", "nope")[1].get("error") == "invalid_offer", "an unknown pack")

    # bundles: stock per period
    check(buy("bundle", "durga")[0] == 200 and buy("bundle", "durga")[1].get("error") == "sold_out", "Durga Starter: one a period")
    check(buy("bundle", "warrior")[0] == 200 and buy("bundle", "warrior")[0] == 200 and buy("bundle", "warrior")[1].get("error") == "sold_out", "Warrior Pack: two")

    # growth: from its Town Hall, once
    check(buy("growth", "th5")[1].get("error") == "locked", "Town Hall 5's pack is locked at Town Hall 4")
    check(buy("growth", "th3")[0] == 200 and buy("growth", "th3")[1].get("error") == "already_bought", "Town Hall 3's pack once")
    check(buy("growth", "lv20", playerLevel=5)[1].get("error") == "locked", "a player-level pack waits for the level")

    # hero packs: owned heroes only
    shards = lambda: next((s["count"] for s in p.get("/heroes")["shards"] if s["id"] == hero), 0)
    s0 = shards()
    r = buy("pack", "hero:" + hero)
    check(r[0] == 200 and shards() == s0 + 20, f"{hero}'s pack: 20 shards")
    check(buy("pack", "hero:Zeus")[1].get("error") == "invalid_offer", "no pack for a hero not owned")

    # monthly card: coins now, then once a day
    c = w()["coins"]
    check(buy("card", "small")[0] == 200 and w()["coins"] == c + 300, "the small card: 300 coins now")
    check(buy("card", "small")[1].get("error") == "already_active", "bought once while it runs")
    collect = lambda: p.post("/store/collect", {"id": "small", "tzMinutes": 0}, ok=False)
    r = collect()
    check(paid(r) == {"Coins": 100, "Gems": 5}, f"the day's payout: {paid(r)}")
    check(collect()[1].get("error") == "already_collected", "once a day")
    check(p.post("/store/collect", {"id": "big", "tzMinutes": 0}, ok=False)[1].get("error") == "not_active", "a card not bought pays nothing")

    # the free daily gift: day 1, once; a missed day starts again
    gift = lambda: p.post("/store/gift", {"tzMinutes": 0}, ok=False)
    c = w()["coins"]
    r = gift()
    check(r[0] == 200 and w()["coins"] == c + 500 and r[1]["state"]["streak"] == 1, "day 1: 500 coins")
    check(gift()[1].get("error") == "already_claimed", "once a day")
    today = r[1]["state"]["today"]
    server.sql("UPDATE store_state SET json = ? WHERE player_id = ?", (json.dumps({**r[1]["state"], "lastGift": today - 1, "streak": 4}), p.id))
    r = gift()
    check(r[0] == 200 and r[1]["state"]["streak"] == 5 and list(paid(r)) == ["HeroShards"], f"after day 4 yesterday, day 5: hero shards {paid(r)}")
    server.sql("UPDATE store_state SET json = ? WHERE player_id = ?", (json.dumps({**r[1]["state"], "lastGift": today - 3}), p.id))
    check(gift()[1]["state"]["streak"] == 1, "a missed day starts the streak again")
    check(p.post("/store/gift-hero", {"id": hero})["state"]["giftHero"] == hero, "the gift hero is kept")
    check(p.post("/store/gift-hero", {"id": "Nobody"}, ok=False)[1].get("error") == "invalid_hero", "only a real hero")

    # Store > Free: rewarded ads, a few a day each; shards are a live hero's; the admin's numbers and switch
    ad = lambda oid: p.post("/store/ad", {"id": oid, "tzMinutes": 0}, ok=False)
    c = w()["coins"]
    check(all(ad("coins")[0] == 200 for _ in range(5)) and w()["coins"] == c + 5000, "5 coin videos: 1,000 each")
    check(ad("coins")[1].get("error") == "sold_out", "the 6th coin video of the day pays nothing")
    r = ad("shards")
    check(r[0] == 200 and list(paid(r)) == ["HeroShards"] and r[1]["claim"]["results"][0]["amount"] == 3, f"a shard video: 3 hero shards {paid(r)}")
    check(ad("nope")[1].get("error") == "invalid_offer", "an unknown video offer")
    save(ads={"gems": 25, "gemsPerDay": 1})
    time.sleep(1.5)
    g = w()["gems"]
    check(ad("gems")[0] == 200 and w()["gems"] == g + 25 and ad("gems")[1].get("error") == "sold_out", "the admin's numbers: 25 gems, once a day")
    save(ads={"rewarded": False})
    time.sleep(1.5)
    check(ad("shards")[1].get("error") == "ads_off", "ads switched off")
    save()

    # the admin turns mock purchases off: no sale; the free gift isn't a sale
    save(purchases={"mock": False})
    time.sleep(1.5)
    check(buy("store", "g2")[1].get("error") == "purchases_off", "purchases off: refused")
    check(p.post("/town/add-builder", {})["error"] == "purchases_off", "and the old builder route too")


run(test, blueprint=FILE)
