using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// How many fights each of the player's heroes has been in (for "Most used heroes" on the Player card), and the
/// player's record against each opponent ("You vs ..."). Saved apart from PlayerHeroes because the server sync
/// rewrites hero entries.
/// </summary>
public static class HeroFights
{
    const string Key = "hero.fights", RecordKey = "opponent.records";

    [Serializable] class Save { public List<KeyCount> list = new List<KeyCount>(); }

    [Serializable]
    public class Record
    {
        public string id;
        public int wins, losses;
        public long last;
        public bool lastWon;
    }

    [Serializable] class Records { public List<Record> list = new List<Record>(); }

    static Save counts;
    static Records records;

    static Save Counts => counts ??= JsonUtility.FromJson<Save>(PlayerPrefs.GetString(Key, "{}")) ?? new Save();
    static Records AllRecords => records ??= JsonUtility.FromJson<Records>(PlayerPrefs.GetString(RecordKey, "{}")) ?? new Records();

    /// <summary>One fight for each hero named (summons and empty slots are skipped by the callers).</summary>
    public static void Count(IEnumerable<string> heroes)
    {
        bool any = false;
        foreach (var h in heroes.Where(h => !string.IsNullOrEmpty(h)).Distinct())
        {
            var e = Counts.list.FirstOrDefault(k => k.key == h);
            if (e == null) Counts.list.Add(e = new KeyCount { key = h });
            e.n++;
            any = true;
        }
        if (!any) return;
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(Counts));
    }

    public static int Fights(string hero) => (int)(Counts.list.FirstOrDefault(k => k.key == hero)?.n ?? 0);

    /// <summary>The player's most used heroes, most fights first.</summary>
    public static List<(string hero, int fights)> Top(int n) =>
        Counts.list.Where(k => k.n > 0).OrderByDescending(k => k.n).Take(n).Select(k => (k.key, (int)k.n)).ToList();

    /// <summary>A fight against (or a defence from) the opponent with this castle id.</summary>
    public static void RecordFight(string opponentId, bool won)
    {
        if (string.IsNullOrEmpty(opponentId)) return;
        var r = AllRecords.list.FirstOrDefault(x => x.id == opponentId);
        if (r == null) AllRecords.list.Add(r = new Record { id = opponentId });
        if (won) r.wins++; else r.losses++;
        r.last = DateTime.UtcNow.Ticks;
        r.lastWon = won;
        PlayerPrefs.SetString(RecordKey, JsonUtility.ToJson(AllRecords));
    }

    /// <summary>The record against this opponent, or null if you never fought.</summary>
    public static Record RecordOf(string opponentId) => AllRecords.list.FirstOrDefault(x => x.id == opponentId);

    /// <summary>Debug reset (and tests).</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.DeleteKey(RecordKey);
        counts = null;
        records = null;
    }
}
