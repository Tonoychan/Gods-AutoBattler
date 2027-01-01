"""Civilizations phase 1 (Docs/Civilizations.md): choose once, one free change early, then a cooldown and gems; the patron
share of summoned heroes; battle perks in the fight record (HP, starting shield); a Town perk (faster builds).
Run from the repo root:  python -I tools/server-tests/test_civilizations.py"""
import datetime, json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run

TEAM = ["Hanuman", "Ganesha", "Isis", "Anubis", "Thoth"]
loadout = lambda heroes: json.dumps({"entries": [{"hero": h, "equipped": ["", ""], "x": i % 2, "y": i // 2} for i, h in enumerate(heroes)]})
KEMET = {"Anubis", "Isis", "Osiris", "Ra", "Set", "Thoth"}


def test(server):
    def player(name):
        p = Player(name).setup(heroes=TEAM, level=10, rarity=0)
        p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
        p.town(server, levels={"TownHall": 3})
        server.sql("UPDATE players SET coins = 1000000, gems = 100, food = 100000, wood = 100000, stone = 100000 WHERE id = ?", (p.id,))
        return p
    civ = lambda p: p.post("/civ")
    choose = lambda p, c: p.post("/civ/choose", {"civ": c}, ok=False)
    change = lambda p, c: p.post("/civ/change", {"civ": c}, ok=False)
    gems = lambda p: p.get("/wallet")["gems"]

    a = player("pharaoh")
    s = civ(a)
    check(s["civ"] == "" and [c["id"] for c in s["civs"]] == ["bharata", "hellas", "asgard", "kemet"] and s["patronShare"] == 35, "four civilizations, none chosen yet")
    check(choose(a, "atlantis")[1]["error"] == "Unknown civilization", "an unknown one is refused")
    check(choose(a, "asgard")[0] == 200 and civ(a)["civ"] == "asgard", "the first choice")
    check(choose(a, "kemet")[1]["error"] == "You already chose a civilization", "chosen once")
    check(civ(a)["canChange"] and civ(a)["changeGems"] == 0, "the first change is free in the first days")
    check(change(a, "kemet")[0] == 200 and civ(a)["civ"] == "kemet" and gems(a) == 100, "free change to Kemet")
    check(change(a, "hellas")[1]["error"].startswith("You can change again on"), "then a cooldown")
    long_ago = (datetime.datetime.now(datetime.timezone.utc) - datetime.timedelta(days=31)).isoformat()
    server.sql("UPDATE player_civ SET changed_utc = ? WHERE player_id = ?", (long_ago, a.id))
    check(civ(a)["changeGems"] == 500 and change(a, "hellas")[1]["error"] == "Not enough gems", "after the cooldown it costs 500 gems")
    server.sql("UPDATE players SET gems = 600 WHERE id = ?", (a.id,))
    check(change(a, "hellas")[0] == 200 and gems(a) == 100 and civ(a)["civ"] == "hellas", "paid change")
    server.sql("UPDATE player_civ SET civ = 'kemet' WHERE player_id = ?", (a.id,))   # back to Kemet for the rest

    # the patron share: about 35% of summoned heroes are Kemet's, plus their natural share of the rest (6 of 39)
    heroes = 0; kemet = 0
    for _ in range(6):
        r = a.post("/gacha/summon", {"pulls": 100, "coinCost": 100 * 200, "shrineLevel": 1}, ok=False)[1]
        for x in r.get("results", []):
            if x.get("kind") in ("Hero", "HeroShards"):
                heroes += 1; kemet += x.get("heroId") in KEMET
    share = kemet / max(1, heroes)
    check(heroes > 100 and 0.35 < share < 0.60, f"Kemet's heroes: {kemet} of {heroes} summoned heroes ({share:.0%}, natural ~15%)")

    # battle perks, in the fight record: Kemet's heroes start with a 6% shield rule; the others don't
    b = player("nomad")   # no civilization: no perks
    fight = lambda p: p.post("/campaign/fight", {"level": 0, "heroesLoadout": loadout(TEAM)})["fight"]["record"]["left"]
    mine, plain = {u["hero"]: u for u in fight(a)}, {u["hero"]: u for u in fight(b)}
    rule = lambda u, i: (u.get("rules") or [0] * 10)[i] if len(u.get("rules") or []) > i else 0
    check(rule(mine["Isis"], 9) == 6 and rule(mine["Thoth"], 9) == 6 and rule(mine["Hanuman"], 9) == 0, "Kemet's heroes get the starting shield rule")
    check(mine["Hanuman"]["hp"] == plain["Hanuman"]["hp"] and mine["Isis"]["hp"] == plain["Isis"]["hp"], "Kemet has no HP perk")
    server.sql("UPDATE player_civ SET civ = 'bharata' WHERE player_id = ?", (a.id,))
    mine = {u["hero"]: u for u in fight(a)}
    check(abs(mine["Hanuman"]["hp"] / plain["Hanuman"]["hp"] - 1.05) < 0.02 and mine["Isis"]["hp"] == plain["Isis"]["hp"], "Bharata: +5% HP, for its own heroes only")

    # the tutorial's forced summon: the chosen civ's own first hero, never another civ's (bug 2027-01-02: the game asked
    # for the default Hanuman after choosing Hellas, the server refused it, a normal summon happened)
    n = Player("newgreek").setup(heroes=[], level=1, rarity=0)
    n.post("/skills/bootstrap", {"Owned": [], "Shards": [], "Levels": []})
    server.sql("UPDATE players SET coins = 100000 WHERE id = ?", (n.id,))
    n.post("/civ/choose", {"civ": "hellas"})
    pull = lambda **forced: n.post("/gacha/summon", {"pulls": 1, "coinCost": 200, "shrineLevel": 1, **forced})["results"][0]
    r = pull(forcedHero="Athena")
    check(r.get("kind") == "Hero" and r.get("heroId") == "Athena", f"Hellas: the tutorial's first summon gives Athena ({r})")
    got = [pull(forcedHero="Hanuman") for _ in range(3)]
    check(not any(x.get("heroId") == "Hanuman" and x.get("kind") == "Hero" for x in got), "but not Bharata's Hanuman")

    # a Town perk: Kemet builds 5% faster
    server.sql("UPDATE player_civ SET civ = 'kemet' WHERE player_id = ?", (a.id,))
    took = lambda p: next((e["buildEnds"] - e["buildStarts"]) for e in json.loads(server.sql("SELECT buildings_json FROM player_progress WHERE player_id = ?", (p.id,))[0][0])["entries"] if e["id"] == "CoinMine")
    for p in (a, b): p.post("/town/upgrade", {"id": "CoinMine"}, ok=False)
    check(abs(took(a) / took(b) - 0.95) < 0.01, f"Kemet's build takes 95% of the time ({took(a) / took(b):.3f})")


run(test)
