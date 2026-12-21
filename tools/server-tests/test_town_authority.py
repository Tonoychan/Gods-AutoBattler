"""Phase 1 of Docs/ServerAuthority.md: the server owns the Town. The game can't set buildings or research through
/progress; rebuilds, upgrades, research and gem speed-ups follow the server's rules and wallet."""
import json, os, sys, threading, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def wallet(p):
    return p.get("/wallet")


def act(p, path, body=None):
    """A Town action: its refusal (None = done)."""
    return p.post(path, body or {})["error"]


def test(server):
    a = Player("builder").setup()
    lie = json.dumps({"entries": [{"id": "TownHall", "level": 25}], "builders": 2})
    research_lie = json.dumps({"levels": [{"id": "might.1", "level": 5}], "busy": ""})
    body = {"highestCleared": 0, "selectedLevel": 0, "stars": "", "buildings": lie, "research": research_lie, "quests": ""}
    a.post("/progress/bootstrap", body)
    b, r = a.progress()
    check(b["TownHall"]["level"] == 1 and b["Farm"]["ruined"] and not b["TownHall"]["ruined"], "a new account starts as a new game, whatever the game sent")
    check(r["levels"] == [], "and with no research")
    a.post("/progress/push", body)
    b, r = a.progress()
    check(b["TownHall"]["level"] == 1 and r["levels"] == [], "/progress/push can't set buildings or research")

    check(act(a, "/town/rebuild", {"id": "Farm"}) == "Not enough resources", "a rebuild needs 500 Food and Wood")
    for kind in ("food", "wood", "stone"):
        a.post("/wallet/grant", {"kind": kind, "amount": 5000, "reason": "test"})
    w = wallet(a)
    check(act(a, "/town/rebuild", {"id": "Farm"}) is None, "rebuild the Farm")
    check(wallet(a)["food"] == w["food"] - 500 and wallet(a)["wood"] == w["wood"] - 500, "the rebuild paid 500 Food and 500 Wood from the server wallet")
    check(act(a, "/town/rebuild", {"id": "Academy"}).startswith("Rebuild it at Town Hall"), "the Academy waits for its Town Hall level")
    check(act(a, "/town/upgrade", {"id": "TownHall"}) == "The builder is busy", "one builder: one build at a time")
    time.sleep(6)
    check(not a.progress()[0]["Farm"]["ruined"], "the 5 s rebuild finished on the server")

    w = wallet(a)
    check(act(a, "/town/upgrade", {"id": "Farm"}) == "Needs Town Hall 2", "no building above the Town Hall")
    check(act(a, "/town/upgrade", {"id": "TownHall"}) is None, "upgrade the Town Hall")
    check(wallet(a)["food"] == w["food"] - 750, f"Town Hall II costs 750 Food ({w['food'] - wallet(a)['food']})")
    b, _ = a.progress()
    secs = (b["TownHall"]["buildEnds"] - b["TownHall"]["buildStarts"]) / 10**7
    check(abs(secs - 60) < 1, f"Town Hall II takes the server's 60 s ({secs:.1f})")
    g = wallet(a)["gems"]
    check(act(a, "/town/speedup", {"kind": "build", "id": "TownHall"}) is None, "speed up with gems")
    check(wallet(a)["gems"] == g - 1 and a.progress()[0]["TownHall"]["level"] == 2, "1 gem a minute left, and the Town Hall is II now")

    check(act(a, "/research/start", {"id": "might.1"}).startswith("Research opens at Town Hall"), "research waits for its Town Hall level")
    a.town(server, levels={"TownHall": 3, "Academy": 1})
    check(act(a, "/research/start", {"id": "might.2"}) == "Needs Academy 6", "a tier needs its Academy level")
    check(act(a, "/research/start", {"id": "nope"}) == "Unknown research", "unknown research refused")
    w = wallet(a)
    check(act(a, "/research/start", {"id": "might.1"}) is None, "start Might I")
    check(wallet(a)["food"] == w["food"] - 300, f"Might I level 1 costs 300 Food ({w['food'] - wallet(a)['food']})")
    check(act(a, "/research/start", {"id": "vitality.1"}) == "The research slot is busy", "one research at a time")
    a.post("/wallet/grant", {"kind": "gems", "amount": 50, "reason": "test"})
    check(act(a, "/town/speedup", {"kind": "research"}) is None, "finish the research with gems")
    check(a.progress()[1]["levels"] == [{"id": "might.1", "level": 1}], "Might I is level 1 on the server")

    # Yagna blessings: paid and kept by the server, and its timers use them
    a.town(server, levels={"TownHall": 5, "Academy": 5, "YagnaAltar": 3})
    for kind in ("food", "wood", "stone"):
        a.post("/wallet/grant", {"kind": kind, "amount": 20000, "reason": "test"})
    check(act(a, "/town/bless", {"kind": "Luck"}) == "Unknown blessing", "unknown blessing refused")
    w = wallet(a)
    check(act(a, "/town/bless", {"kind": "Builder"}) is None, "offer for the Builder blessing")
    paid = [w[k] - wallet(a)[k] for k in ("food", "wood", "stone")]
    check(paid == [1200, 1200, 800], f"an Altar III blessing costs 1,200 / 1,200 / 800 ({paid})")
    check(act(a, "/town/bless", {"kind": "Scholar"}) == "One blessing at a time", "one blessing at a time")
    act(a, "/town/upgrade", {"id": "TownHall"})
    secs = lambda e, s: (e - s) / 10**7
    th = a.progress()[0]["TownHall"]
    full = 60 * 1.507 ** 4
    check(abs(secs(th["buildEnds"], th["buildStarts"]) - full * (1 - 0.1575)) < 1, f"Altar III's Builder cuts Town Hall VI by 15.75% ({full:.0f} -> {secs(th['buildEnds'], th['buildStarts']):.0f} s)")
    act(a, "/research/start", {"id": "might.1"})
    r = a.progress()[1]
    check(abs(secs(r["busyEnds"], r["busyStart"]) - 600) < 1, "Builder leaves research alone")
    a.town(server, levels={"TownHall": 5, "Academy": 5, "YagnaAltar": 1}, ruined=["Farm"])
    check(act(a, "/town/bless", {"kind": "Scholar"}) is None, "offer for the Scholar blessing")
    act(a, "/research/start", {"id": "might.1"})
    r = a.progress()[1]
    check(abs(secs(r["busyEnds"], r["busyStart"]) - 510) < 1, "Scholar cuts research by 15% (600 -> 510 s)")
    a.town(server, levels={"TownHall": 5}, ruined=["YagnaAltar"])
    check(act(a, "/town/bless", {"kind": "Builder"}) == "Rebuild it first", "no blessing from a ruin")

    # the game saves its progress in the same moment it starts an upgrade: the save must not undo the paid upgrade
    lost = 0
    for _ in range(25):
        a.town(server, levels={"TownHall": 3})
        a.post("/wallet/grant", {"kind": "food", "amount": 500, "reason": "test"})
        a.post("/wallet/grant", {"kind": "wood", "amount": 500, "reason": "test"})
        pushes = [threading.Thread(target=lambda: [a.post("/progress/push", body) for _ in range(4)]) for _ in range(3)]
        for x in pushes: x.start()
        err = act(a, "/town/upgrade", {"id": "Farm"})
        for x in pushes: x.join()
        lost += err is not None or a.progress()[0]["Farm"]["buildEnds"] == 0
    check(lost == 0, f"a progress save never undoes an upgrade started in the same moment ({lost} of 25 lost)")


if __name__ == "__main__":
    run(test)
