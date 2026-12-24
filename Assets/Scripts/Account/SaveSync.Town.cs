using System;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Phase 1 of Docs/ServerAuthority.md: the server owns buildings and research. The device runs an action itself with
/// the same rules (the screen answers at once) but keeps its cost local, then asks the server, which pays it from the
/// server wallet; the server's buildings, research and wallet in the answer replace the device's. A refusal just puts
/// the server's state back. Offline (not signed in, or no server) the device plays alone as before.
/// </summary>
public static partial class SaveSync
{
    /// <summary>Signed in and the server answers: the Town is the server's.</summary>
    public static bool ServerOwnsTown => Account.SignedIn && ServerReachable;

    /// <summary>While set, wallet changes stay on the device: a Town action pays for itself on the server.</summary>
    static bool localOnly;

    /// <summary>Runs a Town change on the device without sending what it costs (the server takes that itself).</summary>
    public static T Predict<T>(Func<T> change)
    {
        bool was = localOnly;
        localOnly = ServerOwnsTown;
        try { return change(); }
        finally { localOnly = was; }
    }

    [Serializable] class TownWire { public string id = "", kind = "", action = ""; public int amount, tzMinutes; }
    [Serializable] class TownReply { public string error; public WorldServer.ProgressReply progress; public WorldServer.WalletReply wallet; }

    /// <summary>Asks the server for a Town action ("/town/upgrade", "/research/start"...) and takes its answer.</summary>
    public static void SendTown(string path, string id = "", string kind = "", string action = "", int amount = 0)
    {
        if (!ServerOwnsTown) return;
        string json = JsonUtility.ToJson(new TownWire { id = id ?? "", kind = kind ?? "", action = action ?? "", amount = amount, tzMinutes = WorldServer.TzMinutes });
        townQueue = After(townQueue, path, json);   // one at a time, in order: an upgrade reaches the server before its speed-up
    }

    static Task townQueue = Task.CompletedTask;
    /// <summary>Town actions still on their way (DrainAsync waits for them: a top-up reaches the server before the summon it pays for).</summary>
    internal static Task TownQueue => townQueue;

    static async Task After(Task previous, string path, string json)
    {
        try { await previous; } catch (Exception e) { Debug.LogWarning("Town: " + e.Message); }
        await SendTownAsync(path, json);
    }

    /// <summary>Takes the server's buildings and research only (after an ally's help cut a timer there); the rest of the
    /// progress is left to the normal sync, so nothing the device hasn't sent yet is overwritten.</summary>
    public static async Task RefreshTownAsync()
    {
        if (!ServerOwnsTown) return;
        var got = await WorldServer.GetProgressAsync();
        if (got == null || !got.seeded) return;
        applyingFromServer = true;
        PlayerBuildings.ApplyServer(got.buildings);
        PlayerResearch.ApplyServer(got.research);
        applyingFromServer = false;
    }

    static async Task SendTownAsync(string path, string json)
    {
        await FlushQueueAsync();   // income the device already has reaches the server before the server pays
        var (sent, text) = await WorldServer.SendAsync(path, json);
        if (sent != WorldServer.Sent.Ok)
        {
            if (sent == WorldServer.Sent.Refused) _ = RefreshTownAsync();   // not seeded yet or a bad body: take the server's Town
            return;   // offline: the next progress sync puts the server's Town back
        }
        TownReply r;
        try { r = JsonUtility.FromJson<TownReply>(text); }
        catch (Exception e) { Debug.LogWarning($"Town: unreadable answer to {path}: {e.Message}"); return; }
        if (!string.IsNullOrEmpty(r.error)) Debug.LogWarning($"Town: the server refused {path}: {r.error} (the server's Town wins)");
        if (r.progress != null && r.progress.seeded)
        {
            applyingFromServer = true;
            PlayerBuildings.ApplyServer(r.progress.buildings);
            PlayerResearch.ApplyServer(r.progress.research);
            applyingFromServer = false;
        }
        // with changes still queued the server's wallet is behind the device's: the queue's replies set it then
        if (r.wallet.seeded && string.IsNullOrEmpty(PlayerPrefs.GetString(QueueKey, ""))) ApplyFromServer(r.wallet);
    }
}
