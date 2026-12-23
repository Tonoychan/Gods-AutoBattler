"""Kingdom Knockout (Docs/Events.md 6.4): sign-up, seeds and free places, a round an hour, teams and bets locked before each, bets shared among those who
backed the winner, laurels that never turn into money, places paid by Mail, and it goes on without anybody online.
Run from the repo root:  python -I tools/server-tests/test_kingdom_knockout.py"""
import json, os, sys, tempfile, time
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
z = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
T0 = datetime.now(timezone.utc).replace(minute=0, second=0, microsecond=0)
# gems in the shop: an entry the server must refuse
SHOP = [{"id": "gems", "name": "Gems", "price": 1, "stock": 9, "rewards": [{"kind": "gems", "amount": 500}]}, {"id": "food", "name": "Food pack", "price": 30, "stock": 2, "rewards": [{"kind": "food", "amount": 10000}]},
        {"id": "frame", "name": "Laurel frame", "price": 60, "stock": 1, "rewards": [{"kind": "frame", "amount": 1, "id": "laurel"}]}]
data["events"]["schedule"] = [{"id": "ko", "type": "kingdomKnockout", "name": "Kingdom Knockout", "startUtc": z(T0 - timedelta(hours=1)), "endUtc": z(T0 + timedelta(hours=60)), "config": {"shop": SHOP}}]
with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
SQUAD = ["Shiva", "Durga", "Vishnu", "Isis", "Lakshmi"]
E = "/events/kingdomKnockout"


