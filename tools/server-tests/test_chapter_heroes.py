"""Chapter rewards (2027-01-02): a chapter's first clear (its boss stage X-10) gives the chapter's hero whole, or 10 of its
shards when owned; chapters cleared before the reward existed are paid on the next win; each chapter once.
Run from the repo root:  python -I tools/server-tests/test_chapter_heroes.py"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run

TEAM = ["Athena", "Durga", "Ganesha", "Zeus", "Brahma"]
loadout = json.dumps({"entries": [{"hero": h, "equipped": ["", ""], "x": i % 2, "y": i // 2} for i, h in enumerate(TEAM)]})


def test(server):
    def player(name, cleared):
        p = Player(name).setup(heroes=TEAM)
        p.town(server)
        server.sql("UPDATE player_progress SET highest_cleared = ? WHERE player_id = ?", (cleared - 1, p.id))
        return p
    fight = lambda p, lvl: p.post("/campaign/fight", {"level": lvl, "heroesLoadout": loadout})["fight"]
    owned = lambda p: set(p.get("/heroes")["owned"])
    shards = lambda p, h: next((s["count"] for s in p.get("/heroes").get("shards", []) if s.get("id") == h), 0)

    a = player("finisher", 9)   # 1-1 to 1-9 cleared
    f = fight(a, 8)
    check(f["won"] and f["chapterHeroes"] == [], "a win inside the chapter: no chapter hero")
    f = fight(a, 9)
    check(f["won"] and f["chapterHeroes"] == [{"chapter": 1, "hero": "Lakshmi", "shards": 0}] and "Lakshmi" in owned(a), f"1-10 cleared: Lakshmi joins ({f['chapterHeroes']})")
    f = fight(a, 9)
    check(f["won"] and f["chapterHeroes"] == [], "a replay of 1-10 pays nothing more")

    b = player("veteran", 30)   # three chapters cleared before the reward existed
    server.sql("INSERT INTO hero_owned (player_id, hero_id) VALUES (?, 'Ares')", (b.id,))   # owns chapter 2's hero already
    f = fight(b, 5)
    got = {c["hero"]: c["shards"] for c in f["chapterHeroes"]}
    check(f["won"] and got == {"Lakshmi": 0, "Ares": 10, "Artemis": 0}, f"chapters 1-3 paid on the next win, 10 shards for the owned Ares ({got})")
    check(shards(b, "Ares") >= 10, "the shards are in")
    check(fight(b, 5)["chapterHeroes"] == [], "each chapter once")


run(test)
