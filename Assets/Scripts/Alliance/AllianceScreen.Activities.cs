using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>Weekly quests, the expedition, gift chests (one panel with tabs) and alliance research.</summary>
public partial class AllianceScreen
{
    Panel questsPanel, researchPanel;
    List<Chip> questTabs;
    int questTab;
    GameObject questsView, expeditionView, giftsView;
    RectTransform questList, giftList, expeditionMap, expeditionTeam, researchList;
    TMP_Text questHead, expeditionInfo, expeditionTeamNote, expeditionTeamPower, expeditionLabel, giftHead, researchHead, expeditionStage, expeditionWinsText;
    UiProgressBar expeditionWins;
    Button expeditionBtn, openAllBtn;

    partial void BuildPhase4(RectTransform r)
    {
        questsPanel = MakePanel(r, "QuestsPanel");
        var q = questsPanel.r;
        questTabs = Tabs(q, "tab", 3, i => { questTab = i; Refresh(); });
        questsView = q.Go("questsView");
        questHead = q.Text("questHead");
        questList = q.Rect("quests");

        expeditionView = q.Go("expeditionView");
        expeditionMap = q.Rect("map");
        expeditionInfo = q.Text("info");
        expeditionStage = q.Text("stageTitle");
        expeditionWins = q.Get<UiProgressBar>("winsBar");
        expeditionWinsText = q.Text("winsText");
        expeditionTeam = q.Rect("team");
        expeditionTeamNote = q.Text("teamNote");
        expeditionTeamPower = q.Text("teamPower");
        expeditionBtn = q.Button("fight");
        expeditionLabel = q.Text("fightLabel");
        expeditionBtn.onClick.AddListener(() =>
        {
            var err = S.StartExpedition();
            if (err != null) { Act(err); return; }
            SceneTransition.Load(GameScenes.Battle);
        });

        giftsView = q.Go("giftsView");
        giftHead = q.Text("giftHead");
        openAllBtn = q.Button("openAll");
        openAllBtn.onClick.AddListener(async () =>
        {
            var rewards = new List<RewardItem>();
            foreach (var g in S.Gifts.ToList())
            {
                var (e, rw) = await S.OpenGiftAsync(g.id);   // the server opens them in the background
                if (e == null && rw != null) rewards.Add(rw);
            }
            if (root == null) return;
            if (rewards.Count == 0) { Act(null, "No gifts to open"); return; }
            Act(null);
            RewardsPopup.Show(root.transform, RewardItem.Merge(rewards), rewards.Count == 1 ? "Gift Chest" : $"{rewards.Count} Gift Chests");
        });
        giftList = q.Rect("gifts");

        researchPanel = MakePanel(r, "ResearchPanel");
        researchHead = researchPanel.r.Text("head");
        researchList = researchPanel.r.Rect("list");

        Register("quests", 1, () => { questTab = 0; OpenPanel(questsPanel); }, a =>
            $"{a.quests.Count(x => x.progress >= x.goal)}/{a.quests.Count} done this week");
        Register("gifts", 1, () => { questTab = 2; OpenPanel(questsPanel); }, a =>
        {
            int gifts = S.Gifts.Count;
            return gifts > 0 ? $"{gifts} chest{(gifts == 1 ? "" : "s")} to open" : "No gifts right now";
        });
        Register("expedition", Alliance.ExpeditionLevel, () => { questTab = 1; OpenPanel(questsPanel); }, a =>
            a.expeditionStage > Alliance.ExpeditionStages ? "Expedition complete!"
            : $"Stage {a.expeditionStage} of {Alliance.ExpeditionStages}{(S.ExpeditionFoughtToday ? "  ·  fought today" : "")}");
        Register("research", Alliance.ResearchLevel, () => OpenPanel(researchPanel), a =>
            $"{a.research.Sum(x => x.level)} levels researched  ·  boosts every member");
    }

