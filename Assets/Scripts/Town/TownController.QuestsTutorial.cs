using UnityEngine;

/// <summary>
/// The Quests tutorial: once, after the main tutorial, when Daily Quests unlock (stage 1-5) and the
/// player is on the home screen with nothing open. Vishvakarma opens Quests and walks through Daily, Weekly and Story.
/// Seen only once it is finished: left halfway (game closed), it starts over the next time the player is home.
/// </summary>
public partial class TownController
{
    const string QuestsTutorialKey = Onboarding.QuestsTutorialKey;
    float questsTutorialCheck;
    bool questsTutorialRunning;

    static bool QuestsTutorialSeen => PlayerPrefs.GetInt(QuestsTutorialKey, 0) == 1;

    void TickQuestsTutorial()
    {
        if (!LiveGameData.AllowTutorial || QuestsTutorialSeen || questsTutorialRunning || Time.unscaledTime < questsTutorialCheck) return;
        questsTutorialCheck = Time.unscaledTime + 0.5f;
        if (!Onboarding.IsDone || !TownFeatures.IsUnlocked(TownFeatures.DailyQuests) || !AtHome()) return;
        questsTutorialRunning = true;   // marked seen only at the end: closing the game halfway starts it again next time
        QuestsTutorial();
    }

    /// <summary>The home screen with nothing on top: no screen, panel, popup or other tutorial step.</summary>
    bool AtHome() =>
        hud != null && hud.isActiveAndEnabled && onboarding != null && !onboarding.IsOpen
        && !(debugMenu != null && debugMenu.IsOpen) && !(namePrompt != null && namePrompt.IsOpen)
        && !backpack.IsOpen && !heroes.IsOpen && !skills.IsOpen && !campaign.IsOpen && !quests.IsOpen && !events.IsOpen
        && !mailScreen.IsOpen && !dealsScreen.IsOpen && !storeScreen.IsOpen && !(chatScreen != null && chatScreen.IsOpen)
        && !(gacha != null && gacha.IsOpen) && !(buildingPanel != null && buildingPanel.IsOpen) && !(buildingMenu != null && buildingMenu.IsOpen)
        && !townHallScreen.IsOpen && !producerScreen.IsOpen && !researchScreen.IsOpen && !allianceScreen.IsOpen && !BuildingScreenOpen
        && !(profileScreen != null && profileScreen.IsOpen) && FindAnyObjectByType<RewardsPopupView>() == null && FindAnyObjectByType<BeginnerLoginView>() == null && !ConsentPopup.IsOpen && !(civChoice != null && civChoice.IsOpen);

    void QuestsTutorial()
    {
        string R(string text) => $"<color=#B0442E>{text}</color>";
        void Say(string text, System.Action next) => onboarding.Show(text, null, next);
        void Point(RectTransform at, string text, System.Action tap) => onboarding.Show(text, () => onboarding.RectOf(at), tap);

        Say($"Well fought! {R("Quests")} are now open. Come, let us explore them.", () =>
        Point(hud.Tab("quests"), $"Tap {R("Quests")}.", () =>
        {
            CloseScreens();
            quests.Open();
            quests.ShowTab(QuestTab.Daily);
            Say($"These are {R("Daily quests")}. Complete these tasks every day to earn rewards.", () =>
            Point(quests.TabRect(QuestTab.Weekly), $"Now tap {R("Weekly")}.", () =>
            {
                quests.ShowTab(QuestTab.Weekly);
                Say($"{R("Weekly quests")} give even greater rewards. They need a little grind, so keep at them all week.", () =>
                Point(quests.TabRect(QuestTab.Story), $"Now tap {R("Story")}.", () =>
                {
                    quests.ShowTab(QuestTab.Story);
                    Say($"{R("Story quests")} get completed as you progress through the {R("Campaign")}.", () =>
                    Say("Good luck, hero. We shall meet again!", () =>
                    {
                        onboarding.Hide();
                        questsTutorialRunning = false;
                        PlayerPrefs.SetInt(QuestsTutorialKey, 1);
                        PlayerPrefs.Save();
                        SaveSync.ProfileChanged();
                    }));
                }));
            }));
        }));
    }
}
