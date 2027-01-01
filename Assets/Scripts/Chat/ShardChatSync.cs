using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

/// <summary>Shard global and alliance chat from the world server (step 5.8).</summary>
public static class ShardChatSync
{
    const string GlobalSinceKey = "shardChat.globalSince";
    const string AllianceSincePrefix = "shardChat.allianceSince.";

    static readonly List<ShardChatLine> globalLines = new List<ShardChatLine>();
    static readonly List<ShardChatLine> allianceLines = new List<ShardChatLine>();
    static float nextPoll;
    static string lastAllianceTag = "";

    public static event Action Changed;

    public static IReadOnlyList<ShardChatLine> Global => globalLines;
    public static IReadOnlyList<ShardChatLine> Alliance => allianceLines;

    /// <summary>Signed in to a server game: chat is the server's. Not tied to ServerReachable, which one failed call turns
    /// off: the screens then fell back to the offline chat and the other players' lines seemed to vanish.</summary>
    public static bool Active => WorldOnlinePolicy.WantsServerWorld && Account.SignedIn;

    static string ShardId
    {
        get
        {
            var online = World.Online;
            if (online != null && !string.IsNullOrEmpty(online.Shard.shardId)) return online.Shard.shardId;
            return "dev-1";
        }
    }

    public static void Tick()
    {
        if (!Account.SignedIn) return;
        if (Time.unscaledTime < nextPoll) return;
        nextPoll = Time.unscaledTime + 5f;
        _ = Poll();
    }

    static bool polling;

    /// <summary>Fetches new lines in the background (a blocking fetch froze the game every few seconds).</summary>
    public static async System.Threading.Tasks.Task Poll()
    {
        if (!Account.SignedIn || polling) return;
        polling = true;
        try { await PollNow(); }
        finally { polling = false; }
    }

    static async System.Threading.Tasks.Task PollNow()
    {
        bool changed = false;
        changed |= await Pull("global", "", globalLines, GlobalSinceKey);
        string tag = global::Alliance.Service.Mine?.tag ?? "";
        if (!string.IsNullOrEmpty(tag))
        {
            if (tag != lastAllianceTag)
            {
                lastAllianceTag = tag;
                allianceLines.Clear();
                read.Remove(AllianceSincePrefix + tag);
            }
            changed |= await Pull("alliance", tag, allianceLines, AllianceSincePrefix + tag);
        }
        var dm = await WorldServer.GetPrivateChatAsync(GameChat.LastServerPrivateId);
        if (dm?.messages != null && dm.messages.Length > 0) changed |= GameChat.MergeServerPrivate(dm.messages, Account.PlayerId);
        if (changed)
        {
            SaveSync.MarkServerReachable();
            Changed?.Invoke();
            GameChat.NotifyShardChanged();
        }
    }

    /// <summary>How far each channel has been read from the server, this session only: the lines live in memory, so a
    /// new session reads the channel's newest lines again (a saved position showed only lines after it: old chat vanished).</summary>
    static readonly Dictionary<string, long> read = new Dictionary<string, long>();

    static async System.Threading.Tasks.Task<bool> Pull(string channel, string allianceTag, List<ShardChatLine> target, string sinceKey)
    {
        read.TryGetValue(sinceKey, out long since);
        var feed = await WorldServer.GetShardChatAsync(ShardId, channel, allianceTag, since);
        if (feed == null) return false;
        SaveSync.MarkServerReachable();
        if (feed.messages == null || feed.messages.Length == 0) return false;
        long maxId = since;
        bool added = false;
        foreach (var m in feed.messages)
        {
            if (m == null || m.id <= since) continue;
            if (m.id > maxId) maxId = m.id;
            if (target.Any(l => l.id == m.id)) continue;   // our own line, merged when it was sent
            target.Add(ToLine(m));
            added = true;
        }
        read[sinceKey] = maxId;
        Order(target);
        return added;
    }

    static void Order(List<ShardChatLine> target)
    {
        target.Sort((a, b) => a.id.CompareTo(b.id));
        if (target.Count > 80) target.RemoveRange(0, target.Count - 80);
    }

    static ShardChatLine ToLine(WorldServer.ShardChatMessageWire m)
    {
        long ticks = DateTime.Parse(m.createdUtc, null, DateTimeStyles.RoundtripKind).ToUniversalTime().Ticks;
        return new ShardChatLine
        {
            id = m.id,
            playerId = m.playerId,
            senderName = m.senderName,
            text = m.text,
            time = ticks,
        };
    }

    public static bool TrySendGlobal(string text)
    {
        if (!Active || string.IsNullOrWhiteSpace(text)) return false;
        _ = Send("global", "", globalLines, text.Trim());   // shows when the server has it; the game doesn't wait
        return true;
    }

    public static bool TrySendAlliance(string tag, string text)
    {
        if (!Active || string.IsNullOrWhiteSpace(tag) || string.IsNullOrWhiteSpace(text)) return false;
        _ = Send("alliance", tag, allianceLines, text.Trim());
        return true;
    }

    /// <summary>A private message to a real player; it shows in the conversation when the server has it.</summary>
    public static bool TrySendPrivate(string toPlayerId, string text)
    {
        if (!Active || string.IsNullOrEmpty(toPlayerId) || string.IsNullOrWhiteSpace(text)) return false;
        _ = SendPrivate(toPlayerId, text.Trim());
        return true;
    }

    static async System.Threading.Tasks.Task SendPrivate(string toPlayerId, string text)
    {
        var msg = await WorldServer.SendPrivateChatAsync(toPlayerId, PlayerProfile.Name, text);
        if (msg == null) return;   // logged by WorldServer
        GameChat.MergeServerPrivate(new[] { msg }, Account.PlayerId);
    }

    static async System.Threading.Tasks.Task Send(string channel, string tag, List<ShardChatLine> target, string text)
    {
        var msg = await WorldServer.SendShardChatAsync(ShardId, channel, tag, PlayerProfile.Name, text);
        if (msg == null) return;   // logged by WorldServer
        MergeSent(target, msg);
        Changed?.Invoke();
        GameChat.NotifyShardChanged();
    }

    static void MergeSent(List<ShardChatLine> target, WorldServer.ShardChatMessageWire msg)
    {
        // shown at once; the read position stays where it was, so lines others sent just before it still come in
        if (target.Any(l => l.id == msg.id)) return;
        target.Add(ToLine(msg));
        Order(target);
    }

    public static void ResetAll()
    {
        globalLines.Clear();
        allianceLines.Clear();
        lastAllianceTag = "";
        read.Clear();
        PlayerPrefs.DeleteKey(GlobalSinceKey);   // read positions older games saved
        Changed?.Invoke();
    }
}

[Serializable]
public class ShardChatLine
{
    public long id;
    public string playerId;
    public string senderName;
    public string text;
    public long time;
}