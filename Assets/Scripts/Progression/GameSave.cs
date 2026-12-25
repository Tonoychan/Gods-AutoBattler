using UnityEngine;

/// <summary>Debug and first-launch helpers that touch every local save bucket.</summary>
public static class GameSave
{
    /// <summary>Set by a reset made while signed out (the editor's Reset menu): the server forgets the player at the next sign-in.</summary>
    const string ServerResetPendingKey = "debug.serverResetPending";

    /// <summary>
    /// Wipes all player progress and meta on this device (debug). Does not change audio / display settings.
    /// On the Dev and Staging stages the World server forgets the player too (alliance, castle, heroes), now when signed in,
    /// otherwise at the next sign-in, so old server data doesn't come back into the fresh game.
    /// </summary>
    public static void ResetAll()
    {
        // the server's part is sent in the background (it used to block): noted first, so it is retried at the next
        // sign-in if it doesn't get through now
        bool serverPending = GameEnvironment.Stage != GameStage.Production;   // Dev + Staging (testers) servers allow it
        PlayerInventory.ResetAll();
        PlayerLineup.ResetAll();
        PlayerProgress.ResetAll();
        CampaignStars.ResetAll();
        PlayerMail.ResetAll();
        Replays.ResetAll();
        BattleHistory.ResetAll();
        PlayerDeals.ResetAll();
        PlayerStore.ResetAll();
        PlayerBuildings.ResetAll();
        PlayerResearch.ResetAll();
        KuberaMarket.ResetAll();
        PlayerGurukul.ResetAll();
        YagnaBlessings.ResetAll();
        PlayerTirtha.ResetAll();
        PlayerQuests.ResetAll();
        PlayerSignIn.ResetAll();
        PlayerXp.Reset();
        Alliance.Reset();
        World.ResetAll();
        Arena.ResetAll();
        Pvp.ResetAll();
        GameChat.ResetAll();
        ShardChatSync.ResetAll();
        PlayerAvatar.Reset();
        SaveSync.ClearQueueForDebug();
        PlayerPrefs.DeleteKey(PlayerNamePrompt.Key);
        PlayerPrefs.DeleteKey(BattleManager.SpeedKey);   // battles start at 1x again
        PlayerPrefs.DeleteKey(Onboarding.Key);
        PlayerPrefs.DeleteKey(Onboarding.QuestsTutorialKey);
        PlayerPrefs.DeleteKey(Onboarding.TownHall3TutorialKey);
        PlayerPrefs.DeleteKey(TownController.ResourcesWelcomeKey);
        CampaignScreen.ReopenArea = -1;
        CampaignScreen.JustCleared = -1;
        if (serverPending) PlayerPrefs.SetInt(ServerResetPendingKey, 1);
        PlayerPrefs.Save();
        if (serverPending && Account.SignedIn) _ = FinishPendingServerResetAsync();
    }

    /// <summary>At sign-in, before syncing: finish a server reset left pending by a signed-out reset.</summary>
    public static async System.Threading.Tasks.Task FinishPendingServerResetAsync()
    {
        if (PlayerPrefs.GetInt(ServerResetPendingKey, 0) != 1) return;
        if (GameEnvironment.Stage == GameStage.Production) { PlayerPrefs.DeleteKey(ServerResetPendingKey); return; }
        var err = await WorldServer.ResetMyServerDataAsync();   // not blocking: a server that is down froze the editor here
        if (err != null) { Debug.LogWarning($"GameSave: server reset still pending ({err})"); return; }   // retried next sign-in
        PlayerPrefs.DeleteKey(ServerResetPendingKey);
        PlayerPrefs.Save();
        Debug.Log("GameSave: the server forgot this player (reset made while signed out)");
    }
}
