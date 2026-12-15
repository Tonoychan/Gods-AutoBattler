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

    public static bool Active => WorldOnlinePolicy.WantsServerWorld && Account.SignedIn && SaveSync.ServerReachable;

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
            }
            changed |= await Pull("alliance", tag, allianceLines, AllianceSincePrefix + tag);
        }
        if (changed)
        {
            SaveSync.MarkServerReachable();
            Changed?.Invoke();
            GameChat.NotifyShardChanged();
        }
    }

    static async System.Threading.Tasks.Task<bool> Pull(string channel, string allianceTag, List<ShardChatLine> target, string sinceKey)
    {
        long since = long.Parse(PlayerPrefs.GetString(sinceKey, "0"));
        var feed = await WorldServer.GetShardChatAsync(ShardId, channel, allianceTag, since);
        if (feed == null) return false;
        SaveSync.MarkServerReachable();
        if (feed.messages == null || feed.messages.Length == 0) return false;
        long maxId = since;
        foreach (var m in feed.messages)
        {
            if (m == null || m.id <= since) continue;
            target.Add(ToLine(m));
            if (m.id > maxId) maxId = m.id;
            if (target.Count > 80) target.RemoveAt(0);
        }
        if (maxId > since)
        {
            PlayerPrefs.SetString(sinceKey, maxId.ToString());
            PlayerPrefs.Save();
        }
        return maxId > since;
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
        if (target.Any(l => l.id == msg.id)) return;
        target.Add(ToLine(msg));
        if (target.Count > 80) target.RemoveAt(0);
        string key = target == globalLines ? GlobalSinceKey : AllianceSincePrefix + (global::Alliance.Service.Mine?.tag ?? "");
        if (msg.id > long.Parse(PlayerPrefs.GetString(key, "0")))
        {
            PlayerPrefs.SetString(key, msg.id.ToString());
            PlayerPrefs.Save();
        }
    }

    public static void ResetAll()
    {
        globalLines.Clear();
        allianceLines.Clear();
        lastAllianceTag = "";
        PlayerPrefs.DeleteKey(GlobalSinceKey);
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