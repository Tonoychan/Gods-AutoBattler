"""Campaign fights on the server (Docs/ServerRewards.md step 2b): the server builds both teams, fights, pays as the game
does (first clear, replay, loss), keeps the stars and the cleared level, and a full area's chest pays once.
Run from the repo root:  python -I tools/server-tests/test_campaign.py"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

levels = json.load(open(os.path.join(ROOT, "server", "campaign-levels.json"), encoding="utf-8-sig"))["levels"]
TEAM = ["Athena", "Durga", "Ganesha", "Zeus", "Brahma"]
loadout = lambda heroes: json.dumps({"entries": [{"hero": h, "equipped": ["", ""], "x": i % 2, "y": i // 2} for i, h in enumerate(heroes)]})


def test(server):
    fresh = lambda who: server.sql("update player_progress set highest_cleared = -1 where player_id = ?", (who.id,))   # the game's "none cleared"
    p = Player("hero").setup(heroes=TEAM)
    p.town(server)
    fresh(p)
    def fight(lvl, heroes=TEAM, who=p):
        status, r = who.post("/campaign/fight", {"level": lvl, "heroesLoadout": loadout(heroes)}, ok=False)
        if status == 200:
            assert r["wallet"]["seeded"] and r["heroes"]["owned"], r   # the state the game takes in
            r = r["fight"]
        return status, r
    xp = lambda who, h: next(x for x in who.get("/heroes")["progress"] if x["hero"] == h)
    w0 = p.get("/wallet")
    before = xp(p, "Athena")

    status, r = fight(0)
    check(status == 200 and r["won"] and r["coins"] == 100 and r["gems"] == 5 and r["xp"] == 60, f"level 1-1 won: 100 coins, 5 gems, 60 XP (the same on every stage) ({r.get('coins')}, {r.get('gems')}, {r.get('xp')})")
    w1 = p.get("/wallet")
    check(w1["coins"] == w0["coins"] + 100 and w1["gems"] == w0["gems"] + 5, "paid into the server wallet")
    a = xp(p, "Athena")
    check(a["level"] * 100000 + a["xp"] > before["level"] * 100000 + before["xp"] or a["level"] >= 60, "the team's heroes got the XP")
    check(r["highestCleared"] == 0 and r["starBits"] & 1 and p.get("/progress")["highestCleared"] == 0, f"cleared, with stars {r['starBits']}")
    right = r["record"]["right"]
    e0 = levels[0]["enemies"][0]
    check(len(right) == len(levels[0]["enemies"]) and right[0]["hero"] == e0["hero"] and right[0]["hp"] == e0["maxHealth"] and right[0]["attack"] == e0["attack"],
          f"the enemies are the level's: {right[0]['hero']} {right[0]['hp']} HP, attack {right[0]['attack']}")

    status, r = fight(0)
    check(status == 200 and r["won"] and r["replay"] and r["coins"] == 50 and r["gems"] == 0, f"a replay: half the coins, no gems ({r.get('coins')}, {r.get('gems')})")
    check(fight(5)[1].get("error") == "Clear the level before first", "no skipping ahead")
    check(fight(1, heroes=["Hanuman"])[1].get("error") == "You don't own one of these heroes", "only heroes the player owns")

    # a weak team loses: half the XP, no coins, nothing cleared
    q = Player("weakling").setup(heroes=["Hanuman"], level=1, rarity=0)
    q.town(server)
    fresh(q)
    status, r = fight(9, heroes=["Hanuman"], who=q)
    check(r.get("error") == "Clear the level before first", "a new player starts at the first level")
    status, r = fight(0, heroes=["Hanuman"], who=q)
    check(not r["won"], "one level-1 hero loses to five enemies")
    if not r["won"]:
        check(r["coins"] == 0 and r["xp"] == 30 and r["highestCleared"] == -1, f"a loss: no coins, half the XP ({r['xp']})")

    # a hero training at the Gurukul sits it out
    b = json.loads(server.sql("select buildings_json from player_progress where player_id = ?", (p.id,))[0][0])
    b["gurukul"] = [{"hero": "Zeus", "hours": 1, "starts": 1, "ends": 9 * 10**18, "xp": 1}]
    server.sql("update player_progress set buildings_json = ? where player_id = ?", (json.dumps(b), p.id))
    status, r = fight(1)
    check(status == 200 and "Zeus" not in [u["hero"] for u in r["record"]["left"]] and len(r["record"]["left"]) == 4, "Zeus is at the Gurukul: four fight")

    # the device can't push its own progress any more
    p.post("/progress/push", {"highestCleared": 99, "selectedLevel": 3, "stars": "{\"levels\":[7,7,7],\"chests\":[0]}", "buildings": "", "research": "", "quests": ""}, ok=False)
    check(p.get("/progress")["highestCleared"] <= 1, "a pushed cleared level is ignored")

    # a full area's chest: all 30 stars, once
    check(p.post("/campaign/chest", {"level": 0}, ok=False)[1].get("error") == "not_full", "not before every star")
    server.sql("update player_progress set stars_json = ? where player_id = ?", (json.dumps({"levels": [7] * 10, "chests": []}), p.id))
    c0 = p.get("/wallet")["coins"]
    status, r = p.post("/campaign/chest", {"level": 0}, ok=False)
    check(status == 200 and r["coins"] == 500 and p.get("/wallet")["coins"] == c0 + 500, "area 1's chest: 500 coins")
    check(p.post("/campaign/chest", {"level": 0}, ok=False)[1].get("error") == "already_opened", "once")


run(test)
