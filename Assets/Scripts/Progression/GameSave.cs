using UnityEngine;

/// <summary>Debug and first-launch helpers that touch every local save bucket.</summary>
public static class GameSave
{
    /// <summary>Wipes all player progress and meta on this device (debug). Does not change audio / display settings.</summary>
    public static void ResetAll()
    {
        PlayerInventory.ResetAll();
        PlayerLineup.ResetAll();
        PlayerProgress.ResetAll();
        CampaignStars.ResetAll();
        PlayerMail.ResetAll();
        PlayerDeals.ResetAll();
        PlayerStore.ResetAll();
        PlayerBuildings.ResetAll();
        PlayerResearch.ResetAll();
        PlayerQuests.ResetAll();
        PlayerSignIn.ResetAll();
        PlayerXp.Reset();
        Alliance.Reset();
        Arena.ResetAll();
        Pvp.ResetAll();
        GameChat.ResetAll();
        ShardChatSync.ResetAll();
        PlayerAvatar.Reset();
        SaveSync.ClearQueueForDebug();
        PlayerPrefs.DeleteKey(PlayerNamePrompt.Key);
        PlayerPrefs.DeleteKey(Onboarding.Key);
        CampaignScreen.ReopenArea = -1;
        CampaignScreen.JustCleared = -1;
        PlayerPrefs.Save();
    }
}