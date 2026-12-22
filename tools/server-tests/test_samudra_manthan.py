"""Samudra Manthan (Docs/Events.md 5.2): sign-up, votes, the leader's time, pairing by time and strength, bots in the empty seats, squads on the
battlefield (truce, guardians, buildings, depots, the pot, the temple), substitutes, the result, rewards on the screen or by Mail.
Run from the repo root:  python -I tools/server-tests/test_samudra_manthan.py"""
import json, os, sys, tempfile, time
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, STRONG, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
now = lambda: datetime.now(timezone.utc)
START = now() - timedelta(hours=1)
data["events"]["schedule"] = [{"id": "manthan", "type": "samudraManthan", "name": "Samudra Manthan", "startUtc": z(START), "endUtc": z(START + timedelta(days=7)),
                               "config": {"maxPlayers": 4, "seats": 4, "substitutes": 1}}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
E = "/events/samudraManthan"


def test(server):
    a = [Player(f"a{i}").setup(tag="AAA") for i in range(1, 6)]
    b = [Player(f"b{i}").setup(tag="BBB") for i in range(1, 4)]
    c = [Player(f"c{i}").setup(tag="CCC", level=20, rarity=1) for i in range(1, 3)]
    d = [Player(f"d{i}").setup(tag="DDD", level=20, rarity=1) for i in range(1, 4)]
    lone = Player("lone").setup()
    a[0].town(server, levels={"TownHall": 5})   # two squads
    state = lambda p: p.post(E)["state"]
    refused = lambda p, path, body: p.post(E + path, body, ok=False)[1].get("error", "")
    lineup = lambda heroes: json.dumps([{"hero": h, "equipped": []} for h in heroes])
    mail = lambda p: [m for m in p.get("/events/active")["mails"] if m["title"].startswith("Samudra")]

    # ---- sign-up
    s = state(a[1])
    check(s["open"] and len(s["battles"]) == 2 and len(s["battles"][0]["slots"]) == 3 and s["min"] == 3, "two battles, three times, three players needed")
    check("Join an alliance" in refused(lone, "/join", {"battle": 0}) and not state(lone)["inAlliance"], "only with an alliance")
    for p in a + b + c + d: p.post(E + "/join", {"battle": 0})
    a[1].post(E + "/join", {"battle": 1}); s = a[1].post(E + "/leave", {"battle": 1})["state"]
    check(s["battles"][0]["joined"] and not s["battles"][1]["joined"] and len(s["battles"][0]["team"]) == 5 and s["battles"][0]["power"] > 0, "joined one, left the other")
    a[1].post(E + "/vote", {"battle": 0, "slot": 0}); a[1].post(E + "/vote", {"battle": 0, "slot": 2})
    for p in b[:2]: p.post(E + "/vote", {"battle": 0, "slot": 0})
    b[2].post(E + "/vote", {"battle": 0, "slot": 1})
    d[0].post(E + "/vote", {"battle": 0, "slot": 2})
    check([x["votes"] for x in state(a[2])["battles"][0]["slots"]] == [0, 0, 1] and state(a[1])["battles"][0]["slots"][2]["mine"], "a vote can be moved")
    check("Only the leader" in refused(a[1], "/time", {"battle": 0, "slot": 0}), "a member can't set the time")
    s = a[0].post(E + "/time", {"battle": 0, "slot": 0})["state"]
    check(s["leader"] and s["battles"][0]["slots"][0]["set"] and s["battles"][0]["setBy"] == "a1", "the leader does, against the votes")
    check(refused(a[0], "/vote", {"battle": 5, "slot": 0}) == "No such battle", "a battle that isn't there")

    # ---- pairs
    a[0].post("/debug/events", {"action": "nextDay"}); a[0].post("/debug/events", {"action": "nextDay"})
    check("closed" in refused(a[0], "/join", {"battle": 1}), "sign-up closes")
    fa, fb, fd = (state(x)["battles"][0]["fight"] for x in (a[0], b[0], d[0]))
    check(fa["id"] == fb["id"] and fa["foe"]["tag"] == "BBB" and fb["foe"]["tag"] == "AAA" and not fa["bots"], "the leader's time and the most votes: the same time, so they meet")
    check(fa["startsUtc"][11:16] == "07:00" and fd["startsUtc"][11:16] == "17:00" and fd["bots"] and fd["foe"]["name"], f"the one left over meets a made-up alliance: {fd['foe']['name']}")
    check(state(c[0])["battles"][0]["missed"] and state(a[0])["battles"][1]["missed"], "too few players: no battle")
    check(fa["players"] == 4 and fa["foes"] == 4 and len(server.sql("SELECT * FROM war_battle")) == 2, "bots take the empty seats; five joined, four play")
    subs = [p for p in a if not state(p)["battles"][0]["fight"]["playing"]]
    check(len(subs) == 1, "the fifth waits as a substitute")
    wait, a = subs[0], [p for p in a if p not in subs]
    lead = next((p for p in a if p.name == "a1"), None)
    if lead is None: raise AssertionError("a1 has the same power as the others and an id before them")
    a = [lead] + [p for p in a if p is not lead]

    # ---- the field
    war = fa["id"]
    def at(sec):   # the battle's clock
        server.sql("UPDATE war_battle SET starts_utc = ? WHERE id = ?", ((now() + timedelta(days=2) - timedelta(seconds=sec)).strftime("%Y-%m-%dT%H:%M:%S.%f0Z"), war))
    field = lambda p: p.post(E + "/field", {"id": war})["field"]
    send = lambda p, target, squad=0, heroes=STRONG: p.post(E + "/field/send", {"id": war, "squad": squad, "target": target, "heroesLoadout": lineup(heroes)}, ok=False)
    site = lambda f, i: next(x for x in f["sites"] if x["id"] == i)
    mine = lambda f, n=0: next(x for x in f["squads"] if x["me"] and x["n"] == n)
    check("hasn't started" in send(a[0], "b1")[1]["error"] and field(a[0])["t"] < 0, "nobody moves before the start")
    check(lone.post(E + "/field", {"id": war}, ok=False)[0] == 400, "not your battle")
    # the bots would make the rest of this a matter of luck: they sit still for now
    raw = json.loads(server.sql("SELECT state_json FROM war_battle WHERE id = ?", (war,))[0][0])
    def edit(change):
        raw = json.loads(server.sql("SELECT state_json FROM war_battle WHERE id = ?", (war,))[0][0]); change(raw)
        server.sql("UPDATE war_battle SET state_json = ? WHERE id = ?", (json.dumps(raw), war))
    check(sum(p["bot"] for p in raw["players"]) == 1 and len([q for q in raw["squads"] if q["player"] == a[0].id]) == 2, "one bot; squads as many as march slots")
    def still(r):
        for p in r["players"]:
            if p["bot"]: p["playing"] = p["came"] = False
    edit(still)
    at(1)
    for p in a + b: field(p)
    field(wait)
    check(send(a[0], "b1")[0] == 200 and mine(field(a[0]))["stage"] == "march", "a squad marches")
    check("with another squad" in send(a[0], "d1", 1)[1]["error"], "a hero is in one squad")
    check("temple opens" in send(a[1], "temple")[1]["error"] and "can't be attacked" in send(a[1], "base1")[1]["error"] and "substitute" in send(wait, "d1")[1]["error"], "the temple is closed, their base is safe, a substitute waits")
    check("own" in send(a[1], "d1", heroes=["Rama"])[1]["error"] and send(a[1], "nowhere")[0] == 400, "only owned heroes, only real places")
    send(a[1], "d1"); send(b[0], "b5")
    at(40)
    f = field(a[0])
    check(site(f, "b1")["owner"] == 0 and not site(f, "b1")["guarded"] and site(f, "b5")["owner"] == 1 and mine(f)["stage"] == "in", "guardians beaten, both hold a building")
    check(f["score"] == [130, 130] and f["points"] == 130 and f["buildings"] == 1, f"30 for the guardians, 100 for the building: {f['score']}")
    check("first 5 minutes" in send(b[1], "b1")[1]["error"], "no fights between players yet")
    at(170)
    f = field(a[1])
    check(f["depots"] == 1 and f["points"] == 40 and site(f, "d1")["ready"] > 400, "two minutes at a depot: 40, then it is empty")
    check("empty" in send(a[2], "d1")[1]["error"], "and stays so for 5 minutes")
    check(f["score"][0] == 130 + 40 + 20, f"10 a minute while held: {f['score']}")

    # players fight
    at(301)
    before = field(b[1])["score"]
    send(b[1], "b1")
    at(440)
    f = field(b[1])
    won = site(f, "b1")["owner"] == 1
    check(mine(f)["stage"] == ("in" if won else "base") or mine(f)["stage"] == "down", "one of the two is beaten")
    check(any(" beat " in n["text"] for n in f["news"]) and f["beaten"] + field(a[0])["beaten"] == 1, f"and the news say so: {[n['text'] for n in f['news']][-3:]}")
    hurt = [q for q in f["squads"] if q["at"] == "b1"]
    check(hurt and hurt[0]["hp"] < 1, "the winner keeps its wounds")

    # substitutes
    at(601)
    f = field(wait)
    check(not f["playing"], "all four came: nobody to replace")

    # recall, resend
    if not won:
        a[0].post(E + "/field/recall", {"id": war, "squad": 0})
        check(mine(field(a[0]))["at"] == "base0", "called back")
    at(1000)
    for p in a + b: field(p)
    # the pot
    at(1801)
    f = field(a[0])
    check(f["pot"]["stage"] == "free" and any("Amrit" in n["text"] for n in f["news"]), "the Amrit pot appears")
    for q in range(2):
        if mine(f, q)["stage"] != "base": a[0].post(E + "/field/recall", {"id": war, "squad": q}, ok=False)
    at(1900); send(a[0], "pot"); at(1980)
    f = field(a[0])
    q = mine(f)
    check(q["pot"] and q["stage"] == "march" and f["pot"]["stage"] == "carried", "carried home")
    check(q["arrive"] - q["depart"] >= 140, f"at half speed: {q['arrive'] - q['depart']} s")
    had = f["points"]
    at(2100)
    check("in time" in send(b[2], f"squad:{a[0].id}#0")[1].get("error", ""), "too far away to meet the bearer")
    at(2200)
    f = field(a[0])
    check(f["pots"] == 1 and f["points"] >= had + 500 and f["pot"]["stage"] == "none" and f["pot"]["next"] > 2500, "500 for the pot, another in 10 minutes")
    # the pot is taken from its bearer
    at(2750); f = field(a[0]); had = f["score"]
    check(f["pot"]["stage"] == "free" and send(a[0], "pot")[0] == 200, "again")
    at(2830); f = field(b[0])
    prey = next(x for x in f["squads"] if x["pot"])
    if mine(f)["stage"] == "in": b[0].post(E + "/field/recall", {"id": war, "squad": 0}); at(2831)
    def near(r): next(q for q in r["squads"] if q["player"] == b[1].id).update(stage="in", at="d1", heroes=[{"hero": h, "hp": 1} for h in STRONG], loadout=lineup(STRONG))
    edit(near)
    check(send(b[1], "squad:" + prey["id"])[0] == 200, "who is near can")
    check(send(a[1], "squad:" + prey["id"])[0] == 400, "not by its own side")
    at(2935); f = field(b[1])
    met = next(n["text"] for n in f["news"] if n["t"] > 2831 and " beat " in n["text"])
    check(met.startswith("b2") == any(q["pot"] and q["side"] == 1 for q in f["squads"]), f"the winner has the pot: {met}")
    # the temple, double points
    at(3020); f0 = field(a[2]); send(a[2], "temple"); at(3120)
    f = field(a[2])
    check(site(f, "temple")["owner"] == 0 and f["points"] - f0["points"] >= 660, f"the temple is open and all counts double: {f['points'] - f0['points']}")

    # ---- the end
    lose = b[0]
    def ahead(r): r["score"] = [r["score"][1] + 5000, r["score"][1]]
    edit(ahead)
    at(3700)
    s = state(a[0])["battles"][0]["fight"]
    check(s["over"] and s["won"] and s["score"] > s["foeScore"] and not s["paid"], f"over: {s['score']} to {s['foeScore']}")
    kinds = lambda rs: {r["kind"]: r["amount"] for r in rs}
    check(kinds(s["rewards"])["tokens"] == 300 and kinds(s["rewards"])["allianceCoins"] == 300 and kinds(s["rewards"])["gems"] == {1: 100, 2: 60, 3: 40}[s["place"]], f"an epic chest, 300, 300 and gems for place {s['place']}")
    check("over" in send(a[0], "b2")[1]["error"], "nobody moves any more")
    coins = lambda p: json.loads((server.sql("SELECT json FROM alliance_player WHERE player_id = ?", (p.id,)) or [["{}"]])[0][0]).get("coins", 0)
    had = coins(a[0])
    r = a[0].post(E + "/reward", {"id": war})
    check(kinds(r["rewards"])["tokens"] == 300 and coins(a[0]) == had + 300 and r["state"]["battles"][0]["fight"]["paid"], "taken")
    check(refused(a[0], "/reward", {"id": war}) == "Already taken", "once")
    s = state(lose)["battles"][0]["fight"]
    check(not s["won"] and kinds(s["rewards"])["tokens"] == 120, "less for the losers")
    s = state(wait)["battles"][0]["fight"]
    check([(r["kind"], r["amount"]) for r in s["rewards"]] == [("tokens", 30)], "under 100 points: 30 tokens for coming")
    xp = dict(server.sql("SELECT tag, xp FROM alliance"))
    check(xp["AAA"] == 500 and xp["BBB"] == 200, f"alliance XP: {xp}")
    check(mail(lose) == [], "the reward waits on the screen")
    at(3600 + 7 * 3600)
    m = mail(lose)
    check(len(m) == 1 and kinds(m[0]["rewards"])["tokens"] == 120 and mail(lose) == [], f"then it comes by Mail, once: {m[0]['body'] if m else None}")
    check(state(lose)["battles"][0]["fight"]["paid"] and mail(a[0]) == [], "nothing twice")

    # ---- a whole hour against bots, nobody looking
    war = fd["id"]
    at(1); field(d[0])
    t0 = time.time(); at(3601); s = state(d[1])["battles"][0]["fight"]; took = time.time() - t0
    raw = json.loads(server.sql("SELECT state_json FROM war_battle WHERE id = ?", (war,))[0][0])
    check(s["over"] and s["foeScore"] > 1000 and took < 15, f"the bots play an hour in {took:.1f} s: {s['score']} to {s['foeScore']}")
    check(s["rewards"] == [] and d[1].post(E + "/reward", {"id": war})["rewards"] == [], "nothing for who never came")
    b_ = [p for p in raw["players"] if p["bot"]]
    check(sum(p["depots"] for p in b_) > 5 and sum(p["buildings"] for p in b_) > 5 and sum(p["beaten"] + p["pots"] for p in b_) > 0, f"they do everything: {[(p['buildings'], p['beaten'], p['depots'], p['pots']) for p in b_]}")

    # ---- cheats, and a missing player's seat
    a[1].post("/debug/manthan", {"action": "start"})
    war = state(a[1])["battles"][0]["fight"]["id"]
    check(field(a[1])["t"] >= 0, "a battle at once")
    a[1].post("/debug/manthan", {"action": "skip"})
    check(300 <= field(a[1])["t"] <= 330, "five minutes on")
    def sub(r):
        r["players"].append(dict(r["players"][0], id=a[2].id, name="a3", playing=False, came=True)); r["players"][0]["came"] = False
        r["squads"].append(dict(r["squads"][0], player=a[2].id))
    edit(sub)
    server.sql("INSERT INTO war_seat (battle_id, player_id) VALUES (?, ?)", (war, a[2].id))
    at(605)
    check(field(a[2])["playing"] and any("takes the place" in n["text"] for n in field(a[2])["news"]), "a substitute takes a missing player's seat after 10 minutes")
    a[2].post("/debug/manthan", {"action": "points"}); a[2].post("/debug/manthan", {"action": "finish"})
    s = state(a[2])["battles"][0]["fight"]
    check(s["over"] and kinds(s["rewards"])["tokens"] in (200, 80), "against bots the rewards are smaller")
    card = next(e for e in a[2].get("/events/active")["events"] if e["type"] == "samudraManthan")
    check(card["claimable"] == 1 and card["note"] == "Take your reward", f"its card: {card['note']}")


run(test, FILE)
