"""Alliance and World chat between two players: each sees the other's lines in order, sending doesn't hide lines that
came in just before, and a device starting from nothing gets the newest 50 lines (not the channel's oldest)."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    pc = Player("chatpc").setup(tag="CHT")
    phone = Player("chatphone").setup(tag="CHT")
    say = lambda p, ch, text: p.post("/world/chat/send", {"channel": ch, "senderName": p.name, "text": text})
    feed = lambda p, ch, since=0: p.get(f"/world/chat?channel={ch}&sinceId={since}")["messages"]
    for i in range(3): say(pc, "alliance", f"pc {i}")
    mine = say(phone, "alliance", "phone 0")
    lines = feed(phone, "alliance")
    check([m["text"] for m in lines] == ["pc 0", "pc 1", "pc 2", "phone 0"], "the phone sees the PC's three lines before its own, in order")
    check([m["text"] for m in feed(pc, "alliance")][-1] == "phone 0", "and the PC sees the phone's")
    outsider = Player("chatout").setup()
    check(feed(outsider, "alliance") == [], "someone outside the alliance sees none of it")
    for i in range(60): say(pc, "global", f"g {i}")
    fresh = feed(phone, "global")
    check(len(fresh) == 50 and fresh[0]["text"] == "g 10" and fresh[-1]["text"] == "g 59", "starting from nothing: the newest 50, oldest first")
    check([m["text"] for m in feed(phone, "global", fresh[-2]["id"])] == ["g 59"], "then only what follows")


if __name__ == "__main__":
    run(test)
