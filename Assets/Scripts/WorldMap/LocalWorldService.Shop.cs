using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>The Honor shop (some items also sold for gems), the gem heal for down heroes, and manual teleport.</summary>
public static class HonorShop
{
    public enum Kind { Shield, Teleport, Shards, Coins }

    public class Item
    {
        public Kind kind;
        public string name, desc;
        /// <summary>Icon path under Assets/UI/Icons, without .png.</summary>
        public string icon;
        public int honor, gems;   // one of the two is the price
        /// <summary>The gem price after the Technical research (Shield / Teleport line).</summary>
        public int GemPrice => Research.Gems(kind == Kind.Teleport ? ResearchEffect.GemTeleport : ResearchEffect.GemShield, gems);
        public string Price => honor > 0 ? $"{honor} Honor" : $"{GemPrice} Gems";
    }

    public const int ShieldHours = 8, ShardCount = 5, CoinAmount = 10000;

    public static readonly Item[] Items =
    {
        new Item { kind = Kind.Shield, name = "Shield 8 h", desc = "No one can attack your castle. Attacking breaks it.", icon = "Hud_Shield", honor = 60 },
        new Item { kind = Kind.Shield, name = "Shield 8 h", desc = "No one can attack your castle. Attacking breaks it.", icon = "Hud_Shield", gems = 200 },
        new Item { kind = Kind.Teleport, name = "Teleport", desc = "Move your castle to an empty spot you pick.", icon = "Game/Tile_Expedition", honor = 40 },
        new Item { kind = Kind.Teleport, name = "Teleport", desc = "Move your castle to an empty spot you pick.", icon = "Game/Tile_Expedition", gems = 120 },
        new Item { kind = Kind.Shards, name = $"Hero shards x{ShardCount}", desc = "Shards for a random hero you own.", icon = "Game/HeroShard", honor = 30 },
        new Item { kind = Kind.Coins, name = $"{RewardItem.Short(CoinAmount)} coins", desc = "Coins for summons and skill upgrades.", icon = "Game/CoinStack", honor = 25 },
    };

    /// <summary>Gems to get a down hero back now: 1 per minute left, rounded up.</summary>
    public static int HealGems(long ticksLeft) => ticksLeft <= 0 ? 0 : Research.Gems(ResearchEffect.GemHeal, (int)Math.Ceiling(ticksLeft / (double)TimeSpan.TicksPerMinute));

    /// <summary>Gems to put out a burning castle: 1 per 2 minutes left, rounded up.</summary>
    public static int DouseGems(long ticksLeft) => ticksLeft <= 0 ? 0 : Research.Gems(ResearchEffect.GemDouse, (int)Math.Ceiling(ticksLeft / (2.0 * TimeSpan.TicksPerMinute)));
}

public partial class LocalWorldService
{
    bool Pay(HonorShop.Item it)
    {
        if (it.honor > 0)
        {
            if (s.honor < it.honor) return false;
            s.honor -= it.honor;
            return true;
        }
        return PlayerInventory.Current.SpendGems(it.GemPrice);
    }

    static string NotEnough(HonorShop.Item it) => it.honor > 0 ? "Not enough Honor. Beat Player-Castles to earn it" : "Not enough gems";

    /// <summary>Buys a shield, shards or coins (teleport goes through TeleportTo). The things bought go into <paramref name="got"/>.</summary>
    public string Buy(int index, List<RewardItem> got)
    {
        if (index < 0 || index >= HonorShop.Items.Length) return "Not for sale";
        var it = HonorShop.Items[index];
        if (it.kind == HonorShop.Kind.Teleport) return "Pick a spot on the map first";
        HeroDefinition hero = null;
        if (it.kind == HonorShop.Kind.Shards)
        {
            var owned = GameCatalog.Instance.heroes.Where(h => h != null && PlayerInventory.Current.OwnsHero(h.name)).ToList();
            if (owned.Count == 0) return "You don't own any heroes yet";
            hero = owned[new System.Random(Environment.TickCount).Next(owned.Count)];
        }
        if (!Pay(it)) return NotEnough(it);
        var me = Player;
        switch (it.kind)
        {
            case HonorShop.Kind.Shield:
                me.shieldUntil = Math.Max(me.shieldUntil, Now) + TimeSpan.FromHours(HonorShop.ShieldHours).Ticks;   // stacks on a running shield
                break;
            case HonorShop.Kind.Shards:
                PlayerInventory.Current.AddHeroShards(hero.name, HonorShop.ShardCount);
                got.Add(RewardItem.HeroShards(hero, HonorShop.ShardCount));
                break;
            case HonorShop.Kind.Coins:
                PlayerInventory.Current.AddCoins(HonorShop.CoinAmount);
                got.Add(RewardItem.Coins(HonorShop.CoinAmount));
                break;
        }
        Save();
        return null;
    }

    /// <summary>Why the castle can't move now, or null.</summary>
    public string CanTeleport() => s.marches.Count > 0 ? "Bring every squad home first (rallies too)" : null;

    /// <summary>Why the castle can't stand on this tile, or null: inside the map, and clear of every castle and site's footprint.</summary>
    public string CanPlace(int x, int y)
    {
        if (x < 3 || y < 3 || x >= s.size - 3 || y >= s.size - 3) return "Too close to the edge of the map";
        var me = Player;
        bool Near(int ox, int oy, int r) => Mathf.Abs(ox - x) <= r && Mathf.Abs(oy - y) <= r;
        if (s.castles.Any(c => c != me && Near(c.x, c.y, 3))) return "Too close to another castle";
        if (s.sites.Concat(TreasureHunt.Sites).Any(o => Near(o.x, o.y, o.kind != SiteKind.Building ? 2 : o.size == BuildingSize.Throne ? 6 : o.size == BuildingSize.Big ? 5 : 4)))
            return "Too close to something on the map";
        return null;
    }

    public string TeleportTo(int x, int y, int index)
    {
        if (index < 0 || index >= HonorShop.Items.Length || HonorShop.Items[index].kind != HonorShop.Kind.Teleport) return "Not a teleport";
        var why = CanTeleport() ?? CanPlace(x, y);
        if (why != null) return why;
        var it = HonorShop.Items[index];
        if (!Pay(it)) return NotEnough(it);
        var me = Player;
        me.x = x; me.y = y;   // a shield stays up
        Save();
        return null;
    }

    public int HealCost()
    {
        long now = Now;
        return s.down.Where(d => d.until > now).Sum(d => HonorShop.HealGems(d.until - now));
    }

    public int HealCost(string hero)
    {
        long now = Now;
        return s.down.Where(d => d.hero == hero && d.until > now).Sum(d => HonorShop.HealGems(d.until - now));
    }

    public string HealHero(string hero)
    {
        int cost = HealCost(hero);
        if (cost == 0) return "That hero is not down";
        if (!PlayerInventory.Current.SpendGems(cost)) return "Not enough gems";
        s.down.RemoveAll(d => d.hero == hero);
        Save();
        return null;
    }

    public string HealAll()
    {
        int cost = HealCost();
        if (cost == 0) return "No heroes are down";
        if (!PlayerInventory.Current.SpendGems(cost)) return "Not enough gems";
        s.down.Clear();
        Save();
        return null;
    }
}
