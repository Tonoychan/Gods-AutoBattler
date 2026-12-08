using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>Alliance wars, temples and rankings (one panel with tabs), and the player's saved defence team.</summary>
public partial class AllianceScreen
{
    Panel warsPanel;
    List<Chip> warTabs, rankTabs;
    int warTab, rankTab;
    GameObject warView, templeView, rankView;
    TMP_Text warHead, warScore, warPhase, defenceNote, templeHead, rankHead;
    RectTransform warList, defenceFaces, templeList, rankList;

    partial void BuildPhase5(RectTransform r)
    {
        warsPanel = MakePanel(r, "WARS", out var w);
        warTabs = Tabs(w, new[] { "ALLIANCE WAR", "TEMPLES", "RANKINGS" }, i => { warTab = i; Refresh(); }, -56f);

        // ---- war
        warView = UiKit.Make("War", w).gameObject;
        UiKit.Stretch((RectTransform)warView.transform);
        var wv = (RectTransform)warView.transform;
        var score = Box(wv, new Vector2(40f, -110f), new Vector2(1220f, 120f), new Color(0.3f, 0.1f, 0.14f, 0.55f));
        warHead = T(score, "", 26, Color.white, TopLeft, new Vector2(24f, -14f), new Vector2(760f, 36f), TextAlignmentOptions.Left, true);
        warPhase = T(score, "", 16, Muted, TopLeft, new Vector2(24f, -56f), new Vector2(900f, 56f));
        warScore = T(score, "", 40, TitleGold, TopRight, new Vector2(-24f, -20f), new Vector2(280f, 80f), TextAlignmentOptions.Right, false);
        T(wv, "ENEMY DEFENCES  ·  your attacks earn the stars a defence hasn't lost yet", 17, Muted, TopLeft, new Vector2(40f, -244f), new Vector2(800f, 26f), TextAlignmentOptions.Left, true);
        warList = ListArea(wv, 40, 276, 470, 40, 8);
        var def = Box(wv, new Vector2(830f, -276f), new Vector2(430f, 544f), new Color(0f, 0f, 0f, 0.22f));
        T(def, "YOUR DEFENCE", 18, Muted, TopLeft, new Vector2(22f, -18f), new Vector2(380f, 28f), TextAlignmentOptions.Left, true);
        defenceFaces = At(UiKit.Make("Faces", def), TopLeft, new Vector2(22f, -58f), new Vector2(390f, 170f));
        defenceNote = T(def, "", 17, Muted, TopLeft, new Vector2(22f, -240f), new Vector2(390f, 170f));
        Btn(def, "SAVE LINEUP AS DEFENCE", true, () => Act(S.SaveDefence(), "Your Lineup is now your defence"), Bottom, new Vector2(0f, 24f), new Vector2(380f, 70f), 20f);

        // ---- temples
        templeView = UiKit.Make("Temples", w).gameObject;
        UiKit.Stretch((RectTransform)templeView.transform);
        var tv = (RectTransform)templeView.transform;
        templeHead = T(tv, "", 20, Muted, TopLeft, new Vector2(40f, -110f), new Vector2(1220f, 56f));
        templeList = ListArea(tv, 40, 176, 40, 40, 14);

        // ---- rankings
        rankView = UiKit.Make("Rankings", w).gameObject;
        UiKit.Stretch((RectTransform)rankView.transform);
        var rv = (RectTransform)rankView.transform;
        rankTabs = new List<Chip>();
        string[] rn = { "POWER", "WAR WINS", "BOSS DAMAGE" };
        for (int i = 0; i < rn.Length; i++)
        {
            int k = i;
            rankTabs.Add(MakeChip(rv, rn[i], Vector2.zero, new Vector2(214f, 54f), () => { rankTab = k; Refresh(); }, 18f, TopLeft, new Vector2(40f + i * 230f + 107f, -137f)));
        }
        rankHead = T(rv, "", 18, Muted, TopRight, new Vector2(-40f, -122f), new Vector2(480f, 30f), TextAlignmentOptions.Right);
        rankList = ListArea(rv, 40, 186, 40, 40, 8);

        Register("wars", Alliance.WarLevel, () => OpenPanel(warsPanel), a =>
        {
            var war = a.war;
            if (war.prepEnds == 0) return "A war is being arranged";
            string phase = LocalAllianceService.WarInPrep(war) ? "preparing" : LocalAllianceService.WarInBattle(war) ? $"{war.ourStars} - {war.theirStars} stars" : "ended";
            return $"vs [{war.enemyTag}]  ·  {phase}  ·  temples, rankings";
        });
    }

