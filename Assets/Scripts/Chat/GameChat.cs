using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>Someone the player can chat with: a World player or an alliance member.</summary>
[Serializable]
public class ChatPerson
{
    public string id;
    public string name;
    public string hero;         // avatar: a HeroDefinition asset name
    public string tag;          // their alliance tag ("" when none)
    public float activity;      // bots: 0..1, how often they talk
    public long lastSeen;       // UTC ticks
}

/// <summary>One World or Private message.</summary>
[Serializable]
public class ChatLine
{
    public string from;         // person id; ChatService.Me for the player
    public long id;             // server private message id (0 = offline line)
    public string text;
    public long time;           // UTC ticks
}

/// <summary>A private conversation with one person.</summary>
[Serializable]
public class ChatConversation
{
    public ChatPerson with = new ChatPerson();
    public List<ChatLine> lines = new List<ChatLine>();
    public int unread;
    public long replyAt;        // a bot answers at this time (0 = nothing pending)
}

/// <summary>
/// World and Private chat (offline prototype: World players are bots who talk now and then, also for the time the
/// game was closed, and answer private messages after a few seconds). Alliance chat stays with Alliance.Service.
/// Moves to the real server later.
/// </summary>
public static class GameChat
{
    public const string Me = "me";
    const string Key = "player.chat";
    const int KeepWorld = 80, KeepPrivate = 60;

    [Serializable]
    class State
    {
        public List<ChatPerson> world = new List<ChatPerson>();
        public List<ChatLine> worldLines = new List<ChatLine>();
        public List<ChatConversation> privates = new List<ChatConversation>();
        public long lastSim;
    }

    static State s;
    static float nextTick;

    /// <summary>Raised after any new message (World, Private, or the alliance chat via Alliance.Service).</summary>
    public static event Action Changed;

    static State S
    {
        get
        {
            if (s != null) return s;
            var json = PlayerPrefs.GetString(Key, "");
            s = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<State>(json);
            if (s == null || s.world.Count == 0) s = Seed();
            return s;
        }
    }

