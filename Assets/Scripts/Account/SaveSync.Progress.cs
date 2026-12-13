using System.Threading.Tasks;
using UnityEngine;

public static partial class SaveSync
{
    const string ProgressQueueKey = "saveSync.progressQueue";

    static bool pendingProgressPush;

    public static async Task SyncProgressAsync()
    {
        if (!Account.SignedIn || !ServerReachable) return;

        var got = await WorldServer.GetProgressAsync();
        if (got == null) return;

        if (!got.seeded)
        {
            await WorldServer.BootstrapProgressAsync(CaptureProgress());
            got = await WorldServer.GetProgressAsync();
            if (got == null || !got.seeded) return;
        }

        ApplyProgressFromServer(got);
        FlushQueuedProgress();
    }

    public static void ScheduleProgressPush()
    {
        if (applyingFromServer) return;
        pendingProgressPush = true;
    }

    public static void FlushProgressPush()
    {
        if (!pendingProgressPush || applyingFromServer) return;
        pendingProgressPush = false;

        var snap = CaptureProgress();
        if (Account.SignedIn && ServerReachable)
        {
            if (WorldServer.PushProgress(snap) == null)
            {
                PlayerPrefs.SetString(ProgressQueueKey, JsonUtility.ToJson(snap));
                PlayerPrefs.Save();
                ServerReachable = false;
            }
        }
        else
        {
            PlayerPrefs.SetString(ProgressQueueKey, JsonUtility.ToJson(snap));
            PlayerPrefs.Save();
        }
    }

    static void FlushQueuedProgress()
    {
        var json = PlayerPrefs.GetString(ProgressQueueKey, "");
        if (string.IsNullOrEmpty(json) || !Account.SignedIn || !ServerReachable) return;
        var snap = JsonUtility.FromJson<WorldServer.ProgressSnapWire>(json);
        if (snap != null && WorldServer.PushProgress(snap) != null)
            PlayerPrefs.DeleteKey(ProgressQueueKey);
    }

    public static WorldServer.ProgressSnapWire CaptureProgress() => new WorldServer.ProgressSnapWire
    {
        highestCleared = PlayerProgress.HighestCleared,
        selectedLevel = PlayerProgress.SelectedLevel,
        stars = JsonUtility.ToJson(CampaignStars.Current),
        buildings = JsonUtility.ToJson(PlayerBuildings.Current),
        research = JsonUtility.ToJson(PlayerResearch.Current),
        quests = JsonUtility.ToJson(PlayerQuests.Current),
    };

    public static void ApplyProgressFromServer(WorldServer.ProgressReply reply)
    {
        applyingFromServer = true;
        PlayerProgress.ApplyServer(reply.highestCleared, reply.selectedLevel);
        CampaignStars.ApplyServer(reply.stars);
        PlayerBuildings.ApplyServer(reply.buildings);
        PlayerResearch.ApplyServer(reply.research);
        PlayerQuests.ApplyServer(reply.quests);
        applyingFromServer = false;
    }

    public static void ClearProgressQueueForDebug() => PlayerPrefs.DeleteKey(ProgressQueueKey);
}