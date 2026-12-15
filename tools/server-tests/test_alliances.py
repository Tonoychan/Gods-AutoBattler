"""Step 6.1 alliances on the server: create, open join, approval, ranks, kick, leave cooldown, leader hand-over, and
the map tag / chat / building rules following the server membership instead of the client's claim."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def err(p, path, body=None):
    status, data = p.post(path, body, ok=False)
    return data.get("error") if status >= 300 else None


def test(server):
    lead = Player("lead").setup()
    lead.post("/world/castle/profile", {"name": "lead", "avatar": "", "tag": "FAKE", "power": 8000, "defence": []})   # a claim the server must ignore
    off = Player("officer").setup()
    mem = Player("member").setup()
    late = Player("late").setup()

    me = lead.get("/alliance")
    check(me["mine"] is None, "no alliance at start")
    castle = server.sql("select tag from world_player_castle where player_id=?", (lead.id,))[0][0]
    check(castle == "", f"profile tag claim ignored (tag {castle!r})")

    check(err(lead, "/alliance/create", {"name": "Ab", "tag": "GOD"}) == "The name needs 3 to 20 letters", "short name refused")
    check(err(lead, "/alliance/create", {"name": "Gods", "tag": "GO"}) is not None, "2-letter tag refused")
    coins = lead.get("/wallet")["coins"]
    check(err(lead, "/alliance/create", {"name": "Gods of War", "tag": "gow", "approval": False}) is None, "create")
    check(lead.get("/wallet")["coins"] == coins - 1000, "create costs 1,000 coins on the server")
    st = lead.get("/alliance")
    check(st["mine"]["tag"] == "GOW" and st["rank"] == 2, "founder is Leader of [GOW]")
    aid = st["mine"]["id"]
    check(err(off, "/alliance/create", {"name": "gods of war", "tag": "XYZ"}) == "That name is taken", "duplicate name refused")
    check(err(off, "/alliance/create", {"name": "Other", "tag": "GOW"}) == "That tag is taken", "duplicate tag refused")

    check(err(off, "/alliance/join", {"allianceId": aid}) is None, "open alliance: join at once")
    check(off.get("/alliance")["mine"]["id"] == aid, "officer-to-be is a member")
    check(err(off, "/alliance/promote", {"playerId": lead.id}) is not None, "a member can't promote the leader")
    check(err(lead, "/alliance/promote", {"playerId": off.id}) is None, "leader promotes to Officer")

    check(err(lead, "/alliance/settings", {"notice": "Hi", "approval": True}) is None, "leader turns approval on")
    check(err(mem, "/alliance/join", {"allianceId": aid}) is None and mem.get("/alliance")["pending"] == aid, "approval alliance: application pending")
    check(mem.get("/alliance")["mine"] is None, "applicant not a member yet")
    check(any(a["id"] == mem.id for a in off.get("/alliance")["mine"]["applicants"]), "officer sees the applicant")
    check(err(off, "/alliance/accept", {"playerId": mem.id}) is None, "officer accepts")
    check(mem.get("/alliance")["mine"]["id"] == aid, "applicant is now a member")
    check(any("Welcome" in n["title"] for n in mem.post("/world/tick").get("notices") or []), "accepted player gets a notice")

    check(err(off, "/alliance/kick", {"playerId": lead.id}) is not None, "officer can't kick the leader")
    check(err(off, "/alliance/demote", {"playerId": mem.id}) == "Only the leader can demote", "officer can't demote")
    check(err(mem, "/alliance/settings", {"notice": "x"}) is not None, "member can't change settings")

    # map tag, chat and building rules follow the membership
    mem.post("/world/castle/profile", {"name": mem.name, "avatar": "", "tag": "ZZZ", "power": 8000, "defence": []})
    tag = server.sql("select tag from world_player_castle where player_id=?", (mem.id,))[0][0]
    check(tag == "GOW", f"map tag = server alliance even when the client says ZZZ ({tag!r})")
    check(any(c["id"] == "u:" + mem.id and c["tag"] == "GOW" for c in lead.get("/world/map")["castles"]), "others see [GOW] on the map")
    mem.post("/world/chat/send", {"channel": "alliance", "text": "hello allies", "allianceTag": "ZZZ", "senderName": mem.name})
    feed = lead.get("/world/chat?channel=alliance&sinceId=0")
    check(any(m.get("text", m.get("body")) == "hello allies" for m in feed["messages"]), "alliance chat reaches the alliance")
    check(not late.get("/world/chat?channel=alliance&allianceTag=GOW&sinceId=0")["messages"], "outsiders can't read it by naming the tag")

    # kick: no cooldown; leave: 1 h cooldown
    check(err(lead, "/alliance/kick", {"playerId": mem.id}) is None, "leader kicks")
    check(mem.get("/alliance")["mine"] is None and mem.get("/alliance")["joinCooldown"] == 0, "kicked: out, no wait")
    check(server.sql("select tag from world_player_castle where player_id=?", (mem.id,))[0][0] == "", "kicked: tag gone from the map")
    check(err(off, "/alliance/leave") is None, "officer leaves")
    check(off.get("/alliance")["joinCooldown"] > 3500, "leaving starts the 1 h wait")
    check("recently" in (err(off, "/alliance/join", {"allianceId": aid}) or ""), "can't join during the wait")

    # leader hand-over when the leader leaves
    lead.post("/alliance/settings", {"notice": "Hi", "approval": False})
    late.post("/alliance/join", {"allianceId": aid})
    check(err(lead, "/alliance/leave") is None, "leader leaves")
    check(late.get("/alliance")["rank"] == 2, "the last member becomes Leader")
    check(err(late, "/alliance/leave") is None and not server.sql("select 1 from alliance where id=?", (aid,)), "empty alliance is deleted")
    check([a for a in late.get("/alliance/browse")["alliances"] if not a["id"].startswith("bot")] == [],
          "browse has no real alliance again (the map's bot alliances stay)")


run(test)
