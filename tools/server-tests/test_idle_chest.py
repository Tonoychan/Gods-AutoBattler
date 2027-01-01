"""The idle chest (Docs/RetentionPlan.md step 2): it fills while the player is away, up to the 8-hour cap, faster further
in the campaign; a claim pays it once and starts it again; a second claim right after gets nothing."""
import datetime, json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    a = Player("idlea").setup()
    ago = lambda hours: (datetime.datetime.now(datetime.timezone.utc) - datetime.timedelta(hours=hours)).isoformat()
    set_since = lambda p, hours: server.sql("UPDATE idle_chest SET since_utc = ? WHERE player_id = ?", (ago(hours), p.id))

    s = a.get("/idle")
    check(s["hours"] < 0.01 and not s["full"] and s["capHours"] == 8 and not s["rewards"], "a new chest starts empty, 8-hour cap")
    check(a.post("/idle/claim", {}, ok=False)[0] == 400, "nothing to claim yet")

    set_since(a, 20)   # away for 20 hours: stops at the cap
    s = a.get("/idle")
    check(s["full"] and s["hours"] == 8 and s["rewards"]["coins"] == 8 * 60 and s["rewards"]["gems"] == 4, "full after 8 hours: 480 coins, 4 gems at stage 0")
    before = a.get("/wallet")
    r = a.post("/idle/claim", {})
    check(r["wallet"]["coins"] == before["coins"] + 480 and r["wallet"]["gems"] == before["gems"] + 4 and r["wallet"]["food"] == before["food"] + 240,
          "the claim pays coins, gems and resources")
    check(r["next"]["hours"] < 0.01, "and the chest starts filling again")
    check(a.post("/idle/claim", {}, ok=False)[0] == 400, "a second claim right after gets nothing")

    # further in the campaign, it fills faster
    b = Player("idleb").setup()
    b.post("/progress/bootstrap", {"highestCleared": 19, "selectedLevel": 0, "stars": '{"levels":[],"chests":[]}', "buildings": "{}", "research": "{}",
                                   "quests": "{}", "profile": "{}"})
    b.get("/idle")
    set_since(b, 2)
    s = b.get("/idle")
    check(s["rewards"]["coins"] == 2 * (60 + 8 * 20) and s["rewards"]["gems"] == 1, "stage 20, 2 hours: 440 coins, 1 gem")


if __name__ == "__main__":
    run(test)