    partial void RefreshPhase5(AllianceInfo a)
    {
        if (!warsPanel.overlay.activeSelf) return;
        StyleTabs(warTabs, warTab);
        warView.SetActive(warTab == 0);
        templeView.SetActive(warTab == 1);
        rankView.SetActive(warTab == 2);
        if (warTab == 0) RefreshWar(a);
        else if (warTab == 1) RefreshTemples(a);
        else RefreshRankings(a);
    }

    void RefreshWar(AllianceInfo a)
    {
        var w = a.war;
        bool prep = LocalAllianceService.WarInPrep(w), battle = LocalAllianceService.WarInBattle(w);
        warHead.text = w.prepEnds == 0 ? "No war yet" : $"[{a.tag}] {a.name}  vs  [{w.enemyTag}] {w.enemyName}";
        double left = prep ? (new DateTime(w.prepEnds) - DateTime.UtcNow).TotalSeconds : (new DateTime(w.battleEnds) - DateTime.UtcNow).TotalSeconds;
        warPhase.text = prep ? $"Preparation: battle day starts in {Buildings.Duration(left)}. Save your defence now."
            : battle ? $"Battle day: {Buildings.Duration(left)} left  ·  your attacks: {S.WarAttacksLeft} / {Alliance.WarAttacks}  ·  record {w.wins}W {w.losses}L"
            : "The war has ended.";
        warPhase.text += $"\nWin: +{Alliance.WarWinCoins} alliance coins, loss: +{Alliance.WarLossCoins} (if you attacked). Stars: 1 for a win, 2 with half your team standing, 3 with all.";
        warScore.text = $"<color=#7ee08f>{w.ourStars}</color>  <size=60%>vs</size>  <color=#ff8f8f>{w.theirStars}</color>";

        Clear(warList);
        foreach (var d in w.enemies.OrderByDescending(x => x.power))
        {
            var row = ListRow(warList, 88f, d.starsLost >= 3 ? new Color(0.18f, 0.54f, 0.26f, 0.16f) : (Color?)null);
            var f = AllianceArt.Face(row, new Vector2(0f, 0.5f), new Vector2(14f, 0f), 64f, new Color(1f, 0.5f, 0.45f), out _);
            f.sprite = AllianceArt.FaceOf(d.hero);
            T(row, d.name, 22, Color.white, TopLeft, new Vector2(92f, -12f), new Vector2(300f, 30f), TextAlignmentOptions.Left, true);
            var u = d.team.FirstOrDefault();
            T(row, $"Power {d.power:N0}  ·  {d.team.Count} heroes  ·  Lv {u?.level ?? 1} {(Rarity)(u?.rarity ?? 0)}", 16, Muted, TopLeft, new Vector2(92f, -48f), new Vector2(420f, 26f));
            StarRow(row, new Vector2(1f, 0.5f), new Vector2(-200f, 0f), d.starsLost);
            string id = d.memberId;
            var b = Btn(row, "ATTACK", true, () =>
            {
                var err = S.StartWarAttack(id);
                if (err != null) { Act(err); return; }
                SceneManager.LoadScene(GameScenes.Battle);
            }, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(160f, 60f), 20f);
            b.interactable = battle && S.WarAttacksLeft > 0 && d.starsLost < 3;
        }

        Clear(defenceFaces);
        var team = S.Defence;
        for (int i = 0; i < team.Count; i++)
        {
            var f = AllianceArt.Face(defenceFaces, TopLeft, new Vector2((i % 4) * 96f, -(i / 4) * 92f), 82f, Gold, out _);
            f.sprite = AllianceArt.FaceOf(team[i].hero);
        }
        defenceNote.text = team.Count == 0
            ? "<color=#ff9a8a>No defence saved.</color> Other alliances would fight your current Lineup. Save it so it's fixed even when you change your Lineup."
            : $"{team.Count} heroes, Lv {team.Max(x => x.level)} max. Other alliances fight this team in wars, and it guards temples your alliance captures.";
    }

