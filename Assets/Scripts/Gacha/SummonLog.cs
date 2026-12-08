using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One reward inside a logged summon.</summary>
[Serializable]
public class SummonLogItem
{
    public GachaRewardKind kind;
    public string id;           // hero / skill asset name
    public int amount;          // shards given (or 1 for a new whole hero / skill)
    public bool isNew, duplicate;
}

/// <summary>One summon (x1 or x10) and everything it gave.</summary>
[Serializable]
public class SummonLogEntry
{
    public long time;           // DateTime ticks, local time
    public string banner;
    public int pulls, cost;
    public List<SummonLogItem> items = new List<SummonLogItem>();

    public DateTime When => new DateTime(time);
}

/// <summary>
/// The record of every summon the player made and what it gave, saved on the device (oldest first).
/// Shown by the summon screen's Log button; wiped together with the collection by the debug reset.
/// </summary>
[Serializable]
public class SummonLog
{
    const string Key = "player.summonlog";

    public List<SummonLogEntry> entries = new List<SummonLogEntry>();

    static SummonLog current;
    public static SummonLog Current => current ??= Load();

    public void Add(GachaBanner banner, int pulls, int cost, List<GachaReward> results)
    {
        var e = new SummonLogEntry
        {
            time = DateTime.Now.Ticks,
            banner = banner != null ? banner.displayName : "",
            pulls = pulls,
            cost = cost,
        };
        foreach (var r in results)
            e.items.Add(new SummonLogItem
            {
                kind = r.kind,
                id = r.hero != null ? r.hero.name : r.skill != null ? r.skill.name : "",
                amount = r.amount,
                isNew = r.isNew,
                duplicate = r.duplicate,
            });
        entries.Add(e);
        Save();
    }

    public void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
    }

    static SummonLog Load()
    {
        var json = PlayerPrefs.GetString(Key, "");
        SummonLog log = null;
        if (!string.IsNullOrEmpty(json))
        {
            try { log = JsonUtility.FromJson<SummonLog>(json); }
            catch (Exception e) { Debug.LogWarning("SummonLog: could not read the saved log: " + e.Message); }
        }
        log ??= new SummonLog();
        log.entries ??= new List<SummonLogEntry>();
        return log;
    }

    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
        current = new SummonLog();
    }
}
