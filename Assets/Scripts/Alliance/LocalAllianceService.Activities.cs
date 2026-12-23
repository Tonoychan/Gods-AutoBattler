using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>Weekly alliance quests, the expedition, alliance research and gift chests.</summary>
public partial class LocalAllianceService
{
    partial class State
    {
        public string questClaimWeek = "";
        public List<int> questClaimed = new List<int>();
        public string expeditionDay = "";
        public List<AllianceGift> gifts = new List<AllianceGift>();
    }

    // ================================================================ quests

    partial void Upkeep4(ref bool changed)
    {
        var a = s.mine;
        if (a.questWeek == Week) return;
        a.questWeek = Week;
        a.expeditionStage = 1;
        a.expeditionWins = 0;
        int n = Mathf.Max(4, a.members.Count);      // goals grow with the alliance
        a.quests = new List<AllianceQuest>
        {
            new AllianceQuest { kind = "helps", goal = n * 6 },
            a.level >= Alliance.BossLevel ? new AllianceQuest { kind = "boss", goal = n * 2500 } : new AllianceQuest { kind = "donations", goal = n * 3 },
            new AllianceQuest { kind = "wins", goal = n * 6 },
            new AllianceQuest { kind = "checkins", goal = n * 4 },
        };
        changed = true;
    }

    public static string QuestText(AllianceQuest q) => q.kind switch
    {
        "helps" => $"Give {q.goal:N0} helps",
        "boss" => $"Deal {q.goal:N0} boss damage",
        "wins" => $"Win {q.goal:N0} campaign battles",
        "donations" => $"Donate {q.goal:N0} shards",
        "checkins" => $"Check in {q.goal:N0} times",
        _ => q.kind,
    };

    partial void QuestProgress(string kind, int amount)
    {
        if (!s.inAlliance || amount <= 0) return;
        foreach (var q in s.mine.quests)
            if (q.kind == kind) q.progress = (int)Math.Min(q.goal, (long)q.progress + amount);
    }

    public virtual void ReportCampaignWin()
    {
        if (!s.inAlliance) return;
        QuestProgress("wins", 1);
        Save(false);
    }

    public bool QuestClaimed(int index) => s.questClaimWeek == Week && s.questClaimed.Contains(index);

    public virtual string ClaimQuest(int index)
    {
        if (!s.inAlliance) return "You are not in an alliance";
        var qs = s.mine.quests;
        if (index < 0 || index >= qs.Count) return "No such quest";
        if (qs[index].progress < qs[index].goal) return "Not finished yet";
        if (s.questClaimWeek != Week) { s.questClaimWeek = Week; s.questClaimed.Clear(); }
        if (s.questClaimed.Contains(index)) return "Already claimed";
        s.questClaimed.Add(index);
        s.coins += Alliance.QuestCoins;
        var me = s.mine.Member(PlayerMemberId);
        if (me != null) me.weeklyPoints += Alliance.QuestPoints;
        Save();
        return null;
    }

    // ================================================================ expedition

    public bool ExpeditionFoughtToday => s.expeditionDay == Today;

    /// <summary>The enemy team at a stage: five villains, stronger each stage (the same for everyone).</summary>
    public static List<CustomBattle.Unit> ExpeditionTeam(int stage)
    {
        var villains = BeastTypes.Villains($"expedition:{stage}", 5);
        var cells = new[] { new Vector2Int(0, 0), new Vector2Int(0, 2), new Vector2Int(1, 1), new Vector2Int(1, 3), new Vector2Int(2, 2) };
        var list = new List<CustomBattle.Unit>();
        for (int i = 0; i < 5; i++)
        {
            list.Add(new CustomBattle.Unit { hero = villains[i], cell = cells[i], level = 1 + (stage - 1) * 5, rarity = Mathf.Min(5, (stage - 1) / 2), skillLevel = Mathf.Min(11, stage) });
        }
        return list;
    }

    public virtual string StartExpedition()
    {
        if (!s.inAlliance) return "You are not in an alliance";
        var a = s.mine;
        if (a.level < Alliance.ExpeditionLevel) return $"The expedition opens at alliance level {Alliance.ExpeditionLevel}";
        if (a.expeditionStage > Alliance.ExpeditionStages) return "The expedition is complete for this week";
        if (ExpeditionFoughtToday) return "You already fought today";
        if (PlayerLineup.Load().entries.Count == 0) return "Set up your Lineup first";
        s.expeditionDay = Today;
        Save();
        int stage = a.expeditionStage;
        CustomBattle.Pending = ExpeditionRequest(stage, res =>
            {
                if (!s.inAlliance) return;
                int coins = res.won ? 60 : 20;
                s.coins += coins;
                res.lines.Add($"+{coins} alliance coins");
                if (res.won) res.lines.Add(ExpeditionWin(PlayerMemberId)
                    ? $"<color=#8dff9a>Stage {stage} cleared! Everyone gets a gift chest.</color>"
                    : $"Stage {stage}: {s.mine.expeditionWins} / {Alliance.ExpeditionWinsPerStage} wins");
                else res.lines.Add("No win this time. Try again tomorrow.");
                Save();
            });
        return null;
    }

    protected static CustomBattle.Request ExpeditionRequest(int stage, Action<CustomBattle.Result> onDone) => new CustomBattle.Request
    {
        kind = "expedition", title = $"Expedition · Stage {stage}", enemyName = $"Stage {stage}",
        enemies = ExpeditionTeam(stage), maxRounds = 30, backdropLevel = Mathf.Min(99, (stage - 1) * 10 + 4), onDone = onDone,
    };

