"""Local multi-player test harness for world-server.

Starts its own server (port 5081, a fresh SQLite file in a temp folder, Development + DevAuth) so the real
data/game.db is never touched, and plays as several fake players through the "X-Dev-Player" header.
Run a test from the repo root:  python -I tools/server-tests/test_building_window.py
"""
import json, os, sqlite3, subprocess, sys, tempfile, time, urllib.error, urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
PORT = int(os.environ.get("WORLD_TEST_PORT", 5081))   # another port per test runs them side by side
BASE = f"http://localhost:{PORT}"
STRONG = ["Athena", "Durga", "Ganesha", "Zeus", "Brahma"]


class Server:
    def __init__(self, blueprint=None):
        self.dir = tempfile.mkdtemp(prefix="world-test-")
        self.db_path = os.path.join(self.dir, "game.db")
        self.log = open(os.path.join(self.dir, "server.log"), "w")
        # WORLD_SERVER_DLL: run a build from elsewhere (while a dev server holds world-server/bin)
        dll = os.environ.get("WORLD_SERVER_DLL")
        self.proc = subprocess.Popen(
            (["dotnet", dll] if dll else ["dotnet", "run", "--no-build", "--"]) + ["--environment", "Development", "--DevAuth=true",
             f"--Database:Path={self.db_path}", f"--Urls={BASE}", "--DevHttpTrace=false",
             f"--EventLevels={os.environ.get('EVENT_LEVELS', 'false')}",   # most test players have no Town: test_event_levels.py turns it on
             f"--Gacha:BlueprintPath={blueprint or os.path.join(ROOT, 'server', 'blueprint.json')}"],   # not the dev version: it changes
            cwd=os.path.join(ROOT, "world-server"), stdout=self.log, stderr=subprocess.STDOUT)
        for _ in range(120):
            try:
                urllib.request.urlopen(BASE + "/health", timeout=1)
                return
            except Exception:
                time.sleep(0.5)
        self.stop()
        raise RuntimeError("server did not start, see " + self.log.name)

    def sql(self, query, args=()):
        con = sqlite3.connect(self.db_path, timeout=10)
        try:
            rows = con.execute(query, args).fetchall()
            con.commit()
            return rows
        finally:
            con.close()

    def stop(self):
        self.proc.terminate()
        try:
            self.proc.wait(10)
        except subprocess.TimeoutExpired:
            self.proc.kill()
        self.log.close()


