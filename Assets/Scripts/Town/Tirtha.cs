using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Tirtha Hall (Docs/TownResources.md): a daily list of pilgrimages (3 at I, +1 at IX, XVII, XXV). Each takes 1-3 heroes
/// (ANY heroes: user decision 2026-12-17, no conditions) for 1-8 hours and pays resources, coins and sometimes hero
/// shards, more with the Hall's level. Heroes are not locked (they can still fight); a hero is on one pilgrimage at a
/// time. The list is made from the day (same list all day) and is new at local midnight; pilgrimages on the road or
/// waiting to be claimed stay. Saved on the device ("player.tirtha").
/// </summary>
[Serializable]
public class PlayerTirtha
{
    const string Key = "player.tirtha";
    static readonly string[] Places = { "Kashi", "Haridwar", "Rameswaram", "Puri", "Kedarnath", "Dwarka", "Badrinath", "Prayag" };
    static readonly int[] HourChoices = { 1, 2, 4, 6, 8 };

    [Serializable]
    public class Reward { public RewardKind kind; public int amount; public string id = ""; }

    [Serializable]
    public class Offer
    {
        public string place;
        public int heroes, hours;
        public List<Reward> rewards = new List<Reward>();
        public List<string> sent = new List<string>();
        public long starts, ends;   // UTC ticks; 0 = not sent
        public bool Sent => ends > 0;
    }

    public long day;
    [NonSerialized] long asked;   // the day the server was last asked for its list
    public int made;   // pilgrimages listed today (a claimed one isn't replaced until tomorrow)
    public List<Offer> offers = new List<Offer>();

    public static event Action Changed;
    static PlayerTirtha current;
    public static PlayerTirtha Current { get { current ??= Load(); current.Roll(); return current; } }
    static DateTime Now => DateTime.UtcNow;

    static PlayerTirtha Load()
    {
        PlayerTirtha t = null;
        try { t = JsonUtility.FromJson<PlayerTirtha>(PlayerPrefs.GetString(Key, "")); } catch { }
        return t ?? new PlayerTirtha();
    }

    void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static int Level => PlayerBuildings.Current.Level(Buildings.TirthaHall);
    public static DateTime NewListAt => Quests.NextReset(QuestTab.Daily, GameClock.Now);
    /// <summary>The Hall level that adds the next pilgrimage, or 0 at the top.</summary>
    public static int NextOfferAt(int level) => level < 9 ? 9 : level < 17 ? 17 : level < 25 ? 25 : 0;

    /// <summary>A new day lists the day's pilgrimages (those still on the road or unclaimed count among them); a Hall
    /// level-up adds its extra one at once.</summary>
    void Roll()
    {
        long today = GameClock.Now.Date.Ticks;
        if (SaveSync.ServerOwnsTown)
        {
            // the server makes the day's list (Docs/ServerRewards.md): ask for it once a day, show what it answers
            if (day != today && asked != today) { asked = today; SaveSync.SendTown("/town/tirtha-list"); }
            return;
        }
        int want = Buildings.TirthaOffers(Level);
        if (day != today)
        {
            offers.RemoveAll(o => !o.Sent);
            day = today;
            made = offers.Count;
        }
        else if (made >= want) return;
        var rng = new System.Random((int)(today / TimeSpan.TicksPerDay) * 31 + made);
        while (made < want) { offers.Add(Make(rng)); made++; }
        Save();
    }

    Offer Make(System.Random rng)
    {
        int level = Level;
        var o = new Offer
        {
            place = Places.Where(p => offers.All(x => x.place != p)).OrderBy(_ => rng.Next()).First(),
            heroes = 1 + rng.Next(3),
            hours = HourChoices[rng.Next(HourChoices.Length)],
        };
        // per hour: 700 of a resource at I, +80 a level (bumped 2026-12-17); two kinds; coins and shards sometimes
        int perHour = 700 + 80 * (Mathf.Max(1, level) - 1);
        int Round(float v) => Mathf.RoundToInt(v / 100f) * 100;
        var kinds = new List<RewardKind> { RewardKind.Food, RewardKind.Wood };
        if (TownFeatures.IsUnlocked(TownFeatures.Quarry)) kinds.Add(RewardKind.Stone);
        foreach (var k in kinds.OrderBy(_ => rng.Next()).Take(2))
            o.rewards.Add(new Reward { kind = k, amount = Round(perHour * o.hours * (k == RewardKind.Stone ? 0.7f : 1f)) });
        if (rng.Next(2) == 0) o.rewards.Add(new Reward { kind = RewardKind.Coins, amount = Round(200 * o.hours * (1f + 0.1f * (level - 1))) });
        else if (o.hours >= 6)
        {
            var heroes = GameCatalog.Instance != null ? GameCatalog.Instance.heroes.Where(h => h != null).ToList() : new List<HeroDefinition>();
            if (heroes.Count > 0) o.rewards.Add(new Reward { kind = RewardKind.HeroShards, amount = o.hours >= 8 ? 3 : 2, id = heroes[rng.Next(heroes.Count)].name });
        }
        return o;
    }