    partial void RefreshPhase4(AllianceInfo a)
    {
        if (questsPanel.overlay.activeSelf) RefreshQuests(a);
        if (researchPanel.overlay.activeSelf) RefreshResearch(a);
    }

    void RefreshQuests(AllianceInfo a)
    {
        StyleTabs(questTabs, questTab);
        questsView.SetActive(questTab == 0);
        expeditionView.SetActive(questTab == 1);
        giftsView.SetActive(questTab == 2);
        if (questTab == 0)
        {
            string tied = S.TiedElsewhere("quests");
            questHead.text = tied ?? $"Everyone's actions count. Claim each finished quest for {Alliance.QuestCoins} alliance coins. New quests every Monday.";
            Clear(questList);
            for (int i = 0; i < a.quests.Count; i++)
            {
                var q = a.quests[i];
                bool done = q.progress >= q.goal, claimed = S.QuestClaimed(i);
                var row = NewRow(questList, 124f, claimed ? DoneTint : RowTint);
                Show(row.title, LocalAllianceService.QuestText(q)).fontSize = 24;
                ShowBar(row, q.progress / (float)Mathf.Max(1, q.goal), done ? Gold : Green);
                Show(row.sub2, $"{q.progress:N0} / {q.goal:N0}");
                int k = i;
                RowButton(row, claimed ? "Claimed" : tied != null ? "Not here" : done ? $"Claim {Alliance.QuestCoins}" : "In progress", St.orange, done && !claimed && tied == null,
                          () => Act(S.ClaimQuest(k), $"+{Alliance.QuestCoins} alliance coins"), 230f, 64f);
            }
        }
        else if (questTab == 1) RefreshExpedition(a);
        else
        {
            var gifts = S.Gifts;
            giftHead.text = gifts.Count > 0 ? $"{gifts.Count} gift chest{(gifts.Count == 1 ? "" : "s")} to open: coins, alliance coins or hero shards." : "No gifts right now. They arrive when allies have big moments, and when the alliance beats a boss or an expedition stage.";
            Look(openAllBtn, St.green, gifts.Count > 0);
            Clear(giftList);
            foreach (var g in gifts.Reverse())
            {
                var row = NewRow(giftList, 86f);
                SpriteIcon(row, HudIcons.Store, Gold);
                Show(row.title, $"From {g.from}");
                Show(row.sub, g.reason);
                string id = g.id;
                RowButton(row, "Open", St.green, true, async () =>
                {
                    var (err, rw) = await S.OpenGiftAsync(id);
                    if (root == null) return;
                    Act(err);
                    if (err == null && rw != null) RewardsPopup.Show(root.transform, rw, "Gift Chest");
                }, 160f, 60f);
            }
        }
    }

