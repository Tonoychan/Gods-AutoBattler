"""The debug menu's Events page (EventCheats.cs, development only): start, fill, rivals, next day, end, start over.
Run from the repo root:  python -I tools/server-tests/test_event_cheats.py"""
import json, os, sys, tempfile
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, STRONG, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
# all of them far in the past: only the cheats make them run
past = {"startUtc": "2026-01-01T00:00:00Z", "endUtc": "2026-01-02T00:00:00Z"}
TYPES = {"power_surge": "powerSurge", "myth_quiz": "mythQuiz", "lift_govardhan": "liftGovardhan", "boss_rush": "bossRush", "tandava": "tandava", "divine_path": "divinePath", "draft": "kurukshetraDraft"}
data["events"]["schedule"] = [{"id": i, "type": t, "name": i, **past} for i, t in TYPES.items()]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)


def test(server):
    a, other = Player("tester").setup(tag="CHT"), Player("bystander").setup()
    a.town(server, {"TownHall": 5})
    do = lambda what, ok=True: a.post("/debug/events", {"action": what}, ok=ok)
    events = lambda p=a: {e["type"]: e for e in p.get("/events/active")["events"]}
    state = lambda path: a.post("/events/" + path)["state"]
    lineup = json.dumps({"entries": [{"hero": h, "equipped": [], "x": -1, "y": -1} for h in STRONG]})
    check(set(events()) == {"tower"} and do("nonsense", ok=False)[0] == 400, "nothing runs; an unknown cheat is refused")
    do("startAll")
    check(set(events()) == set(TYPES.values()) | {"tower"}, "start all")
    q0, b0 = state("quiz")["text"], state("bossRush")["title"]
    for _ in range(3): a.post("/events/bossRush/fight", {"heroesLoadout": lineup})
    check(state("bossRush")["tries"] == 0, "three tries used")
    a.post("/events/quiz/answer", {"choice": 0})
    do("tries")
    s = state("bossRush")
    check(s["tries"] == 3 and s["trials"] == [] and s["best"] > 0 and not state("quiz")["answered"], "tries and the quiz again; the best stays")
    do("rivals")
    check(len(state("bossRush")["board"]["rows"]) == 21 and "Ravi" in [r["name"] for r in state("tandava")["board"]["rows"]], "20 rivals on the boards")
    do("fill")
    e = events()
    check(e["bossRush"]["claimable"] == 5 and e["tandava"]["claimable"] == 5 and e["powerSurge"]["claimable"] == 5 and e["tower"]["claimable"] == 3 and e["divinePath"]["claimable"] >= 40
          and e["liftGovardhan"]["note"] == "The hill is 100% up", "fill: every chest can be opened")
    check(e["kurukshetraDraft"]["claimable"] == 1 and (state("kurukshetraDraft")["wins"], state("kurukshetraDraft")["stage"]) == (7, "over"), "the draft has its seven wins")
    server_time = lambda: a.get("/events/active")["serverTime"][:10]
    t0 = server_time()
    checkin = lambda: a.post("/alliance/checkin", ok=False)[0]
    check(checkin() == 200 and checkin() == 400 and a.get("/events/active")["daysAhead"] == 0, "one alliance check-in a day")
    check(do("nextDay")["daysAhead"] == 1 and a.get("/events/active")["daysAhead"] == 1 and checkin() == 200, "+1 day: the game hears it, the alliance has a new day too")
    check(server_time() > t0 and state("quiz")["text"] != q0 and state("bossRush")["title"] != b0 and state("bossRush")["tries"] == 3, "the next day: another question, another boss")
    check(state("bossRush")["board"]["score"] >= 10000, "the week's board goes on")
    do("today")
    check(server_time() == t0 and state("quiz")["text"] == q0, "back to today")
    do("endAll")
    mail = [m["title"] for m in a.get("/events/active")["mails"]]
    check(any(t.startswith("tandava: rank #") for t in mail) and any("boss_rush, whole week: rank #" in t for t in mail) and any(t.startswith("divine_path") for t in mail), f"end all: the prizes come by Mail {mail}")
    check(set(events()) == {"tower"}, "and nothing runs")
    before = other.get("/wallet")
    check(state("tower")["top"] == 20, "the tower stays")
    do("startOver")
    check(state("tower")["top"] == 0 and state("tower")["climbed"] == 0 and other.get("/wallet") == before, "start over: the tower too")
    rivals = server.sql("SELECT COUNT(*) FROM event_score WHERE owner_id LIKE 'rival:%'")[0][0]
    check(rivals == 0, "the rivals are gone")
    do("startAll")
    check(state("kurukshetraDraft")["stage"] == "none" and state("kurukshetraDraft")["free"], "no draft")
    check(state("divinePath")["level"] == 0 and state("bossRush")["best"] == 0 and state("bossRush")["tries"] == 3, "a fresh start")


run(test, FILE)
