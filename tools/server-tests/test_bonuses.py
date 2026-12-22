"""Bonuses the server applies: Neutral-Buildings held (hero stats, shown to the game), XP for a lost beast fight, and the
Forager, Healer and Teleport research. (Shield: test_research_discount. Builder, Scholar, Yagna: test_town_authority.)"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def near(p, sites):
    return min(sites, key=lambda s: (s["x"] - p.x) ** 2 + (s["y"] - p.y) ** 2)


def gems(p):
    return p.get("/wallet")["gems"]


def test(server):
    a = Player("holder").setup(tag="HLD")
    check(a.get("/alliance")["mine"]["held"] == [0, 0, 0, 0], "an alliance without buildings holds none")
    for size, count in ((0, 2), (3, 1)):
        ids = [r[0] for r in server.sql("select building_id from world_map_building where size = ? limit ?", (size, count))]
        for i in ids:
            server.sql("update world_map_building set owner_tag = 'HLD' where building_id = ?", (i,))
    check(a.get("/alliance")["mine"]["held"] == [2, 0, 0, 1], "two Small ones and the Throne are in the alliance's state")

    # a strong squad raids a resource point with Forager I at max (+5%); a weak one loses to a beast
    weak = Player("weak").setup(heroes=["Athena"], level=1, rarity=0)
    a.town(server, levels={"TownHall": 5}, researched=[("forager.1", 5)])
    sites = a.get("/world/map")["sites"]
    point = near(a, [s for s in sites if s["look"] in ("food", "wood", "stone") and s["level"] <= 5])
    beast = near(weak, [s for s in sites if s["kind"] == 0 and s["level"] >= 15])
    raid = a.march(point)
    lost = weak.march(beast)
    f, _ = a.wait_fight(raid["id"], "pveFights")
    want = round(point["level"] * (1200 if point["look"] == "stone" else 1500) * 1.05)
    check(f["won"] and f["rewards"][0]["amount"] == want, f"Forager +5%: Lv {point['level']} {point['look']} pays {want} ({f['rewards']})")
    f, _ = weak.wait_fight(lost["id"], "pveFights")
    xp = round(beast["level"] * 40 * 0.25)
    check(not f["won"] and f["xpPerHero"] == xp, f"a lost Lv {beast['level']} beast fight gives 25% XP ({f['xpPerHero']} of {xp})")
    p = weak.get("/heroes")["progress"][0]
    check(p["xp"] > 0 or p["level"] > 1, f"and the hero has it (Lv {p['level']}, {p['xp']} XP)")

    # the down hero: 15 min left = 15 gems, Healer -20% = 12
    weak.post("/wallet/grant", {"kind": "gems", "amount": 5000, "reason": "test"})
    weak.town(server, researched=[(f"healer.{i}", 5) for i in range(1, 5)])
    g = gems(weak)
    weak.post("/world/heal")
    check(g - gems(weak) == 12, f"Healer -20%: 15 gems becomes 12 ({g - gems(weak)})")

    mover = Player("mover").setup()
    mover.post("/wallet/grant", {"kind": "gems", "amount": 500, "reason": "test"})
    mover.town(server, researched=[("teleport.1", 5), ("teleport.2", 5)])
    g = gems(mover)
    spots = ((x, y) for x in range(20, 200, 7) for y in range(20, 200, 7))
    moved = next((s for s in spots if mover.post("/world/teleport", {"x": s[0], "y": s[1], "index": 3}, ok=False)[0] == 200), None)
    check(moved is not None and g - gems(mover) == 108, f"Teleport -10%: 120 gems becomes 108 ({g - gems(mover)})")


if __name__ == "__main__":
    run(test)
