using System;
using UnityEngine;

/// <summary>
/// The player's profile on the server, inside the progress snapshot: name, avatar, hero lineup, skill loadouts and the
/// tutorial steps. The server keeps what the device sends; a sync from the server writes it back into PlayerPrefs.
/// </summary>
public static partial class SaveSync
{
    [Serializable]
    public class ProfileWire
    {
        public string name, avatar, lineup, loadouts, unlockIntros;
        public int onboarding = -1, questsTutorial = -1, townHall3Tutorial = -1;   // -1 = never set on the device
    }

    /// <summary>Call after the name, avatar, lineup, loadouts or a tutorial step is saved: sends the profile.</summary>
    public static void ProfileChanged()
    {
        ScheduleProgressPush();
        FlushProgressPush();
    }

    static ProfileWire CaptureProfile() => new ProfileWire
    {
        name = PlayerPrefs.GetString(PlayerNamePrompt.Key, ""),
        avatar = PlayerPrefs.GetString(PlayerAvatar.Key, ""),
        lineup = PlayerPrefs.GetString(PlayerLineup.Key, ""),
        loadouts = PlayerPrefs.GetString(PlayerLoadouts.Key, ""),
        onboarding = PlayerPrefs.GetInt(Onboarding.Key, -1),
        questsTutorial = PlayerPrefs.GetInt(Onboarding.QuestsTutorialKey, -1),
        townHall3Tutorial = PlayerPrefs.GetInt(Onboarding.TownHall3TutorialKey, -1),
        unlockIntros = PlayerPrefs.GetString(Onboarding.UnlockIntrosKey, ""),
    };

    /// <summary>Writes the server's profile into PlayerPrefs. False when the server has none yet (an older save).</summary>
    static bool ApplyProfile(string json)
    {
        ProfileWire p = null;
        try { if (!string.IsNullOrEmpty(json)) p = JsonUtility.FromJson<ProfileWire>(json); } catch (ArgumentException) { }
        if (p == null || (string.IsNullOrEmpty(p.name) && p.onboarding < 0)) return false;
        void Str(string key, string v) { if (string.IsNullOrEmpty(v)) PlayerPrefs.DeleteKey(key); else PlayerPrefs.SetString(key, v); }
        void Int(string key, int v) { if (v < 0) PlayerPrefs.DeleteKey(key); else PlayerPrefs.SetInt(key, v); }
        Str(PlayerNamePrompt.Key, p.name);
        Str(PlayerAvatar.Key, p.avatar);
        Str(PlayerLineup.Key, p.lineup);
        Str(PlayerLoadouts.Key, p.loadouts);
        Int(Onboarding.Key, p.onboarding);
        Int(Onboarding.QuestsTutorialKey, p.questsTutorial);
        Int(Onboarding.TownHall3TutorialKey, p.townHall3Tutorial);
        Str(Onboarding.UnlockIntrosKey, p.unlockIntros);
        PlayerPrefs.Save();
        PlayerLoadouts.Reload();   // the only one of them kept in memory
        return true;
    }
}