    public bool OnRoad(int i) => offers[i].Sent && Now.Ticks < offers[i].ends;
    public bool Returned(int i) => offers[i].Sent && Now.Ticks >= offers[i].ends;
    public double SecondsLeft(int i) => Math.Max(0, (new DateTime(offers[i].ends) - Now).TotalSeconds);
    public float Progress(int i) => offers[i].Sent ? Mathf.Clamp01((float)((Now.Ticks - offers[i].starts) / (double)Math.Max(1, offers[i].ends - offers[i].starts))) : 0f;
    public bool AnyReturned => Enumerable.Range(0, offers.Count).Any(Returned);
    public bool IsAway(string hero) => offers.Any(o => o.Sent && o.sent.Contains(hero));

    /// <summary>Sends heroes on pilgrimage <paramref name="i"/>. Returns an error, or null.</summary>
    public string Send(int i, IList<string> heroes)
    {
        var o = offers[i];
        if (o.Sent) return "Already on the road";
        if (heroes.Count != o.heroes || heroes.Any(string.IsNullOrEmpty)) return $"Choose {o.heroes} hero{(o.heroes == 1 ? "" : "es")}";
        if (heroes.Distinct().Count() != heroes.Count) return "Each hero can go once";
        if (heroes.Any(h => !PlayerInventory.Current.OwnsHero(h))) return "You don't own this hero";
        if (heroes.Any(IsAway)) return "A hero is already on a pilgrimage";
        if (heroes.Any(PlayerGurukul.Current.IsTraining)) return "A hero is training at the Gurukul";
        o.sent = heroes.ToList();
        o.starts = Now.Ticks;
        o.ends = Now.AddHours(o.hours).Ticks;
        Save();
        SaveSync.SendTown("/town/tirtha-send", amount: i, heroes: heroes);
        Quests.Report(Quests.Pilgrim);
        WorldServer.ReportActivity("pilgrimage");
        return null;
    }

    /// <summary>Pays a returned pilgrimage and takes it off the list. Returns what it gave (empty if not returned).</summary>
    public List<RewardItem> Claim(int i)
    {
        var got = new List<RewardItem>();
        if (!Returned(i)) return got;
        var inv = PlayerInventory.Current;
        foreach (var r in offers[i].rewards)
        {
            var item = ToItem(r);
            if (item == null) continue;
            // shown at once; the server pays the pilgrimage itself (Docs/ServerRewards.md)
            SaveSync.Predict(() =>
            {
                switch (r.kind)
                {
                    case RewardKind.Coins: inv.AddCoins(r.amount); break;
                    case RewardKind.HeroShards: SaveSync.PredictHeroes(() => inv.AddHeroShards(r.id, r.amount)); break;
                    default: inv.AddResource(Currency(r.kind), r.amount, "tirtha"); break;
                }
                return true;
            });
            got.Add(item);
        }
        offers.RemoveAt(i);
        Save();
        SaveSync.SendTown("/town/tirtha-claim", amount: i);
        return got;
    }

    static SaveSync.Currency Currency(RewardKind k) => k switch
    {
        RewardKind.Food => SaveSync.Currency.Food, RewardKind.Wood => SaveSync.Currency.Wood, _ => SaveSync.Currency.Stone,
    };

    public static RewardItem ToItem(Reward r)
    {
        if (r.kind == RewardKind.HeroShards)
        {
            var h = GameCatalog.Instance?.Hero(r.id);
            return h != null ? RewardItem.HeroShards(h, r.amount) : null;
        }
        return r.kind == RewardKind.Coins ? RewardItem.Coins(r.amount) : RewardItem.Of(Currency(r.kind), r.amount);
    }

    /// <summary>Debug: every pilgrimage on the road returns now.</summary>
    public void ReturnAll() { foreach (var o in offers) if (o.Sent) o.ends = Now.Ticks; Save(); }

    public static void ResetAll() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); current = null; }

    /// <summary>The server's day and pilgrimages (it runs Tirtha Hall when signed in).</summary>
    public static void ApplyServer(PlayerTirtha fromServer)
    {
        current ??= Load();
        current.day = fromServer.day;
        current.made = fromServer.made;
        current.offers = fromServer.offers ?? new List<Offer>();
        foreach (var o in current.offers) { o.rewards ??= new List<Reward>(); o.sent ??= new List<string>(); }
        current.Save();
    }
}
