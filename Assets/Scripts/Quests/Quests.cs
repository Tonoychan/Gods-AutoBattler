using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>Which quest list: Daily resets at local midnight, Weekly on Monday at local midnight; Story never resets
/// (one quest per campaign level, paid in coins instead of activity points).</summary>
public enum QuestTab { Daily, Weekly, Story }

/// <summary>Where a quest's Go button takes the player.</summary>
public enum QuestGo { Campaign, Summon, Heroes, CoinMine, Buildings, Academy, Alliance, Gurukul, Yagna, Tirtha, Skills, World, Arena, Home }   // Home: the Town itself (the idle chest)

/// <summary>One quest: count <see cref="kind"/> events up to <see cref="goal"/>, then claim for activity points.</summary>
public class QuestDef
{
    public string id, text, kind;
    public int goal, points;
    public QuestGo go;
    public Color color;
    /// <summary>Optional Resources path for row icon (server blueprint). Empty = use kind icon on QuestsView.</summary>
    public string iconImage;
    /// <summary>Story quests: the campaign level index to clear (-1 for the others).</summary>
    public int level = -1;
}

/// <summary>
/// The Daily and Weekly quest lists, the activity chests and their rewards (placeholder numbers, tune here).
/// Game code reports what the player did with <see cref="Report"/>; PlayerQuests keeps the progress.
/// </summary>
public static class Quests
{
    // what the game reports (Quests.Report(kind, n))
    public const string Win = "win", Battle = "battle", Summon = "summon", HeroLevel = "heroLevel", Mine = "mine",
                        Upgrade = "upgrade", Research = "research", Help = "help", Spend = "spend",
                        Train = "train", Bless = "bless", Pilgrim = "pilgrim",
                        Idle = "idle", Arena = "arena", Map = "map";   // counted by the server only (RetentionPlan step 7)

