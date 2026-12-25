"""Hosted rule (FreshAccounts): a new account's first sync ignores the device's save and starts as a new player, so a
restored Android backup or an edited save can't seed the server. The name stays; the tutorials start again."""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
os.environ["FRESH_ACCOUNTS"] = "true"
from harness import Player, check, run


def test(server):
    p = Player("restored")
    p.post("/wallet/bootstrap", {"coins": 318718, "gems": 18040, "food": 5000})
    w = p.get("/wallet")
    check((w["coins"], w["gems"], w["food"]) == (0, 0, 0), "the device's coins, gems and food are ignored")
    p.post("/heroes/bootstrap", {"Owned": ["Zeus", "Athena"], "Shards": [], "Progress": []})
    check(p.get("/heroes")["owned"] == [], "the device's heroes are ignored")
    p.post("/skills/bootstrap", {"Owned": ["02_Cleave"], "Shards": [], "Levels": []})
    check(p.get("/skills")["owned"] == [], "the device's skills are ignored")
    profile = json.dumps({"name": "Tonn", "avatar": "Zeus", "lineup": "{\"entries\":[]}", "loadouts": "{}", "onboarding": 99, "questsTutorial": 1, "townHall3Tutorial": 1})
    p.post("/progress/bootstrap", {"highestCleared": 30, "selectedLevel": 30, "stars": '{"levels":[],"chests":[]}', "buildings": "{}", "research": "{}", "quests": "{}", "profile": profile})
    g = p.get("/progress")
    check(g["highestCleared"] == -1, "the device's campaign is ignored")
    pf = json.loads(g["profile"])
    check(pf["name"] == "Tonn" and pf["avatar"] == "Zeus", "the name and avatar stay")
    check(pf["onboarding"] == -1 and pf["questsTutorial"] == -1 and pf["lineup"] == "", "the tutorials start again, no lineup")
    check(p.post("/rewards/tutorial", {"gift": "start_coins"}, ok=False)[0] == 200, "and the tutorial pays the new account")


if __name__ == "__main__":
    run(test)
