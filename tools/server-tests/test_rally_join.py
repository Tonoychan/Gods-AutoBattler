"""Real alliance members in a rally: joining, leaving, calling off, five squads at most, one fight that pays everybody (also when the
leader never asks), and bots only in Development. RALLY_BOTS=0 runs the second part, as every other environment has it.
Run from the repo root:  python -I tools/server-tests/test_rally_join.py"""
import json, os, subprocess, sys
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run

NO_BOTS = os.environ.get("RALLY_BOTS") == "0"
if NO_BOTS: os.environ["RallyBots"] = "false"
SQUAD = ["Shiva", "Durga", "Vishnu", "Isis", "Lakshmi"]
iso = lambda t: t.strftime("%Y-%m-%dT%H:%M:%S.%f0Z")
now = lambda: datetime.now(timezone.utc)
BOTS = json.dumps({"members": [{"name": f"Bot{i}", "power": 300, "joinAtUtc": "2026-01-01T00:00:00Z", "x": 1, "y": 1, "heroes": ["Athena", "Rama", "Isis"]} for i in range(8)]})


def loadout(): return json.dumps({"entries": [{"hero": h, "equipped": ["", ""]} for h in SQUAD]})
def start(p, boss, joined=""): return p.march(boss, rally=True, joinedJson=joined, heroesLoadout=loadout())
def join(p, m, ok=True, squad=0):
    return p.post("/world/march/start", {"squad": squad, "targetId": "", "townHallLevel": 25, "squadPower": 8000, "heroes": SQUAD, "heroesLoadout": loadout(), "rallyOf": m["id"]}, ok=ok)
def others(m): return [x["name"] for x in json.loads(m["joinedJson"])["members"]] if m["joinedJson"] else []
def mine(p): return p.post("/world/tick")["marches"]