def test(server):
    team = lambda heroes=SQUAD: {"heroesLoadout": json.dumps([{"Hero": h, "Equipped": []} for h in heroes])}
    def player(name, level, hall=3): return Player(name).setup(heroes=SQUAD, level=level, rarity=min(5, (level - 1) // 10)).town(server, {"TownHall": hall})
    ann, bob, cem, dan, eva = [player(n, l) for n, l in (("ann", 60), ("bob", 50), ("cem", 40), ("dan", 30), ("eva", 20))]
    fan, kid = player("fan", 10), player("kid", 10, hall=2)
    state = lambda p: p.post(E)["state"]
    debug = lambda p, what: p.post("/debug/knockout", {"action": what})
    err = lambda r: r[1].get("error")
    sign = lambda p, t=None: err(p.post(E + "/team", t or team(), ok=False))
    bet = lambda p, m, side, n: err(p.post(E + "/bet", {"round": m["round"], "slot": m["slot"], "side": str(side), "amount": n}, ok=False))
    laurels = lambda p: server.sql("SELECT laurels FROM players WHERE id = ?", (p.id,))[0][0]
    def shift(minutes_to_round):   # the next round is that far away
        n = datetime.fromisoformat(state(ann)["nextUtc"][:19] + "+00:00")
        start = datetime.fromisoformat(server.sql("SELECT start_utc FROM knockout")[0][0][:19] + "+00:00")
        server.sql("UPDATE knockout SET start_utc = ?", ((start - (n - datetime.now(timezone.utc)) + timedelta(minutes=minutes_to_round)).strftime("%Y-%m-%dT%H:%M:%S.%f0Z"),))

    # ---- sign-up
    s = state(ann)
    check(s["phase"] == "signup" and s["canSign"] and not s["signed"] and [r["name"] for r in s["rounds"]][0] == "Round of 128" and s["laurels"] == 0, "sign-up is open")
    check(sign(kid) == "Opens at Town Hall 3" and sign(ann, team(["Zeus"])) == "You don't own one of these heroes", "Town Hall III, own heroes only")
    for p in (ann, bob, cem, dan, eva): check(sign(p) is None, f"{p.name} is in")
    check(sign(ann, team(SQUAD[:4])) is None and state(ann)["players"] == 5 and len(state(ann)["me"]["heroes"]) == 4 and sign(ann) is None, "the team can be changed")

    # ---- the draw: 5 players, 8 places
    debug(ann, "next"); s = state(ann)
    check(s["phase"] == "rounds" and s["round"] == 3 and s["me"]["seed"] == 1 and [state(p)["me"]["seed"] for p in (bob, cem, dan, eva)] == [2, 3, 4, 5], "the strongest is seed 1")
    pairs = [(m["a"]["seed"], m["b"] and m["b"]["seed"]) for m in s["bracket"]]
    check(pairs == [(1, None), (4, 5), (2, None), (3, None)], f"free places for the top seeds, 1 and 2 on different sides: {pairs}")
    check(sign(fan) == "Sign-up is closed", "too late to sign up")

    # ---- laurels
    check(state(ann)["laurels"] == 200 and state(fan)["laurels"] == 100 and state(kid)["laurels"] == 0 and state(fan)["laurels"] == 100, "200 for a fighter, 100 for the others, none below Town Hall III, once")

    # ---- bets
    m = next(x for x in state(fan)["bracket"] if x["b"])
    check(m["canBet"] and m["betA"] == m["betB"] == 100 and len(m["a"]["heroes"]) == 5, "the kingdom's 100 on both sides; both teams can be seen")
    check(bet(fan, m, 4, 5) == "Bet at least 10 laurels" and bet(fan, m, 4, 101) == "At most 100 laurels on a match" and bet(fan, m, 4, -50) == "Bet at least 10 laurels", "10 to 100")
    check(bet(fan, m, 1, 50) == "Choose who wins" and bet(dan, m, 4, 50) == "You can't bet on your own match" and bet(eva, m, 4, 50) == "You can't bet on your own match", "only the two of the match, never the own one")
    check(bet(fan, m, 4, 40) is None and bet(fan, m, 4, 20) is None and laurels(fan) == 40 and bet(fan, m, 5, 10) == "You bet on the other one already", "more on the same side, never the other")
    check(bet(fan, m, 4, 41) == "At most 100 laurels on a match" and bet(ann, m, 4, 40) is None and bet(bob, m, 5, 100) is None and laurels(bob) == 100, "others bet too")
    free = next(x for x in state(fan)["bracket"] if not x["b"])
    check(bet(fan, free, free["a"]["seed"], 10) == "Bets on this match are closed", "no bets on a free place")

    # ---- locked before the round
    shift(5); check(sign(dan) == "Teams are locked until the round is fought" and bet(cem, m, 4, 10) == "Bets on this match are closed" and not state(cem)["bracket"][1]["canBet"], "ten minutes before the round teams and bets are locked")
    debug(ann, "next"); s = state(fan); m = next(x for x in s["bracket"] if x["round"] == 3 and x["b"])
    check(s["round"] == 2 and m["winner"] == 4 and m["replay"], f"the stronger one won, the fight can be watched")
    check(fan.get("/world/replay/" + m["replay"])["title"].endswith("Quarterfinal"), "by everybody")
    pool = 200 + 60 + 40 + 100
    check(m["myBet"] == 60 and m["paid"] == 60 * pool // 200 == 120 and laurels(fan) == 160 and laurels(ann) == 160 + 80 and laurels(bob) == 100, "the pool of 400 goes to the 200 on the winner")
    check(sum(b[0] for b in server.sql("SELECT paid FROM knockout_bet")) <= pool, "never more than was bet")
    board = {r["name"]: r["score"] for r in s["prophets"]["rows"]}
    check(board == {"fan": 60, "ann": 40, "bob": -100}, f"the prophets: {board}")
    check(state(eva)["place"] == 5 and sign(eva) == "You are out of the knockout" and any("you lost" in n["title"] and "Watch the fight" in n["body"] and not n["replayId"] for n in eva.post("/world/tick")["notices"]), "who lost is out, with a Mail")

    # ---- nobody online: the rest is fought at once
    semi = [(x["a"]["seed"], x["b"]["seed"]) for x in s["bracket"] if x["round"] == 2]
    check(semi == [(1, 4), (2, 3)], f"semifinals {semi}")
    b = next(x for x in s["bracket"] if x["round"] == 2 and x["slot"] == 1)
    check(bet(fan, b, 2, 100) is None, "a bet on a semifinal")
    debug(ann, "finish"); s = state(ann)
    places = [state(p)["place"] for p in (ann, bob, cem, dan, eva)]
    check(s["phase"] == "over" and places == [1, 2, 3, 4, 5] and len([x for x in s["bracket"] if x["round"] == 1]) == 2, f"final and third place are fought: {places}")
    mails = {p.name: p.get("/events/active")["mails"] for p in (ann, eva, fan)}
    check("champion" in mails["ann"][0]["title"] and any(r["kind"] == "frame" and r["id"] == "champion" for r in mails["ann"][0]["rewards"]) and "champion" in ann.get("/events/active")["frames"], "the champion's letter with the frame")
    check(mails["eva"][0]["title"].endswith("place 5") and any(r["kind"] == "gems" for r in mails["eva"][0]["rewards"]), "place 5: top ten")
    check([x["title"] for x in mails["fan"]] == ["Kingdom Knockout: prophet #1"] and mails["fan"][0]["rewards"] == [{"kind": "laurels", "amount": 150, "id": ""}] and fan.get("/events/active")["mails"] == [], "the best prophet gets laurels, once")

    # ---- the shop
    shop = fan.post("/events/laurel-shop")["state"]
    buy = lambda p, i: err(p.post("/events/laurel-shop/buy", {"id": i}, ok=False))
    check([i["id"] for i in shop["items"]] == ["food", "frame"] and buy(fan, "gems") == "The shop has changed. Look again.", "gems for laurels are refused, also when the admin enters them")
    had = laurels(fan)
    check(buy(fan, "food") is None and buy(fan, "food") is None and buy(fan, "food") == "Sold out until the next knockout" and laurels(fan) == had - 60, "stock and price")
    check(buy(fan, "frame") is None and buy(fan, "frame") == "You have this already" and "laurel" in fan.get("/events/active")["frames"] and buy(kid, "food") == "Not enough laurels", "the frame once")

    # ---- a match that can't be played: bets come back
    debug(ann, "forget"); server.sql("UPDATE players SET laurels = 0")
    for p in (ann, bob): sign(p)
    debug(ann, "next"); m = state(fan)["bracket"][0]
    check(m["title"] == "Final" and state(ann)["round"] == 1 and bet(fan, m, 1, 70) is None, "two players: only the final")
    server.sql("DELETE FROM hero_owned WHERE player_id = ?", (bob.id,))
    debug(ann, "next")
    check(laurels(fan) == 100 and state(fan)["bracket"][0]["paid"] == 70 and state(ann)["place"] == 1, "no fight: bets are paid back")

    # ---- three players: the loser of the only semifinal fought is third; one: no knockout
    for who, places in (((ann, cem, dan), [1, 2, 3]), ((ann,), [0])):
        debug(ann, "forget")
        for p in who: sign(p)
        debug(ann, "finish" if len(who) > 1 else "next") if len(who) == 1 else [debug(ann, "next") for _ in range(3)]
        check(state(ann)["phase"] == "over" and [state(p)["place"] for p in who] == places, f"{len(who)} player(s): {[state(p)['place'] for p in who]}")
    check(ann.get("/events/active")["mails"][-1]["title"].endswith("no opponent"), "alone: a letter with a chest")

    # ---- a full kingdom: 87 players
    debug(ann, "forget"); debug(ann, "fill"); debug(ann, "next"); s = state(ann)
    check(s["players"] == 87 and s["round"] == 7 and not s["open"] and s["bracket"] == [] and len(s["mine"]) == 1, "87 players: round of 128, only the own match is shown")
    check(server.sql("SELECT COUNT(*) FROM knockout_match WHERE b = ''")[0][0] == 41, "41 free places")
    for _ in range(3): debug(ann, "next")
    s = state(ann); check(s["open"] and s["round"] == 4 and len(s["bracket"]) == 8 and s["still"] == 16, "the last 16: the bracket is open")
    debug(ann, "bets"); b = time.time(); debug(ann, "finish"); took = time.time() - b
    order = [r[0] for r in server.sql("SELECT place FROM knockout_player ORDER BY place")]
    check(order == list(range(1, 88)) and took < 10, f"every place once; the last rounds in {took:.1f}s")
    for p in (ann, bob): p.post("/debug/events", {"action": "endAll"})
    check(all(e["type"] != "kingdomKnockout" for e in ann.get("/events/active")["events"] if e["active"]), "over")


run(test, FILE)
