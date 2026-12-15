"""The map's bot alliances can be joined: one per bot tag in the browse list, bot castles as named members, open to join.
Also: the reset forgets the player's chat lines."""
import os, sys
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


if __name__ == "__main__":
    run(test)
