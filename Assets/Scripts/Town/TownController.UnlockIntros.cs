using System;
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
        if (Ready(TownFeatures.Alliances))
            Intro(TownFeatures.Alliances, $"{R("Alliances")} are open! Join other players: they help you build faster and fight bosses with you.",
                "alliance", $"Tap {R("Alliance")} to open it.", () => { CloseScreens(); OpenBuildingScreen(Buildings.AllianceTower); });
        else if (Ready(TownFeatures.WorldMap) && LiveGameData.AllowWorldMap)
            Intro(TownFeatures.WorldMap, $"The {R("World Map")} is open! March your squads, hunt beasts and dig for treasure beside other players.",
                "worldMap", $"Tap {R("World Map")} to go there.", OpenWorldMap);
        else if (Ready(TownFeatures.Events))
            Intro(TownFeatures.Events, $"{R("Events")} are open! Each runs for a few days, with its own rewards.",
                "events", $"Tap {R("Events")} to see what's on.", () => OpenEvents(EventsTab.Live));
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
