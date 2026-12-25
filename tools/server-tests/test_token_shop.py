"""Event tokens and the token shop (Docs/Events.md 1.5): buying, weekly stock, tokens turning into coins on Monday.
Run from the repo root:  python -I tools/server-tests/test_token_shop.py"""
import json, os, sys, tempfile, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import ROOT, Player, check, run

FILE = os.path.join(tempfile.mkdtemp(prefix="blueprint-"), "blueprint.json")
data = json.load(open(os.path.join(ROOT, "server", "blueprint.json"), encoding="utf-8"))
def save():
    with open(FILE, "w", encoding="utf-8") as f: json.dump(data, f)
    save.n += 1; os.utime(FILE, (time.time() + save.n, time.time() + save.n))
save.n = 0
save()


def test(server):
    p = Player("shopper").setup()
    p.post("/skills/bootstrap", {"Owned": [], "Shards": [], "Levels": []})
    shop = lambda: p.post("/events/token-shop")["state"]
    item = lambda i: next(x for x in shop()["items"] if x["id"] == i)
    buy = lambda i: p.post("/events/token-shop/buy", {"id": i}, ok=False)
    s = shop()
    check(s["tokens"] == 0 and len([x for x in s["items"] if x["id"] != "moksha_dice"]) == 8 and s["coinsPerToken"] == 10, "eight items (and Moksha Patam's die while it runs), no tokens yet")
    check(buy("coins")[1]["error"] == "Not enough tokens" and item("coins")["left"] == 5, "nothing without tokens, and the stock stays")
    check(p.post("/wallet/grant", {"kind": "eventTokens", "amount": 999, "reason": "x"}, ok=False)[0] == 400 and p.post("/wallet/grant", {"kind": "tokens", "amount": 999, "reason": "x"}, ok=False)[0] == 400,
          "the game can't give itself tokens")
    p.post("/debug/tokens", {"points": 500})
    c0 = p.get("/wallet")["coins"]
    status, r = buy("coins")
    check(status == 200 and r["state"]["tokens"] == 460 and p.get("/wallet")["coins"] - c0 == 5000 and item("coins")["left"] == 4, "coins: 40 tokens for 5,000, one less in stock")
    g0 = p.get("/wallet")["gems"]
    check(buy("gems")[0] == 200 and p.get("/wallet")["gems"] - g0 == 50, "gems arrive")
    check(buy("gems")[1]["error"] == "Sold out until Monday" and shop()["tokens"] == 310, "a second one is sold out and costs nothing")
    status, r = buy("chest")
    got = {x["kind"]: x for x in r["rewards"]}
    check(status == 200 and set(got) == {"heroShards", "skillShards", "gems"} and got["heroShards"]["id"], f"the chest gives all it holds, with a named hero: {got['heroShards']['id']}")
    check(server.sql("SELECT count FROM hero_shards WHERE player_id = ? AND hero_id = ?", (p.id, got["heroShards"]["id"]))[0][0] == 15, "the shards are in the inventory")
    check(buy("nothing")[0] == 400, "an unknown item is refused")
    check(p.get("/events/active")["tokens"] == 10, "the hub knows the tokens")

    # a new week
    p.post("/debug/tokens", {"points": 330})
    server.sql("UPDATE players SET tokens_week = '20260105' WHERE id = ?", (p.id,))
    c0 = p.get("/wallet")["coins"]
    a = p.get("/events/active")
    check(a["tokens"] == 0 and p.get("/wallet")["coins"] - c0 == 3400, "340 old tokens became 3,400 coins")
    check([m["title"] for m in a["mails"]] == ["Your tokens became coins"] and a["mails"][0]["rewards"][0]["amount"] == 3400, "with a letter")
    check(p.get("/events/active")["mails"] == [] and p.get("/wallet")["coins"] - c0 == 3400, "once")
    server.sql("UPDATE players SET event_tokens = 7, tokens_week = '20260105' WHERE id = ?", (p.id,))
    p.post("/debug/tokens", {"points": 100})
    check(shop()["tokens"] == 100, "new tokens don't save old ones")
    server.sql("UPDATE event_claim SET board_key = 'tokenshop@20260105' WHERE owner_id = ?", (p.id,))
    check(item("gems")["left"] == 1, "the stock is full again in a new week")

    data["events"]["tokenShop"] = {"coinsPerToken": 3, "lists": [[{"id": "one", "name": "One", "price": 5, "stock": 2, "rewards": [{"kind": "food", "amount": 9}]}]]}
    save()
    s = shop()
    check([x["id"] for x in s["items"] if x["id"] != "moksha_dice"] == ["one"] and s["coinsPerToken"] == 3 and buy("one")[0] == 200, "the admin's own list is sold")


run(test, FILE)