    static Color C(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.grey;

    // each list's points add up to 100, the last chest
    public static readonly QuestDef[] Daily =
    {
        new QuestDef { id = "d_win", text = "Win 3 campaign battles", kind = Win, goal = 3, points = 20, go = QuestGo.Campaign, color = C("C0504A") },
        new QuestDef { id = "d_summon", text = "Summon 2 times", kind = Summon, goal = 2, points = 15, go = QuestGo.Summon, color = C("7A4FC8") },
        new QuestDef { id = "d_level", text = "Level up any hero", kind = HeroLevel, goal = 1, points = 10, go = QuestGo.Campaign, color = C("3D9A5A") },
        new QuestDef { id = "d_mine", text = "Collect from a producer", kind = Mine, goal = 1, points = 10, go = QuestGo.CoinMine, color = C("C9A020") },
        new QuestDef { id = "d_upgrade", text = "Start a building upgrade", kind = Upgrade, goal = 1, points = 15, go = QuestGo.Buildings, color = C("B07A3A") },
        new QuestDef { id = "d_battle", text = "Fight 5 battles", kind = Battle, goal = 5, points = 10, go = QuestGo.Campaign, color = C("3F6FB0") },
        new QuestDef { id = "d_help", text = "Help an alliance member", kind = Help, goal = 1, points = 10, go = QuestGo.Alliance, color = C("D0505F") },
        new QuestDef { id = "d_spend", text = "Spend 2,000 coins", kind = Spend, goal = 2000, points = 10, go = QuestGo.Summon, color = C("3F8A5A") },
    };

    public static readonly QuestDef[] Weekly =
    {
        new QuestDef { id = "w_win", text = "Win 20 campaign battles", kind = Win, goal = 20, points = 15, go = QuestGo.Campaign, color = C("C0504A") },
        new QuestDef { id = "w_summon", text = "Summon 15 times", kind = Summon, goal = 15, points = 10, go = QuestGo.Summon, color = C("7A4FC8") },
        new QuestDef { id = "w_level", text = "Level up heroes 10 times", kind = HeroLevel, goal = 10, points = 10, go = QuestGo.Campaign, color = C("3D9A5A") },
        new QuestDef { id = "w_mine", text = "Collect from producers 10 times", kind = Mine, goal = 10, points = 5, go = QuestGo.CoinMine, color = C("C9A020") },
        new QuestDef { id = "w_upgrade", text = "Start 3 building upgrades", kind = Upgrade, goal = 3, points = 15, go = QuestGo.Buildings, color = C("B07A3A") },
        new QuestDef { id = "w_research", text = "Start 2 research projects", kind = Research, goal = 2, points = 10, go = QuestGo.Academy, color = C("3F6FB0") },
        new QuestDef { id = "w_help", text = "Help alliance members 10 times", kind = Help, goal = 10, points = 10, go = QuestGo.Alliance, color = C("D0505F") },
        new QuestDef { id = "w_spend", text = "Spend 20,000 coins", kind = Spend, goal = 20000, points = 5, go = QuestGo.Summon, color = C("3F8A5A") },
        // the new Town buildings (Gurukul from Town Hall III, Yagna Altar and Tirtha Hall from V)
        new QuestDef { id = "w_train", text = "Train heroes at the Gurukul 3 times", kind = Train, goal = 3, points = 10, go = QuestGo.Gurukul, color = C("8A5AC0") },
        new QuestDef { id = "w_bless", text = "Offer for a blessing at the Yagna Altar", kind = Bless, goal = 1, points = 5, go = QuestGo.Yagna, color = C("D0702A") },
        new QuestDef { id = "w_pilgrim", text = "Send 3 pilgrimages", kind = Pilgrim, goal = 3, points = 5, go = QuestGo.Tirtha, color = C("2A8A8A") },
    };

    static QuestDef[] serverDaily;
    static QuestDef[] serverWeekly;
    static bool serverDailyWeekly;

    /// <summary>Overlay daily/weekly lists from server blueprint (Story stays client-generated).</summary>
    public static void ApplyServerQuests(ServerQuestCatalogEntry[] catalog, string[] dailyIds, string[] weeklyIds)
    {
        serverDailyWeekly = false;
        serverDaily = null;
        serverWeekly = null;
        if (catalog == null || catalog.Length == 0 || dailyIds == null || dailyIds.Length == 0 || weeklyIds == null || weeklyIds.Length == 0)
            return;

        var map = new Dictionary<string, ServerQuestCatalogEntry>(StringComparer.Ordinal);
        for (int i = 0; i < catalog.Length; i++)
        {
            var e = catalog[i];
            if (e != null && !string.IsNullOrEmpty(e.id))
                map[e.id] = e;
        }

        QuestDef[] Build(string[] ids)
        {
            var list = new List<QuestDef>(ids.Length);
            for (int i = 0; i < ids.Length; i++)
            {
                if (string.IsNullOrEmpty(ids[i]) || !map.TryGetValue(ids[i], out var e))
                    continue;
                list.Add(ToQuestDef(e));
            }
            return list.Count > 0 ? list.ToArray() : null;
        }

        serverDaily = Build(dailyIds);
        serverWeekly = Build(weeklyIds);
        serverDailyWeekly = serverDaily != null && serverWeekly != null;
    }

    public static void ClearServerQuests()
    {
        serverDailyWeekly = false;
        serverDaily = null;
        serverWeekly = null;
        serverDailyChests = null;
        serverWeeklyChests = null;
    }

    static QuestDef ToQuestDef(ServerQuestCatalogEntry e)
    {
        var go = QuestGo.Campaign;
        if (!string.IsNullOrEmpty(e.go))
            Enum.TryParse(e.go, true, out go);
        return new QuestDef
        {
            id = e.id,
            text = e.name,
            kind = e.kind,
            goal = Mathf.Max(1, e.goal),
            points = Mathf.Max(1, e.points),
            go = go,
            color = C(string.IsNullOrEmpty(e.colorHex) ? "808080" : e.colorHex),
            iconImage = e.iconImage ?? "",
            level = -1,
        };
    }

    public static QuestDef[] List(QuestTab tab)
    {
        if (tab == QuestTab.Daily)
            return serverDailyWeekly && serverDaily != null ? serverDaily : Daily;
        if (tab == QuestTab.Weekly)
            return serverDailyWeekly && serverWeekly != null ? serverWeekly : Weekly;
        return Story;
    }

    public const string Clear = "clear";
    static QuestDef[] story;

    /// <summary>One Story quest per campaign level ("Clear Level 1-1"); points = the coins it pays.</summary>
    public static QuestDef[] Story
    {
        get
        {
            var db = LevelDatabase.Instance;
            int n = db != null ? db.Count : 0;
            if (story != null && story.Length == n) return story;
            story = new QuestDef[n];
            for (int i = 0; i < n; i++)
            {
                var lv = db.Get(i);
                story[i] = new QuestDef
                {
                    id = "s_" + (lv != null ? lv.Id : i.ToString()), text = $"Clear Level {(lv != null ? lv.Id : (i + 1).ToString())}",
                    kind = Clear, goal = 1, points = StoryCoins(i), go = QuestGo.Campaign, color = C("C0504A"), level = i,
                };
            }
            return story;
        }
    }

    /// <summary>Coins for clearing campaign level i (placeholder: grows with the level).</summary>
    public static int StoryCoins(int level) => 200 + 50 * level;

    /// <summary>Built-in chest thresholds (Daily) — editor layout preview; runtime uses server blueprint when loaded.</summary>
    public static readonly int[] ChestPoints = { 20, 40, 60, 80, 100 };

    static readonly int[] BuiltinDailyCoins = { 500, 1000, 1500, 2000, 3000 };
    static readonly int[] BuiltinDailyHero = { 0, 0, 2, 0, 5 };
    static readonly int[] BuiltinDailySkill = { 0, 0, 0, 2, 0 };
    static readonly int[] BuiltinWeeklyCoins = { 2000, 3000, 4000, 5000, 8000 };
    static readonly int[] BuiltinWeeklyHero = { 0, 0, 5, 0, 10 };
    static readonly int[] BuiltinWeeklySkill = { 0, 3, 0, 5, 0 };

    static ServerQuestChestEntry[] serverDailyChests;
    static ServerQuestChestEntry[] serverWeeklyChests;

    public static void ApplyServerChests(ServerQuestChestEntry[] daily, ServerQuestChestEntry[] weekly)
    {
        serverDailyChests = daily != null && daily.Length > 0 ? daily : null;
        serverWeeklyChests = weekly != null && weekly.Length > 0 ? weekly : null;
    }

    static ServerQuestChestEntry[] ChestConfig(QuestTab tab)
    {
        if (tab == QuestTab.Daily && serverDailyChests != null) return serverDailyChests;
        if (tab == QuestTab.Weekly && serverWeeklyChests != null) return serverWeeklyChests;
        return null;
    }

    public static int ChestCount(QuestTab tab)
    {
        if (tab == QuestTab.Story) return 0;
        var cfg = ChestConfig(tab);
        if (cfg != null) return cfg.Length;
        return ChestPoints.Length;
    }

    public static int ChestThreshold(QuestTab tab, int index)
    {
        var cfg = ChestConfig(tab);
        if (cfg != null && index >= 0 && index < cfg.Length)
            return Mathf.Max(1, cfg[index].pointsRequired);
        if (tab == QuestTab.Weekly && index >= 0 && index < ChestPoints.Length)
            return ChestPoints[index];
        if (tab == QuestTab.Daily && index >= 0 && index < ChestPoints.Length)
            return ChestPoints[index];
        return 100;
    }

    public static int MaxPoints(QuestTab tab)
    {
        int n = ChestCount(tab);
        return n > 0 ? ChestThreshold(tab, n - 1) : 100;
    }

    public static string[] ChestRewardIds(QuestTab tab, int index)
    {
        var cfg = ChestConfig(tab);
        if (cfg != null && index >= 0 && index < cfg.Length && cfg[index].rewardIds != null && cfg[index].rewardIds.Length > 0)
            return cfg[index].rewardIds;
        return null;
    }

    public static string ChestSpriteName(QuestTab tab, int index)
    {
        var cfg = ChestConfig(tab);
        if (cfg != null && index >= 0 && index < cfg.Length)
            return cfg[index].chestSprite ?? "";
        return "";
    }

    /// <summary>Offline / legacy chest loot when no reward catalog is loaded.</summary>
    public static (int coins, int heroShards, int skillShards) LegacyChestContents(QuestTab tab, int i)
    {
        if (tab == QuestTab.Weekly && i >= 0 && i < BuiltinWeeklyCoins.Length)
            return (BuiltinWeeklyCoins[i], BuiltinWeeklyHero[i], BuiltinWeeklySkill[i]);
        if (i >= 0 && i < BuiltinDailyCoins.Length)
            return (BuiltinDailyCoins[i], BuiltinDailyHero[i], BuiltinDailySkill[i]);
        return (0, 0, 0);
    }

    /// <summary>The game tells the quests what the player just did (n = how many / how much).</summary>
    public static void Report(string kind, int n = 1)
    {
        if (n <= 0) return;
        try { PlayerQuests.Current.Add(kind, n); }
        catch (Exception e) { Debug.LogException(e); }   // never break the action that reported it
    }

    /// <summary>When the tab next resets (local time).</summary>
    public static DateTime NextReset(QuestTab tab, DateTime now)
    {
        var tomorrow = now.Date.AddDays(1);
        if (tab == QuestTab.Daily) return tomorrow;
        int days = ((int)DayOfWeek.Monday - (int)now.DayOfWeek + 7) % 7;
        return now.Date.AddDays(days == 0 ? 7 : days);
    }
}

/// <summary>Progress for one tab's current period.</summary>
[Serializable]
public class QuestTabSave
{
    public long resetsAt;                       // DateTime ticks: progress is wiped when this passes
    public List<ItemCount> progress = new List<ItemCount>();
    public List<string> claimed = new List<string>();
    public List<int> chests = new List<int>();  // opened chest indexes
}

/// <summary>The player's quest progress, saved on the device (PlayerPrefs "player.quests").</summary>
[Serializable]
public class PlayerQuests
{
    const string Key = "player.quests";

