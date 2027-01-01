using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Keeps coins and gems in sync with the World Map server when online (step 4). Offline changes stay on the device and
/// are replayed when the server is reachable again.
/// </summary>
public static partial class SaveSync
{
    public enum Currency { Coins, Gems, Food, Wood, Stone }

    /// <summary>The server's name for a wallet entry ("coins", "food", ...).</summary>
    public static string Kind(Currency c) => c.ToString().ToLowerInvariant();

    const string QueueKey = "saveSync.walletQueue";

    internal static bool applyingFromServer;
    static bool flushing;

    /// <summary>True after a successful wallet sync this session.</summary>
    public static bool ServerReachable { get; private set; }

    internal static void MarkServerUnreachable() => ServerReachable = false;
    internal static void MarkServerReachable() => ServerReachable = true;

    [Serializable]
    class WalletOp
    {
        public bool grant;   // false = spend
        public string kind;  // coins | gems
        public int amount;
        public string reason;
    }

    [Serializable]
    class WalletOpList
    {
        public List<WalletOp> ops = new List<WalletOp>();
    }

    /// <summary>Runs after sign-in: wallet then heroes.</summary>
    public static async Task SyncAllAsync()
    {
        await SyncWalletAsync();
        await SyncHeroesAsync();
        await SyncSkillsAsync();
        await SyncProgressAsync();
    }

    /// <summary>Runs after sign-in: bootstrap once, pull server wallet, flush the offline queue.</summary>
    public static async Task SyncWalletAsync()
    {
        if (!Account.SignedIn || GameSave.ServerResetPending) return;   // a pending reset would bring the old data back

        var inv = PlayerInventory.Current;
        var got = await WorldServer.GetWalletAsync();
        if (got == null)
        {
            ServerReachable = false;
            return;
        }

        ServerReachable = true;

        if (!got.Value.seeded)
        {
            // the account's first visit: changes queued before it are older than the server's account (a restored
            // backup's), and a copied save already includes them, so they are never sent
            ClearQueueForDebug();
            NewPlayerScreen.ForgetTutorialFinished();
            await WorldServer.BootstrapWalletAsync(inv.coins, inv.gems, inv.food, inv.wood, inv.stone);
            got = await WorldServer.GetWalletAsync();
            if (got == null || !got.Value.seeded) return;
        }

        ApplyFromServer(got.Value);
        await FlushQueueAsync();
    }

    /// <summary>Positive = grant, negative = spend. Returns false if spend can't be afforded.</summary>
    public static bool ChangeWallet(Currency currency, int delta, string reason)
    {
        if (delta == 0) return true;
        if (applyingFromServer)
            return ApplyLocal(currency, delta);

        var inv = PlayerInventory.Current;
        if (delta < 0 && inv.Amount(currency) < -delta) return false;

        if (!ApplyLocal(currency, delta)) return false;
        inv.Save();
        if (localOnly) return true;   // a Town action: the server takes its cost itself (SaveSync.Town)

        // the device has it now; the server checks it in the background (a refusal shows the error popup)
        Enqueue(delta > 0, Kind(currency), Mathf.Abs(delta), reason);
        if (Account.SignedIn && ServerReachable) _ = FlushQueueAsync();
        return true;
    }

    static bool ApplyLocal(Currency currency, int delta)
    {
        var inv = PlayerInventory.Current;
        int have = inv.Amount(currency);
        if (delta < 0 && have < -delta) return false;
        int now = Mathf.Max(0, have + delta);
        switch (currency)
        {
            case Currency.Coins: inv.coins = now; break;
            case Currency.Gems: inv.gems = now; break;
            case Currency.Food: inv.food = now; break;
            case Currency.Wood: inv.wood = now; break;
            default: inv.stone = now; break;
        }
        return true;
    }

    /// <summary>Coins and gems from a reply that carries only those (a summon, a skill upgrade): resources stay as they are.</summary>
    static void ApplyFromServer(int coins, int gems)
    {
        applyingFromServer = true;
        var inv = PlayerInventory.Current;
        inv.coins = coins;
        inv.gems = gems;
        inv.Save();
        applyingFromServer = false;
    }

    /// <summary>A whole wallet reply: coins, gems, and Food / Wood / Stone when the server has them (an older server doesn't).</summary>
    internal static void ApplyFromServer(WorldServer.WalletReply w)
    {
        applyingFromServer = true;
        var inv = PlayerInventory.Current;
        // analytics: what the server changed since the device last knew (its own changes were counted when made)
        void Delta(string kind, int was, int now)
        {
            if (now == was) return;
            Tracking.Event(now > was ? "earn_virtual_currency" : "spend_virtual_currency", ("virtual_currency_name", kind), ("value", Mathf.Abs(now - was)), ("source", "server"));
        }
        Delta("coins", inv.coins, w.coins);
        Delta("gems", inv.gems, w.gems);
        if (w.resources) { Delta("food", inv.food, w.food); Delta("wood", inv.wood, w.wood); Delta("stone", inv.stone, w.stone); }
        inv.coins = w.coins;
        inv.gems = w.gems;
        if (w.resources) { inv.food = w.food; inv.wood = w.wood; inv.stone = w.stone; }
        inv.Save();
        applyingFromServer = false;
    }

