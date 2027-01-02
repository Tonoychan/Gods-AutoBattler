using UnityEngine;

/// <summary>Debug and first-launch helpers that touch every local save bucket.</summary>
public static class GameSave
{
    /// <summary>Set by a reset made while signed out (the editor's Reset menu): the server forgets the player at the next sign-in.</summary>
    const string ServerResetPendingKey = "debug.serverResetPending";
    /// <summary>The server still has to forget this player: a sync now would copy its old data back into the fresh save.</summary>
    public static bool ServerResetPending => PlayerPrefs.GetInt(ServerResetPendingKey, 0) == 1;

    /// <summary>
    /// Wipes all player progress and meta on this device (debug). Does not change audio / display settings.
    /// On the Dev and Staging stages the World server forgets the player too (alliance, castle, heroes) when the Boot scene
    /// signs in / resyncs next (the reset button loads it), so old server data doesn't come back into the fresh game.
    /// </summary>
    public static void ResetAll()
    {
        // the server's part is only noted here: the Boot scene sends it before it syncs, and retries it at the next sign-in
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
        HeroFights.ResetAll();     // fight records per hero and opponent
        LiveEvents.ResetAll();     // frames and blessing
        TownFeatures.ResetClaims();
        SaveSync.ClearQueueForDebug();
        PlayerPrefs.DeleteKey(PlayerNamePrompt.Key);
        PlayerPrefs.DeleteKey(BattleManager.SpeedKey);   // battles start at 1x again
        PlayerPrefs.DeleteKey(Onboarding.Key);
        NewPlayerScreen.ForgetTutorialFinished();
        PlayerPrefs.DeleteKey(Onboarding.QuestsTutorialKey);
        PlayerPrefs.DeleteKey(Onboarding.TownHall3TutorialKey);
        PlayerPrefs.DeleteKey(Onboarding.UnlockIntrosKey);
        CivClient.Forget();
        PlayerPrefs.DeleteKey(TownController.ResourcesWelcomeKey);
        CampaignScreen.ReopenArea = -1;
        CampaignScreen.JustCleared = -1;
        if (serverPending) PlayerPrefs.SetInt(ServerResetPendingKey, 1);
        PlayerPrefs.Save();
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