    /// <summary>Three small stars (the fonts have no star glyph, so these are images).</summary>
    void StarRow(RectTransform parent, Vector2 anchor, Vector2 pos, int lit)
    {
        var host = At(UiKit.Make("Stars", parent), anchor, pos, new Vector2(120f, 36f));
        for (int i = 0; i < 3; i++)
        {
            var img = UiKit.Make("Star", host).gameObject.AddComponent<Image>();
            img.sprite = Star;
            img.color = i < lit ? Gold : new Color(1f, 1f, 1f, 0.15f);
            img.raycastTarget = false;
            At(img.rectTransform, new Vector2(0f, 0.5f), new Vector2(i * 40f, 0f), new Vector2(34f, 34f));
        }
    }

    void RefreshTemples(AllianceInfo a)
    {
        bool open = a.level >= Alliance.TempleLevel;
        templeHead.text = open
            ? $"Capture a temple by beating its guardian with 2+ stars. Your alliance keeps its bonus until someone takes it back. One challenge a day{(S.TempleFoughtToday ? " (used today)" : "")}."
            : $"Temples open at alliance level {Alliance.TempleLevel}. You can see who holds them now.";
        Clear(templeList);
        foreach (var t in S.Temples)
        {
            bool ours = t.holderId == a.id;
            var row = ListRow(templeList, 150f, ours ? new Color(1f, 0.82f, 0.48f, 0.16f) : (Color?)null);
            var ic = SummonArt.Deco(row, "Icon", HudIcons.Shield, ours ? Gold : new Color(0.75f, 0.68f, 0.9f), new Vector2(84f, 84f), Vector2.zero);
            At(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(84f, 84f));
            T(row, $"Temple of {t.name}", 30, TitleGold, TopLeft, new Vector2(130f, -14f), new Vector2(600f, 40f), TextAlignmentOptions.Left, true);
            T(row, t.bonus, 20, Green, TopLeft, new Vector2(130f, -60f), new Vector2(600f, 30f));
            double hours = (DateTime.UtcNow - new DateTime(t.heldSince)).TotalHours;
            var g = t.defenders.FirstOrDefault();
            T(row, $"Held by {(ours ? "<color=#ffd27a>your alliance</color>" : t.holderName)} for {Buildings.Duration(hours * 3600)}  ·  guardian: {(g != null ? $"{g.name}, power {g.power:N0}" : "none")}",
                17, Muted, TopLeft, new Vector2(130f, -100f), new Vector2(820f, 30f));
            string id = t.id;
            var b = Btn(row, ours ? "HELD" : "CHALLENGE", true, () =>
            {
                var err = S.StartTempleChallenge(id);
                if (err != null) { Act(err); return; }
                SceneManager.LoadScene(GameScenes.Battle);
            }, new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(220f, 70f), 22f);
            b.interactable = open && !ours && !S.TempleFoughtToday;
        }
    }

    void RefreshRankings(AllianceInfo a)
    {
        StyleTabs(rankTabs, rankTab);
        var all = S.AllAlliances().ToList();
        Func<AllianceInfo, long> key = rankTab == 0 ? (x => x.TotalPower) : rankTab == 1 ? (x => x.war.wins) : (Func<AllianceInfo, long>)(x => x.bossDamageTotal);
        var sorted = all.OrderByDescending(key).ToList();
        int mine = sorted.FindIndex(x => x.id == a.id);
        rankHead.text = mine >= 0 ? $"Your alliance is #{mine + 1} of {sorted.Count}" : "";
        Clear(rankList);
        for (int i = 0; i < sorted.Count; i++)
        {
            var x = sorted[i];
            bool me = x.id == a.id;
            var row = ListRow(rankList, 76f, me ? new Color(1f, 0.82f, 0.48f, 0.16f) : (Color?)null);
            T(row, $"#{i + 1}", 26, i < 3 ? Gold : Muted, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(80f, 40f), TextAlignmentOptions.Left, true);
            T(row, $"[{x.tag}] {x.name}", 24, Color.white, new Vector2(0f, 0.5f), new Vector2(110f, 0f), new Vector2(560f, 36f), TextAlignmentOptions.Left, true);
            T(row, $"Lv {x.level}  ·  {x.members.Count} members", 17, Muted, new Vector2(0f, 0.5f), new Vector2(680f, 0f), new Vector2(260f, 30f));
            string v = rankTab == 0 ? $"{x.TotalPower:N0}" : rankTab == 1 ? $"{x.war.wins} wins" : $"{x.bossDamageTotal:N0}";
            T(row, v, 24, me ? TitleGold : Color.white, new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(240f, 36f), TextAlignmentOptions.Right, true);
        }
    }
}