    static void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(s));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    static DateTime Now => DateTime.UtcNow;

    // ================================================================ reading

    public static IReadOnlyList<ChatLine> World => S.worldLines;
    public static IReadOnlyList<ChatPerson> WorldPeople => S.world;
    public static IReadOnlyList<ChatConversation> Conversations => Shown.OrderByDescending(c => c.lines.Count > 0 ? c.lines[^1].time : 0).ToList();
    public static int UnreadPrivate => Shown.Sum(c => c.unread);

    /// <summary>Online: conversations with real players (server); offline: the bot ones.</summary>
    static IEnumerable<ChatConversation> Shown => S.privates.Where(c => IsServerConversation(c.with.id) == UseServerPrivate);

    public static ChatPerson WorldPerson(string id) => S.world.Find(p => p.id == id);
    public static ChatConversation Conversation(string id) => S.privates.Find(c => c.with.id == id);
    public static bool Online(ChatPerson p) => (Now - new DateTime(p.lastSeen)).TotalMinutes < 20;

    // ================================================================ writing

    public static bool UseShardChat => WorldOnlinePolicy.WantsServerWorld && ShardChatSync.Active;

    /// <summary>Private chat goes through the world server (real players only).</summary>
    public static bool UseServerPrivate => ShardChatSync.Active;

    /// <summary>A real player's conversation id: their map castle id (the server's "u:" prefix + player id).</summary>
    const string ServerPrefix = "u:";
    static bool IsServerConversation(string id) => id != null && id.StartsWith(ServerPrefix);

    /// <summary>The server player id behind a chat person: "u:id" (World, map) or "m:alliance:id" (an online alliance
    /// member); null for bots.</summary>
    public static string ServerPlayerId(string personId)
    {
        if (string.IsNullOrEmpty(personId)) return null;
        if (personId.StartsWith(ServerPrefix)) return personId.Substring(ServerPrefix.Length);
        if (UseServerPrivate && personId.StartsWith("m:"))
        {
            int i = personId.IndexOf(':', 2);
            return i > 0 && i < personId.Length - 1 ? personId.Substring(i + 1) : null;
        }
        return null;
    }

    /// <summary>Whether Message can be offered for this person (online: only real players).</summary>
    public static bool CanMessage(string personId) => !UseServerPrivate || ServerPlayerId(personId) != null;

    internal static void NotifyShardChanged() => Changed?.Invoke();

    public static void SendWorld(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (ShardChatSync.TrySendGlobal(text.Trim())) return;
        AddWorld(Me, text.Trim(), Now.Ticks);
        // sometimes somebody answers in World
        if (Random.value < 0.5f) pendingWorldReply = Now.AddSeconds(Random.Range(4f, 12f)).Ticks;
        Save();
    }

    static long pendingWorldReply;

    /// <summary>Opens (or starts) a private conversation with someone from World or the alliance.</summary>
    public static ChatConversation Open(ChatPerson who)
    {
        if (UseServerPrivate && ServerPlayerId(who.id) is string pid)
        {
            who = Copy(who);
            who.id = ServerPrefix + pid;   // one conversation per player, however they were tapped
        }
        var c = Conversation(who.id);
        if (c == null)
        {
            c = new ChatConversation { with = Copy(who) };
            S.privates.Add(c);
        }
        else
        {
            c.with.name = who.name; c.with.hero = who.hero; c.with.tag = who.tag; c.with.lastSeen = Math.Max(c.with.lastSeen, who.lastSeen);
        }
        c.unread = 0;
        Save();
        return c;
    }

    public static void MarkRead(string id)
    {
        var c = Conversation(id);
        if (c == null || c.unread == 0) return;
        c.unread = 0;
        Save();
    }

    public static void SendPrivate(string id, string text)
    {
        if (UseServerPrivate)
        {
            // the line shows when the server has it (MergeServerPrivate)
            if (ServerPlayerId(id) is string pid && !string.IsNullOrWhiteSpace(text)) ShardChatSync.TrySendPrivate(pid, text.Trim());
            return;
        }
        var c = Conversation(id);
        if (c == null || string.IsNullOrWhiteSpace(text)) return;
        c.lines.Add(new ChatLine { from = Me, text = text.Trim(), time = Now.Ticks });
        Trim(c.lines, KeepPrivate);
        if (c.replyAt == 0) c.replyAt = Now.AddSeconds(Random.Range(3f, 10f)).Ticks;
        Save();
    }

    /// <summary>Newest server private message already here (the next fetch asks for what follows).</summary>
    public static long LastServerPrivateId => S.privates.Where(c => IsServerConversation(c.with.id)).SelectMany(c => c.lines).Select(l => l.id).DefaultIfEmpty(0).Max();

    /// <summary>Adds server private messages to their conversations (grouped by the other player). True if any were new.</summary>
    internal static bool MergeServerPrivate(IEnumerable<WorldServer.PrivateChatMessageWire> messages, string myId)
    {
        bool added = false;
        foreach (var m in messages)
        {
            if (m == null || string.IsNullOrEmpty(m.fromId)) continue;
            bool mine = m.fromId == myId;
            string cid = ServerPrefix + (mine ? m.toId : m.fromId);
            string otherName = mine ? m.toName : m.fromName;
            var c = Conversation(cid);
            if (c == null)
            {
                var castle = global::World.Service?.State?.castles.FirstOrDefault(x => x.id == cid);
                c = new ChatConversation { with = new ChatPerson { id = cid, name = otherName, hero = castle?.avatar ?? "", tag = castle?.tag ?? "" } };
                S.privates.Add(c);
            }
            if (c.lines.Any(l => l.id == m.id)) continue;   // our own line, merged when it was sent
            long ticks = DateTime.TryParse(m.createdUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var at) ? at.ToUniversalTime().Ticks : Now.Ticks;
            c.lines.Add(new ChatLine { id = m.id, from = mine ? Me : cid, text = m.text, time = ticks });
            c.lines.Sort((a, b) => a.id.CompareTo(b.id));
            Trim(c.lines, KeepPrivate);
            if (!string.IsNullOrEmpty(otherName)) c.with.name = otherName;
            if (!mine) { c.unread++; c.with.lastSeen = Math.Max(c.with.lastSeen, ticks); }
            added = true;
        }
        if (added) Save();
        return added;
    }

    static ChatPerson Copy(ChatPerson p) => new ChatPerson { id = p.id, name = p.name, hero = p.hero, tag = p.tag, activity = p.activity, lastSeen = p.lastSeen };

    // ================================================================ bots

    /// <summary>Call every frame (the Town does): bots talk in World and answer private messages.</summary>
    public static void Tick()
    {
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 1f;
        var st = S;
        bool changed = false;
        var now = Now;

        if (!UseShardChat)
        {
            // World, minute by minute since last time (catching up at most 6 hours)
            var from = st.lastSim == 0 ? now.AddMinutes(-90) : new DateTime(st.lastSim);
            if (from < now.AddHours(-6)) from = now.AddHours(-6);
            for (var t = from.AddMinutes(1); t <= now; t = t.AddMinutes(1))
            {
                st.lastSim = t.Ticks;
                if (Random.value < 0.35f) { BotSaysWorld(t); changed = true; }
            }
        }
        else st.lastSim = now.Ticks;

        if (pendingWorldReply != 0 && now.Ticks >= pendingWorldReply)
        {
            pendingWorldReply = 0;
            var b = Weighted(st.world);
            AddWorld(b.id, Pick(WorldReplies), now.Ticks);
            b.lastSeen = now.Ticks;
            changed = true;
        }

        foreach (var c in st.privates)
        {
            if (c.replyAt == 0 || now.Ticks < c.replyAt || IsServerConversation(c.with.id)) continue;   // real players answer themselves
            c.replyAt = 0;
            var last = c.lines.LastOrDefault(l => l.from == Me)?.text ?? "";
            c.lines.Add(new ChatLine { from = c.with.id, text = Reply(last), time = now.Ticks });
            Trim(c.lines, KeepPrivate);
            c.with.lastSeen = now.Ticks;
            c.unread++;
            changed = true;
        }

        if (changed) Save();
    }

    static void BotSaysWorld(DateTime t)
    {
        var b = Weighted(S.world);
        AddWorld(b.id, Pick(WorldLines), t.Ticks);
        b.lastSeen = t.Ticks;
    }

    static void AddWorld(string from, string text, long time)
    {
        S.worldLines.Add(new ChatLine { from = from, text = text, time = time });
        Trim(S.worldLines, KeepWorld);
    }

    static void Trim(List<ChatLine> list, int keep)
    {
        if (list.Count > keep) list.RemoveRange(0, list.Count - keep);
    }

    static ChatPerson Weighted(List<ChatPerson> people)
    {
        float total = people.Sum(p => p.activity);
        float r = Random.value * total;
        foreach (var p in people) { r -= p.activity; if (r <= 0f) return p; }
        return people[^1];
    }

    static string Pick(string[] list) => list[Random.Range(0, list.Length)];

    /// <summary>A bot's answer: a little matching on what the player said, else a friendly line.</summary>
    static string Reply(string said)
    {
        var l = said.ToLowerInvariant();
        if (l.Contains("hi") || l.Contains("hello") || l.Contains("hey") || l.Contains("namaste")) return Pick(new[] { "Hey! How's it going?", "Namaste! What's up?", "Hi there :)" });
        if (l.Contains("help")) return Pick(new[] { "Sure, what do you need?", "Send a help request in your alliance, I'll tap it", "Happy to help, ask away" });
        if (l.Contains("join") || l.Contains("alliance")) return Pick(new[] { "Our alliance is recruiting, check the Join list", "Maybe! What's your power?", "We're full right now, sorry" });
        if (l.Contains("shard")) return Pick(new[] { "Request them in alliance donations, people send spares", "I have a few spare, ask in donations" });
        if (l.Contains("?")) return Pick(new[] { "Hmm, not sure. Try it and see!", "Good question. I'd level skills first", "Depends on your lineup honestly" });
        if (l.Contains("thank") || l.Contains("thx") || l.Contains("ty")) return Pick(new[] { "Anytime!", "No problem :)", "gl out there" });
        return Pick(new[] { "Haha nice", "Agreed", "Same here", "Let's push the campaign together sometime", "Cool, good luck!", "Talk later, boss fight now" });
    }

    // ================================================================ seed

    static State Seed()
    {
        var st = new State();
        var heroes = GameCatalog.Instance != null ? GameCatalog.Instance.heroes.Where(h => h != null).Select(h => h.name).ToList() : new List<string>();
        var names = WorldNames.OrderBy(_ => Random.value).Take(24).ToList();
        for (int i = 0; i < names.Count; i++)
        {
            st.world.Add(new ChatPerson
            {
                id = "w" + i,
                name = names[i],
                hero = heroes.Count > 0 ? heroes[Random.Range(0, heroes.Count)] : "",
                tag = Random.value < 0.75f ? Pick(WorldTags) : "",
                activity = Random.Range(0.2f, 1f),
                lastSeen = Now.AddMinutes(-Random.Range(0, 240)).Ticks,
            });
        }
        return st;
    }

    static readonly string[] WorldNames =
    {
        "Asura_Slayer", "MoonPriestess", "Devraj", "Sanvi", "Kabir", "TridentKing", "LotusBloom", "Ashwin", "NagaRani", "Pratap",
        "Ishaan", "Meera_M", "Vikram07", "Aarav", "Diya", "Rudransh", "Kavya", "VajraFist", "Anaya", "Advait", "Riya_R",
        "Shaurya", "Tanvi", "Om_Prakash", "Nila", "Veer", "Saanvi", "Kiaan", "Dhanush", "Ira",
    };

    static readonly string[] WorldTags = { "SUN", "GRD", "NAG", "VJR", "LTS", "TRI", "KAL", "DEV", "OM", "ASH" };

    static readonly string[] WorldLines =
    {
        "Anyone else stuck on Area 5?", "Just pulled Kali from the shrine!!", "Recruiting: [SUN] needs active players, power 10k+",
        "What's the best front row tank?", "Hanuman with Earth's Endurance is so good", "Daily sign-in day 28 hero is worth it",
        "gg to whoever won the temple war", "Is Durga better than Parvati?", "Coin Mine first, always", "Looking for an alliance, 15k power",
        "Skill shards drop more from weekly chests btw", "Area 3 boss melts if you stack burn", "Ranked arena when?", "Good evening gods",
        "Saving up for a x10 summon", "Agni + Surya burn team is wild", "Who else maxed Guard research?", "Help, how do star-ups work?",
        "Star-ups need shards, 10 for the first star", "LF alliance with daily boss hits", "Expedition stage 7 is brutal",
    };

    static readonly string[] WorldReplies =
    {
        "Welcome to world chat!", "lol same", "True that", "Agreed", "Nice one", "Good luck!", "Haha", "Facts",
    };

    /// <summary>Drops world / private chat (debug full reset).</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        s = null;
        Changed?.Invoke();
    }
}
