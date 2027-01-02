using System;
using System.Linq;
using UnityEngine;

/// <summary>
/// A short intro when a stage-gated feature opens (Docs/RetentionPlan.md 5a): once each, after the Quests and Arena
/// tutorials, on the home screen. Vishvakarma says what it is and points at its button; the tap opens it.
/// Daily Quests and the Arena have their own, longer tutorials.
/// </summary>
public partial class TownController
{
    float unlockIntroCheck;
    bool unlockIntroRunning;

    static bool UnlockIntroSeen(string id) => ("," + PlayerPrefs.GetString(Onboarding.UnlockIntrosKey, "") + ",").Contains("," + id + ",");

    void TickUnlockIntros()
    {
        if (!LiveGameData.AllowTutorial || unlockIntroRunning || questsTutorialRunning || townHall3Running || Time.unscaledTime < unlockIntroCheck) return;
        unlockIntroCheck = Time.unscaledTime + 0.5f;
        if (!Onboarding.IsDone || !QuestsTutorialSeen || !AtHome()) return;
        string R(string text) => $"<color=#B0442E>{text}</color>";
        if (Ready(TownFeatures.Alliances) && PlayerBuildings.Current.IsRuined(Buildings.AllianceTower))
        {
            // its button stays locked until the Alliance Tower stands: rebuild it first, the intro comes once it's up
            if (!PlayerBuildings.Current.IsBuilding(Buildings.AllianceTower) && !towerHintShown) RebuildTowerHint(R);
        }
        else if (Ready(TownFeatures.Alliances))
            Intro(TownFeatures.Alliances, $"{R("Alliances")} are open! Join other players: they help you build faster and fight bosses with you.",
                "alliance", $"Tap {R("Alliance")} to find one.", () => { CloseScreens(); OpenBuildingScreen(Buildings.AllianceTower); StartCoroutine(StarterAlliance()); });
        else if (Ready(TownFeatures.WorldMap) && LiveGameData.AllowWorldMap)
            Intro(TownFeatures.WorldMap, $"The {R("World Map")} is open! March your squads, hunt beasts and dig for treasure beside other players.",
                "worldMap", $"Tap {R("World Map")} to go there.", OpenWorldMap);
        else if (Ready(TownFeatures.Events))
            Intro(TownFeatures.Events, $"{R("Events")} are open! Each runs for a few days, with its own rewards.",
                "events", $"Tap {R("Events")} to see what's on.", () => OpenEvents(EventsTab.Live));
    }

    /// <summary>The starter invite (RetentionPlan step 8): with the join list open, one tap joins a recruiting alliance;
    /// then, if allies are waiting for help, one tap helps them all. Each step is skipped when it doesn't apply.</summary>
    System.Collections.IEnumerator StarterAlliance()
    {
        string R(string text) => $"<color=#B0442E>{text}</color>";
        yield return new WaitForSecondsRealtime(0.4f);   // the join list fills on the screen's next refresh
        if (Alliance.Service.Mine != null || !allianceScreen.IsOpen || allianceScreen.StarterJoin is not { } join) yield break;
        onboarding.Show($"This alliance is recruiting. Tap {R("Join")}!", () => onboarding.RectOf((RectTransform)join.transform), () =>
        {
            onboarding.Hide();
            join.onClick.Invoke();
            StartCoroutine(FirstHelp());
        });
    }

    System.Collections.IEnumerator FirstHelp()
    {
        string R(string text) => $"<color=#B0442E>{text}</color>";
        yield return new WaitForSecondsRealtime(1f);   // joined: the alliance's open requests arrive
        if (Alliance.Service.Mine == null) yield break;
        allianceScreen.Close();
        yield return null;
        if (hud.HelpAllReady is not { } help) yield break;
        onboarding.Show($"Your new allies asked for help. Tap {R("Help all")}: it speeds up their builds, and they'll do the same for you.",
            () => onboarding.RectOf((RectTransform)help.transform), () => { onboarding.Hide(); help.onClick.Invoke(); });
    }

    bool towerHintShown;   // once a session: closing the building panel without rebuilding doesn't nag every half second

    void RebuildTowerHint(Func<string, string> R)
    {
        var tower = FindObjectsByType<TownBuilding>(FindObjectsInactive.Include).FirstOrDefault(b => b.id == Buildings.AllianceTower);
        if (tower == null || tower.GetComponent<Collider2D>() is not { } col) return;
        towerHintShown = true;
        unlockIntroRunning = true;
        onboarding.Show($"{R("Alliances")} are open, but the {R("Alliance Tower")} is still in ruins. Tap it and rebuild it: then you can join an alliance.",
            () => onboarding.RectOf(col.bounds), () =>
            {
                onboarding.Hide();
                unlockIntroRunning = false;
                CloseScreens();
                OpenBuildingScreen(Buildings.AllianceTower);
            });
    }

    static bool Ready(string id) => !UnlockIntroSeen(id) && TownFeatures.IsUnlocked(id);

    void Intro(string id, string say, string tab, string tapText, Action open)
    {
        unlockIntroRunning = true;   // marked seen only at the end: closing the game halfway shows it again
        onboarding.Show(say, null, () =>
        onboarding.Show(tapText, () => onboarding.RectOf(hud.Tab(tab)), () =>
        {
            onboarding.Hide();
            var have = PlayerPrefs.GetString(Onboarding.UnlockIntrosKey, "");
            PlayerPrefs.SetString(Onboarding.UnlockIntrosKey, have.Length == 0 ? id : have + "," + id);
            PlayerPrefs.Save();
            SaveSync.ProfileChanged();
            unlockIntroRunning = false;
            open();
        }));
    }
}
