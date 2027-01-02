using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>An event as the server's schedule has it (GET /events/active): running now or starting within 7 days.</summary>
public class LiveEvent
{
    public string id, key, type, name;
    public DateTime start, end;
    /// <summary>The player's part, for the card: what it is about now, points of the next goal, things to claim.</summary>
    public string note = "";
    /// <summary>The hero on its card, when the event names one (else its EventLook's).</summary>
    public string hero = "";
    public long score, goal;
    public int claimable;
    /// <summary>The Town Hall level it opens at: a coming-soon card below it (the server refuses it too, EventLevels.cs).</summary>
    public int townHall;
    public bool Locked => PlayerBuildings.Current.Level(Buildings.TownHall) < townHall;
    /// <summary>On now, and open to this player.</summary>
    public bool Active => !Locked && start <= LiveEvents.Now && LiveEvents.Now < end;
    public EventLook Look => EventLook.Of(type);
}

/// <summary>How an event type looks on its card, and its screen. The one place to restyle a card: a new event adds a line.</summary>
public class EventLook
{
    public string type, sub, hero;
    public Color color;
    /// <summary>One of the week's main events: the large card on the left and the Town's banner.</summary>
    public bool headline;
    /// <summary>Opens the event's screen; null = not built yet (the button says Soon).</summary>
    public Action<LiveEvent> open;

    static Color C(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.grey;

    static readonly EventLook[] All =
    {
        new EventLook { type = "powerSurge", sub = "Each day another activity gives points.", hero = "Durga", color = C("7A4FC8"), headline = true },
        new EventLook { type = "newPlayer", sub = "Do tasks, open chests, unlock a hero.", hero = "Durga", color = C("A8443C") },
        new EventLook { type = "liftGovardhan", sub = "The whole kingdom lifts the hill together.", hero = "Krishna", color = C("2F6FB0"), headline = true },
        new EventLook { type = "bossRush", sub = "A villain a day: deal all the damage you can.", hero = "Ravana", color = C("9A2F2F"), headline = true },
        new EventLook { type = "tandava", sub = "Win one fight as fast as you can.", hero = "Shiva", color = C("2B4C8C") },
        new EventLook { type = "battleHonors", sub = "Win fights on the World Map, alone and as an alliance.", hero = "Durga", color = C("B4532A"), headline = true },
        new EventLook { type = "asuraInvasion", sub = "Two hours of demon camps around your alliance.", hero = "Ravana", color = C("6B2A5B"), headline = true },
        new EventLook { type = BarbarianSiegeScreen.Type, sub = "Sixty waves against every castle of your alliance.", hero = "Kumbhakarna", color = C("6B2F1E"), headline = true },
        new EventLook { type = DragonFeastScreen.Type, sub = "One dragon, five attacks: only your best one counts.", hero = "VritraFoe", color = C("23304F"), headline = true },
        new EventLook { type = KingdomKnockoutScreen.Type, sub = "One team against another until only the champion is left.", hero = "Ares", color = C("4B2A5E"), headline = true },
        new EventLook { type = KingdomWarScreen.Type, sub = "Seven days against another kingdom: every score counts.", hero = "Thor", color = C("4A1D3A"), headline = true },
        new EventLook { type = "allianceDuel", sub = "Your alliance against another: win more days of the week.", hero = "Athena", color = C("3E3A78"), headline = true },
        new EventLook { type = MirrorBrawlScreen.Type, sub = "The same five heroes for everyone: outplay the others.", hero = "Hanuman", color = C("1F4E5F"), headline = true },
        new EventLook { type = KurukshetraDraftScreen.Type, sub = "Draft five heroes and win as often as you can.", hero = "Krishna", color = C("732F2B"), headline = true },
        new EventLook { type = RelicLabyrinthScreen.Type, sub = "Three floors, ten heroes, and relics that add up.", hero = "Vishnu", color = C("24483F"), headline = true },
        new EventLook { type = SamudraManthanScreen.Type, sub = "Your alliance against another on a map of its own: temples and Amrit pots.", hero = "Vishnu", color = C("1D5F7A"), headline = true },
        new EventLook { type = SummonFestivalPage.Type, sub = "One hero comes far more often at the Summon Shrine.", hero = "Shiva", color = C("8A1F1F"), headline = true },
        new EventLook { type = "mokshaPatam", sub = "Roll the dice around a board of rewards.", hero = "Vishnu", color = C("7A2E4F") },
        new EventLook { type = KuberasWheelScreen.Type, sub = "A free spin every day, and chests for every few.", hero = "Kubera", color = C("5A2A6B"), headline = true },
        new EventLook { type = TreasureHunt.Type, sub = "Find dig sites on the World Map and send a squad to dig.", hero = "Hamsa", color = C("8A5410"), headline = true },
        new EventLook { type = "tower", sub = "Climb 90 floors of villains.", hero = "Brahma", color = C("6A4FA0") },
        new EventLook { type = "divinePath", sub = "Quests and events fill it: a reward on every level.", hero = "Durga", color = C("B9781C") },
        new EventLook { type = "mythQuiz", sub = "One question a day about gods and heroes.", hero = "Ganesha", color = C("3D9A5A") },
    };
    static readonly EventLook Unknown = new EventLook { type = "", sub = "", hero = "", color = C("6B5240") };

    public static EventLook Of(string type) => All.FirstOrDefault(l => l.type == type) ?? Unknown;
}

/// <summary>The running and coming events (Docs/Events.md F1, F6). Times are the server's.</summary>
public static class LiveEvents
{
    const float FreshSeconds = 60f;

