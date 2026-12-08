using System;
using System.Collections.Generic;

/// <summary>An alliance member's rank (higher = more permissions).</summary>
public enum AllianceRank { Member, Officer, Leader }

/// <summary>One member of an alliance: the player or (in the offline prototype) a bot.</summary>
[Serializable]
public class AllianceMember
{
    public string id;
    public string name;
    public string hero;             // avatar: a HeroDefinition asset name
    public AllianceRank rank;
    public int power;
    public int weeklyPoints;
    public float activity;          // bots: 0..1, how often they help, chat and ask
    public long lastSeen;           // UTC ticks
    public bool isPlayer;
}

/// <summary>A request for help with a running build or research. Each help cuts the requester's timer.</summary>
[Serializable]
public class HelpRequest
{
    public string id;
    public string memberId;
    public string kind;             // "build" or "research"
    public string target;           // building id or research id
    public string label;            // "Town Hall IV", "Research: Might II"
    public int helps, maxHelps;
    public List<string> helpers = new List<string>();
    public long created;
}

[Serializable]
public class ChatMessage
{
    public string memberId;         // "" for a system line
    public string text;
    public long time;
}

/// <summary>An alliance: its look, rules, members, open help requests and chat.</summary>
[Serializable]
public class AllianceInfo
{
    public string id;
    public string name, tag, motto, notice;
    public int emblem, color;       // indices into AllianceArt
    public int level = 1, xp;
    public bool approval;           // true = joining needs approval
    public int minPower;
    public List<AllianceMember> members = new List<AllianceMember>();
    public List<HelpRequest> requests = new List<HelpRequest>();
    public List<ChatMessage> chat = new List<ChatMessage>();

    public int MaxMembers => Math.Min(30, 18 + level * 2);
    public int XpToNext => 1000 * level;
    public int TotalPower { get { int p = 0; foreach (var m in members) p += m.power; return p; } }
    public AllianceMember Member(string id) => members.Find(m => m.id == id);
}
