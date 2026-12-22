"""Asura Boss Rush and Shiva's Tandava (Docs/Events.md 2.2, 2.3): the server fights, keeps the best, pays chests and ranks.
Run from the repo root:  python -I tools/server-tests/test_event_fights.py"""
import json, os, sys, tempfile, time
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, STRONG, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda **d: (datetime.now(timezone.utc) + timedelta(**d)).strftime("%Y-%m-%dT%H:%M:%SZ")
rush = {"id": "rush", "type": "bossRush", "name": "Asura Boss Rush", "startUtc": z(days=-1), "endUtc": z(days=2),
        "config": {"rotation": [{"hero": "Kumbhakarna", "weakness": [{"target": "all", "stat": "magicalTaken", "value": 30}]}]}}
dance = {"id": "dance", "type": "tandava", "name": "Shiva's Tandava", "startUtc": z(days=-1), "endUtc": z(days=2)}
data["events"]["schedule"] = [rush, dance]
def save():
    with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
    save.n += 1; os.utime(FILE, (time.time() + save.n, time.time() + save.n))
save.n = 0
save()
lineup = lambda heroes, skills=(): json.dumps({"entries": [{"hero": h, "x": i // 2, "y": i, "equipped": list(skills) if i == 0 else []} for i, h in enumerate(heroes[:4])]})


def test(server):
    a, b, c = Player("strong").setup(), Player("weak").setup(level=20, rarity=1), Player("beginner").setup(level=1, rarity=0)
    state = lambda p, e: p.post(f"/events/{e}")["state"]
    fight = lambda p, e, l=None: p.post(f"/events/{e}/fight", {"heroesLoadout": lineup(STRONG) if l is None else l}, ok=False)
    card = lambda p, t: next(e for e in p.get("/events/active")["events"] if e["type"] == t)

    # ---- Boss Rush
    s = state(a, "bossRush")
    check(s["enemies"][0]["hero"] == "Kumbhakarna" and s["rule"] == "Takes 30% more magical damage" and s["tries"] == 3 and s["best"] == 0, "today's boss, its weakness, three tries")
    for bad, why in ((lineup(["Zeus", "Zeus"]), "a hero twice"), (lineup(["Zeus", "Loki"]), "a hero not owned"), (lineup(["Zeus"], ["Fireball"]), "a skill not owned"), ("", "no team")):
        st, r = fight(a, "bossRush", bad)
        check(st == 400 and state(a, "bossRush")["tries"] == 3, f"refused, and no try lost: {why} ({r['error']})")
    done = [fight(a, "bossRush")[1] for _ in range(3)]
    rec = done[0]["fight"]["record"]
    dealt = [50_000_000 - r["fight"]["record"]["rightHp"][0] for r in done]
    check(rec["right"][0]["rules"][:5] == [0, 0, 0, 30, -1000] and rec["rounds"] <= 20 and rec["left"][0]["level"] == 60 and rec["seed"], "the record has the teams, the seed and the weakness: the game plays the same fight")
    check(all(f"{d:,} damage" in r["fight"]["text"] for d, r in zip(dealt, done)), f"the damage is what the boss lost: {dealt}")
    s = done[-1]["state"]
    check(s["trials"] == dealt and s["best"] == max(dealt) and s["board"]["score"] == max(dealt) and s["tries"] == 0, "every try shows, the best counts, not the sum")
    check(fight(a, "bossRush")[1]["error"] == "No tries left today", "three a day")
    fight(b, "bossRush")
    check([r["name"] for r in state(b, "bossRush")["board"]["rows"]] == ["strong", "weak"], "the board")
    reached = [t["points"] for t in s["tiers"] if t["points"] <= max(dealt)]
    check(card(a, "bossRush")["claimable"] == len(reached) >= 3 and "No tries left" in card(a, "bossRush")["note"], "the card shows the chests to open")
    st, r = a.post("/events/bossRush/claim", {"points": reached[0]}, ok=False)
    check(st == 200 and {"tokens", "coins"} == {x["kind"] for x in r["rewards"]} and a.post("/events/bossRush/claim", {"points": reached[0]}, ok=False)[0] == 400, "a chest opens once")
    check(a.post("/events/bossRush/claim", {"points": 10000}, ok=False)[0] == 400 or max(dealt) >= 10000, "not before its damage")

    # ---- Tandava
    s = state(a, "tandava")
    check(len(s["enemies"]) == 5 and s["tries"] == -1 and [t["label"] for t in s["tiers"]] == ["Win", "10 rounds", "7 rounds", "5 rounds", "3 rounds"], "five villains, five bands, no limit")
    check([e["hero"] for e in s["enemies"]] == [e["hero"] for e in state(b, "tandava")["enemies"]], "the same team for everybody")
    wins = [fight(a, "tandava")[1] for _ in range(8)]
    recs = [w["fight"]["record"] for w in wins]
    key = lambda m: (m["rounds"], -sum(m["leftHp"]))
    best = min(recs, key=key)
    s = state(a, "tandava")
    check(all(m["outcome"] == "LeftWon" for m in recs) and s["rounds"] == best["rounds"] and "tried 8 times" in s["sub"], f"the fewest rounds count: {[m['rounds'] for m in recs]} -> {s['rounds']}, {s['sub']}")
    check(s["board"]["rows"][0]["text"].startswith(f"{best['rounds']} r, "), "the board says it in rounds")
    st, r = fight(c, "tandava")
    check(r["fight"]["text"] == "Not won this time" and state(c, "tandava")["best"] == 0 and state(c, "tandava")["board"]["rank"] == 0, "a lost fight isn't a result")
    ok = [t for t in s["tiers"] if t["points"] <= s["best"]]
    check(1 <= len(ok) and a.post("/events/tandava/claim", {"points": ok[0]["points"]}, ok=False)[0] == 200 and c.post("/events/tandava/claim", {"points": ok[0]["points"]}, ok=False)[0] == 400, "bands are claimed once they are reached")

    # ---- the end
    a.get("/events/active")
    data["events"]["schedule"] = []
    save()
    server.sql("UPDATE event_board SET ends_utc = '2026-01-01T00:00:00.0000000Z'")
    mail = {m["title"]: m["body"] for m in a.get("/events/active")["mails"]}
    check("Asura Boss Rush, whole week: rank #1" in mail and "damage" in mail["Asura Boss Rush, whole week: rank #1"], "the week's rank comes by Mail")
    check(any(t.startswith("Shiva's Tandava: rank #1") and "Your best: " in x and "round" in x for t, x in mail.items()), "and the Tandava's")
    check(fight(a, "tandava")[0] == 400 and a.post("/events/bossRush", ok=False)[0] == 400, "closed when they don't run")


run(test, FILE)
