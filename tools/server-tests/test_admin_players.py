"""The admin tool's Players page: /admin/players lists every player and /admin/players/{id} shows one, read only, and
only with the shared AdminKey (a player's own sign-in, or a wrong key, gets nothing)."""
import json, os, sys, urllib.error, urllib.request
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
KEY = "test-admin-key-0123456789abcdef"
os.environ["ADMIN_KEY"] = KEY
from harness import BASE, Player, check, run


def admin(path, key=KEY):
    req = urllib.request.Request(BASE + path, headers={"X-Admin-Key": key} if key else {})
    try:
        with urllib.request.urlopen(req, timeout=30) as r: return r.status, json.loads(r.read().decode())
    except urllib.error.HTTPError as e: return e.code, None


def test(server):
    a = Player("viewa").setup()
    a.post("/progress/bootstrap", {"highestCleared": -1, "selectedLevel": 0, "stars": '{"levels":[],"chests":[]}', "buildings": "{}", "research": "{}", "quests": "{}",
                                   "profile": json.dumps({"name": "Tonn", "onboarding": 3})})
    Player("viewb").setup()
    check(admin("/admin/players", key=None)[0] == 401 and admin("/admin/players", key="wrong-key-0123456789abcdef")[0] == 401, "no key or a wrong key: nothing")
    check(a.get("/admin/players", ok=False)[0] == 401, "a player's own sign-in: nothing")
    status, body = admin("/admin/players")
    check(status == 200 and body["count"] == 2, "the list has both players")
    row = next(p for p in body["players"] if p["id"] == a.id)
    check(row["name"] == "Tonn" and row["heroes"] == 5 and row["coins"] > 0, "a row: name from the profile, heroes, coins")
    status, one = admin("/admin/players/" + a.id)
    check(status == 200 and len(one["heroes"]["owned"]) == 5 and one["wallet"]["coins"] == row["coins"], "one player's heroes and wallet")
    check(json.loads(one["progress"]["profile"])["name"] == "Tonn", "and their profile")
    check(admin("/admin/players/nobody")[0] == 404, "an unknown id: not found")


if __name__ == "__main__":
    run(test)
