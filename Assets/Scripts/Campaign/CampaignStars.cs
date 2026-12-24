using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Campaign stars: each level has three goals, and the best result ever is kept (goals add up over replays).
///   ★ Win            clear the level
///   ★ No hero falls  win with the whole team standing
///   ★ Quick win      win in <see cref="QuickRounds"/> rounds or fewer
/// Each area also has a chest that opens once all its stars are earned (10 levels x 3 = 30).
/// Levels cleared before stars existed count as one star (the win). Saved on the device.
/// </summary>
[Serializable]
public class CampaignStars
{
    public const int StarsPerLevel = 3;
    /// <summary>Rounds (not seconds: battles can run at 2x) a win must take at most for the third star.</summary>
    public const int QuickRounds = 15;
    /// <summary>The area chest: coins for area N (placeholder: 500 x area number).</summary>
    public static int ChestCoins(int area) => 500 * (area + 1);

    public static readonly string[] GoalNames = { "Win", "No hero falls", $"Win in {QuickRounds} rounds" };

    const string Key = "progress.stars";
    public List<int> levels = new List<int>();   // index: level index in the LevelDatabase; value: goal bits (1, 2, 4)
    public List<int> chests = new List<int>();   // areas whose chest was opened

    static CampaignStars current;
    public static CampaignStars Current => current ??= Load();
    public static event Action Changed;

    static async System.Threading.Tasks.Task OpenChestOnServer(int area)
    {
        var (reply, error) = await WorldServer.CampaignChestAsync(area);
        if (reply != null) SaveSync.ApplyFromServer(reply.wallet);
        else Debug.LogWarning($"Campaign chest {area}: the server said {error}");
    }

    static CampaignStars Load()
    {
        var json = PlayerPrefs.GetString(Key, "");
        return string.IsNullOrEmpty(json) ? new CampaignStars() : JsonUtility.FromJson<CampaignStars>(json) ?? new CampaignStars();
    }

    void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    /// <summary>The goal bits earned on a level (bit 0 win, 1 no hero falls, 2 quick win).</summary>
    public int Goals(int levelIndex)
    {
        int bits = levelIndex >= 0 && levelIndex < levels.Count ? levels[levelIndex] : 0;
        if (bits == 0 && levelIndex <= PlayerProgress.HighestCleared) bits = 1;   // cleared before stars existed
        return bits;
    }

    public bool Has(int levelIndex, int goal) => (Goals(levelIndex) & (1 << goal)) != 0;

    public int Stars(int levelIndex)
    {
        int b = Goals(levelIndex), n = 0;
        for (int i = 0; i < StarsPerLevel; i++) if ((b & (1 << i)) != 0) n++;
        return n;
    }

    public int AreaStars(int area)
    {
        int first = CampaignAreas.FirstLevel(area), n = 0;
        for (int k = 0; k < CampaignAreas.LevelCount(area); k++) n += Stars(first + k);
        return n;
    }

    public int AreaMaxStars(int area) => CampaignAreas.LevelCount(area) * StarsPerLevel;

    /// <summary>Records a battle's result; returns the goal bits this battle earned.</summary>
    public int Record(int levelIndex, bool won, bool noneFell, int rounds)
    {
        if (!won || levelIndex < 0) return 0;
        int bits = 1 | (noneFell ? 2 : 0) | (rounds <= QuickRounds ? 4 : 0);
        while (levels.Count <= levelIndex) levels.Add(0);
        int before = Goals(levelIndex);
        levels[levelIndex] = before | bits;
        if (levels[levelIndex] != before || before == 0)
        {
            Save();
            SaveSync.ScheduleProgressPush();
            SaveSync.FlushProgressPush();
        }
        return bits;
    }

    public bool ChestOpened(int area) => chests.Contains(area);
    public bool ChestReady(int area) => !ChestOpened(area) && AreaMaxStars(area) > 0 && AreaStars(area) >= AreaMaxStars(area);

    /// <summary>Opens a full area's chest; returns the coins given (0 if it isn't ready).</summary>
    public int OpenChest(int area)
    {
        if (!ChestReady(area)) return 0;
        chests.Add(area);
        int coins = ChestCoins(area);
        // shown at once; the server checks the stars and pays (its answer sets the wallet)
        SaveSync.Predict(() => { PlayerInventory.Current.AddCoins(coins); return true; });
        Save();
        if (SaveSync.ServerOwnsTown) _ = OpenChestOnServer(area);
        SaveSync.ScheduleProgressPush();
        SaveSync.FlushProgressPush();
        return coins;
    }

    /// <summary>Server-owned save: replace local stars from JSON.</summary>
    public static void ApplyServer(string json)
    {
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            current = JsonUtility.FromJson<CampaignStars>(json) ?? new CampaignStars();
            PlayerPrefs.SetString(Key, json);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
        catch (System.Exception e) { Debug.LogWarning("CampaignStars.ApplyServer: " + e.Message); }
    }

    /// <summary>Forgets stars and chests (debug full reset).</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        current = new CampaignStars();
        Changed?.Invoke();
    }
}
