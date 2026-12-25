"""/skills/combine turns 10 shards into the skill on the server (the device used to send a grant, refused when hosted)."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Player, check, run


def test(server):
    p = Player("combiner").setup()
    p.post("/skills/bootstrap", {"Owned": [], "Shards": [], "Levels": []})
    check(p.post("/skills/combine", {"skillId": "20_WarCry"}, ok=False)[0] == 409, "no shards: refused")
    server.sql("INSERT INTO skill_shards (player_id, skill_id, count) VALUES (?, '20_WarCry', 12)", (p.id,))
    s = p.post("/skills/combine", {"skillId": "20_WarCry"})
    check("20_WarCry" in s["owned"], "10 shards: the skill is owned")
    check(next(x["count"] for x in s["shards"] if x["id"] == "20_WarCry") == 2, "and 2 shards are left")
    check(p.post("/skills/combine", {"skillId": "20_WarCry"}, ok=False)[0] == 409, "owned already: refused")


if __name__ == "__main__":
    run(test)
