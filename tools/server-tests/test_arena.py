"""The Arena on the server (Docs/ServerRewards.md step 3a): one ladder per kingdom, players and bots up to 50; attacks
are real fights on offered rivals, once a day each, within today's fights; a lost defence costs the points and sends
a notice with the replay; bots fight once a day; the week's chest goes by rank, once.
Run from the repo root:  python -I tools/server-tests/test_arena.py"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run

STRONG = ["Athena", "Durga", "Ganesha", "Zeus", "Brahma"]
lineup = lambda heroes: json.dumps({"entries": [{"hero": h, "equipped": ["", ""], "x": i % 2, "y": i // 2} for i, h in enumerate(heroes)]})


def test(server):
    a = Player("champ").setup(heroes=STRONG)
    b = Player("rookie").setup(heroes=["Hanuman", "Ganesha"], level=1, rarity=0)
    for p in (a, b):
        p.town(server, levels={"TownHall": 4}, cleared=10)
        p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    state = lambda p: p.get("/arena")
    def season():
        k = server.sql("select state_key, json from arena_state where state_key like 'season:%'")[0]
        return k[0], json.loads(k[1])
    def put(key, data): server.sql("update arena_state set json = ? where state_key = ?", (json.dumps(data), key))
    def player(p): return json.loads(server.sql("select json from arena_state where state_key = ?", ("player:" + p.id,))[0][0])

    sa = state(a); sb = state(b)
    check(len(sb["board"]) == 50 and sum(1 for f in sb["board"] if f["real"]) == 2 and sa["attacksLeft"] == 5, f"one ladder: 2 players + 48 bots, 5 fights a day ({len(sb['board'])})")
    check(a.post("/arena/lineup", {"heroesLoadout": lineup(["Hanuman"])}, ok=False)[1].get("error") == "You don't own one of these heroes", "only owned heroes")
    a.post("/arena/lineup", {"heroesLoadout": lineup(STRONG)})
    b.post("/arena/lineup", {"heroesLoadout": lineup(["Hanuman", "Ganesha"])})

    sa = state(a)
    foe = next(r for r in sa["rivals"] if not next(f for f in sa["board"] if f["id"] == r)["real"])
    status, r = a.post("/arena/fight", {"foe": foe}, ok=False)
    check(status == 200 and r["record"] and r["state"]["attacksLeft"] == 4 and (r["won"] and r["state"]["points"] == 5 or not r["won"]), f"a real fight on a bot: won {r.get('won')}, {r['state']['points']} points")
    check(a.post("/arena/fight", {"foe": foe}, ok=False)[1].get("error") == "You already fought them today", "each rival once a day")
    far = next(f["id"] for f in reversed(r["state"]["board"]) if f["id"] not in r["state"]["rivals"] and not f["player"])
    check(a.post("/arena/fight", {"foe": far}, ok=False)[1].get("error") == "They're too far from your rank", "not someone far from your rank")

    # player against player: bring the rookie next to the champion, then attack
    key, s = season()
    pa, pb = player(a), player(b)
    pb["points"] = pa["points"]
    put("player:" + b.id, pb)
    for bot in s["bots"]: bot["points"] = 0 if bot["points"] >= pa["points"] else bot["points"]
    put(key, s)
    sa = state(a)
    if b.id not in sa["rivals"]: a.post("/arena/reroll", ok=False); sa = state(a)
    if b.id in sa["rivals"]:
        before = player(b)["points"]
        status, r = a.post("/arena/fight", {"foe": b.id}, ok=False)
        notes = b.post("/world/tick").get("notices") or []
        lost = r["won"] and player(b)["points"] == max(0, before - 5)
        check(status == 200 and (lost or not r["won"]) and any("Arena" in n["body"] or "Arena" in n["title"] for n in notes) and any(n.get("replayId") for n in notes),
              f"the rookie's defence {'lost' if r['won'] else 'held'}: a notice with the replay, points {before} -> {player(b)['points']}")
    else:
        check(False, "the rookie wasn't offered to the champion")

    # the bots fight the days that ended
    key, s = season()
    before = sum(bot["points"] for bot in s["bots"])
    s["simulatedDay"] = "2026-01-01"
    put(key, s)
    state(a)
    _, s = season()
    check(sum(bot["points"] for bot in s["bots"]) != before or any(bot["wins"] for bot in s["bots"]), "bots fought the days that ended")

    # a new week: each player's chest by rank, once
    rank = state(a)["rank"]
    key, s = season()
    s["season"] = "2026-01-05"
    put(key, s)
    for p in (a, b):
        pp = player(p); pp["season"] = "2026-01-05"; put("player:" + p.id, pp)   # the players were on that week too
    sa = state(a)
    check(sa["chests"] and sa["chests"][0]["rank"] == rank and sa["points"] == 0, f"a new week: last week's chest (#{rank}), points from 0")
    w = a.get("/wallet")
    status, r = a.post("/arena/chest", ok=False)
    paid = r["claim"]["results"] if status == 200 else r
    check(status == 200 and (paid or rank > 25) and (a.get("/wallet")["coins"] > w["coins"] or rank > 25), f"the chest pays: {[(x['kind'], x['amount']) for x in paid] if status == 200 else paid}")
    check(a.post("/arena/chest", ok=False)[1].get("error") == "no_chest", "once")


run(test)
