using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>One fight in the Profile's Battles tab.</summary>
[Serializable]
public class BattleEntry
{
    public enum Mode { Campaign, Arena, PvP, World, Alliance }

    public string title;
    public long at;   // UTC ticks
    public MailReport report = new MailReport();

    public DateTime Time => new DateTime(at, DateTimeKind.Utc);
    public Mode Kind => report.mode switch
    {
        "Campaign" => Mode.Campaign,
        "Arena" => Mode.Arena,
        "World Map" => Mode.World,
        "Alliance" => Mode.Alliance,
        _ => Mode.PvP,   // Ranked, Unranked and their tournaments
    };
}

/// <summary>
/// The player's last fights of every mode, for the Profile's Battles tab. Fights with a mail report come from
/// PlayerMail.SendReport (deleting the mail keeps them here); campaign and alliance fights from LevelBattleController.
/// A file on this device, beside the replays it points to.
/// </summary>
public static class BattleHistory
{
    public const int Keep = 100;

    [Serializable] class Save { public List<BattleEntry> list = new List<BattleEntry>(); }

    static Save save;
    static string FilePath => Path.Combine(Application.persistentDataPath, "battles.json");

    /// <summary>Oldest first.</summary>
    public static IReadOnlyList<BattleEntry> All => (save ??= Load()).list;

    public static void Add(string title, MailReport report)
    {
        if (report == null) return;
        save ??= Load();
        save.list.Add(new BattleEntry { title = title, at = DateTime.UtcNow.Ticks, report = report });
        if (save.list.Count > Keep) save.list.RemoveRange(0, save.list.Count - Keep);
        try { File.WriteAllText(FilePath, JsonUtility.ToJson(save)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Debug.LogWarning("Battle history not saved: " + e.Message); }
    }

    static Save Load()
    {
        try { if (File.Exists(FilePath)) return JsonUtility.FromJson<Save>(File.ReadAllText(FilePath)) ?? new Save(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { Debug.LogWarning("Battle history not read: " + e.Message); }
        return new Save();
    }

    public static void ResetAll()
    {
        save = null;
        try { File.Delete(FilePath); }
        catch (IOException e) { Debug.LogWarning("Battle history not deleted: " + e.Message); }
    }
}