    public QuestTabSave daily = new QuestTabSave(), weekly = new QuestTabSave();
    /// <summary>Story quests never reset: only their claimed ids are used.</summary>
    public QuestTabSave story = new QuestTabSave();

    public static event Action Changed;
    static PlayerQuests current;
    public static PlayerQuests Current => current ??= Load();

    /// <summary>Refresh quest UI after server blueprint reload (lists may have changed).</summary>
    public static void NotifyBlueprintReloaded() => Changed?.Invoke();

    /// <summary>The debug menu moved the game's date. Back: the tabs' ends are too far ahead, so they start over.</summary>
    public static void ClockMoved(bool back)
    {
        if (back) Current.daily.resetsAt = Current.weekly.resetsAt = 0;
        Changed?.Invoke();
        RefreshFromServer();
    }

    /// <summary>Signed in, the server counts and pays (Docs/ServerRewards.md step 4); this keeps its last answer.</summary>
    static bool ServerMode => Account.SignedIn;
    static bool refreshing, refreshAgain;

    /// <summary>Asks the server for the quests now (after the queued changes it must count have gone).</summary>
    public static async void RefreshFromServer()
    {
        if (!ServerMode) return;
        if (refreshing) { refreshAgain = true; return; }
        refreshing = true;
        try
        {
            do
            {
                refreshAgain = false;
                await SaveSync.DrainAsync();
                TakeServer((await WorldServer.QuestStateAsync())?.state);
            } while (refreshAgain);
        }
        catch (Exception e) { Debug.LogWarning("Quests refresh: " + e.Message); }
        finally { refreshing = false; }
    }

