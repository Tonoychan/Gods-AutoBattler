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
    public enum Currency { Coins, Gems }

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
        if (!Account.SignedIn) return;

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
            await WorldServer.BootstrapWalletAsync(inv.coins, inv.gems);
            got = await WorldServer.GetWalletAsync();
            if (got == null || !got.Value.seeded) return;
        }

        ApplyFromServer(got.Value.coins, got.Value.gems);
        await FlushQueueAsync();
    }

    /// <summary>Positive = grant, negative = spend. Returns false if spend can't be afforded.</summary>
    public static bool ChangeWallet(Currency currency, int delta, string reason)
    {
        if (delta == 0) return true;
        if (applyingFromServer)
            return ApplyLocal(currency, delta);

        var inv = PlayerInventory.Current;
        if (delta < 0)
        {
            int spend = -delta;
            if ((currency == Currency.Coins ? inv.coins : inv.gems) < spend) return false;
        }

        if (!ApplyLocal(currency, delta)) return false;

        string kind = currency == Currency.Coins ? "coins" : "gems";
        if (delta > 0)
        {
            if (Account.SignedIn && ServerReachable)
            {
                var after = WorldServer.GrantWallet(kind, delta, reason);
                if (after == null)
                {
                    Enqueue(true, kind, delta, reason);
                    ServerReachable = false;
                }
                else
                    ApplyFromServer(after.Value.coins, after.Value.gems);
            }
            else
                Enqueue(true, kind, delta, reason);
        }
        else
        {
            int spend = -delta;
            if (Account.SignedIn && ServerReachable)
            {
                var after = WorldServer.SpendWallet(kind, spend, reason);
                if (after == null)
                {
                    ApplyLocal(currency, -delta); // revert
                    inv.Save();
                    return false;
                }
                ApplyFromServer(after.Value.coins, after.Value.gems);
            }
            else
                Enqueue(false, kind, spend, reason);
        }

        inv.Save();
        return true;
    }

    static bool ApplyLocal(Currency currency, int delta)
    {
        var inv = PlayerInventory.Current;
        if (currency == Currency.Coins)
        {
            if (delta < 0 && inv.coins < -delta) return false;
            inv.coins = Mathf.Max(0, inv.coins + delta);
        }
        else
        {
            if (delta < 0 && inv.gems < -delta) return false;
            inv.gems = Mathf.Max(0, inv.gems + delta);
        }
        return true;
    }

    static void ApplyFromServer(int coins, int gems)
    {
        applyingFromServer = true;
        var inv = PlayerInventory.Current;
        inv.coins = coins;
        inv.gems = gems;
        inv.Save();
        applyingFromServer = false;
    }

    static void Enqueue(bool grant, string kind, int amount, string reason)
    {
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

    static async Task FlushQueueAsync()
    {
        if (flushing || !Account.SignedIn) return;
        flushing = true;
        try
        {
            var list = LoadQueue();
            for (int i = 0; i < list.ops.Count;)
            {
                var op = list.ops[i];
                WorldServer.WalletReply? after = op.grant
                    ? WorldServer.GrantWallet(op.kind, op.amount, op.reason)
                    : WorldServer.SpendWallet(op.kind, op.amount, op.reason);
                if (after == null)
                {
                    ServerReachable = false;
                    break;
                }
                ApplyFromServer(after.Value.coins, after.Value.gems);
                list.ops.RemoveAt(i);
            }
            SaveQueue(list);
        }
        finally
        {
            flushing = false;
        }

        await Task.CompletedTask;
    }

    public static void ClearQueueForDebug()
    {
        PlayerPrefs.DeleteKey(QueueKey);
        ClearHeroQueueForDebug();
        ClearProgressQueueForDebug();
    }
}