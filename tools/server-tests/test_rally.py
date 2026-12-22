"""A rally on a tier 1 boss: four squads one after another, the boss's HP carrying over; it dies in a few rallies and
never heals. Rally times are moved into the past instead of waiting for the gather and the trip."""
import json, os, sys
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run

SQUAD = ["Shiva", "Durga", "Vishnu", "Isis", "Lakshmi"]


def iso(t): return t.strftime("%Y-%m-%dT%H:%M:%S.%f0Z")


def rally(server, p, boss, allies):
    now = datetime.now(timezone.utc)
    joined = {"members": [{"name": n, "power": pw, "joinAtUtc": iso(now), "x": 1, "y": 1, "heroes": ["Athena", "Rama", "Isis"]} for n, pw in allies]}
    server.sql("delete from world_march")
    server.sql("delete from world_hero_down")
    m = p.march(boss, rally=True, joinedJson=json.dumps(joined), squadPower=2342,
                heroesLoadout=json.dumps({"entries": [{"hero": h, "equipped": ["", ""]} for h in SQUAD]}))
    server.sql("update world_march set start_utc = ?, arrive_utc = ? where id = ?", (iso(now + timedelta(seconds=1)), iso(now), m["id"]))
    f, _ = p.wait_fight(m["id"], "rallyFights", timeout=20)
    return f


def test(server):
    p = Player("leader").setup(tag="RLY", heroes=SQUAD, level=6, rarity=0)
    bosses = p.get("/world/map")["bosses"]
    t1 = {b["name"]: b for b in bosses if b["level"] == 1}
    check(all(b["maxHp"] == 3500 for b in t1.values()), "every tier 1 boss has 3,500 HP")
    check(max(b["maxHp"] for b in bosses) > 85000, "tier 5 stays near 88,000")
    allies = [("Arjun99", 2300), ("DhruvBolt", 2200), ("DhruvStar", 2100)]
    boss, hp, n = t1["Cerberus"], 3500, 0
    while n < 8:
        f = rally(server, p, boss, allies)
        n += 1
        print("      ", f["title"], f["damageLines"], f["bossHp"])
        check(len(f["damageLines"]) == 4 or f["won"], "four squads fight, strongest first")
        check(sum(s["damage"] for s in f["squads"]) == hp - f["bossHp"] and sum(s["me"] for s in f["squads"]) == 1, "each squad's damage adds up")
        check(f["bossHp"] < hp - 100, f"the damage stays: {hp} -> {f['bossHp']}")
        hp = f["bossHp"]
        if f["won"]: break
    check(f["won"] and n <= 5, f"a small alliance kills it in {n} rallies")
    check(any(r["kind"] == "coins" and r["amount"] == 6000 for r in f["rewards"]), "Cerberus pays double coins")

    f = rally(server, p, next(b for b in bosses if b["level"] == 5), [(f"Ally{i}", 2000) for i in range(8)])
    check(len(f["squads"]) == 5, f"five squads at most ({len(f['squads'])} of 9 fought)")
    down = {r[0] for r in server.sql("select hero_id from world_hero_down where player_id = ?", (p.id,))}
    check(f["downHeroes"] and down == set(f["downHeroes"]), f"weak heroes fell to a tier 5: {f['downHeroes']} are down")
    strong = Player("strong").setup(tag="RLY", heroes=SQUAD, level=60, rarity=5)
    f = rally(server, strong, next(b for b in bosses if b["level"] == 5), [("Ally", 2000)])
    check(not f["won"] and f["downHeroes"] == [] and not server.sql("select 1 from world_hero_down where player_id = ?", (strong.id,)),
          "a squad still standing after 30 rounds lost the rally but nobody is down")

    # calling a rally off while it gathers
    server.sql("delete from world_march")
    server.sql("delete from world_hero_down")   # the tier 5 rally lost
    m = p.march(t1["Hydra"], rally=True, joinedJson="")
    other = Player("other").setup(tag="RLY")
    status, r = other.post("/world/march/cancel-rally", {"marchId": m["id"]}, ok=False)
    check(status == 400 and r["error"] == "no_rally", "only its leader can call it off")
    p.post("/world/march/cancel-rally", {"marchId": m["id"]})
    check(p.post("/world/tick")["marches"] == [], "called off: the squad is home")
    m = p.march(t1["Hydra"], rally=True, joinedJson="")
    server.sql("update world_march set start_utc = ? where id = ?", (iso(datetime.now(timezone.utc) - timedelta(seconds=1)), m["id"]))
    status, r = p.post("/world/march/cancel-rally", {"marchId": m["id"]}, ok=False)
    check(status == 400 and r["error"] == "rally_set_off", "too late once it has set off")


if __name__ == "__main__":
    run(test)