def test(server):
    names = ["lead", "ann", "ben", "cat", "dan", "eve"]
    lead, ann, ben, cat, dan, eve = [Player(n).setup(tag="RJN", heroes=SQUAD) for n in names]
    foe = Player("foe").setup(tag="FOE", heroes=SQUAD)
    bosses = {b["level"]: b for b in lead.get("/world/map")["bosses"]}
    def clean(): server.sql("DELETE FROM world_march"); server.sql("DELETE FROM world_hero_down")
    def arrive(m):
        server.sql("UPDATE world_march SET start_utc = ?, arrive_utc = ?, back_utc = ? WHERE id = ? OR rally_of = ?",
                   (iso(now() - timedelta(seconds=9)), iso(now() - timedelta(seconds=1)), iso(now() + timedelta(seconds=30)), m["id"], m["id"]))

    if NO_BOTS:
        m = start(lead, bosses[1], BOTS)
        gather = (datetime.fromisoformat(m["start"][:19] + "+00:00") - now()).total_seconds()
        check(280 < gather <= 300 and others(m) == [], f"five minutes to join, no bots ({gather:.0f} s, {others(m)})")
        server.sql("UPDATE world_march SET start_utc = ?", (iso(now() - timedelta(seconds=1)),))
        t = lead.post("/world/tick")
        check(t["rallyFights"][0]["title"].startswith("Rally cancelled") and t["marches"] == [], "nobody joined: it doesn't go")
        m = start(lead, bosses[1], BOTS); join(ann, m); arrive(m)
        f = lead.post("/world/tick")["rallyFights"][0]
        check({s["name"] for s in f["squads"]} <= {"Your squad", "ann"}, "only real players fight")
        return

    # joining
    m = start(lead, bosses[1], BOTS)
    chat = lead.get("/world/chat?channel=alliance&sinceId=0")["messages"]
    check(chat and "I started a rally on T1" in chat[-1]["text"], "the alliance reads it in chat")
    check(len(others(m)) == 4 and all(n.startswith("Bot") for n in others(m)), "Development: bots take the four places")
    seen = next(o for o in ann.post("/world/tick")["others"] if o["march"]["id"] == m["id"])
    check(seen["march"]["rally"] and seen["ownerTag"] == "RJN", "an ally sees it gather")
    check(join(foe, m, ok=False)[1]["error"] == "not_same_alliance", "another alliance can't join")
    j = join(ann, m)
    check(j["rally"] and j["rallyOf"] == m["id"] and j["targetId"] == bosses[1]["id"] and (j["start"], j["arrive"]) == (m["start"], m["arrive"]), "ann goes with it, at the same time")
    check((j["fromX"], j["fromY"]) == (lead.x, lead.y), "from the leader's castle")
    check(others(mine(lead)[0])[0] == "ann" and len(others(mine(lead)[0])) == 4, f"she takes a bot's place: {others(mine(lead)[0])}")
    check(others(mine(ann)[0])[0] == "lead", "she sees the leader in it")
    check(join(ann, m, ok=False, squad=1)[1]["error"] == "already_rallying", "one rally at a time")
    check(not any(o["march"].get("rallyOf") for o in cat.post("/world/tick")["others"]), "the others see one march, not two")
    ann.post("/world/march/cancel-rally", {"marchId": j["id"]})
    check(mine(ann) == [] and "ann" not in others(mine(lead)[0]), "she can leave while it gathers")
    for p in (ann, ben, cat, dan): join(p, m)
    check(others(mine(lead)[0]) == ["ann", "ben", "cat", "dan"] and join(eve, m, ok=False)[1]["error"] == "rally_full", "five players: full, and no bots left")
    lead.post("/world/march/cancel-rally", {"marchId": m["id"]})
    t = ben.post("/world/tick")
    check(t["marches"] == [] and t["notices"][0]["title"] == "Rally called off", "called off: everybody is home and knows")
    check(join(ann, m, ok=False)[1]["error"] == "rally_gone", "nothing to join any more")

    # one fight for all; the leader never asks
    clean()
    m = start(lead, bosses[1]); join(ann, m); join(ben, m); arrive(m)
    before = {p.name: p.get("/wallet")["coins"] for p in (lead, ann, ben)}
    t = ann.post("/world/tick"); f = t["rallyFights"][0]
    check(f["won"] and f["rewards"] and sum(s["me"] for s in f["squads"]) <= 1, f"ann asks first: {f['title']}")
    check(server.sql("SELECT COUNT(*) FROM world_map_boss WHERE hp <= 0")[0][0] == 1, "the boss is dead, once")
    gain = {p.name: p.get("/wallet")["coins"] - before[p.name] for p in (lead, ann, ben)}
    check(len(set(gain.values())) == 1 and gain["ann"] == f["coins"] > 0, f"everybody is paid at once, the same: {gain}")
    back = t["marches"][0]
    check((back["fromX"], back["fromY"]) == (ann.x, ann.y) and back["fought"], "ann's squad walks to her own castle")
    g = ben.post("/world/tick")["rallyFights"][0]
    check(g["won"] and g["marchId"] != f["marchId"] and [s["damage"] for s in g["squads"]] == [s["damage"] for s in f["squads"]], "ben gets his own report of the same fight")
    h = lead.post("/world/tick")["rallyFights"][0]
    check(h["won"] and lead.get("/wallet")["coins"] - before["lead"] == gain["lead"], "the leader reads it later and isn't paid twice")
    check(ann.post("/world/tick")["rallyFights"] == [], "a report comes once")

    # a lost one: only each player's own fallen heroes go down
    clean()
    weak = Player("weak").setup(tag="RJN", heroes=SQUAD, level=1, rarity=0)
    m = start(lead, bosses[5]); join(weak, m); arrive(m)
    f = weak.post("/world/tick")["rallyFights"][0]
    down = {r[0] for r in server.sql("SELECT hero_id FROM world_hero_down WHERE player_id = ?", (weak.id,))}
    check(not f["won"] and f["downHeroes"] and down == set(f["downHeroes"]), f"the weak player's heroes fell: {len(down)}")
    server.sql("DELETE FROM world_hero_down")
    lead.post("/world/tick"); weak.post("/world/tick")
    check(not server.sql("SELECT 1 FROM world_hero_down WHERE player_id = ?", (weak.id,)), "asking again doesn't put them down again")

    # the leader's account is gone in the middle
    clean()
    m = start(lead, bosses[4]); join(ann, m); arrive(m)
    server.sql("DELETE FROM world_march WHERE id = ?", (m["id"],))
    f = ann.post("/world/tick")["rallyFights"][0]
    check(f["noFight"] and "called off" in f["lines"][0], "a rally without its leader sends the squad home")


run(test)