    void RefreshExpedition(AllianceInfo a)
    {
        bool open = a.level >= Alliance.ExpeditionLevel;
        int stage = a.expeditionStage, total = Alliance.ExpeditionStages;
        bool done = stage > total, fought = S.ExpeditionFoughtToday;

        // the map and the team only change with the stage: rebuilt then, not every second (the ring keeps pulsing)
        int key = open ? stage : -1;
        if (key != expeditionBuilt)
        {
            expeditionBuilt = key;
            DrawExpeditionMap(stage, total, open);
            foreach (Transform c in expeditionTeam) UnityEngine.Object.Destroy(c.gameObject);
            if (open && !done)
            {
                var team = LocalAllianceService.ExpeditionTeam(stage);
                foreach (var u in team.Take(5))
                {
                    var cell = UiKit.Make("Enemy", expeditionTeam);
                    cell.sizeDelta = new Vector2(76f, 116f);
                    var av = Avatar(cell, u.hero, 76f);
                    At((RectTransform)av.transform, Top, Vector2.zero, new Vector2(76f, 76f));
                    var lv = Txt(cell, $"Lv {u.level}", 20, Ink, TextAlignmentOptions.Center, true);
                    At(lv.rectTransform, Bottom, Vector2.zero, new Vector2(76f, 32f));
                }
                expeditionTeamNote.text = $"{(Rarity)team[0].rarity} heroes  ·  skills Lv {team[0].skillLevel}";
                int power = team.Sum(Pvp.UnitPower);
                if (expeditionTeamPower != null) expeditionTeamPower.text = $"Power {power:N0}";
            }
            else
            {
                expeditionTeamNote.text = "";
                if (expeditionTeamPower != null) expeditionTeamPower.text = "";
            }
        }

        if (!open)
        {
            expeditionStage.text = "Locked";
            expeditionWins.SetInstant(0f);
            expeditionWinsText.text = "";
            expeditionInfo.text = $"The expedition opens at alliance level {Alliance.ExpeditionLevel}.";
            Look(expeditionBtn, St.orange, false);
            expeditionLabel.text = $"Opens at level {Alliance.ExpeditionLevel}";
            return;
        }
        expeditionStage.text = done ? "Expedition complete!" : $"Stage {stage} of {total}";
        expeditionWins.Value = done ? 1f : a.expeditionWins / (float)Alliance.ExpeditionWinsPerStage;
        expeditionWinsText.text = done ? "All stages fallen" : $"{a.expeditionWins} / {Alliance.ExpeditionWinsPerStage} alliance wins";
        string tied = S.TiedElsewhere("expedition");
        expeditionInfo.text = tied ?? (done
            ? "Every stage has fallen. A new expedition starts with the new week."
            : $"Each member fights once a day. When the alliance wins {Alliance.ExpeditionWinsPerStage} fights, the stage falls.");
        Look(expeditionBtn, St.orange, !done && !fought && tied == null);
        expeditionLabel.text = tied != null ? OtherAlliance : done ? "Complete" : fought ? "Fought today  ·  back tomorrow" : $"Fight stage {stage}";
    }

    int expeditionBuilt = int.MinValue;

    /// <summary>The trail: dots between the stops (bright where cleared), gold ticks on cleared stops, a pulsing ring
    /// on the current one, and the reward chest at the end (open once the expedition is done).</summary>
    void DrawExpeditionMap(int stage, int total, bool open)
    {
        foreach (Transform c in expeditionMap) UnityEngine.Object.Destroy(c.gameObject);
        var size = expeditionMap.rect.size;
        if (size.x < 10f) size = new Vector2(1208f, 304f);
        Vector2 Stop(int i)
        {
            float x = Mathf.Lerp(90f, size.x - 110f, (i - 1) / (float)(total - 1));
            float y = -size.y * 0.6f + Mathf.Sin(i * 1.25f + 0.4f) * size.y * 0.18f;
            return new Vector2(x, y);
        }
        RectTransform Place(string name, Vector2 centre, float d)
        {
            var rt = UiKit.Make(name, expeditionMap);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = centre;
            rt.sizeDelta = new Vector2(d, d);
            return rt;
        }
        Image Disc(RectTransform rt, Color c)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = St.stageDisc;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        // the trail
        for (int i = 1; i < total; i++)
        {
            Vector2 p = Stop(i), q = Stop(i + 1);
            int dots = Mathf.Max(2, Mathf.RoundToInt(Vector2.Distance(p, q) / 24f));
            bool walked = open && i < stage;
            for (int d = 1; d < dots; d++)
                Disc(Place("Dot", Vector2.Lerp(p, q, d / (float)dots), walked ? 12f : 10f),
                     walked ? new Color(1f, 0.93f, 0.7f) : new Color(1f, 1f, 1f, 0.55f));
        }

        // the stops
        for (int i = 1; i <= total; i++)
        {
            bool cleared = open && i < stage, current = open && i == stage, last = i == total;
            var c = Stop(i);
            if (last)
            {
                var chest = Place("Chest", c + new Vector2(0f, 6f), 116f);
                var img = chest.gameObject.AddComponent<Image>();
                img.sprite = stage > total ? St.chestOpen : St.chestClosed;
                img.preserveAspect = true;
                img.raycastTarget = false;
                img.color = open ? Color.white : new Color(0.6f, 0.6f, 0.6f);
                if (current) Disc(Place("Ring", c, 116f), new Color(1f, 0.85f, 0.4f)).gameObject.AddComponent<UiPulse>();
                continue;
            }
            float d = current ? 84f : 66f;
            if (current) Disc(Place("Ring", c, d), new Color(1f, 0.85f, 0.4f)).gameObject.AddComponent<UiPulse>();
            Disc(Place("Rim", c, d + 8f), new Color(0.24f, 0.17f, 0.12f));
            var node = Place("Stop", c, d);
            Disc(node, cleared ? Hex(0xF5C04A) : current ? Hex(0xF08A3C) : Hex(0xEFE3CF));
            if (cleared)
            {
                var tick = UiKit.Make("Tick", node);
                UiKit.Stretch(tick, 14f, 14f, 14f, 14f);
                var ti = tick.gameObject.AddComponent<Image>();
                ti.sprite = St.stageTick;
                ti.color = Ink;
                ti.preserveAspect = true;
                ti.raycastTarget = false;
            }
            else UiKit.Stretch(Txt(node, i.ToString(), current ? 38 : 30, current ? Color.white : Ink, TextAlignmentOptions.Center, true).rectTransform, 0, 0, 0, 3);
        }
    }

