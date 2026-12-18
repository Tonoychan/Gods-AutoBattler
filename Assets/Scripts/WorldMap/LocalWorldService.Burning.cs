using System;
using System.Linq;
using UnityEngine;

/// <summary>A castle hit in the last hour burns: it eats the player's Food, Wood and Stone until it goes out or is put out for gems.</summary>
public partial class LocalWorldService
{
    /// <summary>Takes what burned since the last call (also while the game was closed), by whole minutes.</summary>
    // shortcut: the device counts the loss and sends it as wallet spends, like its other spending; a second device could
    // count the same hour again. Move it to the server when the server stops trusting wallet spends.
    public void Burn() => BurnTo(Now);

    void BurnTo(long now)
    {
        var me = Player;
        var hits = me.hits.Where(h => h > me.doused).ToList();
        if (hits.Count == 0) return;
        long minute = TimeSpan.TicksPerMinute, t = Math.Max(s.burnedTo, hits.Min());
        int minutes = 0;
        for (; t + minute <= now; t += minute)
            if (me.BurnLeft(t) > 0) minutes++;
        s.burnedTo = Math.Max(s.burnedTo, t);
        if (minutes == 0) return;
        var inv = PlayerInventory.Current;
        foreach (var c in KuberaMarket.Resources)
        {
            int lose = WorldRules.BurnLoss(inv.Amount(c), minutes);
            if (lose > 0) SaveSync.ChangeWallet(c, -lose, "burned");
        }
        Save();
    }

    public int DouseCost() => HonorShop.DouseGems(Player.BurnLeft(Now));

    public string Douse()
    {
        Burn();
        int cost = DouseCost();
        if (cost == 0) return "Your castle isn't burning";
        if (!PlayerInventory.Current.SpendGems(cost)) return "Not enough gems";
        Player.doused = Now;   // the hits stay: they still count toward the teleport
        Save();
        return null;
    }
}
