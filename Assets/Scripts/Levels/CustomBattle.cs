using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A battle that is not a campaign level: the alliance boss, an expedition stage, a war attack or a temple
/// challenge. The caller fills <see cref="Pending"/> and loads the Battle scene; <see cref="LevelBattleController"/>
/// fights the player's Lineup against these enemies, then calls <see cref="Request.onDone"/> with the result and
/// offers a way back to the Town (which reopens the alliance screen, or Events on the Arena tab).
/// </summary>
public static class CustomBattle
{
    /// <summary>One enemy: a hero at a level and rarity, optionally renamed, resized or with a fixed HP.</summary>
    [Serializable]
    public class Unit
    {
        public string hero;
        public Vector2Int cell;
        public int level = 1;
        public int rarity;
        public int skillLevel = 1;
        public string[] skills = new string[0];
        public bool useUnique = true;
        /// <summary>The signature skill's level: other players' heroes (PvP, Arena) use Progression.SignatureLevel(level); monsters stay at 1.</summary>
        public int uniqueLevel = 1;
        public string displayName;
        /// <summary>A fixed HP (the alliance boss carries the shared HP bar); 0 = from level and rarity.</summary>
        public int hp;
        /// <summary>Multiplies the hero's attack-side stats (a boss hits harder).</summary>
        public float power = 1f;
        public float scale = 1f;
        public Color tint = Color.white;
        /// <summary>Event rules (FightRules).</summary>
        public float[] rules = new float[0];
    }

    public class Request
    {
        public string kind;                 // "boss", "expedition", "war", "temple", "arena", "unranked", "ranked", "replay"
        public string title;
        public string enemyName;
        public List<Unit> enemies = new List<Unit>();
        /// <summary>When set, this team fights instead of the campaign lineup. Not written back to that lineup.</summary>
        public List<LineupEntry> playerTeam;
        public int maxRounds = 30;
        /// <summary>Campaign level whose area painting is the backdrop.</summary>
        public int backdropLevel;
        /// <summary>The boss battle: show damage instead of stars.</summary>
        public bool damageMode;
        /// <summary>Seed for the fight's rolls (null = random). The same seed replays the same fight (QuickBattle too).</summary>
        public int? seed;
        /// <summary>A finished match to watch again (Replays.Watch): both teams come from it, and nothing is won or counted.</summary>
        public MatchRecord replay;
        /// <summary>The player's team is the replay's right one (they were attacked).</summary>
        public bool replayMineRight;
        /// <summary>An event's fight the server has decided, played for the first time: the result's ribbon and line (else null).</summary>
        public string headline, resultLine;
        /// <summary>The scene to go back to after a replay.</summary>
        public string returnScene;
        public Action<Result> onDone;
    }

    public class Result
    {
        public bool won;
        public int stars;
        public long damage;
        public int survivors, teamSize;
        public int enemySurvivors;
        public int round = 1;
        public int maxRounds = 30;
        /// <summary>The fight ended in a draw or was stopped: neither side won.</summary>
        public bool neutral;
        /// <summary>Set by onDone when its lines come from a server answer: the result panel waits for it (a few seconds at most).</summary>
        public System.Threading.Tasks.Task pending;
        /// <summary>Lines for the result panel (rewards and so on), filled by onDone.</summary>
        public List<string> lines = new List<string>();
        /// <summary>Each hero on both sides, for battle reports in the mail.</summary>
        public List<ReportHero> mine = new List<ReportHero>(), theirs = new List<ReportHero>();
        /// <summary>The fight, to watch it again (Replays.Save).</summary>
        public MatchRecord record;
    }

    /// <summary>The battle to fight next; the battle scene takes it (and clears it).</summary>
    public static Request Pending;

    /// <summary>Set when a custom battle ends; the Town reopens the alliance screen and clears it.</summary>
    public static bool ReturnToAlliance;

    /// <summary>Set when an Arena fight or team edit ends; the Town reopens Events on the Arena tab.</summary>
    public static bool ReturnToArena;

    /// <summary>Stars for a fight: 1 for a win, +1 if at least half the team survived, +1 if everyone did.</summary>
    public static int Stars(bool won, int survivors, int teamSize)
    {
        if (!won) return 0;
        int s = 1;
        if (survivors * 2 >= teamSize) s++;
        if (survivors >= teamSize) s++;
        return s;
    }

    /// <summary>Turns a saved defence (or a generated bot team) into enemy units.</summary>
    public static List<Unit> FromDefence(IEnumerable<DefenceUnit> team)
    {
        var list = new List<Unit>();
        foreach (var d in team)
            list.Add(new Unit { hero = d.hero, cell = d.cell, level = d.level, rarity = d.rarity, skillLevel = d.skillLevel, skills = d.skills ?? new string[0] });
        return list;
    }
}