    public static event Action Changed;
    public static IReadOnlyList<LiveEvent> List { get; private set; } = new List<LiveEvent>();
    public static bool AnyActive => List.Any(e => e.Active);
    /// <summary>Things to claim in all running events (the red dots).</summary>
    public static int Claimable => List.Where(e => e.Active && !OnTownHud.Contains(e.type)).Sum(e => e.claimable);

    /// <summary>Events with their own button on the Town's right side instead of a card in Events (user 2027-01-02).</summary>
    public static readonly string[] OnTownHud = { "newPlayer", "divinePath" };

    /// <summary>The running event of this type, or null.</summary>
    public static LiveEvent ActiveOf(string type) => List.FirstOrDefault(e => e.type == type && e.Active);
    /// <summary>The player's event tokens (the server keeps them).</summary>
    public static int Tokens { get; private set; }
    /// <summary>The server has answered at least once this session.</summary>
    public static bool Loaded { get; private set; }

    static TimeSpan ahead;   // the server's clock minus this device's
    public static DateTime Now => DateTime.UtcNow + ahead;

    static float asked = -999f;
    static bool asking;

    /// <summary>Asks the server when the list is older than a minute, or forced to.</summary>
    public static async void Refresh(bool force = false)
    {
        if (asking || !force && Time.realtimeSinceStartup - asked < FreshSeconds) return;
        asking = true;
        asked = Time.realtimeSinceStartup;
        try
        {
            var reply = await WorldServer.GetEventsAsync();
            if (reply != null) Apply(reply);
        }
        finally { asking = false; }
    }

    public static void Apply(WorldServer.EventsReply reply)
    {
        ahead = Utc(reply.serverTime) - DateTime.UtcNow;
        GameClock.DaysAhead = reply.daysAhead;
        List = (reply.events ?? new WorldServer.EventWire[0]).Where(e => e != null)
            .Select(e => new LiveEvent { id = e.id, key = e.key, type = e.type, name = e.name, start = Utc(e.startUtc), end = Utc(e.endUtc),
                note = e.note ?? "", hero = e.hero ?? "", score = e.score, goal = e.goal, claimable = e.claimable, townHall = e.townHall })
            .GroupBy(e => e.id).Select(g => g.OrderBy(e => e.start).First())   // next week's run waits until this one is over
            .ToList();
        Loaded = true;
        Tokens = reply.tokens;
        PlayerPrefs.SetInt(BlessingKey, reply.blessing);
        if (reply.frames != null) PlayerPrefs.SetString(FramesKey, string.Join(",", reply.frames));   // also shown without a connection
        bool paid = false;
        foreach (var m in reply.mails ?? new WorldServer.EventMailWire[0])
        {
            if (!m.held) { PlayerMail.SendReceived(MailKind.System, m.title, m.body, "Events", WorldServer.EventRewardWire.Items(m.rewards)); paid = true; continue; }
            // a held prize: a letter with a Claim button (the server sends it again until it is claimed)
            string key = PlayerMail.EventClaimPrefix + m.id;
            if (PlayerMail.Current.mail.Exists(x => x != null && x.claimKey == key)) continue;
            PlayerMail.Send(MailKind.System, m.title, m.body, "Events", WorldServer.EventRewardWire.Items(m.rewards)).claimKey = key;
        }
        if (paid) TakeRewards();
        Changed?.Invoke();
    }

    const string FramesKey = "player.frames", BlessingKey = "player.blessing";

    /// <summary>Reset All Game Data: the frames and blessing kept from the server's last answer.</summary>
    public static void ResetAll() { PlayerPrefs.DeleteKey(FramesKey); PlayerPrefs.DeleteKey(BlessingKey); }
    /// <summary>The blessing of the kingdom that won the last Kingdom War: percent more production and march speed (the server keeps it, and speeds the marches).</summary>
    public static int Blessing => PlayerPrefs.GetInt(BlessingKey, 0);
    /// <summary>The player has won this avatar frame (the server keeps them).</summary>
    public static bool HasFrame(string id) => PlayerPrefs.GetString(FramesKey, "").Split(',').Contains(id);

    public static void SetTokens(int n)
    {
        if (Tokens == n) return;
        Tokens = n;
        Changed?.Invoke();
    }

    /// <summary>The server put rewards in the account: takes its wallet, heroes and skills.</summary>
    public static async void TakeRewards()
    {
        await SaveSync.SyncWalletAsync();
        await SaveSync.SyncHeroesAsync();
        await SaveSync.SyncSkillsAsync();
    }

    /// <summary>Takes ended events off the list at once and asks the server for what comes next.</summary>
    public static void Drop()
    {
        List = List.Where(e => e.end > Now).ToList();
        Changed?.Invoke();
        Refresh(true);   // an event ended: what comes next, and its prizes by Mail
    }

    static DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);

    /// <summary>"2d 09h", then "09:41:20" on the last day.</summary>
    public static string Left(DateTime until)
    {
        var t = until - Now;
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return t.TotalDays >= 1 ? $"{(int)t.TotalDays}d {t.Hours:00}h" : $"{t.Hours:00}:{t.Minutes:00}:{t.Seconds:00}";
    }
}
