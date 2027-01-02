using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Purchasing;

/// <summary>
/// Real-money payment through Unity IAP (test mode: the editor's fake store, no store accounts yet). Every offer is sold
/// as one consumable price tier ("$4.99" -> "gods.tier499"), so the stores need only a handful of products and the
/// server decides what the offer gives. Flow: the store takes the money -> <c>grant</c> asks the server to pay the
/// offer -> the order is confirmed only if that worked.
/// Without a store (Windows build, store not reachable) the offer is granted directly while mock purchases are on.
/// shortcut: no receipt check, and an unconfirmed order the store hands back on a later start is ignored (not paid);
/// both need the server (receipt + offer id stored with the order) before real money is switched on.
/// </summary>
public static class Billing
{
    static readonly string[] Prices = { "$0.99", "$1.99", "$2.99", "$4.99", "$7.99", "$9.99", "$14.99", "$19.99", "$29.99", "$49.99", "$99.99" };

    static StoreController store;
    static Task connecting;
    static TaskCompletionSource<PendingOrder> waiting;

    /// <summary>The store product of a price ("$4.99" -> "gods.tier499").</summary>
    public static string ProductId(string price) => "gods.tier" + (price ?? "").Replace("$", "").Replace(".", "");

    /// <summary>Pays for an offer of this price, then runs <paramref name="grant"/> (the server's pay); null when either fails.</summary>
    public static async Task<T> PayAsync<T>(string price, Func<Task<T>> grant) where T : class
    {
        if (!GameEnvironment.MockPurchases) return null;   // test mode only until the stores are set up
        var order = await BuyAsync(ProductId(price));
        if (order == null && Ready) return null;           // the player cancelled or the store said no
        var got = await grant();
        if (order != null && got != null) store.ConfirmPurchase(order);
        return got;
    }

    static bool Ready => store != null && store.GetConnectionState() == ConnectionState.Connected;

    static async Task<PendingOrder> BuyAsync(string productId)
    {
        try
        {
            await (connecting ??= ConnectAsync());
            if (!Ready) return null;
            if (store.GetProductById(productId) is not { } product) { Debug.LogWarning($"Billing: no store product {productId} (add its price to Billing.Prices)"); return null; }
            waiting = new TaskCompletionSource<PendingOrder>();
            store.PurchaseProduct(product);
            return await waiting.Task;
        }
        catch (Exception e) { Debug.LogWarning("Billing: " + e.Message); connecting = null; return null; }   // retried on the next buy
    }

    static async Task ConnectAsync()
    {
        // Unity IAP 5 needs Unity Services started (sign-in does that, even when it then fails); never wait forever
        await Task.WhenAny(Account.SignIn(), Task.Delay(8000));
        store = UnityIAPServices.StoreController();
        var fetched = new TaskCompletionSource<bool>();
        store.OnProductsFetched += _ => fetched.TrySetResult(true);
        store.OnProductsFetchFailed += f => { Debug.LogWarning("Billing products: " + f.FailureReason); fetched.TrySetResult(false); };
        store.OnPurchasePending += o => waiting?.TrySetResult(o);
        store.OnPurchaseFailed += f => { Debug.Log($"Billing: {f.FailureReason} {f.Details}"); waiting?.TrySetResult(null); };
        store.OnPurchaseDeferred += _ => waiting?.TrySetResult(null);   // pays later (parents' approval): nothing yet
        await store.Connect();
        var products = new List<ProductDefinition>();
        foreach (var p in Prices) products.Add(new ProductDefinition(ProductId(p), ProductType.Consumable));
        store.FetchProducts(products);
        await Task.WhenAny(fetched.Task, Task.Delay(10000));
    }
}
