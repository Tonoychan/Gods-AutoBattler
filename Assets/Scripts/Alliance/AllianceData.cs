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
    public string action;           // system lines about an event: "boss", "wars", "temples", "expedition" (a rally card)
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
    public List<AllianceMember> applicants = new List<AllianceMember>();
    public List<ShardRequest> shardRequests = new List<ShardRequest>();
    public AllianceBoss boss = new AllianceBoss();
    public string questWeek = "";
    public List<AllianceQuest> quests = new List<AllianceQuest>();
    public int expeditionStage = 1, expeditionWins;
    public List<AllianceResearchLevel> research = new List<AllianceResearchLevel>();
    public AllianceWar war = new AllianceWar();
    public long bossDamageTotal;            // rankings: all boss damage ever

    public int MaxMembers => Alliance.MaxMembers(level);
    public int XpToNext => 1000 * level;
    public int TotalPower { get { int p = 0; foreach (var m in members) p += m.power; return p; } }
    public AllianceMember Member(string id) => members.Find(m => m.id == id);
    public int ResearchLevel(string id) => research.Find(r => r.id == id)?.level ?? 0;
}

/// <summary>A member's request for shards of one hero or skill; allies donate one at a time.</summary>
[Serializable]
public class ShardRequest
{
    public string id;
    public string memberId;
    public string item;             // hero or skill asset name
    public bool skill;
    public int got, max = 10;
    public List<string> donors = new List<string>();
    public long created;
}

/// <summary>Damage one member dealt to the alliance boss this week.</summary>
[Serializable]
public class BossHit
{
    public string memberId;
    public long damage;
    public int attacks;
}

/// <summary>The weekly alliance boss: a shared HP bar everyone attacks.</summary>
[Serializable]
public class AllianceBoss
{
    public string week = "";
    public int tier = 1;
    public long hp, maxHp;
    public int defeats;                         // bosses beaten this week
    public List<BossHit> hits = new List<BossHit>();
    public long Damage(string member) { var h = hits.Find(x => x.memberId == member); return h != null ? h.damage : 0; }
}

/// <summary>A shared weekly goal: everyone's actions count toward it.</summary>
[Serializable]
public class AllianceQuest
{
    public string kind;             // "helps", "boss", "wins", "donations", "checkins"
    public int goal, progress;
}

/// <summary>A level of one alliance research, funded together with alliance coins.</summary>
[Serializable]
public class AllianceResearchLevel
{
    public string id;
    public int level;
    public int funded;              // coins put toward the next level
}

/// <summary>One defender in a war or temple: a member's saved defence team.</summary>
[Serializable]
public class Defender
{
    public string memberId;
    public string name;
    public string hero;             // face
    public int power;
    public List<DefenceUnit> team = new List<DefenceUnit>();
    public int starsLost;           // war: most stars an attacker has taken from this defence
}

/// <summary>A hero in a saved defence team (bots get generated ones).</summary>
[Serializable]
public class DefenceUnit
{
    public string hero;
    public UnityEngine.Vector2Int cell;
    public int level = 1;
    public int rarity;
    public int skillLevel = 1;
    public string[] skills = new string[0];
}

/// <summary>An alliance war: a battle day against another alliance's defences, decided by stars.</summary>
[Serializable]
public class AllianceWar
{
    public long prepEnds, battleEnds;           // UTC ticks: preparation until prepEnds, then battle until battleEnds
    public string enemyName, enemyTag;
    public int enemyEmblem, enemyColor;
    public List<Defender> enemies = new List<Defender>();
    public int ourStars, theirStars;
    public int attacksUsed;                     // the player's attacks this war
    public bool settled;
    public int wins, losses;                    // all wars so far
}
