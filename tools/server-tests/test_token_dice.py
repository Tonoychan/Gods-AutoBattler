"""Moksha Patam's dice in the token shop while it runs (user): at the board's own token price, and the die lands on the board."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
os.environ["ALL_EVENTS_OPEN"] = "true"
from harness import Player, check, run


def test(server):
    p = Player("dicebuyer").setup()
    p.town(server, {"TownHall": 5})
    p.post("/debug/tokens", {"points": 500})
    shop = p.post("/events/token-shop")["state"]
    die = next((i for i in shop["items"] if i["id"] == "moksha_dice"), None)
    board = p.post("/events/mokshaPatam")["state"]
    check(die is not None and die["price"] == board["tokenPrice"] and die["rewards"] == [{"kind": "dice", "amount": 1, "id": ""}], "the shop sells the die at the board's price")
    tokens, dice = shop["tokens"], board["dice"]
    status, r = p.post("/events/token-shop/buy", {"id": "moksha_dice"}, ok=False)
    after = p.post("/events/token-shop")["state"]["tokens"]
    check(status == 200 and tokens - after == die["price"], "buying it spends the tokens")
    check(p.post("/events/mokshaPatam")["state"]["dice"] == dice + 1, "and the die is on the board")


if __name__ == "__main__":
    run(test)