    static void TakeServer(PlayerQuests s)
    {
        if (s?.daily == null || s.daily.resetsAt == 0) return;   // JsonUtility makes an empty one when the reply had none
        s.weekly ??= new QuestTabSave();
        s.story ??= new QuestTabSave();
        current = s;
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(s));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    QuestTabSave Tab(QuestTab tab)
    {
        if (tab == QuestTab.Story) return story;
        var t = tab == QuestTab.Daily ? daily : weekly;
        var now = GameClock.Now;
        if (t.resetsAt == 0 || now.Ticks >= t.resetsAt)
        {
            t.progress.Clear();
            t.claimed.Clear();
            t.chests.Clear();
            t.resetsAt = Quests.NextReset(tab, now).Ticks;
            RefreshFromServer();
        }
        return t;
    }

    // ================================================================ queries

    public DateTime ResetsAt(QuestTab tab) => new DateTime(Tab(tab).resetsAt);
    public int Progress(QuestTab tab, QuestDef q) =>
        q.kind == Quests.Clear ? (PlayerProgress.HighestCleared >= q.level ? 1 : 0)
        : Mathf.Min(q.goal, Tab(tab).progress.FirstOrDefault(p => p.id == q.kind)?.count ?? 0);
    public bool Claimed(QuestTab tab, QuestDef q) => Tab(tab).claimed.Contains(q.id);
    public bool CanClaim(QuestTab tab, QuestDef q) => !Claimed(tab, q) && Progress(tab, q) >= q.goal;
    public int Points(QuestTab tab) => Quests.List(tab).Where(q => Claimed(tab, q)).Sum(q => q.points);
    public bool ChestOpened(QuestTab tab, int i) => Tab(tab).chests.Contains(i);
    public bool ChestReady(QuestTab tab, int i) =>
        tab != QuestTab.Story && i >= 0 && i < Quests.ChestCount(tab) && !ChestOpened(tab, i) &&
        Points(tab) >= Quests.ChestThreshold(tab, i);

