"""Myth Quiz (Docs/Events.md 1.9): one question a day for everyone, one try, and nothing given away before the answer.
Run from the repo root:  python -I tools/server-tests/test_myth_quiz.py"""
import json, os, sys, tempfile, time
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda **d: (datetime.now(timezone.utc) + timedelta(**d)).strftime("%Y-%m-%dT%H:%M:%SZ")
data["events"]["schedule"] = [{"id": "q", "type": "mythQuiz", "name": "Myth Quiz", "startUtc": z(days=-1), "endUtc": z(days=2)}]
def save():
    with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
    save.n += 1; os.utime(FILE, (time.time() + save.n, time.time() + save.n))
save.n = 0
save()
ALL = json.load(open(os.path.join(ROOT, "server", "myth-quiz.json"), encoding="utf-8"))["questions"]


def test(server):
    heroes = {h["id"] for h in json.load(open(os.path.join(ROOT, "server", "hero-combat.json"), encoding="utf-8-sig"))["heroes"]}
    check(len(ALL) == 60 and len({q["text"] for q in ALL}) == 60 and all(len(set(q["answers"])) == 4 and 0 <= q["correct"] < 4 and q["heroId"] in heroes and q["fact"] for q in ALL),
          "60 different questions, four different answers each, a known hero and a fact")
    a, b, c = (Player(n).setup() for n in ("asker", "other", "third"))
    state = lambda p: p.post("/events/quiz")["state"]
    answer = lambda p, n: p.post("/events/quiz/answer", {"choice": n}, ok=False)
    s = state(a)
    q = next(x for x in ALL if x["text"] == s["text"])
    check(q == ALL[int(time.time() // 86400) % 60] and state(b)["text"] == s["text"], f"everyone gets today's: {s['text']}")
    check(not s["answered"] and s["correct"] == -1 and s["fact"] == "" and s["heroId"] == "" and q["fact"] not in json.dumps(s), "the solution isn't sent before the answer")
    card = lambda p: next(e for e in p.get("/events/active")["events"] if e["type"] == "mythQuiz")
    check(card(a)["claimable"] == 1 and card(a)["note"] == "Today's question is open", "the card has a dot while it is open")
    check(answer(a, 7)[0] == 400 and not state(a)["answered"], "a made-up answer isn't a try")
    g0 = a.get("/wallet")["gems"]
    st, r = answer(a, q["correct"])
    check(st == 200 and {x["kind"]: x["amount"] for x in r["rewards"]} == {"tokens": 40, "gems": 10} and a.get("/wallet")["gems"] - g0 == 10, "right: 40 tokens and 10 gems")
    check(r["state"]["answered"] and r["state"]["correct"] == q["correct"] and r["state"]["fact"] == q["fact"] and r["state"]["heroId"] == q["heroId"], "then the solution, the fact and the hero")
    check(answer(a, q["correct"])[1]["error"] == "You already answered today" and card(a)["claimable"] == 0, "one try a day")
    wrong = (q["correct"] + 1) % 4
    st, r = answer(b, wrong)
    check([(x["kind"], x["amount"]) for x in r["rewards"]] == [("tokens", 10)] and state(b)["choice"] == wrong and state(b)["correct"] == q["correct"], "wrong: 10 tokens, and it shows what was right")
    server.sql("UPDATE event_claim SET board_key = 'mythquiz@20260101' WHERE owner_id = ?", (a.id,))
    check(not state(a)["answered"], "a new day, a new try")

    data["events"]["quiz"] = {"questions": [{"text": "Mine?", "answers": ["a", "b", "c", "d"], "correct": 2, "heroId": "Zeus", "fact": "F"}, {"text": "broken", "answers": ["x"], "correct": 0, "heroId": "", "fact": ""}], "right": [{"kind": "coins", "amount": 7}]}
    save()
    check(state(c)["text"] == "Mine?" and answer(c, 2)[1]["rewards"][0]["amount"] == 7, "the admin's own questions and rewards are used; a broken question is left out")
    data["events"]["schedule"] = []
    save()
    check(c.post("/events/quiz", ok=False)[0] == 400 and answer(c, 1)[0] == 400, "closed when it doesn't run")


run(test, FILE)
