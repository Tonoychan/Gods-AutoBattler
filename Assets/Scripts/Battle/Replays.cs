using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Watching a finished fight again. A report keeps an id (MailReport.replay, RallySquad.replay): "d..." is a fight this
/// device ran (a file here), anything else one the world server keeps. <see cref="Watch(string)"/> loads it, makes sure it
/// still ends the same way (the rules or a skill may have changed since), and plays it in the Battle scene.
/// </summary>
public static class Replays
{
    /// <summary>The last fight watched on this device (not a replay), e.g. for "watch again" on its result.</summary>
    public static MatchRecord Last;

    const int Keep = 100;   // the mail holds 50 reports
    static string Dir => Path.Combine(Application.persistentDataPath, "replays");

    /// <summary>Keeps a fight on this device; returns its id ("" if it couldn't).</summary>
    public static string Save(MatchRecord r)
    {
        if (r == null || r.left.Count == 0 || r.right.Count == 0) return "";
        try
        {
            Directory.CreateDirectory(Dir);
            string id = "d" + Guid.NewGuid().ToString("N");
            File.WriteAllText(PathOf(id), JsonUtility.ToJson(r));
            foreach (var old in new DirectoryInfo(Dir).GetFiles("d*.json").OrderByDescending(f => f.LastWriteTimeUtc).Skip(Keep)) old.Delete();
            return id;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Debug.LogWarning("Replay not kept: " + e.Message); return ""; }
    }

    static string PathOf(string id) => Path.Combine(Dir, id + ".json");
    static bool ValidId(string id) => !string.IsNullOrEmpty(id) && id.All(char.IsLetterOrDigit);

    /// <summary>A kept fight, or null when it is gone or the server can't be reached.</summary>
    public static async Task<MatchRecord> Load(string id)
    {
        if (!ValidId(id)) return null;
        try
        {
            string json = id[0] == 'd' ? (File.Exists(PathOf(id)) ? File.ReadAllText(PathOf(id)) : null) : await WorldServer.GetReplayAsync(id);
            return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<MatchRecord>(json);
        }
        catch (Exception e) when (e is IOException or ArgumentException) { Debug.LogWarning("Replay not read: " + e.Message); return null; }
    }

    /// <summary>Fights it at once, unseen: null when it ends as recorded, else what is different.</summary>
    public static string Check(MatchRecord r)
    {
        var got = QuickBattle.Run(r).record;
        if (r.SameEnding(got)) return null;
        string Show(MatchRecord m) => m == null ? "no fight" : $"{m.outcome} in {m.rounds}, HP {string.Join("/", m.leftHp)} vs {string.Join("/", m.rightHp)}";
        return $"recorded {Show(r)}; now {Show(got)}";
    }

    /// <summary>Loads and plays a kept fight. Returns why it can't be watched, or null when the Battle scene is loading.</summary>
    public static async Task<string> Watch(string id, bool mineRight = false)
    {
        var r = await Load(id);
        return r == null ? "This replay isn't available any more" : Watch(r, mineRight);
    }

    /// <summary>Plays a fight in the Battle scene, then comes back to the scene now open.</summary>
    /// <param name="mineRight">The player's team is the right one.</param>
    /// <param name="headline">An event's fresh fight: the words on the result's ribbon, and the line under it.</param>
    public static string Watch(MatchRecord r, bool mineRight = false, string headline = null, string resultLine = null)
    {
        if (r == null || r.left.Count == 0 || r.right.Count == 0) return "This replay isn't available any more";
        var differs = Check(r);
        if (differs != null)
        {
            Debug.LogWarning($"Replay '{r.title}' not shown: {differs}");
            return "This fight can't be replayed: the battle rules changed since";
        }
        CustomBattle.Pending = new CustomBattle.Request
        {
            kind = "replay", title = r.title, enemyName = r.rightName, maxRounds = r.maxRounds, backdropLevel = r.backdrop, seed = r.seed,
            replay = r, replayMineRight = mineRight, headline = headline, resultLine = resultLine, returnScene = SceneManager.GetActiveScene().name,
        };
        SceneTransition.Load(GameScenes.Battle);
        return null;
    }

    public static void ResetAll()
    {
        try { if (Directory.Exists(Dir)) foreach (var f in Directory.GetFiles(Dir, "d*.json")) File.Delete(f); }
        catch (IOException e) { Debug.LogWarning("Replays not deleted: " + e.Message); }
    }
}
