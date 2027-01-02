"""Tutorial off (blueprint featureFlags.allowTutorial false, as on Development): a new player who picks a civilization
gets one held letter with what the tutorial gives (the civ's three heroes, the first skill, Level 0's coins, the finish
gift's Food and Wood), once; claiming it gives them; the 7 days start. Tutorial on, or a player who already has heroes:
no letter. Run from the repo root:  python -I tools/server-tests/test_skipped_tutorial.py"""
import json, os, sys, tempfile, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))


def save(tutorial):
    data["featureFlags"]["allowTutorial"] = tutorial
    with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
    save.n += 1
    os.utime(FILE, (time.time() + save.n,) * 2)
save.n = 0
save(False)


def test(server):
    def fresh(name, heroes=()):
        p = Player(name, auto_claim=False)
        p.post("/wallet/bootstrap", {"coins": 0, "gems": 0})
        p.post("/heroes/bootstrap", {"Owned": list(heroes), "Shards": [], "Progress": []})
        p.post("/skills/bootstrap", {"Owned": [], "Shards": [], "Levels": []})
        return p
    letters = lambda p: [m for m in p.get("/events/active")["mails"] if m["title"] == "Your first heroes"]
    started = lambda p: server.sql("SELECT COUNT(*) FROM new_player WHERE player_id = ?", (p.id,))

    a = fresh("newcomer")
    check(a.post("/civ/choose", {"civ": "kemet"}, ok=False)[0] == 200, "a new player picks Kemet")
    mail = letters(a)
    heroes = [r["id"] for r in mail[0]["rewards"] if r["kind"] == "hero"] if mail else []
    kinds = {r["kind"]: r["amount"] for r in mail[0]["rewards"]} if mail else {}
    check(len(mail) == 1 and mail[0]["held"], f"one held letter: {mail}")
    check(len(heroes) == 3 and kinds.get("skill") == 1 and kinds.get("coins") == 500 and kinds.get("food") == 2000 and kinds.get("wood") == 2000,
          f"three heroes, a skill, 500 coins, 2,000 Food and Wood: {mail[0]['rewards'] if mail else None}")
    check(not a.get("/heroes")["owned"], "nothing given before the claim")
    check(started(a) and started(a)[0][0] == 1, "the new player's 7 days started")
    got = a.post("/events/mail/claim", {"id": mail[0]["id"]})
    owned = a.get("/heroes")["owned"]
    check(sorted(owned) == sorted(heroes) and len(a.get("/skills")["owned"]) == 1, f"claimed: owns {owned} and the skill")
    check(a.post("/rewards/tutorial", {"gift": "finish_gift"}, ok=False)[1].get("error") == "already_claimed", "the tutorial's own finish gift can't be paid too")

    b = fresh("veteran", heroes=["Hanuman"])
    b.post("/civ/choose", {"civ": "bharata"})
    check(not letters(b), "a player who already has heroes gets no letter")

    save(True)
    time.sleep(1.5)
    c = fresh("tutee")
    c.post("/civ/choose", {"civ": "asgard"})
    check(not letters(c), "tutorial on: no letter (the tutorial gives them)")

    # skipping halfway (tutorial on): a letter with what's still missing, once; the 7 days start
    d = fresh("skipper", heroes=["Athena"])
    d.post("/civ/choose", {"civ": "hellas"})
    check(d.post("/rewards/tutorial/skip", ok=False)[0] == 200, "skip the tutorial halfway")
    mail = letters(d)
    heroes = sorted(r["id"] for r in mail[0]["rewards"] if r["kind"] == "hero") if mail else []
    check(len(mail) == 1 and heroes == ["Apollo", "Zeus"] and any(r["kind"] == "skill" for r in mail[0]["rewards"]), f"only the heroes not owned yet, and the skill: {heroes}")
    check(started(d)[0][0] == 1, "the 7 days started")
    check(d.post("/rewards/tutorial/skip", ok=False)[1].get("error") in ("already_skipped", "tutorial_done"), "once")


run(test, blueprint=FILE)