    /// <summary>Counts a win on the current stage; returns true when it cleared the stage.</summary>
    bool ExpeditionWin(string by)
    {
        var a = s.mine;
        if (a.expeditionStage > Alliance.ExpeditionStages) return false;
        a.expeditionWins++;
        AddXp(15);
        if (a.expeditionWins < Alliance.ExpeditionWinsPerStage) return false;
        Post("", $"Expedition stage {a.expeditionStage} cleared!", "expedition");
        AddGift("The expedition", $"stage {a.expeditionStage} cleared");
        a.expeditionStage++;
        a.expeditionWins = 0;
        return true;
    }

    // ================================================================ alliance research

    public int ResearchLeftToday => Math.Max(0, Alliance.ResearchPerDay - (s.researchDay == Today ? s.researchToday : 0));

    public virtual string FundResearch(string id, int coins)
    {
        if (!s.inAlliance) return "You are not in an alliance";
        var a = s.mine;
        if (a.level < Alliance.ResearchLevel) return $"Alliance research opens at alliance level {Alliance.ResearchLevel}";
        var def = Alliance.Researches.FirstOrDefault(x => x.id == id);
        if (def.id == null) return "Unknown research";
        if (a.ResearchLevel(id) >= def.maxLevel) return "Already at max level";
        int left = Enumerable.Range(a.ResearchLevel(id) + 1, def.maxLevel - a.ResearchLevel(id)).Sum(Alliance.ResearchCost) - (a.research.Find(x => x.id == id)?.funded ?? 0);
        coins = Mathf.Min(coins, left);   // never more than the last level needs
        if (coins > ResearchLeftToday) return $"You can give {ResearchLeftToday:N0} more coins today";
        if (coins <= 0 || !PlayerInventory.Current.SpendCoins(coins)) return $"Needs {coins:N0} coins";
        s.researchToday = (s.researchDay == Today ? s.researchToday : 0) + coins;
        s.researchDay = Today;
        s.coins += coins / Alliance.ResearchCoinsPerAllianceCoin;
        var me = a.Member(PlayerMemberId);
        if (me != null) me.weeklyPoints += coins / 200;
        Fund(id, coins, PlayerProfile.Name);
        Save();
        return null;
    }

    void Fund(string id, int coins, string who)
    {
        var a = s.mine;
        var def = Alliance.Researches.First(x => x.id == id);
        var r = a.research.Find(x => x.id == id);
        if (r == null) a.research.Add(r = new AllianceResearchLevel { id = id });
        r.funded += coins;
        while (r.level < def.maxLevel && r.funded >= Alliance.ResearchCost(r.level + 1))
        {
            r.funded -= Alliance.ResearchCost(r.level + 1);
            r.level++;
            Post("", $"{def.name} reached level {r.level}!");
            AddXp(100);
        }
        if (r.level >= def.maxLevel) r.funded = 0;
    }

    // ================================================================ gifts

    public IReadOnlyList<AllianceGift> Gifts => s.inAlliance ? s.gifts : new List<AllianceGift>();

    void AddGift(string from, string reason)
    {
        s.gifts.Add(new AllianceGift { id = "g" + s.nextId++, from = from, reason = reason, time = Now.Ticks });
        if (s.gifts.Count > 20) s.gifts.RemoveAt(0);
    }

    partial void BossDefeatedGift(string bossName) => AddGift("The alliance", $"{bossName} defeated");

    public virtual System.Threading.Tasks.Task<(string error, RewardItem reward)> OpenGiftAsync(string giftId)
    {
        var e = OpenGift(giftId, out var r);
        return System.Threading.Tasks.Task.FromResult((e, r));
    }

    public virtual string OpenGift(string giftId, out RewardItem reward)
    {
        reward = null;
        var g = s.gifts.Find(x => x.id == giftId);
        if (g == null) return "That gift is gone";
        s.gifts.Remove(g);
        float roll = Random.value;
        var inv = PlayerInventory.Current;
        if (roll < 0.55f) { int c = Random.Range(4, 17) * 50; inv.AddCoins(c); reward = RewardItem.Coins(c); }
        else if (roll < 0.85f) { int c = Random.Range(3, 11) * 10; s.coins += c; reward = RewardItem.AllianceCoins(c); }
        else
        {
            var h = GameCatalog.Instance.heroes.Where(x => x != null).OrderBy(_ => Random.value).First();
            int n = Random.Range(1, 3);
            inv.AddHeroShards(h.name, n);
            reward = RewardItem.HeroShards(h, n);
        }
        Save();
        return null;
    }

    // ================================================================ bots

    static readonly string[] BigMoments = { "did a x10 summon", "upgraded their Town Hall", "unlocked a new hero", "maxed a research", "cleared a campaign area" };

    partial void SimulatePhase4(DateTime t, AllianceInfo a, List<AllianceMember> bots)
    {
        foreach (var b in bots)
        {
            if (Random.value < 0.006f * b.activity) QuestProgress("wins", 1);
            if (Random.value < 0.0007f * b.activity) QuestProgress("checkins", 1);
            if (a.level >= Alliance.ExpeditionLevel && Random.value < 0.0008f * b.activity) ExpeditionWin(b.id);
            if (a.level >= Alliance.ResearchLevel && Random.value < 0.0015f * b.activity)
            {
                var open = Alliance.Researches.Where(x => a.ResearchLevel(x.id) < x.maxLevel).ToList();
                if (open.Count > 0) Fund(open[Random.Range(0, open.Count)].id, Random.Range(5, 21) * 200, b.name);
            }
            if (Random.value < 0.0012f * b.activity)
            {
                AddGift(b.name, Pick(BigMoments));
                b.lastSeen = t.Ticks;
            }
        }
    }
}