    /// <summary>The Story quests shown: every one not yet claimed, far-off levels included.</summary>
    public List<QuestDef> StoryShown() => Quests.Story.Where(q => !Claimed(QuestTab.Story, q)).ToList();

    /// <summary>Quests to claim plus chests to open in a tab (the badges).</summary>
    public int ReadyCount(QuestTab tab) =>
        Quests.List(tab).Count(q => CanClaim(tab, q)) + Enumerable.Range(0, Quests.ChestCount(tab)).Count(i => ChestReady(tab, i));

    public int ReadyCount() => ReadyCount(QuestTab.Daily) + ReadyCount(QuestTab.Weekly) + ReadyCount(QuestTab.Story);

    // ================================================================ changes

    /// <summary>Counts an event for both tabs (each counts by kind, so one battle counts for every "win" quest).</summary>
    public void Add(string kind, int n)
    {
        if (ServerMode) { RefreshFromServer(); return; }   // the server counted it itself
        foreach (var tab in new[] { QuestTab.Daily, QuestTab.Weekly })
        {
            var t = Tab(tab);
            var e = t.progress.FirstOrDefault(p => p.id == kind);
            if (e == null) t.progress.Add(e = new ItemCount { id = kind });
            e.count = (int)Mathf.Min(int.MaxValue / 2, (long)e.count + n);
        }
        Save();
    }

    /// <summary>Claims a finished quest: its activity points (Story: its coins). False if it isn't finished or was claimed.</summary>
    public bool Claim(QuestTab tab, QuestDef q)
    {
        if (!CanClaim(tab, q)) return false;
        Tab(tab).claimed.Add(q.id);
        Tracking.Event("unlock_achievement", ("achievement_id", $"{tab.ToString().ToLowerInvariant()}:{q.id}"));
        if (ServerMode) { Changed?.Invoke(); claiming.RemoveAll(t => t.IsCompleted); claiming.Add(ClaimServerAsync(tab, q.id)); return true; }   // shown now; the server's answer is the truth
        if (tab == QuestTab.Story) PlayerInventory.Current.AddCoins(q.points);
        Save();
        return true;
    }