    void RefreshResearch(AllianceInfo a)
    {
        researchHead.text = $"Put coins into research: every level helps all members. You have <color={GreenHex}>{RewardItem.Short(PlayerInventory.Current.coins)} coins</color>.\nThe alliance thanks you: 1 alliance coin for every {Alliance.ResearchCoinsPerAllianceCoin} coins. {(Alliance.ResearchPerDay == int.MaxValue ? "" : S.ResearchLeftToday > 0 ? $"You can give {RewardItem.Short(S.ResearchLeftToday)} more today." : $"You gave {RewardItem.Short(Alliance.ResearchPerDay)} today: come back tomorrow.")}";
        Clear(researchList);
        foreach (var def in Alliance.Researches)
        {
            int lv = a.ResearchLevel(def.id);
            var entry = a.research.Find(x => x.id == def.id);
            bool max = lv >= def.maxLevel;
            int cost = Alliance.ResearchCost(lv + 1), funded = entry?.funded ?? 0;
            var row = NewRow(researchList, max ? 96f : 152f, max ? MineTint : RowTint);
            string effect = def.id == "swift" ? $"-{def.perLevel * lv:0}% building time" : def.id == "veins" ? $"+{def.perLevel * lv:0}% Coin Mine" : $"+{def.perLevel * lv:0}% {def.text.Split(' ')[0]}";
            Show(row.title, $"{def.name}  <size=75%><color={SoftHex}>Lv {lv} / {def.maxLevel}</color></size>").fontSize = 24;
            Show(row.sub, $"{effect} for every member  <color={SoftHex}>({(def.id == "swift" ? "-" : "+")}{def.perLevel:0}% a level)</color>", Green);
            if (!max)
            {
                ShowBar(row, funded / (float)cost, Gold);
                Show(row.sub2, $"{RewardItem.Short(funded)} / {RewardItem.Short(cost)} to level {lv + 1}");
            }
            string id = def.id;
            int have = Mathf.Min(PlayerInventory.Current.coins, S.ResearchLeftToday);
            SetButton(row.button2, row.button2Label, "+2,000", St.blue, !max && have >= 2000, () => Give(2000), 150f, 60f);
            RowButton(row, "+10,000", St.orange, !max && have >= 10000, () => Give(10000), 150f, 60f);
            void Give(int coins) => Act(S.FundResearch(id, coins), $"+{RewardItem.Short(coins / Alliance.ResearchCoinsPerAllianceCoin)} alliance coins");
        }
    }
}
