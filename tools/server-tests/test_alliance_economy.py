"""Steps 6.3-6.5 on the server: alliance coins, check-in, quests, shop, research, gifts, boss, expedition, lending
and wars. Alliance levels and clocks are moved by editing the server's SQLite file directly."""
import os, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def err(p, path, body=None):
    status, data = p.post(path, body, ok=False)
    return data.get("error") if status >= 300 else None


def me(p): return p.get("/alliance")["me"]
def mine(p): return p.get("/alliance")["mine"]
def coins(p): return p.get("/wallet")["coins"]
def shard_total(p): return sum(s["count"] for s in p.get("/heroes")["shards"])
def ticks(seconds_from_now): return int((time.time() + seconds_from_now + 62135596800) * 10_000_000)


def test(server):
    a = Player("ecoA").setup(tag="ECO")
    b = Player("ecoB").setup(tag="ECO")
    for p in (a, b):
        p.post("/skills/bootstrap", {"Owned": [], "Shards": [], "Levels": []})
    alliance_id = mine(a)["id"]

    def level(n): server.sql("UPDATE alliance SET level = ? WHERE id = ?", (n, alliance_id))
    def set_player(p, path, value): server.sql(f"UPDATE alliance_player SET json = json_set(json, '{path}', ?) WHERE player_id = ?", (value, p.id))
    def set_shared(path, value): server.sql(f"UPDATE alliance_shared SET json = json_set(json, '{path}', ?) WHERE alliance_id = ?", (value, alliance_id))

    # check-in and quests
    check(err(a, "/alliance/checkin") is None, "check in")
    check(me(a)["coins"] == 50, "check-in pays 50 alliance coins")
    check(err(a, "/alliance/checkin") == "Already checked in today", "one check-in a day")
    quests = mine(a)["quests"]
    check(len(quests) == 4 and next(q for q in quests if q["kind"] == "checkins")["progress"] == 1, "quest counts the check-in")
    check(err(a, "/alliance/win") is None and next(q for q in mine(a)["quests"] if q["kind"] == "wins")["progress"] == 1, "a reported campaign win counts")
    check(err(a, "/alliance/quest/claim", {"index": 0}) == "Not finished yet", "unfinished quest can't be claimed")
    set_shared("$.quests[0].progress", 9999)
    check(err(a, "/alliance/quest/claim", {"index": 0}) is None and me(a)["coins"] == 250, "finished quest pays 200")
    check(err(a, "/alliance/quest/claim", {"index": 0}) == "Already claimed", "claimed once a week")

    # helps and donations pay on the server
    b.town(server, building="TownHall")   # help is only for a build that runs on the server
    b.post("/alliance/help/ask", {"kind": "build", "target": "TownHall", "label": "Town Hall IV", "maxHelps": 5})
    req = mine(a)["requests"][0]
    check(err(a, "/alliance/help", {"id": req["id"]}) is None and me(a)["coins"] == 260, "a help pays 10 alliance coins")
    pts = next(m for m in mine(a)["members"] if m["id"] == a.id)["weeklyPoints"]
    check(pts == 50 + 100 + 10, f"weekly points add up ({pts})")

    # shop
    shop = me(a)["shop"]
    check(len(shop) == 8, "8 shop items a day")
    check(all(i["unlockLevel"] == 1 for i in shop), "every shop slot opens at alliance level 1")
    check(err(a, "/alliance/shop/buy", {"id": shop[0]["id"]}) == "Needs 300 alliance coins", "too few alliance coins")
    set_player(a, "$.coins", 5000)
    before = coins(a)
    check(err(a, "/alliance/shop/buy", {"id": shop[3]["id"]}) is None and coins(a) == before + 2000, "2,000 coins land in the server wallet")
    before = shard_total(a)
    check(err(a, "/alliance/shop/buy", {"id": shop[0]["id"]}) is None and shard_total(a) == before + 5, "5 random hero shards land on the server")
    check(me(a)["coins"] == 5000 - 100 - 300, "alliance coins spent")
    for _ in range(4): a.post("/alliance/shop/buy", {"id": shop[3]["id"]}, ok=False)
    check(err(a, "/alliance/shop/buy", {"id": shop[3]["id"]}) == "Sold out today", "stock runs out")

    # research
    server.sql("UPDATE players SET coins = 25000 WHERE id = ?", (a.id,)); had = me(a)["coins"]
    check(err(a, "/alliance/research/fund", {"id": "might", "coins": 20000}) is None, "fund research with coins")
    check(coins(a) == 5000 and me(a)["coins"] == had + 200, "20,000 coins gone, 200 alliance coins as thanks")
    r = next(x for x in mine(a)["research"] if x["id"] == "might")
    check(r["level"] == 1 and r["funded"] == 0, f"20,000 coins = United Might I ({r})")
    fund = lambda p, n: err(p, "/alliance/research/fund", {"id": "might", "coins": n})
    check(fund(a, 1000) == "You gave 20,000 coins today: come back tomorrow" and coins(a) == 5000, "20,000 coins a day")
    a.post("/debug/events", {"action": "nextDay"})
    check(fund(a, 9000) == "Needs 9,000 coins" and coins(a) == 5000, "can't fund more than you have")
    check(fund(a, 10) == "At least 1,000 coins", "no crumbs")
    server.sql("UPDATE players SET coins = 1000000 WHERE id = ?", (a.id,))
    check(fund(a, 15000) is None and fund(a, 10000) == "You can give 5,000 more coins today" and fund(a, 5000) is None, "a new day, and the rest of it")
    days = 0
    while next(x for x in mine(a)["research"] if x["id"] == "might")["level"] < 5 and days < 20:
        a.post("/debug/events", {"action": "nextDay"}); fund(a, 20000); days += 1
    check(coins(a) == 1000000 - 280000 and days == 13, f"all five levels take 300,000 coins ({days} more days alone)")
    a.post("/debug/events", {"action": "nextDay"})
    check(fund(a, 5000) == "Already at max level", "then no more")
    a.post("/debug/events", {"action": "today"})

    # boss
    boss = mine(a)["boss"]
    check(boss["tier"] == 1 and boss["hp"] == 60000, "a tier 1 boss with 60,000 HP")
    check(err(a, "/alliance/boss/report", {"damage": 1000}) == "No boss fight to report", "no report without a fight")
    c0 = me(a)["coins"]
    check(err(a, "/alliance/boss/start") is None and err(a, "/alliance/boss/report", {"damage": 999999}) is None, "attack the boss")
    boss = mine(a)["boss"]
    check(boss["hp"] == 60000 - 40000, f"damage capped at 5x power ({boss['hp']} HP left)")
    check(me(a)["coins"] == c0 + 300, "boss damage pays alliance coins")
    a.post("/alliance/boss/start")
    a.post("/alliance/boss/report", {"damage": 25000})
    boss = mine(a)["boss"]
    check(boss["tier"] == 2 and boss["defeats"] == 1, "boss defeated: tier 2 is next")
    check(len(me(a)["gifts"]) == 1, "the boss leaves a gift chest")
    check(err(a, "/alliance/boss/start") is None and err(a, "/alliance/boss/start") == "No attacks left today", "3 attacks a day")
    a.post("/alliance/boss/report", {"damage": 0})
    check(mine(a)["bossDamageTotal"] == 60000, "boss damage counts for the rankings")

    # gift chest
    gift = me(a)["gifts"][0]
    status, st = a.post("/alliance/gift/open", {"id": gift["id"]}, ok=False)
    check(status == 200 and st["reward"]["amount"] > 0 and len(st["me"]["gifts"]) == 0, f"gift opened: {st['reward']}")
    check(err(a, "/alliance/gift/open", {"id": gift["id"]}) == "That gift is gone", "a gift opens once")

    # expedition
    check(err(a, "/alliance/expedition/start") is None, "expedition fight")
    hero = a.get("/heroes")["progress"][0]; before = (hero["level"], hero["xp"])
    check(err(a, "/alliance/expedition/report", {"won": True, "heroes": [hero["hero"], "Loki"]}) is None and mine(a)["expeditionWins"] == 1, "a win counts on the stage")
    after = next(x for x in a.get("/heroes")["progress"] if x["hero"] == hero["hero"])
    check(after["level"] > before[0] or after["xp"] - before[1] == 25, f"its heroes get 25 Hero XP for the win ({before} -> {after['level']}, {after['xp']})")
    check(err(a, "/alliance/expedition/start") == "You already fought today", "one expedition fight a day")

    # lending
    check(err(b, "/alliance/lend", {"id": "NotAHero"}) == "You don't own that hero", "can't lend a hero you don't own")
    check(err(b, "/alliance/lend", {"id": "Athena"}) is None, "lend Athena")
    loans = mine(a)["loans"]
    check(len(loans) == 1 and loans[0]["hero"] == "Athena" and loans[0]["level"] == 60, "allies see the loan at its server level")
    bc = me(b)["coins"]
    check(err(a, "/alliance/borrow", {"playerId": b.id}) is None and me(b)["coins"] == bc + 10, "borrowing pays the lender")
    a.post("/alliance/borrow", {"playerId": b.id})
    check(err(a, "/alliance/borrow", {"playerId": b.id}) == "No borrows left today", "2 borrows a day")

    # wars: the enemy is the other real alliance's castle defences
    Player("foe").setup(tag="FOE")
    set_shared("$.war.prepEnds", 0)   # every feature opens at level 1, so a war (on a bot) began before FOE existed: declare anew
    war = mine(a)["war"]
    check(war["enemyTag"] == "FOE" and len(war["enemies"]) == 1 and len(war["enemies"][0]["team"]) == 5, f"war declared on FOE, its defence lineup ({war['enemyTag']}, {[len(e['team']) for e in war['enemies']]})")
    foe = war["enemies"][0]
    check(foe["team"][0]["level"] == 60 and foe["team"][0]["cell"] == {"x": 0, "y": 1}, f"defenders at server levels and placed ({foe['team'][0]})")
    check(err(a, "/alliance/war/start", {"id": foe["memberId"]}) == "The battle day hasn't started yet", "no attacks during preparation")
    set_shared("$.war.prepEnds", ticks(-60))
    set_shared("$.war.lastSim", ticks(0))
    check(err(a, "/alliance/war/start", {"id": foe["memberId"]}) is None and err(a, "/alliance/war/report", {"stars": 3}) is None, "attack: 3 stars")
    check(mine(a)["war"]["ourStars"] == 3 and mine(a)["war"]["attacksUsed"] == 1, "3 stars for us, 1 attack used")
    a.post("/alliance/war/start", {"id": foe["memberId"]})
    a.post("/alliance/war/report", {"stars": 2})
    check(mine(a)["war"]["ourStars"] == 3, "no new stars from the same defender")
    check(err(a, "/alliance/war/start", {"id": foe["memberId"]}) == "You have used your attacks in this war", "2 attacks a war")
    c0 = me(a)["coins"]
    set_shared("$.war.battleEnds", ticks(-1))
    war = mine(a)["war"]
    check(war["wins"] + war["losses"] == 1 and war["ourStars"] == 0 and war["prepEnds"] > ticks(0), "war settled, the next one declared")
    won = war["wins"] == 1
    check(me(a)["coins"] == c0 + (600 if won else 150), "the attacker gets the spoils")
    check(len(me(a)["gifts"]) == 1 and len(me(b)["gifts"]) == 0, "gift chest only for attackers")


if __name__ == "__main__":
    run(test)
