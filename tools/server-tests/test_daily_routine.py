"""The 15-minute daily loop (Docs/RetentionPlan.md step 7): the idle chest and Arena fights count for the daily quests,
the daily list adds up to 100 points, and the last chest pays a free 10-summon on top of its coins and shards.
Run from the repo root:  python -I tools/server-tests/test_daily_routine.py"""
import datetime, json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

STRONG = ["Athena", "Durga", "Ganesha", "Zeus", "Brahma"]
lineup = lambda heroes: json.dumps({"entries": [{"hero": h, "equipped": ["", ""], "x": i % 2, "y": i // 2} for i, h in enumerate(heroes)]})


def test(server):
    bp = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8-sig"))
    catalog = {q["id"]: q for q in bp["questCatalog"]}
    daily = bp["dailyQuestIds"]
    check(sum(catalog[i]["points"] for i in daily) == 100, "the daily list adds up to 100 points")
    check({"idle", "arena", "map"} <= {catalog[i]["kind"] for i in daily}, "it covers the idle chest, the Arena and the World Map")

    p = Player("routine").setup(heroes=STRONG)
    p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    p.town(server, levels={"TownHall": 4}, cleared=10)
    count = lambda kind: next((c["count"] for c in p.get("/quests?tzMinutes=0")["state"]["daily"]["progress"] if c["id"] == kind), 0)

    p.get("/idle")
    ago = (datetime.datetime.now(datetime.timezone.utc) - datetime.timedelta(hours=2)).isoformat()
    server.sql("UPDATE idle_chest SET since_utc = ? WHERE player_id = ?", (ago, p.id))
    p.post("/idle/claim", {})
    check(count("idle") == 1, "opening the idle chest counts")

    p.post("/arena/lineup", {"heroesLoadout": lineup(STRONG)})
    foe = next(f["id"] for f in p.get("/arena")["board"] if f.get("id") and f["id"] != p.id)
    status, fr = p.post("/arena/fight", {"foe": foe}, ok=False)
    check(status == 200 and count("arena") == 1, "an Arena fight counts")

    # every daily quest claimed today: the last chest (100 points) pays coins, shards and ten summons
    local = datetime.datetime.now(datetime.timezone.utc).strftime("d%Y%m%d")   # tzMinutes=0
    for q in daily:
        server.sql("INSERT INTO reward_claim (player_id, source, claim_key, created_utc) VALUES (?, 'quest', ?, ?)", (p.id, f"{local}:{q}", ago))
    status, r = p.post("/quests/chest", {"tab": "daily", "index": 4, "tzMinutes": 0}, ok=False)
    results = (r.get("claim") or {}).get("results") or []
    check(status == 200 and len(results) >= 12, f"the last chest: coins, shards and 10 summons ({len(results)} results)")


run(test)
