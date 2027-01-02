using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// The main quest line on the device (Docs/RetentionPlan.md 5b): the server's current goal, asked again every minute
/// and after a claim; the claim is paid by the server. Only with a server game.
/// </summary>
public static class MainQuestClient
{
    static WorldServer.MainQuestState state;
    static float fetchedAt = -999f;
    static bool fetching, claiming;

    /// <summary>A goal to show (a server game, the tutorial done, goals left).</summary>
    public static WorldServer.MainQuestState Current => ShardChatSync.Active && Onboarding.IsDone && state != null && !state.finished ? state : null;

    public static void RefreshIfStale()
    {
        if (fetching || !ShardChatSync.Active) return;
        float age = Time.realtimeSinceStartup - fetchedAt;
        if (age < 60f && !(soon && age > 2f)) return;   // a minute, or soon after the inventory moved (at most every 2 s)
        soon = false;
        _ = Refresh();
    }

    // collecting, summoning, upgrading, fighting all change the inventory once the server has counted them: ask again
    static bool soon;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook() { PlayerInventory.Changed -= Soon; PlayerInventory.Changed += Soon; }
    static void Soon() => soon = true;

    /// <summary>Ask again on the next check (after a fight, an upgrade...).</summary>
    public static void Stale() => fetchedAt = -999f;

    static async Task Refresh()
    {
        fetching = true;
        try
        {
            var s = await WorldServer.MainQuestAsync();
            fetchedAt = Time.realtimeSinceStartup;   // also on failure: no retry storm
            if (s != null) state = s;
        }
        finally { fetching = false; }
    }

    /// <summary>Claims the current goal (skip: finishes it now for its gems first): what the server paid, or null with its reason.</summary>
    public static async Task<(List<RewardItem> items, string error)> ClaimAsync(bool skip = false)
    {
        if (claiming || state == null) return (null, "busy");
        claiming = true;
        try
        {
            var (reply, error) = skip ? await WorldServer.SkipMainQuestAsync(state.index) : await WorldServer.ClaimMainQuestAsync(state.index);
            if (reply?.state == null) { Stale(); return (null, error ?? "failed"); }
            Tracking.Event("main_goal", ("index", (float)state.index));
            Tracking.Event("unlock_achievement", ("achievement_id", $"main_goal_{state.index}"));
            state = reply.state;
            fetchedAt = Time.realtimeSinceStartup;
            LiveEvents.TakeRewards();   // the wallet, heroes and skills from the server
            return (WorldServer.EventRewardWire.Items(reply.rewards), null);
        }
        finally { claiming = false; }
    }
}
