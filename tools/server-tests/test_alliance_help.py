"""Step 6.2 on the server: help requests (ask, help once, help all, daily limit, full request, close) and shard
requests / donations (8 h clocks, shards move between server inventories, outsiders refused)."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def err(p, path, body=None):
    status, data = p.post(path, body, ok=False)
    return data.get("error") if status >= 300 else None


def shards(p, item, skill=False):
    snap = p.get("/skills" if skill else "/heroes")
    return next((s["count"] for s in snap["shards"] if s["id"] == item), 0)


def test(server):
    a = Player("asker").setup(tag="HLP")
    b = Player("helper").setup(tag="HLP")
    c = Player("other").setup(tag="HLP")
    out = Player("outsider").setup(tag="OUT")
    for p in (a, b, c, out):
        p.post("/skills/bootstrap", {"Owned": [], "Shards": [{"Id": "20_WarCry", "Count": 5}], "Levels": []})
    b.post("/heroes/grant-shards", {"heroId": "Kali", "count": 3})

    # help requests
    check(err(out, "/alliance/help/ask", {"kind": "build", "target": "TownHall", "label": "x", "maxHelps": 5}) is None, "outsider asks in their own alliance")
    check(err(a, "/alliance/help/ask", {"kind": "build", "target": "TownHall", "label": "Town Hall IV", "maxHelps": 2}) is None, "ask help for a build")
    check(err(a, "/alliance/help/ask", {"kind": "build", "target": "TownHall", "label": "Town Hall IV", "maxHelps": 2}) == "Already asked", "same build twice refused")
    check(err(a, "/alliance/help/ask", {"kind": "steal", "target": "x", "maxHelps": 2}) == "Nothing to help with", "unknown kind refused")
    check(err(a, "/alliance/help/ask", {"kind": "research", "target": "Might2", "label": "Research: Might II", "maxHelps": 99}) is None, "ask help for research")
    reqs = b.get("/alliance")["mine"]["requests"]
    check(len(reqs) == 2 and all(r["memberId"] == a.id for r in reqs), "members see both requests (and not the other alliance's)")
    build = next(r for r in reqs if r["kind"] == "build")
    research = next(r for r in reqs if r["kind"] == "research")
    check(research["maxHelps"] == 29, f"maxHelps capped at 29, the Alliance Tower XXV most ({research['maxHelps']})")
    check(err(a, "/alliance/help", {"id": build["id"]}) == "You can't help yourself", "can't help yourself")
    check(err(out, "/alliance/help", {"id": build["id"]}) == "That request is gone", "outsider can't help")
    xp = b.get("/alliance")["mine"]["xp"]
    left = b.get("/alliance")["helpsLeft"]
    check(err(b, "/alliance/help", {"id": build["id"]}) is None, "helper helps")
    st = b.get("/alliance")
    check(st["helpsLeft"] == left - 1 and st["mine"]["xp"] == xp + 5, "help uses a daily help and gives 5 alliance xp")
    check(err(b, "/alliance/help", {"id": build["id"]}) == "Already helped", "help once per request")
    r = next(r for r in a.get("/alliance")["mine"]["requests"] if r["id"] == build["id"])
    check(r["helps"] == 1 and r["helpers"] == [b.id], "asker sees 1 help from the helper")

    st = c.post("/alliance/help/all")
    check(st["helpsLeft"] == left - 2, "help all: 2 requests helped")
    full = next((r for r in a.get("/alliance")["mine"]["requests"] if r["id"] == build["id"]), None)
    check(full is not None and full["helps"] == 2, "a full request stays for its owner (to count the last help)")
    check(all(r["id"] != build["id"] for r in b.get("/alliance")["mine"]["requests"]), "a full request is hidden from others")
    check(err(b, "/alliance/help/close", {"id": research["id"]}) == "That's not your request", "only the owner closes")
    check(err(a, "/alliance/help/close", {"id": build["id"]}) is None, "owner closes it")
    check(all(r["id"] != build["id"] for r in a.get("/alliance")["mine"]["requests"]), "closed request gone")

    server.sql("update alliance_clock set helps_today = 999 where player_id = ?", (b.id,))
    check(err(b, "/alliance/help", {"id": research["id"]}) == "No helps left today", "daily help limit")

    # shard requests and donations
    check(err(a, "/alliance/shards/ask", {"item": "Kali", "skill": False}) is None, "ask for Kali shards")
    check(err(a, "/alliance/shards/ask", {"item": "Kali", "skill": False}).startswith("Next request in"), "one request every 8 h")
    st = a.get("/alliance")
    check(st["shardRequestCooldown"] > 8 * 3600 - 60, "request clock is about 8 h")
    req = st["mine"]["shardRequests"][0]
    check(req["memberId"] == a.id and req["max"] == 10 and req["got"] == 0, "request for 10 shards")
    check(err(a, "/alliance/shards/donate", {"id": req["id"]}) == "That's your own request", "can't donate to yourself")
    check(err(out, "/alliance/shards/donate", {"id": req["id"]}) == "That request is gone", "outsider can't donate")
    check(err(c, "/alliance/shards/donate", {"id": req["id"]}) == "You have no shards of that to spare", "no shards, no donation")
    before_a, before_b = shards(a, "Kali"), shards(b, "Kali")
    check(err(b, "/alliance/shards/donate", {"id": req["id"]}) is None, "helper donates a Kali shard")
    check(shards(a, "Kali") == before_a + 1 and shards(b, "Kali") == before_b - 1, "the shard moved on the server")
    st = b.get("/alliance")
    check(st["donateCooldown"] > 8 * 3600 - 60, "donation clock is about 8 h")
    check(st["mine"]["shardRequests"][0]["got"] == 1 and st["mine"]["shardRequests"][0]["donors"] == [b.id], "request shows 1 of 10 from the helper")
    check(err(b, "/alliance/shards/donate", {"id": req["id"]}).startswith("Next donation in"), "one donation every 8 h")

    # skill shards, and a completed request closes
    server.sql("update alliance_clock set last_request_utc = '' where player_id = ?", (c.id,))
    check(err(c, "/alliance/shards/ask", {"item": "20_WarCry", "skill": True}) is None, "ask for skill shards")
    sreq = next(r for r in a.get("/alliance")["mine"]["shardRequests"] if r["memberId"] == c.id)
    server.sql("update alliance_shard_request set got = 9 where id = ?", (sreq["id"],))
    before = shards(c, "20_WarCry", True)
    check(err(a, "/alliance/shards/donate", {"id": sreq["id"]}) is None, "the 10th skill shard")
    check(shards(c, "20_WarCry", True) == before + 1 and shards(a, "20_WarCry", True) == 4, "skill shard moved")
    check(all(r["id"] != sreq["id"] for r in a.get("/alliance")["mine"]["shardRequests"]), "a filled request closes")

    # leaving takes your requests along
    a.post("/alliance/leave")
    check(not c.get("/alliance")["mine"]["requests"] and not c.get("/alliance")["mine"]["shardRequests"], "leaving removes the player's requests")


if __name__ == "__main__":
    run(test)
