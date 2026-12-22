"""Every server fight is kept so it can be watched again: a beast, a castle and each squad of a rally.
REPLAY_DUMP=<dir> also writes the records there, to check in Unity (Play mode) that they end the same: Replays.Check."""
import itertools, json, os, sys
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run

SKILLS = json.load(open(os.path.join(os.path.dirname(__file__), "..", "..", "server", "skill-combat.json"), encoding="utf-8-sig"))["skills"]
EQUIP = [s["id"] for s in SKILLS if s["id"][0].isdigit()]   # the others are signature skills


def iso(t): return t.strftime("%Y-%m-%dT%H:%M:%S.%f0Z")


def test(server):
    p = Player("watcher").setup(tag="RPL", level=25, rarity=2)
    foe = Player("target").setup(level=22, rarity=2)
    world = p.get("/world/map")
    skill = itertools.cycle(EQUIP)

    def fight(target, key, **extra):
        server.sql("delete from world_march")
        server.sql("delete from world_hero_down")
        cells = [(3, 0), (0, 0), (1, 1), (0, 3), (2, 2)]
        entries = [{"hero": h, "equipped": [next(skill), next(skill)], "x": x, "y": y} for h, (x, y) in zip(p.heroes, cells)]
        m = p.march(target, heroesLoadout=json.dumps({"entries": entries}), **extra)
        now = datetime.now(timezone.utc)
        server.sql("update world_march set start_utc = ?, arrive_utc = ? where id = ?", (iso(now - timedelta(seconds=9)), iso(now), m["id"]))
        return p.wait_fight(m["id"], key, timeout=20)[0], cells

    def kept(replay_id, what):
        r = p.get("/world/replay/" + replay_id)
        check(r["outcome"] and r["rounds"] > 0 and len(r["left"]) == len(r["leftHp"]) and len(r["right"]) == len(r["rightHp"]), f"{what}: kept ({r['outcome']} in {r['rounds']})")
        if os.environ.get("REPLAY_DUMP"):
            with open(os.path.join(os.environ["REPLAY_DUMP"], replay_id + ".json"), "w", encoding="utf-8") as f: json.dump(r, f)
        return r

    sites = {s["name"]: s for s in world["sites"] if 10 <= s["level"] <= 25 or "Point" in s["name"]}   # one of each kind
    check(len(sites) > 9, f"{len(sites)} kinds of beasts and points")
    for site in sites.values():
        f, cells = fight(site, "pveFights")
        r = kept(f["replayId"], f["title"])
        check([(u["x"], u["y"]) for u in r["left"]] == cells, "heroes stand where the player put them")
    server.sql("update world_player_castle set shield_until_utc = null")   # a new castle starts shielded
    bot = max((c for c in world["castles"] if not c["realPlayer"] and not c["shieldUntilUtc"]), key=lambda c: c["power"])
    for castle in ({"id": "u:" + foe.id, "x": foe.x, "y": foe.y}, bot):
        f, _ = fight(castle, "castleFights")
        kept(f["replayId"], f["title"])
        if castle is not bot:   # the attacked player hears of it, with the fight to watch
            n = [n for n in foe.post("/world/tick")["notices"] if n["replayId"] == f["replayId"]]
            check(len(n) == 1 and "watcher" in n[0]["title"], f"the defender's notice: {n}")
    bosses = {b["name"]: b for b in world["bosses"]}
    check(len(bosses) == 6, f"{len(bosses)} kinds of rally bosses")
    for boss in bosses.values():
        now = datetime.now(timezone.utc)
        joined = {"members": [{"name": "Ally", "power": 2300, "joinAtUtc": iso(now - timedelta(seconds=60)), "x": 1, "y": 1, "heroes": ["Athena", "Rama", "Isis"]}]}
        f, _ = fight(boss, "rallyFights", rally=True, tag="RPL", joinedJson=json.dumps(joined))
        check(len(f["squads"]) > 0, f"{f['title']}: {len(f['squads'])} squads fought {f['lines']}")
        for s in f["squads"]: kept(s["replayId"], f"T{boss['level']} {boss['name']}, {s['name']}")
    status, _ = p.call("GET", "/world/replay/fnope", ok=False)
    check(status == 404, "an unknown replay is not found")


if __name__ == "__main__":
    run(test)
