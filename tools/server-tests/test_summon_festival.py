"""Summon festival (Docs/Events.md 6.1): the chances that are shown are the ones that are rolled, the hero comes at the latest with the guaranteed
summon, the count outlives the festival, the Shrine's price from the server, rewards once, the rest by Mail; and a changed game can't choose what
a normal summon gives.  Run from the repo root:  python -I tools/server-tests/test_summon_festival.py"""
import json, os, sys, tempfile
from collections import Counter
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
now = datetime.now(timezone.utc)
entry = lambda id, start, days: {"id": id, "type": "summonFestival", "name": "Festival of Shiva", "startUtc": z(start), "endUtc": z(start + timedelta(days=days)), "config": {"hero": "Shiva"}}
data["events"]["schedule"] = [entry("fest", now - timedelta(hours=1), 1), entry("fest2", now + timedelta(days=2), 3)]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
E = "/events/summonFestival"
COMMON = ["Durga", "Ganesha", "Zeus", "Brahma", "Athena"]


def test(server):
    make = lambda n: Player(n).setup(heroes=COMMON)
    a, b = make("a"), make("b")
    for p in (a, b):
        p.post("/skills/bootstrap", {"Owned": [], "Shards": [], "Levels": []}); server.sql("UPDATE players SET coins = 100000000 WHERE id = ?", (p.id,))
    state = lambda p: p.post(E)["state"]
    summon = lambda p, n=10: p.post(E + "/summon", {"pulls": n})
    count = lambda p, n: server.sql("INSERT INTO festival_count (player_id, summons) VALUES (?, ?) ON CONFLICT (player_id) DO UPDATE SET summons = excluded.summons", (p.id, n))

    # ---- what is shown
    s = state(a)
    ch = {c["kind"]: c for c in s["chances"]}
    check(s["hero"] == "Shiva" and not s["owned"] and s["left"] == s["guarantee"] == 150 and s["price"] == 200 and s["count"] == 0, "Shiva, for sure with the 150th, 200 coins")
    check(abs(sum(c["festival"] for c in s["chances"]) - 100) < 1e-3 and abs(sum(c["normal"] for c in s["chances"]) - 100) < 1e-3, "both columns of chances add up to 100%")
    n = ch["others"]["count"] + 1   # the launch roster (39 since Maui went seasonal)
    check(ch["hero"]["festival"] == 1 and abs(ch["hero"]["normal"] - 1 / n) < 1e-4 and n == 39, f"1% instead of {1 / n:.3f}%")

    # ---- price and refusals
    w = a.get("/wallet")["coins"]; r = summon(a, 1)
    check(w - a.get("/wallet")["coins"] == 200 and len(r["summon"]["results"]) == 1 and r["state"]["count"] == 1, "one summon")
    a.town(server, levels={"SummonShrine": 25})
    w = a.get("/wallet")["coins"]; summon(a)
    check(w - a.get("/wallet")["coins"] == 1400 and state(a)["price"] == 140, "ten at Shrine XXV: 1,400")
    check(a.post(E + "/summon", {"pulls": 7}, ok=False)[0] == 400 and a.post(E + "/summon", {"pulls": -1}, ok=False)[0] == 400, "only 1 or 10")
    server.sql("UPDATE players SET coins = 100 WHERE id = ?", (b.id,)); had = state(b)["left"]
    check(b.post(E + "/summon", {"pulls": 1}, ok=False)[1]["error"] == "Not enough coins" and state(b)["left"] == had, "no coins, no summon, no count")
    server.sql("UPDATE players SET coins = 100000000 WHERE id = ?", (b.id,))

    # ---- the guarantee
    count(a, 149); r = summon(a)
    check(r["summon"]["results"][0]["heroId"] == "Shiva" and r["summon"]["results"][0]["kind"] == "Hero", "the 150th is Shiva")
    check(state(a)["owned"] and state(a)["left"] >= 141, "then the count starts again")
    count(a, 149); r = summon(a, 1)["summon"]["results"][0]
    check(r["duplicate"] and r["amount"] == 10, "who owns Shiva gets 10 shards")

    # ---- the real chances
    got, gap, most = Counter(), 0, 0
    for _ in range(600):
        for x in summon(b)["summon"]["results"]:
            festival = x["kind"] == "Hero" and x["heroId"] == "Shiva"
            got["Shiva" if festival else x["kind"]] += 1
            if x["kind"] == "HeroShards" and x["heroId"] == "Shiva": got["ShivaShards"] += 1
            gap += 1; most = max(most, gap)
            if festival: gap = 0
    n = 6000; share = {k: 100 * v / n for k, v in got.items()}
    # with the guarantee: one Shiva in (1 - 0.99^150) / 0.01 = 77.9 summons, 1.28%
    check(0.85 < share["Shiva"] < 1.75 and most <= 150, f"Shiva {share['Shiva']:.2f}% with the guarantee, never more than 150 apart (longest {most})")
    check(0.2 < share["Hero"] < 0.9 and 3.2 < share["Skill"] < 4.9 and 42.5 < share["HeroShards"] < 47.5 and 47 < share["SkillShards"] < 52, f"the others as shown: {({k: round(v, 2) for k, v in share.items()})}")
    check(0.45 < got["ShivaShards"] / got["HeroShards"] < 0.55, "every second hero shard drop is Shiva's")

    # ---- rewards
    kinds = lambda rs: {(r["kind"], r["id"] if r["kind"] == "heroShards" else ""): r["amount"] for r in rs}
    check(a.post(E + "/claim", {"points": 60}, ok=False)[1]["error"] == "Not enough points yet", "not before the summons are made")
    check(kinds(b.post(E + "/claim", {"points": 30})["rewards"]) == {("gems", ""): 50, ("heroShards", "Shiva"): 3} and b.post(E + "/claim", {"points": 30}, ok=False)[1]["error"] == "Already claimed", "30 summons: 50 gems and 3 of Shiva's shards, once")
    card = next(e for e in b.get("/events/active")["events"] if e["id"] == "fest")
    check(card["claimable"] == 4 and card["hero"] == "Shiva" and "Shiva for sure in" in card["note"], f"its card: {card['note']}")

    # ---- a changed game and a normal summon
    seen = Counter()
    for _ in range(40): seen.update(x["heroId"] for x in b.post("/gacha/summon", {"pulls": 10, "coinCost": 2000, "shrineLevel": 1, "forcedHero": "Krishna", "forcedHeroShards": "Krishna"})["results"] if x["heroId"])
    check(seen["Krishna"] < 40, f"it can't choose the hero ({seen['Krishna']} of {sum(seen.values())} by chance)")
    new = Player("new"); new.post("/wallet/bootstrap", {"coins": 5000, "gems": 0}); new.post("/heroes/bootstrap", {"Owned": [], "Shards": [], "Progress": []}); new.post("/skills/bootstrap", {"Owned": [], "Shards": [], "Levels": []})
    r = new.post("/gacha/summon", {"pulls": 1, "coinCost": 200, "shrineLevel": 1, "forcedHero": "Ganesha"})["results"][0]
    check(r["kind"] == "Hero" and r["heroId"] == "Ganesha", "the tutorial still gives its hero")

    # ---- after it
    count(b, 77); b.post("/debug/events", {"action": "nextDay"})
    mails = [m for m in b.get("/events/active")["mails"] if m["title"].startswith("Festival")]
    check(len(mails) == 1 and "summons" in mails[0]["body"] and b.post(E, ok=False)[0] == 400, f"over: the rewards nobody took by Mail: {mails[0]['body'] if mails else None}")
    b.post("/debug/events", {"action": "nextDay"})
    s = state(b)
    check(s["left"] == 73 and s["count"] == 0, "the next festival goes on counting to Shiva, its rewards start again")


run(test, FILE)
