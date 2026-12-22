"""Battle Honors (Docs/Events.md 3.1): points for map fights, a quarter for weak castles, chests, the two boards and their prizes.
Run from the repo root:  python -I tools/server-tests/test_battle_honors.py"""
import json, os, sys, tempfile
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, STRONG, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
now = datetime.now(timezone.utc)
data["events"]["schedule"] = [{"id": "battle_honors", "type": "battleHonors", "name": "Battle Honors", "startUtc": z(now - timedelta(hours=1)), "endUtc": z(now + timedelta(days=3))}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)


def test(server):
    a, mate, foe, lone = Player("honA").setup(tag="AAA"), Player("honMate").setup(tag="AAA"), Player("honFoe").setup(tag="BBB"), Player("honLone").setup()
    state = lambda p: p.post("/events/battleHonors")["state"]
    score = lambda p: state(p)["players"]["score"]
    clans = lambda p: {r["name"]: r["score"] for r in state(p)["alliances"]["rows"]}
    s = state(a)
    check(len(s["tiers"]) == 5 and {i["kind"]: i["points"] for i in s["items"]} == {"castleWin": 100, "defenceWin": 80, "rallyWin": 50, "buildingWin": 40, "beastKill": 10}, "five chests, five kinds of fight")
    check("70%" in s["weak"] and "25%" in s["weak"], s["weak"])
    check(state(lone)["note"].startswith("Join an alliance"), "without an alliance the screen says so")

    # a beast
    site = next(x for x in a.get("/world/map")["sites"] if x["kind"] == 0 and x["level"] <= 5)
    server.sql("UPDATE world_map_site SET x = ?, y = ? WHERE site_id = ?", (a.x + 1, a.y, site["id"]))
    fight, _ = a.wait_fight(a.march({"id": site["id"], "x": a.x + 1, "y": a.y}, heroes=STRONG)["id"], "pveFights")
    check(fight["won"] and score(a) == 10 and "+10 Battle Honors points" in fight["lines"], f"a beast: 10 points, and the report says it ({score(a)})")

    server.sql("DELETE FROM world_march")   # the squad is home at once

    # castles: an empty one is much weaker, a strong one defends
    server.sql("UPDATE world_player_castle SET shield_until_utc = NULL, defence_json = '[]', x = ?, y = ? WHERE player_id = ?", (a.x + 2, a.y, foe.id))
    fight, _ = a.wait_fight(a.march({"id": "u:" + foe.id, "x": a.x + 2, "y": a.y}, squad=1)["id"], "castleFights")
    check(fight["won"] and score(a) == 35, f"a castle without defence: 25, not 100 ({score(a)})")
    server.sql("UPDATE world_player_castle SET shield_until_utc = NULL, defence_json = ?, x = ?, y = ? WHERE player_id = ?",
               (json.dumps([{"Hero": h, "Equipped": []} for h in STRONG]), foe.x + 1, foe.y, mate.id))
    server.sql("DELETE FROM world_hero_down")
    fight, _ = foe.wait_fight(foe.march({"id": "u:" + mate.id, "x": foe.x + 1, "y": foe.y}, heroes=STRONG[:1])["id"], "castleFights")
    check(not fight["won"] and score(mate) == 80 and score(foe) == 0, "a castle that holds: 80 for its owner, nothing for the attacker")
    check([(n["text"], n["points"]) for n in state(a)["fights"]] == [("honFoe, much weaker", 25), (fight_name(state(a)), 10)], f"the last fights: {state(a)['fights']}")

    # the alliances: members' points together, one alliance a player
    check(clans(a) == {"[AAA] Team AAA": 115} and state(a)["alliances"]["rows"][0]["me"], f"the alliance has both players' points: {clans(a)}")
    def move(p, tag):
        p.post("/alliance/leave")
        server.sql("DELETE FROM alliance_left WHERE player_id = ?", (p.id,))
        p.post("/alliance/join", {"allianceId": next(x for x in p.get("/alliance/browse")["alliances"] if x["tag"] == tag)["id"]})
    points = lambda p, n: p.post("/debug/battle-honors", {"points": n})
    move(a, "BBB")
    check("[AAA]" in state(a)["note"], state(a)["note"])
    points(a, 500)
    check(score(a) == 535 and clans(a) == {"[AAA] Team AAA": 115}, "in another alliance: own points go on, no alliance gets them")
    points(foe, 60)
    check(clans(a)["[BBB] Team BBB"] == 60, "the others there score for it")
    move(a, "AAA")
    points(a, 100)
    check(state(a)["note"] == "" and clans(a)["[AAA] Team AAA"] == 215, "back in the first one it goes on")

    # chests
    check(a.post("/events/battleHonors/claim", {"points": 1000}, ok=False)[1]["error"] == "Not enough points yet", "a chest too far")
    r = a.post("/events/battleHonors/claim", {"points": 600})
    check(len(r["rewards"]) == 3 and a.post("/events/battleHonors/claim", {"points": 600}, ok=False)[1]["error"] == "Already claimed", "a chest, once")
    card = next(e for e in a.get("/events/active")["events"] if e["type"] == "battleHonors")
    check((card["score"], card["goal"], card["claimable"]) == (635, 1000, 2), f"its card: {card}")
    a.post("/debug/events", {"action": "rivals"})
    check(len(state(a)["alliances"]["rows"]) == 22 and any(n.endswith("'s Clan") for n in clans(a)), "made-up players and alliances for a look")
    server.sql("DELETE FROM event_score WHERE owner_id LIKE 'rival:%'")

    # the end: chests, player ranks and alliance ranks by Mail, the last also for one who left
    move(mate, "BBB")
    a.post("/debug/events", {"action": "endAll"})
    mails = {p.name: [m["title"] for m in p.get("/events/active")["mails"]] for p in (a, mate, foe, lone)}
    check(mails["honA"] == ["Battle Honors: rank #1", "Battle Honors: your alliance is #1"], f"both prizes: {mails['honA']}")
    check(mails["honMate"][1:] == ["Battle Honors: your alliance is #1"], f"the one who left gets the first alliance's, only: {mails['honMate']}")
    check(mails["honFoe"][1:] == ["Battle Honors: your alliance is #2"] and mails["honLone"] == [], f"the others: {mails['honFoe']}, {mails['honLone']}")
    check(a.get("/events/active")["mails"] == [] and a.post("/events/battleHonors", ok=False)[0] == 400, "paid once, and it is over")


def fight_name(s): return s["fights"][1]["text"]


run(test, FILE)