class Player:
    def __init__(self, name):
        self.name = name
        self.id = "dev-" + name

    def call(self, method, path, body=None, ok=True):
        req = urllib.request.Request(BASE + path, method=method, data=None if body is None else json.dumps(body).encode(),
                                     headers={"X-Dev-Player": self.name, "Content-Type": "application/json"})
        try:
            with urllib.request.urlopen(req, timeout=30) as r:
                status, text = r.status, r.read().decode()
        except urllib.error.HTTPError as e:
            status, text = e.code, e.read().decode()
        data = json.loads(text) if text else None
        if ok and status >= 300:
            raise AssertionError(f"{self.name} {method} {path} -> {status} {text}")
        return data if ok else (status, data)

    def get(self, path, **kw): return self.call("GET", path, **kw)
    def post(self, path, body=None, **kw): return self.call("POST", path, body or {}, **kw)

    def setup(self, tag="", heroes=STRONG, level=60, rarity=5):
        """Wallet, heroes and a castle on the map with a profile (name, alliance tag, defence)."""
        self.post("/wallet/bootstrap", {"coins": 1000, "gems": 100})
        self.post("/heroes/bootstrap", {"Owned": heroes, "Shards": [],
                                        "Progress": [{"Hero": h, "Level": level, "Xp": 0, "Rarity": rarity} for h in heroes]})
        shard = self.get("/world/shard")
        self.x, self.y = shard["castle"]["x"], shard["castle"]["y"]
        self.heroes = heroes
        self.post("/world/castle/profile", {"name": self.name, "avatar": "", "tag": tag, "power": 8000,
                                            "defence": [{"Hero": h, "Equipped": []} for h in heroes[:5]]})
        if tag:   # the server ignores the profile's tag: be in a real alliance with it
            have = [x for x in self.get("/alliance/browse")["alliances"] if x["tag"] == tag]
            if have:
                self.post("/alliance/join", {"allianceId": have[0]["id"]})
            else:
                self.post("/wallet/grant", {"kind": "coins", "amount": 1000, "reason": "test"})
                self.post("/alliance/create", {"name": "Team " + tag, "tag": tag})
        return self

    def town(self, server, levels=None, ruined=(), building=None, build_secs=3600, research=None, research_secs=3600, researched=()):
        """Seeds this player's progress, then writes its server-owned Town straight into the test DB (the game can't):
        building levels ({"TownHall": 5}), ruins, one running build and the running research, research levels."""
        self.post("/wallet/bootstrap", {"coins": 1000, "gems": 100}, ok=False)   # progress needs a wallet first
        self.post("/progress/bootstrap", {"highestCleared": 0, "selectedLevel": 0, "stars": "", "buildings": "", "research": "", "quests": ""}, ok=False)
        now = ticks()
        ids = ["TownHall", "SummonShrine", "CoinMine", "Academy", "AllianceTower", "Farm", "LumberMill", "Quarry", "Workshop",
               "Storehouse", "KuberaMarket", "Gurukul", "YagnaAltar", "TirthaHall"]
        entries = [{"id": i, "level": (levels or {}).get(i, 1), "ruined": i in ruined, "since": 0, "banked": 0,
                    "buildStarts": now if i == building else 0, "buildEnds": now + build_secs * 10**7 if i == building else 0} for i in ids]
        res = {"levels": [{"id": i, "level": lv} for i, lv in researched], "busy": research or "",
               "busyStart": now if research else 0, "busyEnds": now + research_secs * 10**7 if research else 0}
        server.sql("update player_progress set buildings_json = ?, research_json = ? where player_id = ?",
                   (json.dumps({"entries": entries, "builders": 1}), json.dumps(res), self.id))
        return self

    def progress(self):
        """The server's Town now: (buildings by id, research)."""
        p = self.get("/progress")
        b = json.loads(p["buildings"])
        return {e["id"]: e for e in b["entries"]}, json.loads(p["research"])

    def march(self, target, squad=0, tag="", heroes=None, **extra):
        body = {"squad": squad, "targetId": target["id"], "fromX": self.x, "fromY": self.y, "toX": target["x"], "toY": target["y"],
                "townHallLevel": 25, "squadPower": 8000, "accountPower": 1000, "allianceTag": tag,
                "heroes": heroes or self.heroes}
        body.update(extra)
        return self.post("/world/march/start", body)

    def wait_fight(self, march_id, key, timeout=90):
        """Ticks until the march's fight comes back in the tick reply's `key` list; returns (fight, notices seen)."""
        notices = []
        end = time.time() + timeout
        while time.time() < end:
            t = self.post("/world/tick")
            notices += t.get("notices") or []
            for f in t.get(key) or []:
                if f.get("marchId") == march_id:
                    return f, notices
            time.sleep(1)
        raise AssertionError(f"{self.name}: no {key} result for {march_id} in {timeout}s")


def ticks():
    """.NET UTC ticks now (the server's timers)."""
    return int((time.time() + 62135596800) * 10**7)


def check(cond, what):
    print(("  ok   " if cond else "  FAIL ") + what)
    if not cond:
        check.failed += 1
check.failed = 0


def run(test, blueprint=None):
    server = Server(blueprint)
    try:
        test(server)
    except Exception as e:
        check(False, f"crashed: {e!r}")
    finally:
        server.stop()
    print("PASSED" if check.failed == 0 else f"FAILED ({check.failed})", "| server log:", server.log.name)
    sys.exit(1 if check.failed else 0)
