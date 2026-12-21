"""Technical research on the server: the server-owned research levels cut the gem price of a shield (and never to zero)."""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def gems(p):
    return p.get("/wallet")["gems"]


def test(server):
    def research(p, levels):
        p.town(server, researched=levels)   # research is the server's: written straight into the test DB

    a = Player("alpha").setup()
    a.post("/wallet/grant", {"kind": "gems", "amount": 2000, "reason": "test"})

    g = gems(a); a.post("/world/shop/buy", {"index": 1})
    check(g - gems(a) == 200, f"no research: a shield costs 200 gems ({g - gems(a)})")

    # Shield I and II at max (5 + 5 levels, 1% a level) = -10%; another line's levels don't count
    research(a, [("shield.1", 5), ("shield.2", 5), ("teleport.1", 5)])
    g = gems(a); a.post("/world/shop/buy", {"index": 1})
    check(g - gems(a) == 180, f"Shield -10%: 180 gems ({g - gems(a)})")

    research(a, [("shield.1", 5)])
    g = gems(a); a.post("/world/shop/buy", {"index": 1})
    check(g - gems(a) == 190, f"Shield -5%: 190 gems ({g - gems(a)})")


if __name__ == "__main__":
    run(test)
