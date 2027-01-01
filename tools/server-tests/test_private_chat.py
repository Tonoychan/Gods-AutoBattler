"""Private chat between two real players: both see the conversation (sent and received), the map castle id ("u:" +
player id) works as the recipient, a third player sees none of it, and bad recipients are refused."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    a = Player("dma").setup()
    b = Player("dmb").setup()
    send = lambda p, to, text, **kw: p.post("/world/dm/send", {"to": to, "senderName": p.name, "text": text}, **kw)
    feed = lambda p, since=0: p.get(f"/world/dm?sinceId={since}")["messages"]

    first = send(a, b.id, "hi b")
    check(first["fromId"] == a.id and first["toId"] == b.id and first["toName"] == b.name, "the reply names both players")
    send(b, "u:" + a.id, "hi a")   # the castle id from the map works too
    mine = feed(a)
    check([(m["fromId"], m["text"]) for m in mine] == [(a.id, "hi b"), (b.id, "hi a")], "a sees both lines, in order")
    check([m["text"] for m in feed(b)] == ["hi b", "hi a"], "and so does b")
    check([m["text"] for m in feed(a, mine[0]["id"])] == ["hi a"], "then only what follows")

    c = Player("dmc").setup()
    check(feed(c) == [], "a third player sees none of it")
    check(send(a, a.id, "me", ok=False)[0] == 400, "no messages to yourself")
    check(send(a, "dev-nobody", "x", ok=False)[0] == 400, "nor to a player who doesn't exist")
    check(send(a, b.id, "   ", ok=False)[0] == 400, "nor empty ones")
    check(send(a, b.id, "x" * 281, ok=False)[0] == 400, "nor too long ones")


if __name__ == "__main__":
    run(test)