    // quest claims still on their way: a chest opened meanwhile must wait for them, or the server hasn't counted their points yet
    static readonly List<System.Threading.Tasks.Task> claiming = new List<System.Threading.Tasks.Task>();

    /// <summary>The server pays the claim (story coins; daily / weekly points, which Divine Path counts there).</summary>
    static async System.Threading.Tasks.Task ClaimServerAsync(QuestTab tab, string id)
    {
        await SaveSync.DrainAsync();   // the reply replaces the inventory: it must already include earlier changes
        var (reply, error) = await WorldServer.QuestCallAsync("/quests/claim", tab, id, 0);
        if (error == null && reply?.claim?.wallet != null) SaveSync.ApplyGachaSummon(reply.claim);
        if (error != null) Debug.LogWarning($"Quest {id} not claimed: {error}");
        if (reply?.state != null) TakeServer(reply.state); else RefreshFromServer();
    }

    /// <summary>Opens a chest the points have reached and gives its contents: signed in, the server pays it. Null if it can't be opened.</summary>
    public async System.Threading.Tasks.Task<List<RewardItem>> OpenChestAsync(QuestTab tab, int i)
    {
        if (!ChestReady(tab, i)) return null;
        if (!ServerMode) return OpenChest(tab, i);
        var waiting = claiming.ToArray();
        claiming.Clear();
        await System.Threading.Tasks.Task.WhenAll(waiting);
        await SaveSync.DrainAsync();
        var (reply, error) = await WorldServer.QuestCallAsync("/quests/chest", tab, null, i);
        if (reply?.state != null) TakeServer(reply.state);
        if (error != null || reply?.claim?.wallet == null) { Debug.LogWarning($"Chest {i} not opened: {error}"); return null; }
        SaveSync.ApplyGachaSummon(reply.claim);
        return WorldServer.ToRewardItems(reply.claim.results);
    }

    List<RewardItem> OpenChest(QuestTab tab, int i)
    {
        if (!ChestReady(tab, i)) return null;
        Tab(tab).chests.Add(i);
        var rewardIds = Quests.ChestRewardIds(tab, i);
        if (rewardIds != null && BlueprintRewards.HasCatalog)
        {
            var granted = BlueprintRewards.Grant(rewardIds);
            Save();
            return granted;
        }

        var (coins, heroShards, skillShards) = Quests.LegacyChestContents(tab, i);
        var inv = PlayerInventory.Current;
        var cat = GameCatalog.Instance;
        var got = new List<RewardItem>();
        if (coins > 0) { inv.AddCoins(coins); got.Add(RewardItem.Coins(coins)); }
        if (heroShards > 0)
        {
            var h = cat.heroes.Where(x => x != null).OrderBy(_ => Random.value).First();
            inv.AddHeroShards(h.name, heroShards);
            got.Add(RewardItem.HeroShards(h, heroShards));
        }
        if (skillShards > 0)
        {
            var s = cat.equipSkills.Where(x => x != null).OrderBy(_ => Random.value).First();
            inv.AddSkillShards(s.name, skillShards);
            got.Add(RewardItem.SkillShards(s, skillShards));
        }
        Save();
        return got;
    }

    // ================================================================ save

    static PlayerQuests Load()
    {
        var json = PlayerPrefs.GetString(Key, "");
        PlayerQuests q = null;
        if (!string.IsNullOrEmpty(json))
        {
            try { q = JsonUtility.FromJson<PlayerQuests>(json); }
            catch (Exception e) { Debug.LogWarning($"Quest save unreadable, starting fresh: {e.Message}"); }
        }
        q ??= new PlayerQuests();
        q.daily ??= new QuestTabSave();
        q.weekly ??= new QuestTabSave();
        q.story ??= new QuestTabSave();
        return q;
    }

    void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        Changed?.Invoke();
        SaveSync.ScheduleProgressPush();
        SaveSync.FlushProgressPush();
    }

    /// <summary>Forgets all quest progress (debug).</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        current = new PlayerQuests();
        Changed?.Invoke();
    }
}
