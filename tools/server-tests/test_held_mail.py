"""Event letters hold their prize (user: rewards that land on their own make the player unsure): nothing is paid until
the player claims the letter, the letter comes again until then, a claim pays once, and a second claim gets nothing."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    p = Player("holder", auto_claim=False).setup()
    server.sql("INSERT INTO event_mail (id, player_id, title, body, rewards_json, created_utc, held) VALUES "
               "('m1', ?, 'Prize', 'A prize', '[{\"kind\":\"coins\",\"amount\":700,\"id\":\"\"}]', '2026-12-26T00:00:00Z', 1)", (p.id,))
    before = p.get("/wallet")["coins"]
    mails = [m for m in p.get("/events/active")["mails"] if m["id"] == "m1"]
    check(len(mails) == 1 and mails[0]["held"] and p.get("/wallet")["coins"] == before, "the letter arrives holding 700 coins: none paid yet")
    check(len([m for m in p.get("/events/active")["mails"] if m["id"] == "m1"]) == 1, "it comes again until it is claimed")
    got = p.post("/events/mail/claim", {"id": "m1"})
    check(got["given"] == [{"kind": "coins", "amount": 700, "id": ""}] and p.get("/wallet")["coins"] == before + 700, "the claim pays the 700 coins")
    check(p.post("/events/mail/claim", {"id": "m1"}, ok=False)[1]["error"] == "already_claimed", "a second claim pays nothing")
    check(not [m for m in p.get("/events/active")["mails"] if m["id"] == "m1"], "and the letter doesn't come again")
    other = Player("thief", auto_claim=False).setup()
    server.sql("INSERT INTO event_mail (id, player_id, title, body, rewards_json, created_utc, held) VALUES "
               "('m2', ?, 'Prize', 'A prize', '[{\"kind\":\"gems\",\"amount\":50,\"id\":\"\"}]', '2026-12-26T00:00:00Z', 1)", (p.id,))
    check(other.post("/events/mail/claim", {"id": "m2"}, ok=False)[1]["error"] == "already_claimed", "nobody else can claim it")


if __name__ == "__main__":
    run(test)