    static void Enqueue(bool grant, string kind, int amount, string reason)
    {
        Tracking.Event(grant ? "earn_virtual_currency" : "spend_virtual_currency", ("virtual_currency_name", kind), ("value", amount), ("source", reason ?? ""));
        var list = LoadQueue();
        list.ops.Add(new WalletOp { grant = grant, kind = kind, amount = amount, reason = reason ?? "" });
        PlayerPrefs.SetString(QueueKey, JsonUtility.ToJson(list));
        PlayerPrefs.Save();
    }

    static WalletOpList LoadQueue()
    {
        var json = PlayerPrefs.GetString(QueueKey, "");
        if (string.IsNullOrEmpty(json)) return new WalletOpList();
        try { return JsonUtility.FromJson<WalletOpList>(json) ?? new WalletOpList(); }
        catch { return new WalletOpList(); }
    }

    static void SaveQueue(WalletOpList list)
    {
        if (list.ops.Count == 0) PlayerPrefs.DeleteKey(QueueKey);
        else PlayerPrefs.SetString(QueueKey, JsonUtility.ToJson(list));
        PlayerPrefs.Save();
    }

    /// <summary>Sends the queued wallet changes in order. The server's totals are applied once nothing is waiting,
    /// so they never undo a change still on its way.</summary>
    static async Task FlushQueueAsync()
    {
        if (flushing || !Account.SignedIn) return;
        flushing = true;
        try
        {
            WorldServer.WalletReply? last = null;
            while (true)
            {
                var list = LoadQueue();
                if (list.ops.Count == 0) break;
                var op = list.ops[0];
                var (sent, text) = await WorldServer.WalletChangeAsync(op.grant, op.kind, op.amount, op.reason);
                if (sent == WorldServer.Sent.Offline) { ServerReachable = false; return; }
                if (sent == WorldServer.Sent.Refused) { Rejected($"{(op.grant ? "grant" : "spend")} {op.amount} {op.kind}"); return; }
                last = JsonUtility.FromJson<WorldServer.WalletReply>(text);
                list = LoadQueue();   // more may have been queued while this one was on its way
                if (list.ops.Count > 0) list.ops.RemoveAt(0);
                SaveQueue(list);
            }
            if (last != null) ApplyFromServer(last.Value);
        }
        finally
        {
            flushing = false;
        }
    }

    internal static bool WalletQueueEmpty => LoadQueue().ops.Count == 0;

    /// <summary>
    /// Sends everything still queued and waits for it (a few seconds at most): for a server call whose reply replaces
    /// the whole inventory (a summon), so the reply already includes the changes the device made before it.
    /// </summary>
    public static async Task DrainAsync(float maxSeconds = 5f)
    {
        try { await TownQueue; } catch (Exception e) { Debug.LogWarning("Town: " + e.Message); }
        FlushPendingHeroOps();
        float until = Time.realtimeSinceStartup + maxSeconds;
        while (Account.SignedIn && ServerReachable && Time.realtimeSinceStartup < until)
        {
            bool idle = !flushing && !flushingHeroes;
            if (idle && WalletQueueEmpty && LoadHeroQueue().ops.Count == 0) return;
            if (!flushing && !WalletQueueEmpty) _ = FlushQueueAsync();
            if (!flushingHeroes && LoadHeroQueue().ops.Count > 0) _ = FlushHeroQueuesAsync();
            await Task.Yield();
        }
    }

    /// <summary>
    /// The server refused a change the device already made: the two disagree. The error popup offers a restart, which
    /// drops the device's unsent changes and loads the server's data again (through the Boot scene).
    /// </summary>
    static void Rejected(string what)
    {
        Debug.LogWarning($"SaveSync: the server refused {what}; the game restarts with the server's data");
        ServerErrorPopup.Show(RestartFromServer);
    }

    public static void RestartFromServer()
    {
        ClearQueueForDebug();   // the unsent changes are what the server disagreed with
        pendingHeroOps.Clear();
        pendingProgressPush = false;
        UnityEngine.SceneManagement.SceneManager.LoadScene(Bootstrap.Scene);   // Boot signs in again and syncs from the server
    }

    public static void ClearQueueForDebug()
    {
        PlayerPrefs.DeleteKey(QueueKey);
        ClearHeroQueueForDebug();
        ClearProgressQueueForDebug();
    }
}