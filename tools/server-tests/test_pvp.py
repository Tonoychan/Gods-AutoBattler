"""Unranked and Ranked PvP on the server (Docs/ServerRewards.md step 3b): the month's roster, the kingdom's ladder (49
bots and the players), quick matches with ELO and coins, an 8-person tournament, a forfeit, the month's chest by rank.
Run from the repo root:  python -I tools/server-tests/test_pvp.py"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run

lineup = lambda heroes: json.dumps({"entries": [{"hero": h, "equipped": ["", ""], "x": i % 2, "y": i // 2} for i, h in enumerate(heroes)]})


def test(server):
    def player(name, heroes, **kw):
        p = Player(name).setup(heroes=heroes, **kw)
        p.town(server, levels={"TownHall": 5})
        p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
        return p
    probe = player("probe", ["Hanuman"])
    s = probe.get("/pvp")
    roster = s["heroes"]
    check(len(roster) == 10 and len(s["skills"]) == 30 and sum(1 for f in s["board"] if not f["real"]) == 49, f"a roster of 10 heroes and 30 skills, 49 bots: {roster[:4]}...")

    a = player("pvpA", roster[:5])
    off = next(h for h in ["Athena", "Durga", "Zeus", "Brahma", "Ganesha", "Hanuman", "Vishnu"] if h not in roster)
    a2 = player("pvpA2", roster[:4] + [off])
    check(a2.post("/pvp/lineup", {"ranked": True, "heroesLoadout": lineup(roster[:4] + [off])}, ok=False)[1].get("error") == "Only this season's heroes can fight", f"{off} isn't on this season's roster")
    check(a.post("/pvp/fight", {"ranked": True}, ok=False)[1].get("error", "").startswith("Set a lineup"), "no fight without a lineup")
    a.post("/pvp/lineup", {"ranked": True, "heroesLoadout": lineup(roster[:5])})

    coins = a.get("/wallet")["coins"]
    r = a.post("/pvp/fight", {"ranked": True})
    f = r["fight"]
    ok_delta = (5 <= f["delta"] <= 10) if f["won"] else (-7 <= f["delta"] <= 0) if not f["draw"] else f["delta"] == 0
    check(f["record"] and ok_delta and r["state"]["elo"] == max(0, f["delta"]), f"a ranked match: won {f['won']}, ELO {f['delta']:+}")
    check(a.get("/wallet")["coins"] == coins + (200 if f["won"] and not f["draw"] else 0), "200 coins for a ranked win")

    check(a.post("/pvp/fight", {"ranked": False}, ok=False)[1].get("error", "").startswith("Set a lineup"), "unranked has its own lineup")
    a.post("/pvp/lineup", {"ranked": False, "heroesLoadout": lineup(roster[:5])})
    elo = a.get("/pvp")["elo"]
    r = a.post("/pvp/fight", {"ranked": False})
    check(r["fight"]["record"] and r["fight"]["delta"] == 0 and r["state"]["elo"] == elo, "an unranked match moves no ELO")

    # a tournament: open it, fight up to the final, a won final pays the gems
    t = a.post("/pvp/tournament/open", {"ranked": True})["tourney"]
    check(t["open"] and len(t["ids"]) == 8 and t["ids"][0] == a.id and t["winners"][1] and t["winners"][5], "an 8-person bracket, the other matches decided")
    check(a.post("/pvp/fight", {"ranked": True}, ok=False)[1].get("error") == "Finish or forfeit the tournament first", "no quick match during it")
    gems = a.get("/wallet")["gems"]
    rounds, last = 0, None
    while rounds < 3:
        last = a.post("/pvp/tournament/fight")
        rounds += 1
        if not last["state"]["tourney"]["open"]: break
    won_all = last["fight"]["won"] and not last["state"]["tourney"]["open"] and rounds == 3
    check(won_all and a.get("/wallet")["gems"] == gems + 40 or not last["fight"]["won"], f"{rounds} match(es): {'won the tournament, +40 gems' if won_all else 'knocked out'}")

    # a forfeit ends it and costs ELO
    a.post("/pvp/tournament/open", {"ranked": True})
    elo = a.get("/pvp")["elo"]
    r = a.post("/pvp/tournament/forfeit")
    check(not r["tourney"]["open"] and r["elo"] <= elo and "forfeited" in r["rankedLog"][-1], f"a forfeit: ELO {elo} -> {r['elo']}")

    # a new month: a ranked player's chest by rank, once
    rank = a.get("/pvp")["rank"]
    k = server.sql("select state_key, json from arena_state where state_key like 'pvp:season:%'")[0]
    season = json.loads(k[1]); season["month"] = "2026-01"
    server.sql("update arena_state set json = ? where state_key = ?", (json.dumps(season), k[0]))
    pk = "pvp:player:" + a.id
    pa = json.loads(server.sql("select json from arena_state where state_key = ?", (pk,))[0][0]); pa["month"] = "2026-01"; pa["elo"] = max(pa["elo"], 1)
    server.sql("update arena_state set json = ? where state_key = ?", (json.dumps(pa), pk))
    s = a.get("/pvp")
    check(s["chests"] and s["elo"] <= 8 * 10, f"a new month (ELO from 0, then today's bot fights: {s['elo']}): last month's chest (#{s['chests'][0]['rank'] if s['chests'] else '-'}), ELO from 0")
    status, r = a.post("/pvp/chest", ok=False)
    check(status == 200 and r["claim"]["results"], f"the chest pays: {[(x['kind'], x['amount']) for x in r['claim']['results']] if status == 200 else r}")
    check(a.post("/pvp/chest", ok=False)[1].get("error") == "no_chest", "once")


run(test)
