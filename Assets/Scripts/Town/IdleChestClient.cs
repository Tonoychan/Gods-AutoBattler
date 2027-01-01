using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// The idle chest on the device (Docs/RetentionPlan.md step 2): the server's state, refreshed every couple of minutes,
/// with the fill estimated in between; claiming asks the server, which pays it. Only with a server game (no offline
/// chest).
/// </summary>
public static class IdleChestClient
{
    static WorldServer.IdleStateWire state;
    static float fetchedAt = -999f;
    static bool fetching, claiming;

    public static bool Available => ShardChatSync.Active && state != null;

    /// <summary>Hours filled now (the server's value plus the time since it was asked), up to the cap.</summary>
    public static double Hours => state == null ? 0 : System.Math.Min(state.capHours, state.hours + (Time.realtimeSinceStartup - fetchedAt) / 3600.0);
    public static double CapHours => state != null && state.capHours > 0 ? state.capHours : 8;
    public static float Fraction => (float)(Hours / CapHours);
    public static bool Full => Hours >= CapHours - 1e-6;

    /// <summary>"FULL", or how long it has been filling ("2h 15m", "12m").</summary>
    public static string Label
    {
        get
        {
            if (Full) return "FULL";
            int minutes = (int)(Hours * 60);
            return minutes >= 60 ? $"{minutes / 60}h {minutes % 60:00}m" : $"{minutes}m";
        }
    }

    /// <summary>Asks the server again when the state is a few minutes old (call every frame; cheap).</summary>
    public static void RefreshIfStale()
    {
        if (fetching || !ShardChatSync.Active || Time.realtimeSinceStartup - fetchedAt < 120f) return;
        _ = Refresh();
    }

    static async Task Refresh()
    {
        fetching = true;
        try
        {
            var s = await WorldServer.GetIdleAsync();
            if (s != null) { state = s; fetchedAt = Time.realtimeSinceStartup; }
        }
        finally { fetching = false; }
    }

    /// <summary>Opens the chest: the rewards the server paid (already in the wallet), or null with a reason.</summary>
    public static async Task<(List<RewardItem> items, string error)> ClaimAsync()
    {
        if (claiming) return (null, "busy");
        claiming = true;
        try
        {
            await SaveSync.DrainAsync();   // the reply replaces the wallet: earlier spends must be in first
            var (reply, error) = await WorldServer.ClaimIdleAsync();
            if (error != null || reply?.paid?.rewards == null) { await Refresh(); return (null, error ?? "failed"); }
            SaveSync.ApplyFromServer(reply.wallet);   // always sent with a paid claim
            if (reply.next != null) { state = reply.next; fetchedAt = Time.realtimeSinceStartup; }
            var r = reply.paid.rewards;
            var items = new List<RewardItem>();
            if (r.coins > 0) items.Add(RewardItem.Coins(r.coins));
            if (r.gems > 0) items.Add(RewardItem.Gems(r.gems));
            if (r.food > 0) items.Add(RewardItem.Of(SaveSync.Currency.Food, r.food));
            if (r.wood > 0) items.Add(RewardItem.Of(SaveSync.Currency.Wood, r.wood));
            if (r.stone > 0) items.Add(RewardItem.Of(SaveSync.Currency.Stone, r.stone));
            Tracking.Event("idle_claim", ("hours", (float)reply.paid.hours));
            return (items, null);
        }
        finally { claiming = false; }
    }
}
