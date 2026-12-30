using System.Threading.Tasks;
using UnityEngine;

public static partial class SaveSync
{
    const string ProgressQueueKey = "saveSync.progressQueue";

    static bool pendingProgressPush;

    public static async Task SyncProgressAsync()
    {
        if (!Account.SignedIn || !ServerReachable || GameSave.ServerResetPending) return;   // a pending reset would bring the old data back

        var got = await WorldServer.GetProgressAsync();
        if (got == null) return;

        if (!got.seeded)
        {
            await WorldServer.BootstrapProgressAsync(CaptureProgress());
            got = await WorldServer.GetProgressAsync();
            if (got == null || !got.seeded) return;
        }

        ApplyProgressFromServer(got);
        await FlushQueuedProgressAsync();
    }

    public static void ScheduleProgressPush()
    {
        if (applyingFromServer) return;
        pendingProgressPush = true;
    }

    /// <summary>Saves the latest progress snapshot and sends it in the background (only the newest one matters).</summary>
    public static void FlushProgressPush()
    {
        if (!pendingProgressPush || applyingFromServer) return;
        pendingProgressPush = false;
        PlayerPrefs.SetString(ProgressQueueKey, JsonUtility.ToJson(CaptureProgress()));
        PlayerPrefs.Save();
        if (Account.SignedIn && ServerReachable) _ = FlushQueuedProgressAsync();
    }

    static bool pushingProgress;

    static async Task FlushQueuedProgressAsync()
    {
        if (pushingProgress || !Account.SignedIn || !ServerReachable) return;
        pushingProgress = true;
        try
        {
            while (true)
            {
                var json = PlayerPrefs.GetString(ProgressQueueKey, "");
                if (string.IsNullOrEmpty(json)) return;
                var snap = JsonUtility.FromJson<WorldServer.ProgressSnapWire>(json);
                var (sent, _) = await WorldServer.PushProgressAsync(snap);
                if (sent == WorldServer.Sent.Offline) { ServerReachable = false; return; }
                if (sent == WorldServer.Sent.Refused) { Rejected("progress"); return; }
                if (PlayerPrefs.GetString(ProgressQueueKey, "") == json) { PlayerPrefs.DeleteKey(ProgressQueueKey); PlayerPrefs.Save(); return; }
                // a newer snapshot was saved while this one was on its way: send that too
            }
        }
        finally { pushingProgress = false; }
    }

    public static WorldServer.ProgressSnapWire CaptureProgress() => new WorldServer.ProgressSnapWire
    {
        highestCleared = PlayerProgress.HighestCleared,
        selectedLevel = PlayerProgress.SelectedLevel,
        stars = JsonUtility.ToJson(CampaignStars.Current),
        buildings = JsonUtility.ToJson(PlayerBuildings.Current),
        research = JsonUtility.ToJson(PlayerResearch.Current),
        quests = JsonUtility.ToJson(PlayerQuests.Current),
        profile = JsonUtility.ToJson(CaptureProfile()),
    };

    public static void ApplyProgressFromServer(WorldServer.ProgressReply reply)
    {
        applyingFromServer = true;
        PlayerProgress.ApplyServer(reply.highestCleared, reply.selectedLevel);
        CampaignStars.ApplyServer(reply.stars);
        PlayerBuildings.ApplyServer(reply.buildings);
        PlayerResearch.ApplyServer(reply.research);
        PlayerQuests.RefreshFromServer();   // quests are the server's own (its /quests), not this snapshot
        // an unsent snapshot is newer than the server's: it goes up next (FlushQueuedProgressAsync), so keep this device's
        bool hadProfile = PlayerPrefs.HasKey(ProgressQueueKey) || ApplyProfile(reply.profile);
        applyingFromServer = false;
        if (!hadProfile) { ScheduleProgressPush(); FlushProgressPush(); }   // a save from before profiles: send this device's
    }

    public static void ClearProgressQueueForDebug() => PlayerPrefs.DeleteKey(ProgressQueueKey);
}