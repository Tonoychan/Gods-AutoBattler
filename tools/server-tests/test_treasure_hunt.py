"""Treasure Hunt (Docs/Events.md 3.3): dig sites come up and refill each day, a Hamsa shows what a site is only once it is there, a squad digs
half an hour, guards are fought first, five digs a day, one dig a site, and the server pays when the digging ends.
Run from the repo root:  python -I tools/server-tests/test_treasure_hunt.py"""
import json, os, sys, tempfile
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
now = lambda: datetime.now(timezone.utc)
iso = lambda t: t.strftime("%Y-%m-%dT%H:%M:%S.%f0Z")
data["events"]["schedule"] = [{"id": "hunt", "type": "treasureHunt", "name": "Treasure Hunt", "startUtc": z(now() - timedelta(hours=1)), "endUtc": z(now() + timedelta(days=3))}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
SQUAD = ["Shiva", "Durga", "Vishnu", "Isis", "Lakshmi"]
LOAD = json.dumps({"entries": [{"hero": h, "equipped": ["", ""]} for h in SQUAD]})
POOR, RICH, GUARDED = 0, 1, 2


def test(server):
    a, b, low = Player("a").setup(heroes=SQUAD), Player("b").setup(heroes=SQUAD), Player("low").setup(heroes=SQUAD, level=8, rarity=0)
    state = lambda p: p.post("/events/treasureHunt")["state"]
    hint_of = lambda i: server.sql("SELECT hint FROM dig_site WHERE id = ?", (i,))[0][0]
    debug = lambda p, what: p.post("/debug/treasure-hunt", {"action": what})
    tick = lambda p: p.post("/world/tick")
    def home(): server.sql("DELETE FROM world_march"); server.sql("DELETE FROM world_hero_down")
    def send(p, site, ok=True, squad=0, **kw):
        r = p.post("/world/march/start", {"squad": squad, "targetId": site, "townHallLevel": 25, "squadPower": 8000, "heroes": SQUAD, "heroesLoadout": LOAD, **kw}, ok=ok)
        return r if ok else r[1].get("error")
    def arrive(m, ago=1): server.sql("UPDATE world_march SET start_utc = ?, arrive_utc = ?, back_utc = ? WHERE id = ?",
                                     (iso(now() - timedelta(seconds=ago + 20)), iso(now() - timedelta(seconds=ago)), iso(now() - timedelta(seconds=ago - 20)), m["id"]))
    wallet = lambda p: p.get("/wallet")

    # the sites
    s = state(a)
    ids = [x["id"] for x in s["sites"]]
    check(len(ids) == 30 and s["left"] == 30 and s["used"] == 0 and s["perDay"] == 5, "30 sites, no dig used of 5")
    check(all(x["hint"] == -1 and x["heroes"] == [] and x["power"] == 0 for x in s["sites"]), "nobody knows what they are, nothing gives it away")
    check([x["id"] for x in state(b)["sites"]] == ids, "the same sites for everybody")
    m = a.get("/world/map")
    m = m.get("map", m)
    others = [(c["x"], c["y"], 3) for c in m["castles"]] + [(c["x"], c["y"], 2) for c in m["sites"] + m["bosses"]]
    check(all(abs(x["x"] - o[0]) > o[2] or abs(x["y"] - o[1]) > o[2] for x in s["sites"] for o in others), "on free ground")
    kinds = {k: [i for i in ids if hint_of(i) == k] for k in (POOR, RICH, GUARDED)}
    for i, k in zip(ids, [RICH] * 8 + [POOR] * 8 + [GUARDED] * 14): server.sql("UPDATE dig_site SET hint = ? WHERE id = ?", (k, i))   # a known mix
    rich, poor, guarded = ids[:8], ids[8:16], ids[16:]
    check(all(kinds.values()), f"poor, rich and guarded ones ({[len(v) for v in kinds.values()]})")

    # scouting
    site = lambda p, i: next((x for x in state(p)["sites"] if x["id"] == i), None)
    a.post("/events/treasureHunt/scout", {"targetId": rich[0]})
    check(site(a, rich[0])["hint"] == -1, "the Hamsa is still on its way")
    check(a.post("/events/treasureHunt/scout", {"targetId": rich[1]}, ok=False)[1]["error"] == "hamsa_out", "one Hamsa at a time")
    there = lambda: server.sql("UPDATE dig_scout SET seen_utc = ?", (iso(now() - timedelta(seconds=1)),))
    there()
    check(site(a, rich[0])["hint"] == RICH and site(b, rich[0])["hint"] == -1, "then its player knows, nobody else")
    a.post("/events/treasureHunt/scout", {"targetId": guarded[0]}); low.post("/events/treasureHunt/scout", {"targetId": guarded[0]}); there()
    g, gl = site(a, guarded[0]), site(low, guarded[0])
    check(g["hint"] == GUARDED and len(g["heroes"]) == 5 and gl["heroes"] == g["heroes"] and gl["power"] < g["power"], f"guards as strong as the player allows: {g['power']} and {gl['power']}")
    check(a.post("/events/treasureHunt/scout", {"targetId": "dnothing"}, ok=False)[1]["error"] == "invalid_target", "no such site")

    # a dig
    check(send(a, rich[0], ok=False, rally=True) == "invalid_target", "no rallies")
    mine, late = send(a, rich[0]), send(b, rich[0]); arrive(mine); t = tick(a)
    check(t["pveFights"] == [] and t["marches"][0]["fought"], "it just starts digging")
    back = datetime.fromisoformat(t["marches"][0]["back"][:26] + "+00:00")
    check(timedelta(minutes=30) < back - now() < timedelta(minutes=30, seconds=25), "the squad is home after 30 minutes and the way back")
    x = site(b, rich[0])
    check(x["digEndsUtc"] and not x["mine"] and site(a, rich[0])["mine"] and state(b)["left"] == 29, "the others see somebody digs")
    check(send(low, rich[0], ok=False) == "invalid_target", "nobody else can go there")
    arrive(late); f = tick(b)["pveFights"][0]
    check(f["noFight"] and "Someone dug here first" in f["lines"][0] and state(b)["used"] == 0, "the second squad comes back and keeps its dig")
    check(state(a)["used"] == 1 and tick(a)["pveFights"] == [], "one dig used, nothing found yet")
    before = wallet(a)
    debug(a, "finish"); f = tick(a)["pveFights"]
    check(len(f) == 1 and f[0]["title"] == "Treasure found!" and len(f[0]["rewards"]) == 1, f"the treasure: {f[0]['rewards'] if f else None}")
    r = f[0]["rewards"][0]
    if r["kind"] != "hero_shards": check(wallet(a)[r["kind"]] == before[r["kind"]] + r["amount"], "it is in the account")
    check(tick(a)["pveFights"] == [] and site(a, rich[0]) is None, "paid once, and the site is used up")

    # what they hold
    def dig(p, i, ago=1900):
        home(); arrive(send(p, i), ago); return tick(p)["pveFights"]
    f = dig(b, rich[1])
    check(len(f) == 1 and f[0]["title"] == "Treasure found!" and tick(b)["marches"] == [], "a player who comes back later gets it at once, the squad is home")
    lo, hi = {"coins": 2000, "food": 1000, "wood": 1000, "stone": 800, "gems": 5}, {"coins": 5000, "food": 2000, "wood": 2000, "stone": 1600, "gems": 10}
    finds = [dig(b, i)[0]["rewards"][0] for i in poor[:4]]
    check(all(lo[r["kind"]] <= r["amount"] <= hi[r["kind"]] for r in finds), f"poor ones: {[(r['kind'], r['amount']) for r in finds]}")

    # five a day
    check(state(b)["used"] == 5 and send(b, poor[4], ok=False) == "dig_limit", "the sixth is refused")
    card = next(e for e in b.get("/events/active")["events"] if e["type"] == "treasureHunt")
    check(card["note"] == "No digs left today" and card["goal"] == 5, "its card says so")
    debug(b, "again")
    check(state(b)["used"] == 0, "again (debug)")
    home()
    server.sql("UPDATE dig_site SET digger = 'x', paid = 1, dig_day = '20200101' WHERE id = ?", (poor[7],))
    for i in range(4): dig(b, poor[4] if i == 0 else rich[1 + i])
    home(); send(b, poor[5], heroes=SQUAD[:4])
    check(state(b)["used"] == 4 and send(b, poor[6], ok=False, squad=1, heroes=SQUAD[4:]) == "dig_limit", "a squad on its way counts")

    # guards
    for p, name in ((a, "level 60"), (low, "level 8")):
        won = lost = 0
        for i in (guarded[:7] if p is a else guarded[7:]):
            debug(p, "again"); home(); m = send(p, i); arrive(m); f = tick(p)["pveFights"][0]
            if f["won"]:
                won += 1
                check(any("digs now" in l for l in f["lines"]) and site(p, i)["mine"], f"{name}: won, now it digs")
            else:
                lost += 1
                check(f["downHeroes"] == SQUAD and site(p, i)["digEndsUtc"] == "" and state(p)["used"] == 0, f"{name}: lost, no dig used, the site is still there")
            rec = p.get("/world/replay/" + f["replayId"])
            check(f["xpPerHero"] > 0 and len(rec["right"]) > 0 and not any(u["unique"] for u in rec["right"]), "XP, and a replay of the guards (villains: no skills since 2026-12-29)")
        print("      ", name, won, "won", lost, "lost")
        check(won >= 5, f"a {name} player's best squad beats most guards ({won} of 7)")
        debug(p, "finish"); home()
        f = tick(p)["pveFights"]
        check(len(f) == won and all(x["title"] == "Treasure found!" for x in f), "every one of them pays, also with the squad long home")

    # the next days, the end
    have = server.sql("SELECT COUNT(*) FROM dig_site")[0][0]
    a.post("/debug/events", {"action": "nextDay"}); s = state(a)
    check(server.sql("SELECT COUNT(*) FROM dig_site")[0][0] == have + 10 and s["used"] == 0 and state(a)["left"] == s["left"], "ten more the next day, once, and five new digs")
    fresh = next(x["id"] for x in s["sites"] if x["hint"] == -1 and not x["digEndsUtc"])
    server.sql("UPDATE dig_site SET hint = 0 WHERE id = ?", (fresh,))
    home(); m = send(a, fresh)
    server.sql("UPDATE dig_site SET run_ends_utc = ?", (iso(now() - timedelta(days=1)),))
    arrive(m); f = tick(a)["pveFights"][0]
    check(f["noFight"] and "hunt is over" in f["lines"][0], "over: a squad on its way comes back")
    a.post("/debug/events", {"action": "nextWeek"})
    check(state(a) is None, "no hunt, no sites")


run(test, FILE)
