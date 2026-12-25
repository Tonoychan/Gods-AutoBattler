using System.Linq;
using UnityEngine;

/// <summary>
/// The Town Hall III tutorial: once, after the Quests tutorial, when the Town Hall reaches level III and the player is
/// on the home screen. Vishvakarma points at the Academy and the Alliance Tower to rebuild, then opens the Arena.
/// Seen only once it is finished: left halfway (game closed), it starts over the next time the player is home.
/// </summary>
public partial class TownController
{
    float townHall3Check;
    bool townHall3Running;

    static bool TownHall3Seen => PlayerPrefs.GetInt(Onboarding.TownHall3TutorialKey, 0) == 1;

    void TickTownHall3Tutorial()
    {
        if (!LiveGameData.AllowTutorial || TownHall3Seen || townHall3Running || questsTutorialRunning || Time.unscaledTime < townHall3Check) return;
        townHall3Check = Time.unscaledTime + 0.5f;
        if (!BlueprintEvents.ArenaRunTownHallTutorial || !Onboarding.IsDone || !QuestsTutorialSeen || !TownFeatures.IsUnlocked(TownFeatures.Arena) || !AtHome()) return;
        townHall3Running = true;
        TownHall3Tutorial();
    }

    void TownHall3Tutorial()
    {
        string R(string text) => $"<color=#B0442E>{text}</color>";
        void Say(string text, System.Action next) => onboarding.Show(text, null, next);
        void Point(RectTransform at, string text, System.Action tap) => onboarding.Show(text, () => onboarding.RectOf(at), tap);
        System.Func<Rect?> BuildingRect(string id) => () =>
        {
            var b = FindObjectsByType<TownBuilding>(FindObjectsInactive.Exclude).FirstOrDefault(x => x.id == id);
            return b != null && b.TryGetComponent<Collider2D>(out var c) ? onboarding.RectOf(c.bounds) : null;
        };

        Say($"Well done! Your {R("Town Hall")} has reached level {R("3")}.", () =>
        onboarding.ShowBoth($"The {R("Academy")} for research and the {R("Alliance Tower")} are now unlocked. Rebuild them!",
            BuildingRect(Buildings.Academy), BuildingRect(Buildings.AllianceTower), () =>
        Point(hud.Tab("pvp"), $"Now tap {R("PvP")}.", () =>
        {
            CloseScreens();
            events.Open(EventsTab.Arena);
            Point(events.TabRect(EventsTab.Arena), $"Tap {R("Arena")}.", () =>
            {
                events.ShowTab(EventsTab.Arena);
                Say($"The {R("Arena")} is now open! Compete with all players for rewards.", () =>
                Say($"You get {R(Arena.AttacksPerDay + " fights")} every day. Use them all to climb the ranking.", () =>
                Say($"Each Arena season runs for {R("7 days")}. Rewards are given out on the last day, by your rank.", () =>
                Say($"Your Arena lineup attacks, and the same lineup also {R("defends")} you when other players attack.", () =>
                Point(events.ArenaLineupButton, $"Tap {R("Set lineup")} to choose your Arena team.", () =>
                {
                    // last step: the Lineup is another scene, so the tutorial ends here
                    onboarding.Hide();
                    townHall3Running = false;
                    PlayerPrefs.SetInt(Onboarding.TownHall3TutorialKey, 1);
                    PlayerPrefs.Save();
                    SaveSync.ProfileChanged();
                    events.PressArenaLineup();
                })))));
            });
        })));
    }
}
