"""One alliance per player for each alliance activity (alliance_tie): what a player began with one alliance only goes on there.
Run from the repo root:  python -I tools/server-tests/test_alliance_tie.py"""
import os, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def err(p, path, body=None):
    status, data = p.post(path, body, ok=False)
    return data.get("error") if status >= 300 else None


def me(p): return p.get("/alliance")["me"]
def mine(p): return p.get("/alliance")["mine"]
def ticks(seconds_from_now): return int((time.time() + seconds_from_now + 62135596800) * 10_000_000)


def test(server):
    a, stay, b = Player("tieA").setup(tag="AAA"), Player("tieStay").setup(tag="AAA"), Player("tieB").setup(tag="BBB")
    first, second = mine(a)["id"], mine(b)["id"]
    check(first != second and mine(stay)["id"] == first, "two alliances")

    def move(p, to):
        check(err(p, "/alliance/leave") is None, "leave")
        server.sql("DELETE FROM alliance_left WHERE player_id = ?", (p.id,))
        check(err(p, "/alliance/join", {"allianceId": to}) is None and (mine(p) or {}).get("id") == to, "join the other one")

    def battle_day(alliance):
        server.sql("UPDATE alliance_shared SET json = json_set(json, '$.war.prepEnds', ?, '$.war.battleEnds', ?, '$.war.lastSim', ?) WHERE alliance_id = ?",
                   (ticks(-60), ticks(3600), ticks(3600), alliance))
    quest = lambda p, kind: next(q for q in mine(p)["quests"] if q["kind"] == kind)["progress"]
    foe = lambda p: {"id": mine(p)["war"]["enemies"][0]["memberId"]}

    check(me(a)["ties"] == [], "no part taken yet: nothing is tied")
    mine(b); battle_day(first); battle_day(second)
    check(err(a, "/alliance/checkin") is None and quest(a, "checkins") == 1, "a check-in counts for the first alliance's quests")
    check(err(a, "/alliance/boss/start") is None and err(a, "/alliance/boss/report", {"damage": 1000}) is None, "hit its boss")
    check(err(a, "/alliance/expedition/start") is None and err(a, "/alliance/expedition/report", {"won": True}) is None, "fight its expedition")
    check(err(a, "/alliance/war/start", foe(a)) is None and err(a, "/alliance/war/report", {"stars": 0}) is None, "attack in its war")
    check(err(a, "/alliance/boss/start") is None, "a boss fight begun and not reported")
    check(me(a)["ties"] == [] and me(a)["warAttacks"] == 1, "at home nothing is refused")

    move(a, second)
    ties = {t["activity"]: t["text"] for t in me(a)["ties"]}
    check(set(ties) == {"quests", "boss", "expedition", "war"} and all("[AAA]" in t for t in ties.values()), f"the other alliance: all four are tied ({ties})")
    hp, coins = mine(b)["boss"]["hp"], me(a)["coins"]
    check(err(a, "/alliance/boss/report", {"damage": 5000}) == ties["boss"] and mine(b)["boss"]["hp"] == hp, "the begun fight doesn't hit this boss")
    check(err(a, "/alliance/boss/start") == ties["boss"], "no boss attack")
    server.sql("UPDATE alliance_player SET json = json_set(json, '$.expeditionDay', '') WHERE player_id = ?", (a.id,))
    check(err(a, "/alliance/expedition/start") == ties["expedition"], "no expedition fight, the next day either")
    check(err(a, "/alliance/war/start", foe(a)) == ties["war"], "no war attack")
    check(err(a, "/alliance/win") is None and quest(b, "wins") == 0, "a campaign win doesn't count for these quests")
    server.sql("UPDATE alliance_shared SET json = json_set(json, '$.quests[0].progress', 99999) WHERE alliance_id = ?", (second,))
    check(err(a, "/alliance/quest/claim", {"index": 0}) == ties["quests"] and me(a)["coins"] == coins, "no claim of a quest others finished")
    server.sql("UPDATE alliance_shared SET json = json_set(json, '$.expeditionWins', 9) WHERE alliance_id = ?", (second,))
    check(err(b, "/alliance/expedition/start") is None and err(b, "/alliance/expedition/report", {"won": True}) is None, "the alliance clears a stage")
    check(len(me(b)["gifts"]) == 1 and me(a)["gifts"] == [], "its gift goes to its own players only")

    move(a, first)
    check(me(a)["ties"] == [] and me(a)["warAttacks"] == 1, "back home: nothing tied, the war attack still counts as used")
    left = mine(a)["boss"]["hp"]
    check(err(a, "/alliance/boss/report", {"damage": 1000}) is None and mine(a)["boss"]["hp"] == left - 1000, "the begun boss fight can be finished")
    check(err(a, "/alliance/expedition/start") is None and err(a, "/alliance/war/start", foe(a)) is None, "expedition and war go on")
    check(err(a, "/alliance/war/start", foe(a)) == "You have used your attacks in this war", "but no extra attacks")

    server.sql("UPDATE alliance_tie SET until_utc = '2026-01-01T00:00:00.0000000Z' WHERE player_id = ?", (a.id,))
    move(a, second)
    check(me(a)["ties"] == [] and err(a, "/alliance/boss/start") is None, "once it is over the player is free again")


run(test)
