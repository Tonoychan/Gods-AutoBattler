using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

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
        warsPanel = MakePanel(r, "WarsPanel");
        var w = warsPanel.r;
        warTabs = Tabs(w, "tab", 3, i => { warTab = i; Refresh(); });

        warView = w.Go("warView");
        warHead = w.Text("warHead");
        warPhase = w.Text("warPhase");
        warScore = w.Text("warScore");
        warList = w.Rect("warList");
        defenceFaces = w.Rect("defenceFaces");
        defenceNote = w.Text("defenceNote");
        w.Button("saveDefence").onClick.AddListener(() => Act(S.SaveDefence(), "Your Lineup is now your defence"));

        templeView = w.Go("templeView");
        templeHead = w.Text("templeHead");
        templeList = w.Rect("temples");

        rankView = w.Go("rankView");
        rankTabs = Tabs(w, "rank", 3, i => { rankTab = i; Refresh(); });
        rankHead = w.Text("rankHead");
        rankList = w.Rect("ranks");

        Register("defence", Alliance.WarLevel, () => { warTab = 0; OpenPanel(warsPanel); }, a => "");
        Register("temples", Alliance.WarLevel, () => { warTab = 1; OpenPanel(warsPanel); }, a =>
            a.level < Alliance.TempleLevel ? $"Capture opens at level {Alliance.TempleLevel}" : S.TempleFoughtToday ? "Challenged today" : "One challenge a day");
        Register("rankings", Alliance.WarLevel, () => { warTab = 2; OpenPanel(warsPanel); }, a => "Power, war wins, boss damage");
        Register("wars", Alliance.WarLevel, () => { warTab = 0; OpenPanel(warsPanel); }, a =>
        {
            var war = a.war;
            if (war.prepEnds == 0) return "A war is being arranged";
            string phase = LocalAllianceService.WarInPrep(war) ? "preparing" : LocalAllianceService.WarInBattle(war) ? $"{war.ourStars} - {war.theirStars} stars" : "ended";
            return $"vs [{war.enemyTag}]  ·  {phase}";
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
        warScore.text = $"<color={GreenHex}>{w.ourStars}</color>  <size=60%>vs</size>  <color={RedHex}>{w.theirStars}</color>";

        Clear(warList);
        foreach (var d in w.enemies.OrderByDescending(x => x.power))
        {
            var row = NewRow(warList, 90f, d.starsLost >= 3 ? DoneTint : RowTint);
            Face(row.avatar, d.hero, 76f);
            Show(row.title, d.name);
            var u = d.team.FirstOrDefault();
            Show(row.sub, $"Power {d.power:N0}  ·  {d.team.Count} heroes  ·  Lv {u?.level ?? 1} {(Rarity)(u?.rarity ?? 0)}");
            row.stars.SetActive(true);
            for (int i = 0; i < row.starImages.Length; i++) row.starImages[i].color = i < d.starsLost ? Color.white : Faint;
            string id = d.memberId;
            RowButton(row, "ATTACK", St.red, battle && S.WarAttacksLeft > 0 && d.starsLost < 3, () =>
            {
                var err = S.StartWarAttack(id);
                if (err != null) { Act(err); return; }
                SceneManager.LoadScene(GameScenes.Battle);
            }, 150f, 60f);
        }

        Clear(defenceFaces);
        var team = S.Defence;
        foreach (var u in team) Avatar(defenceFaces, u.hero, 86f);
        defenceNote.text = team.Count == 0
            ? $"<color={RedHex}>No defence saved.</color> Other alliances would fight your current Lineup. Save it so it's fixed even when you change your Lineup."
            : $"{team.Count} heroes, Lv {team.Max(x => x.level)} max. Other alliances fight this team in wars, and it guards temples your alliance captures.";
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
            var row = NewRow(templeList, 140f, ours ? MineTint : RowTint);
            SpriteIcon(row, HudIcons.Shield, ours ? Gold : Muted, 96f);
            Show(row.title, $"Temple of {t.name}", Gold).fontSize = 28;
            row.title.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 40f;
            Show(row.sub, t.bonus, Green).fontSize = 20;
            double hours = (DateTime.UtcNow - new DateTime(t.heldSince)).TotalHours;
            var g = t.defenders.FirstOrDefault();
            Show(row.sub2, $"Held by {(ours ? $"<color={GoldHex}>your alliance</color>" : t.holderName)} for {Buildings.Duration(hours * 3600)}  ·  guardian: {(g != null ? $"{g.name}, power {g.power:N0}" : "none")}");
            string id = t.id;
            RowButton(row, ours ? "HELD" : "CHALLENGE", St.orange, open && !ours && !S.TempleFoughtToday, () =>
            {
                var err = S.StartTempleChallenge(id);
                if (err != null) { Act(err); return; }
                SceneManager.LoadScene(GameScenes.Battle);
            }, 230f, 72f);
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
            var row = NewRow(rankList, 84f, me ? MineTint : RowTint);
            var n = Show(row.number, $"#{i + 1}", i < 3 ? Gold : Muted);
            n.fontSize = 26;
            AllianceRowView.Size(n, 70f, 40f);
            row.emblem.gameObject.SetActive(true);
            AllianceRowView.Size(row.emblem, 56f, 63f);
            row.emblem.Set(x.emblem, x.color);
            Show(row.title, $"[{x.tag}] {x.name}").fontSize = 24;
            Show(row.sub, $"Lv {x.level}  ·  {x.members.Count} members");
            Show(row.value, rankTab == 0 ? $"{x.TotalPower:N0}" : rankTab == 1 ? $"{x.war.wins} wins" : $"{x.bossDamageTotal:N0}", me ? Gold : Ink).fontSize = 24;
        }
    }
}
