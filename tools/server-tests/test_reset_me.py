"""Development "Reset all game data": /debug/reset-me forgets the player on the server (alliance, castle, heroes,
civilization, Arena / PvP records and ladder places, Kingdom War picks, knockout sign-ups, digs), and the alliance
passes to the next member. A sweep of every table then finds no row that still names the player, except a seat in a
knockout bracket already drawn (the other players' matches point at it)."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    lead = Player("resetlead").setup(tag="RST")
    mate = Player("resetmate").setup(tag="RST")
    check(lead.get("/alliance").get("mine") is not None, "leader is in the alliance")
    lead.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    check(lead.post("/rewards/tutorial", {"gift": "start_coins"}, ok=False)[0] == 200, "the tutorial's start coins once")
    lead.post("/store/gift", {"tzMinutes": 0}, ok=False)
    check(lead.post("/civ/choose", {"civ": "hellas"}, ok=False)[0] == 200, "a civilization chosen")
    # rows the game makes in events the test can't play through quickly: written straight into the DB
    pid = lead.id
    server.sql("INSERT INTO arena_state (state_key, json) VALUES (?, '{\"points\":900}')", ("player:" + pid,))
    server.sql("INSERT INTO arena_state (state_key, json) VALUES (?, '{\"points\":1400}')", ("pvp:player:" + pid,))
    server.sql("INSERT INTO arena_state (state_key, json) VALUES ('season:test', ?)", ('{"season":"s","players":["%s","someone"]}' % pid,))
    server.sql("INSERT INTO kingdom_pick (run_key, kingdom, player_id, sub) VALUES ('war1', 'k1', ?, 0)", (pid,))
    server.sql("INSERT INTO knockout_player (run_key, player_id, team_json, heroes, power) VALUES ('ko_open', ?, '[]', '', 100)", (pid,))
    server.sql("INSERT INTO knockout_player (run_key, player_id, team_json, heroes, power) VALUES ('ko_drawn', ?, '[]', '', 100)", (pid,))
    server.sql("INSERT INTO knockout_match (run_key, round, slot, a, b, winner) VALUES ('ko_drawn', 1, 0, ?, 'other', '')", (pid,))
    server.sql("INSERT INTO dig_site (id, run_key, run_ends_utc, x, y, hint, digger, dig_day, march_id) VALUES ('d1', 'r', '2099-01-01', 1, 1, 0, ?, 'today', 'm1')", (pid,))
    lead.post("/debug/reset-me")
    # the sweep, before any new request (each one starts a new player's rows): any table or column still naming them
    left_over = []
    for (table,) in server.sql("SELECT name FROM sqlite_master WHERE type = 'table'"):
        for col in [c[1] for c in server.sql(f"PRAGMA table_info({table})")]:
            if server.sql(f"SELECT COUNT(*) FROM {table} WHERE CAST({col} AS TEXT) = ?", (pid,))[0][0] and not (table, col) in (("knockout_player", "player_id"), ("knockout_match", "a")):
                left_over.append(f"{table}.{col}")
    check(not left_over, f"after reset: no other row names the player {left_over}")
    check(lead.post("/civ")["civ"] == "", "after reset: no civilization (the choice comes again)")
    check(not server.sql("SELECT 1 FROM arena_state WHERE state_key IN (?, ?)", ("player:" + pid, "pvp:player:" + pid)), "after reset: no Arena or PvP record")
    check(server.sql("SELECT json FROM arena_state WHERE state_key = 'season:test'")[0][0].count(pid) == 0, "after reset: not on the season's ladder (the others stay)")
    check(server.sql("SELECT digger, march_id FROM dig_site WHERE id = 'd1'")[0] == ("", ""), "after reset: their dig site is free")
    check([r[0] for r in server.sql("SELECT run_key FROM knockout_player WHERE player_id = ?", (pid,))] == ["ko_drawn"], "after reset: knockout sign-up gone, the drawn bracket's seat kept")
    check(lead.get("/alliance").get("mine") is None, "after reset: in no alliance")
    check(server.sql("SELECT COUNT(*) FROM hero_owned WHERE player_id = ?", (lead.id,))[0][0] == 0, "after reset: no heroes on the server")
    check(server.sql("SELECT COUNT(*) FROM world_player_castle WHERE x >= 0 AND player_id = ?", (lead.id,))[0][0] == 0, "after reset: no castle on the map")
    left = sum(server.sql(f"SELECT COUNT(*) FROM {t} WHERE player_id = ?", (lead.id,))[0][0] for t in ("reward_claim", "quest_count", "store_state"))
    check(left == 0, "after reset: no claimed rewards, quest counts or Store state (a new tutorial pays again)")
    lead.setup(); lead.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    check(lead.post("/rewards/tutorial", {"gift": "start_coins"}, ok=False)[0] == 200, "the start coins pay again after the reset")
    mine = mate.get("/alliance")["mine"]
    check(mine is not None and len(mine["members"]) == 1, "the alliance lives on with the other member")
    check(next(m for m in mine["members"] if m["id"] == mate.id)["rank"] == 2, "and they lead it now")


if __name__ == "__main__":
    run(test)
