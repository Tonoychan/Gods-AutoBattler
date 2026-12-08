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
    TMP_Text questHead, expeditionInfo, giftHead, researchHead;
    Button expeditionBtn, openAllBtn;

    partial void BuildPhase4(RectTransform r)
    {
        questsPanel = MakePanel(r, "QUESTS", out var w);
        questTabs = Tabs(w, new[] { "WEEKLY QUESTS", "EXPEDITION", "GIFTS" }, i => { questTab = i; Refresh(); }, -56f);

        questsView = UiKit.Make("Quests", w).gameObject;
        UiKit.Stretch((RectTransform)questsView.transform);
        var qv = (RectTransform)questsView.transform;
        questHead = T(qv, "", 20, Muted, TopLeft, new Vector2(40f, -110f), new Vector2(1220f, 30f));
        questList = ListArea(qv, 40, 156, 40, 40, 12);

        expeditionView = UiKit.Make("Expedition", w).gameObject;
        UiKit.Stretch((RectTransform)expeditionView.transform);
        var ev = (RectTransform)expeditionView.transform;
        expeditionMap = At(UiKit.Make("Map", ev), TopLeft, new Vector2(40f, -110f), new Vector2(1220f, 300f));
        expeditionInfo = T(ev, "", 21, Color.white, TopLeft, new Vector2(40f, -430f), new Vector2(760f, 150f));
        T(ev, "ENEMY TEAM AT THIS STAGE", 18, Muted, TopLeft, new Vector2(820f, -430f), new Vector2(440f, 28f), TextAlignmentOptions.Left, true);
        expeditionTeam = At(UiKit.Make("Team", ev), TopLeft, new Vector2(820f, -466f), new Vector2(440f, 200f));
        expeditionBtn = Btn(ev, "FIGHT", true, () =>
        {
            var err = S.StartExpedition();
            if (err != null) { Act(err); return; }
            SceneManager.LoadScene(GameScenes.Battle);
        }, BottomLeft, new Vector2(40f, 40f), new Vector2(420f, 80f), 26f);

        giftsView = UiKit.Make("Gifts", w).gameObject;
        UiKit.Stretch((RectTransform)giftsView.transform);
        var gv = (RectTransform)giftsView.transform;
        giftHead = T(gv, "", 20, Muted, TopLeft, new Vector2(40f, -110f), new Vector2(900f, 30f));
        openAllBtn = Btn(gv, "OPEN ALL", true, () =>
        {
            var rewards = new List<string>();
            foreach (var g in S.Gifts.ToList()) if (S.OpenGift(g.id, out var rw) == null) rewards.Add(rw);
            Act(null, rewards.Count > 0 ? "You got: " + string.Join(", ", rewards) : "No gifts to open");
        }, TopRight, new Vector2(-40f, -100f), new Vector2(240f, 60f));
        giftList = ListArea(gv, 40, 156, 40, 40, 10);

        researchPanel = MakePanel(r, "ALLIANCE RESEARCH", out var rw2);
        researchHead = T(rw2, "", 20, Muted, TopLeft, new Vector2(40f, -96f), new Vector2(1220f, 56f));
        researchList = ListArea(rw2, 40, 160, 40, 40, 12);

        Register("quests", 1, () => OpenPanel(questsPanel), a =>
        {
            int done = a.quests.Count(q => q.progress >= q.goal);
            int gifts = S.Gifts.Count;
            return $"{done}/{a.quests.Count} quests done{(gifts > 0 ? $"  ·  {gifts} gift{(gifts == 1 ? "" : "s")}" : "")}  ·  expedition";
        });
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
            questHead.text = $"Everyone's actions count. Claim each finished quest for {Alliance.QuestCoins} alliance coins. New quests every Monday.";
            Clear(questList);
            for (int i = 0; i < a.quests.Count; i++)
            {
                var q = a.quests[i];
                bool done = q.progress >= q.goal, claimed = S.QuestClaimed(i);
                var row = ListRow(questList, 100f, claimed ? new Color(0.18f, 0.54f, 0.26f, 0.18f) : (Color?)null);
                T(row, LocalAllianceService.QuestText(q), 24, Color.white, TopLeft, new Vector2(24f, -14f), new Vector2(800f, 34f), TextAlignmentOptions.Left, true);
                Bar(row, TopLeft, new Vector2(24f, -58f), new Vector2(760f, 14f), q.progress / (float)Mathf.Max(1, q.goal), done ? Gold : Green);
                T(row, $"{q.progress:N0} / {q.goal:N0}", 18, Muted, TopLeft, new Vector2(800f, -52f), new Vector2(200f, 28f));
                int k = i;
                var b = Btn(row, claimed ? "CLAIMED" : done ? $"CLAIM {Alliance.QuestCoins}" : "IN PROGRESS", true, () => Act(S.ClaimQuest(k), $"+{Alliance.QuestCoins} alliance coins"), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(220f, 64f), 20f);
                b.interactable = done && !claimed;
            }
        }
        else if (questTab == 1) RefreshExpedition(a);
        else
        {
            var gifts = S.Gifts;
            giftHead.text = gifts.Count > 0 ? $"{gifts.Count} gift chest{(gifts.Count == 1 ? "" : "s")} to open: coins, alliance coins or hero shards." : "No gifts right now. They arrive when allies have big moments, and when the alliance beats a boss or an expedition stage.";
            openAllBtn.interactable = gifts.Count > 0;
            Clear(giftList);
            foreach (var g in gifts.Reverse())
            {
                var row = ListRow(giftList, 84f);
                var ic = SummonArt.Deco(row, "Chest", HudIcons.Store, Gold, new Vector2(52f, 52f), Vector2.zero);
                At(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(52f, 52f));
                T(row, $"From {g.from}", 22, Color.white, TopLeft, new Vector2(92f, -12f), new Vector2(700f, 32f), TextAlignmentOptions.Left, true);
                T(row, g.reason, 18, Muted, TopLeft, new Vector2(92f, -46f), new Vector2(700f, 28f));
                string id = g.id;
                var b = Btn(row, "OPEN", false, () => { var err = S.OpenGift(id, out var rw); Act(err, $"You got {rw}"); }, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(160f, 60f), 20f);
                GreenBtnLook(b, true);
            }
        }
    }

    void RefreshExpedition(AllianceInfo a)
    {
        bool open = a.level >= Alliance.ExpeditionLevel;
        int stage = a.expeditionStage, total = Alliance.ExpeditionStages;
        Clear(expeditionMap);
        Rounded(expeditionMap, new Color(0.23f, 0.16f, 0.08f, 0.9f), 24f);
        Frame(expeditionMap, new Color(1f, 0.82f, 0.48f, 0.4f), 24f);
        for (int i = 1; i <= total; i++)
        {
            float x = 70f + (i - 1) * 120f, y = -150f + Mathf.Sin(i * 1.3f) * 70f;
            bool cleared = i < stage, current = i == stage;
            var node = At(UiKit.Make("Stage", expeditionMap), TopLeft, new Vector2(x - 34f, y + 34f), new Vector2(68f, 68f));
            var img = node.gameObject.AddComponent<Image>();
            img.sprite = SummonArt.Circle;
            img.color = cleared ? Gold : current ? Orange : new Color(0.35f, 0.27f, 0.19f);
            img.raycastTarget = false;
            var t = ui.Text(node, cleared ? "✓" : i.ToString(), 26, cleared || current ? new Color(0.23f, 0.1f, 0f) : new Color(0.75f, 0.66f, 0.52f), TextAlignmentOptions.Center, true);
            UiKit.Stretch(t.rectTransform, 0, 0, 0, 2);
        }
        if (!open)
        {
            expeditionInfo.text = $"The expedition opens at alliance level {Alliance.ExpeditionLevel}.";
            expeditionBtn.interactable = false;
            Clear(expeditionTeam);
            return;
        }
        bool done = stage > total;
        expeditionInfo.text = done
            ? "<b>Expedition complete!</b> Every stage has fallen. A new expedition starts with the new week."
            : $"<b>Stage {stage} of {total}</b>  ·  {a.expeditionWins} / {Alliance.ExpeditionWinsPerStage} alliance wins\nEach member fights once a day. When the alliance wins {Alliance.ExpeditionWinsPerStage} fights, the stage falls and everyone gets a gift chest.\nYour fight: +60 alliance coins for a win, +20 for a loss.";
        bool fought = S.ExpeditionFoughtToday;
        expeditionBtn.interactable = !done && !fought;
        expeditionBtn.GetComponentInChildren<TMP_Text>().text = done ? "COMPLETE" : fought ? "FOUGHT TODAY" : $"FIGHT STAGE {stage}";
        Clear(expeditionTeam);
        if (done) return;
        var team = LocalAllianceService.ExpeditionTeam(stage);
        for (int i = 0; i < team.Count; i++)
        {
            var u = team[i];
            var f = AllianceArt.Face(expeditionTeam, TopLeft, new Vector2(i * 86f, 0f), 78f, new Color(1f, 0.5f, 0.45f), out _);
            f.sprite = AllianceArt.FaceOf(u.hero);
            T(expeditionTeam, $"Lv {u.level}", 16, Muted, TopLeft, new Vector2(i * 86f, -84f), new Vector2(78f, 24f), TextAlignmentOptions.Center);
        }
        T(expeditionTeam, $"{(Rarity)team[0].rarity}  ·  skills Lv {team[0].skillLevel}", 16, Muted, TopLeft, new Vector2(0f, -116f), new Vector2(440f, 24f));
    }

    void RefreshResearch(AllianceInfo a)
    {
        researchHead.text = $"Put alliance coins into research; every level helps all members. You have <color=#7ee08f>{S.Coins:N0} alliance coins</color>.\nAllies (bots) fund research too.";
        Clear(researchList);
        foreach (var def in Alliance.Researches)
        {
            int lv = a.ResearchLevel(def.id);
            var entry = a.research.Find(x => x.id == def.id);
            bool max = lv >= def.maxLevel;
            int cost = Alliance.ResearchCost(lv + 1), funded = entry?.funded ?? 0;
            var row = ListRow(researchList, 112f, max ? new Color(1f, 0.82f, 0.48f, 0.12f) : (Color?)null);
            string effect = def.id == "swift" ? $"-{def.perLevel * lv:0}% building time" : def.id == "veins" ? $"+{def.perLevel * lv:0}% Coin Mine" : $"+{def.perLevel * lv:0}% {def.text.Split(' ')[0]}";
            T(row, $"{def.name}  <size=75%><color=#cbb8f0>Lv {lv} / {def.maxLevel}</color></size>", 24, Color.white, TopLeft, new Vector2(24f, -12f), new Vector2(620f, 34f), TextAlignmentOptions.Left, true);
            T(row, $"{effect} for every member  <color=#cbb8f0>({(def.id == "swift" ? "-" : "+")}{def.perLevel:0}% a level)</color>", 18, Green, TopLeft, new Vector2(24f, -48f), new Vector2(760f, 28f));
            if (!max)
            {
                Bar(row, TopLeft, new Vector2(24f, -84f), new Vector2(560f, 12f), funded / (float)cost, new Color(0.65f, 0.55f, 1f));
                T(row, $"{funded:N0} / {cost:N0} to level {lv + 1}", 16, Muted, TopLeft, new Vector2(600f, -78f), new Vector2(260f, 26f));
            }
            string id = def.id;
            var b100 = Btn(row, "+100", false, () => Act(S.FundResearch(id, 100)), new Vector2(1f, 0.5f), new Vector2(-196f, 0f), new Vector2(160f, 60f), 20f);
            var b500 = Btn(row, "+500", true, () => Act(S.FundResearch(id, 500)), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(160f, 60f), 20f);
            b100.interactable = !max && S.Coins >= 100;
            b500.interactable = !max && S.Coins >= 500;
        }
    }
}
