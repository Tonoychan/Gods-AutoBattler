"""A rally on a tier 1 boss: four squads one after another, the boss's HP carrying over; it dies in a few rallies and
never heals. Rally times are moved into the past instead of waiting for the gather and the trip."""
import json, os, sys
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run

SQUAD = ["Shiva", "Durga", "Vishnu", "Ganga", "Lakshmi"]


def iso(t): return t.strftime("%Y-%m-%dT%H:%M:%S.%f0Z")


def rally(server, p, boss, allies):
    now = datetime.now(timezone.utc)
    joined = {"members": [{"name": n, "power": pw, "joinAtUtc": iso(now), "x": 1, "y": 1, "heroes": []} for n, pw in allies]}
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
        check(f["bossHp"] < hp - 100, f"the damage stays: {hp} -> {f['bossHp']}")
        hp = f["bossHp"]
        if f["won"]: break
    check(f["won"] and n <= 5, f"a small alliance kills it in {n} rallies")
    check(any(r["kind"] == "coins" and r["amount"] == 6000 for r in f["rewards"]), "Cerberus pays double coins")


if __name__ == "__main__":
    run(test)
