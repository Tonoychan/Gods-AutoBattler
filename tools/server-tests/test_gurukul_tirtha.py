"""The Gurukul and Tirtha Hall on the server (Docs/ServerRewards.md step 1): training costs Food now and pays its fixed XP
when it ends; the day's pilgrimages are the server's, take the right number of heroes, and pay what they list when
back; a hero training can't go on a pilgrimage and the other way round.
Run from the repo root:  python -I tools/server-tests/test_gurukul_tirtha.py"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run, ticks

FOOD, WOOD, STONE, COINS, SHARDS = 10, 11, 12, 0, 3


def test(server):
    p = Player("monk").setup(heroes=["Hanuman", "Ganesha", "Vishnu", "Athena"], level=1, rarity=0)
    p.town(server, levels={"TownHall": 5, "Gurukul": 1, "TirthaHall": 1})
    server.sql("UPDATE players SET food = 10000 WHERE id = ?", (p.id,))
    town = lambda path, **b: p.post(path, b)
    state = lambda: json.loads(p.get("/progress")["buildings"])
    def edit(change):
        b = json.loads(server.sql("select buildings_json from player_progress where player_id = ?", (p.id,))[0][0])
        change(b)
        server.sql("update player_progress set buildings_json = ? where player_id = ?", (json.dumps(b), p.id))
    xp = lambda h: next(x for x in p.get("/heroes")["progress"] if x["hero"] == h)["xp"]

    # the Gurukul
    r = town("/town/gurukul-start", amount=0, id="Hanuman", hours=1)
    slot = state()["gurukul"][0]
    check(r["error"] is None and r["wallet"]["food"] == 9100 and slot["hero"] == "Hanuman" and slot["xp"] == 250, f"1 hour at level I: 900 Food, 250 XP fixed ({slot['xp']})")
    check(town("/town/gurukul-start", amount=1, id="Ganesha", hours=1)["error"] == "That slot isn't open", "a second slot opens at level VIII")
    check(town("/town/gurukul-start", amount=0, id="Ganesha", hours=1)["error"] == "This slot is busy", "a busy slot")
    check(town("/town/gurukul-start", amount=0, id="Ganesha", hours=3)["error"] == "Pick 1, 4 or 8 hours", "only 1, 4 or 8 hours")
    check(town("/town/gurukul-claim", amount=0)["error"] == "Still training", "not before it ends")
    before = xp("Hanuman")
    edit(lambda b: b["gurukul"][0].update(ends=ticks() - 1))
    check(town("/town/gurukul-claim", amount=0)["error"] is None and xp("Hanuman") > before and state()["gurukul"][0]["hero"] == "", "its XP when it ends, and the slot is free")
    check(town("/town/gurukul-claim", amount=0)["error"] == "Nothing is training there", "once")

    # Tirtha Hall
    offers = town("/town/tirtha-list", tzMinutes=0) and state()["tirtha"]["offers"]
    check(len(offers) == 3 and len({o["place"] for o in offers}) == 3, f"3 pilgrimages at level I, each to its own place: {[o['place'] for o in offers]}")
    o = offers[0]
    wrong = ["Hanuman"] * (o["heroes"] + 1)
    check(town("/town/tirtha-send", amount=0, heroes=wrong[:o["heroes"] + 1], tzMinutes=0)["error"].startswith(("Choose", "Each hero")), "the wrong number of heroes")
    team = ["Ganesha", "Vishnu", "Athena"][:o["heroes"]]
    check(town("/town/tirtha-send", amount=0, heroes=team, tzMinutes=0)["error"] is None and state()["tirtha"]["offers"][0]["ends"] > 0, f"{o['heroes']} hero(es) set off for {o['place']}")
    check(town("/town/gurukul-start", amount=0, id=team[0], hours=1)["error"] == "On a pilgrimage", "a hero on the road can't train")
    check(town("/town/tirtha-claim", amount=0)["error"] == "Still on the road", "not before they're back")
    w = p.get("/wallet")
    edit(lambda b: b["tirtha"]["offers"][0].update(ends=ticks() - 1))
    check(town("/town/tirtha-claim", amount=0)["error"] is None, "back: claimed")
    after = p.get("/wallet")
    paid = {COINS: after["coins"] - w["coins"], FOOD: after["food"] - w["food"], WOOD: after["wood"] - w["wood"], STONE: after["stone"] - w["stone"]}
    check(all(paid.get(r["kind"], 0) == r["amount"] for r in o["rewards"] if r["kind"] != SHARDS), f"it pays what it listed: {o['rewards']}")
    check(len(state()["tirtha"]["offers"]) == 2 and town("/town/tirtha-list", tzMinutes=0) and len(state()["tirtha"]["offers"]) == 2, "a claimed one isn't replaced until tomorrow")


run(test)
