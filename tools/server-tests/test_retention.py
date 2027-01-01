"""The server event log (Docs/RetentionPlan.md step 1): every signed-in player is marked as seen today; D1/D3/D7 count the
players of a first day who came back 1, 3 and 7 days later; server events (summons, gems spent, rewards) are logged;
/admin/retention answers only with the AdminKey."""
import datetime, json, os, sys, urllib.error, urllib.request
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
    today = datetime.datetime.now(datetime.timezone.utc).date()
    day = lambda n: (today - datetime.timedelta(days=n)).strftime("%Y%m%d")
    a = Player("reta").setup()      # seen today by signing in
    b = Player("retb").setup()
    check(server.sql("SELECT COUNT(*) FROM player_day WHERE day = ?", (day(0),))[0][0] == 2, "both players are marked as seen today")

    # history: three players first seen 8 days ago; one came back the next day, one after 3 days, one after 7
    for pid, back in (("old1", 7), ("old2", 5), ("old3", 1)):
        server.sql("INSERT INTO player_day (player_id, day) VALUES (?, ?)", (pid, day(8)))
        server.sql("INSERT INTO player_day (player_id, day) VALUES (?, ?)", (pid, day(back)))
    check(admin("/admin/retention", key=None)[0] == 401 and a.get("/admin/retention", ok=False)[0] == 401, "no key, or a player's sign-in: nothing")
    status, body = admin("/admin/retention?days=10")
    check(status == 200 and len(body["days"]) == 10, "ten days")
    row = next(r for r in body["days"] if r["day"] == day(8))
    check((row["newPlayers"], row["d1"], row["d3"], row["d7"]) == (3, 1, 1, 1), "8 days ago: 3 new, one back on D1, D3 and D7 each")
    check(body["days"][-1]["newPlayers"] == 2 and body["days"][-1]["active"] == 2, "today: the 2 new players are active")

    # server events
    a.post("/wallet/spend", {"kind": "gems", "amount": 5, "reason": "test"})
    status, body = admin("/admin/retention")
    kinds = {e["kind"]: e for e in body["events7d"]}
    check("gems_spent" in kinds and kinds["gems_spent"]["players"] == 1, "spending gems is logged")


if __name__ == "__main__":
    run(test)
