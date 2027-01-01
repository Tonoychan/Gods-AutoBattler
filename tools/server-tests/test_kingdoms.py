"""Several kingdoms (Docs/Events.md 5.3), here with room for two players each: newcomers join the newest, the next opens when it is full; maps, alliances, chat, marches,
event boards, sieges and tournaments are each kingdom's own.
Run from the repo root:  python -I tools/server-tests/test_kingdoms.py"""
import json, os, sys, tempfile
from datetime import datetime, timedelta, timezone
os.environ["KingdomSize"] = "2"
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
T0 = datetime.now(timezone.utc).replace(minute=0, second=0, microsecond=0)
data["events"]["schedule"] = [{"id": i, "type": t, "name": t, "startUtc": z(T0 - timedelta(hours=1)), "endUtc": z(T0 + timedelta(hours=60))}
                              for i, t in (("surge", "powerSurge"), ("hill", "liftGovardhan"), ("hunt", "treasureHunt"), ("ko", "kingdomKnockout"), ("duel", "allianceDuel"), ("dragon", "dragonFeast"), ("siege", "barbarianSiege"))]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)


def test(server):
    ann, bob, cem, dan, eva = [Player(n).setup(tag=t) for n, t in (("ann", "AAA"), ("bob", "BBB"), ("cem", "AAA"), ("dan", ""), ("eva", ""))]
    of = lambda p: p.get("/world/shard")["kingdom"]
    check([of(p) for p in (ann, bob, cem, dan, eva)] == ["Kingdom 1", "Kingdom 1", "Kingdom 2", "Kingdom 2", "Kingdom 3"], "two each, then the next one opens")
    check([r[0] for r in server.sql("SELECT id FROM kingdom ORDER BY number")] == ["dev-1", "k2", "k3"], "three kingdoms")

    # ---- the map
    names = lambda p: {c["name"] for c in p.get("/world/map")["castles"] if c["realPlayer"]}
    check(names(ann) == {"bob"} and names(cem) == {"dan"} and names(eva) == set(), "everybody sees their own kingdom's castles")
    spots = lambda p: {(s["id"], s["x"], s["y"]) for s in p.get("/world/map")["sites"]}
    check(len(spots(ann)) == len(spots(cem)) and len(spots(ann) & spots(cem)) < 60, "each map is its own")
    start = lambda p, target: p.post("/world/march/start", {"squad": 0, "targetId": target, "fromX": p.x, "fromY": p.y, "toX": 50, "toY": 50, "townHallLevel": 25, "squadPower": 8000, "accountPower": 1000, "heroes": p.heroes}, ok=False)
    check(start(ann, "u:" + cem.id)[0] != 200 and ann.post("/world/scout", {"targetId": "u:" + cem.id}, ok=False)[0] != 200, "no march to and no Hamsa over a castle of another kingdom")
    check(ann.post("/world/scout", {"targetId": "u:" + bob.id}, ok=False)[0] == 200, "in the own one it flies")
    m = next(s for s in cem.get("/world/map")["sites"] if s["id"] == "m0")
    cem.march(m)
    check(len(dan.post("/world/tick")["others"]) == 1 and ann.post("/world/tick")["others"] == [], "marches are seen in their own kingdom only")

    # ---- alliances and chat
    tags = lambda p: {a["tag"] for a in p.get("/alliance/browse")["alliances"] if not a["id"].startswith("bot")}
    check(tags(ann) == {"BBB"} and tags(dan) == {"AAA"} and tags(eva) == set(), "the same tag in two kingdoms, each lists its own")
    first = ann.get("/alliance")["mine"]["id"]
    check(dan.post("/alliance/join", {"allianceId": first}, ok=False)[1]["error"] == "That alliance no longer exists", "nobody joins an alliance of another kingdom")
    ann.post("/world/chat/send", {"shardId": "k2", "channel": "global", "senderName": "ann", "text": "hi"})
    said = lambda p: [x["text"] for x in p.get("/world/chat?shardId=dev-1&channel=global&sinceId=0")["messages"]]
    check(said(bob) == ["hi"] and said(cem) == [], "world chat is the kingdom's, whatever the game sends")

    # ---- events
    for p, n in ((ann, 700), (bob, 300), (cem, 500)): p.post("/debug/event-points", {"points": n})
    board = lambda p: [(r["name"].split(" ")[0], r["score"]) for r in p.post("/events/power-surge")["state"]["total"]["rows"]]
    check(board(ann) == [("ann", 700), ("bob", 300)] and board(cem) == [("cem", 500)] and board(eva) == [], "a board for each kingdom")
    hill = lambda p: p.post("/events/govardhan")["state"]
    ann.post("/debug/govardhan", {"points": 100})
    check(hill(bob)["total"] - hill(cem)["total"] >= 100 and hill(eva)["goal"] == hill(ann)["goal"] > 0, "each lifts its own hill, to the same fixed goal (50 players x 250 points since 2026-12-26)")
    sites = lambda p: {s["id"] for s in p.post("/events/treasureHunt")["state"]["sites"]}
    a, c = sites(ann), sites(cem)
    check(a and c and not a & c and sites(ann) == a, "own dig sites, and one kingdom's don't clear the other's away")
    check(start(ann, sorted(c)[0])[0] != 200, "no digging in another kingdom")
    check(ann.post("/events/allianceDuel")["state"] and cem.post("/events/allianceDuel")["state"], "each pairs its own alliances")
    pairs = dict(server.sql("SELECT alliance_id, foe_id FROM alliance_duel"))
    second = cem.get("/alliance")["mine"]["id"]
    check(pairs[first] == bob.get("/alliance")["mine"]["id"] and pairs[second].startswith("bot:"), "a rival from the own kingdom")
    for p in (ann, cem): p.post("/world/tick")
    check(server.sql("SELECT COUNT(DISTINCT board_key) FROM event_claim WHERE owner_id = '*dragon'")[0][0] == 2, "a dragon in each")
    for p in (ann, bob, cem): p.town(server, {"TownHall": 5})
    for p in (ann, bob, cem): p.post("/events/kingdomKnockout/team", {"heroesLoadout": json.dumps([{"Hero": h, "Equipped": []} for h in p.heroes])})
    ko = lambda p: p.post("/events/kingdomKnockout")["state"]
    ann.post("/debug/knockout", {"action": "next"})
    check(ko(ann)["players"] == 2 and ko(ann)["phase"] == "rounds" and ko(cem)["players"] == 1 and ko(cem)["phase"] == "signup", "a tournament in each, on its own")
    cem.post("/debug/siege", {"action": "start"})
    check(dan.post("/world/tick")["siege"] is None and cem.post("/world/tick")["siege"]["wave"] >= 1 and ann.post("/world/tick")["siege"] is None, "a siege in one of them")

    # ---- the end: who asks first pays their own kingdom's boards only
    ann.post("/debug/events", {"action": "endAll"})
    a = [m["title"] for m in ann.get("/events/active")["mails"]]
    check(any("rank #1" in t for t in a), f"kingdom 1 is paid: {a}")
    open_ = lambda: server.sql("SELECT COUNT(*) FROM event_board WHERE settled = 0 AND board_key LIKE 'surge%~k2~%'")[0][0]
    server.sql("UPDATE event_board SET ends_utc = '2020-01-01T00:00:00.0000000Z' WHERE board_key LIKE '%~k2~%'")
    ann.get("/events/active"); before = open_(); c = [m["title"] for m in cem.get("/events/active")["mails"]]
    check(before > 0 and open_() == 0 and any("rank #1" in t for t in c), f"then kingdom 2, by its own player: {c}")

    # ---- places: who left before they saw the map makes room again
    ghost = Player("ghost"); ghost.post("/wallet/bootstrap", {"coins": 1, "gems": 1})
    check(server.sql("SELECT shard_id, x FROM world_player_castle WHERE player_id = ?", (ghost.id,)) == [("k3", -1)], "a newcomer has a kingdom at once, a castle later")
    server.sql("UPDATE world_player_castle SET updated_utc = '2020-01-01T00:00:00.0000000Z' WHERE player_id = ?", (ghost.id,))
    check(of(Player("fay")) == "Kingdom 3" and of(Player("gil")) == "Kingdom 4", "their place is given to the next one")
    check(of(ann) == "Kingdom 1" and of(ghost) == "Kingdom 3", "nobody moves")

    # ---- the cheat
    check(dan.post("/debug/kingdom", {"action": "new"})["kingdom"] == "Kingdom 5" and of(dan) == "Kingdom 5" and names(cem) == set() and dan.post("/debug/kingdom", {"action": "first"})["kingdom"] == "Kingdom 1" and of(dan) == "Kingdom 1" and "dan" in names(ann), "the debug menu can open a new one")


run(test, FILE)
