"""The map's bot alliances can be joined: one per bot tag in the browse list, bot castles as named members, open to join.
Also: the reset forgets the player's chat lines."""
import os, sys
from datetime import datetime, timedelta, timezone
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    p = Player("botjoiner").setup()
    p.get("/world/map")   # makes sure the map (and its bot castles) exists
    bot_tags = {r[0] for r in server.sql("SELECT DISTINCT tag FROM world_map_castle WHERE tag != ''")}
    check(len(bot_tags) > 0, f"the map has bot alliances ({len(bot_tags)} tags)")
    listed = p.get("/alliance/browse")["alliances"]
    listed_tags = {a["tag"] for a in listed}
    check(bot_tags <= listed_tags, "every bot tag is a joinable alliance in the list")
    bot = next(a for a in listed if a["tag"] in bot_tags)
    check(len(bot["members"]) > 0 and all(m["name"] != "Player" for m in bot["members"]), "its members are the named bot castles")
    check(not bot["approval"], "open to join")
    again = p.get("/alliance/browse")["alliances"]
    check(len(again) == len(listed), "asking again makes no duplicates")
    p.post("/alliance/join", {"allianceId": bot["id"]})
    mine = p.get("/alliance").get("mine")
    check(mine is not None and mine["tag"] == bot["tag"], "the player joined the bot alliance")
    p.post("/world/chat/send", {"shardId": "dev-1", "channel": "global", "allianceTag": "", "senderName": "Old", "text": "hello"})
    check(server.sql("SELECT COUNT(*) FROM shard_chat WHERE player_id = ?", (p.id,))[0][0] == 1, "a chat line is stored")
    p.post("/debug/reset-me")
    check(server.sql("SELECT COUNT(*) FROM shard_chat WHERE player_id = ?", (p.id,))[0][0] == 0, "the reset deletes the player's chat lines")

    # a player who never opened the World Map (profile sent from the Town, castle not placed) can still join
    q = Player("townonly")
    q.post("/world/castle/profile", {"name": "TownOnly", "avatar": "", "power": 100, "defence": []})
    check(server.sql("SELECT x FROM world_player_castle WHERE player_id = ?", (q.id,))[0][0] == -1, "profile alone leaves the castle unplaced")
    q.post("/alliance/join", {"allianceId": bot["id"]})
    mine = q.get("/alliance").get("mine")
    check(mine is not None and mine["tag"] == bot["tag"], "they joined without opening the map")
    check(any(m["name"] == "TownOnly" for m in mine["members"]), "and show by name in the member list")

    # the bot members help requests: one more help each 20 s of a request's age, each bot once
    q.town(server, building="Farm")   # help is only for a build that runs on the server
    q.post("/alliance/help/ask", {"kind": "build", "target": "Farm", "label": "Farm II", "maxHelps": 3})
    ends = q.progress()[0]["Farm"]["buildEnds"]
    req = lambda: next(r for r in q.get("/alliance")["mine"]["requests"] if r["target"] == "Farm")
    check(req()["helps"] == 0, "a new request has no bot help yet")
    old = (datetime.now(timezone.utc) - timedelta(seconds=45)).strftime("%Y-%m-%dT%H:%M:%S.%fZ")   # the server's own "O" form
    server.sql("UPDATE player_progress SET buildings_json = json_set(buildings_json, '$.entries[5].buildStarts', 1) WHERE player_id = ?", (q.id,))   # the Farm's build is older than the request
    server.sql("UPDATE alliance_help SET created_utc = ? WHERE player_id = ?", (old, q.id))
    first = req()
    check(first["helps"] == 1 and first["helpers"][0] != q.id, "45 s later a bot member helped once")
    check(ends - q.progress()[0]["Farm"]["buildEnds"] == 60 * 10**7, "the bot's help cut the build on the server by the Tower's 1 min")
    second = req()
    check(second["helps"] == 2 and len(set(second["helpers"])) == 2, "the next poll another bot helped (40 s worth)")
    check(req()["helps"] == 2, "no more until the request is older")


if __name__ == "__main__":
    run(test)
