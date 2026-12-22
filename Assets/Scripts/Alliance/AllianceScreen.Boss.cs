using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>The alliance boss panel: the shared HP bar, ATTACK (a real battle), and this week's damage ranking.</summary>
public partial class AllianceScreen
{
    Panel bossPanel;
    AvatarIconView bossFace;
    TMP_Text bossName, bossHp, bossEnds, bossAttackLabel, bossDesc;
    string bossRules;
    UiProgressBar bossBar;
    RectTransform bossRanking;
    Button bossAttack;

    partial void BuildPhase3(RectTransform r)
    {
        bossPanel = MakePanel(r, "BossPanel");
        var b = bossPanel.r;
        bossFace = b.Get<AvatarIconView>("face");
        bossName = b.Text("name");
        bossBar = b.Get<UiProgressBar>("hpBar");
        bossBar.SetColor(Color.white);   // the red fill sprite carries the colour
        bossHp = b.Text("hp");
        bossEnds = b.Text("ends");
        bossDesc = b.Text("desc");
        bossRules = $"Your Lineup fights the boss for {Alliance.BossRounds} rounds. Every point of damage comes off the alliance's shared HP. Beat it and the next, stronger tier appears.";
        bossAttack = b.Button("attack");
        bossAttackLabel = b.Text("attackLabel");
        bossAttack.onClick.AddListener(() =>
        {
            var err = S.StartBossAttack();
            if (err != null) { Act(err); return; }
            SceneTransition.Load(GameScenes.Battle);
        });
        bossRanking = b.Rect("ranking");
        b.Text("rewards").text = $"REWARDS\nEach attack: 20 alliance coins + 1 per 10 damage (up to 300).\nBoss defeated: +{Alliance.BossDefeatCoins} alliance coins and a gift chest for everyone who hit it.\n{Alliance.BossAttacksPerDay} attacks a day; a new boss every Monday.";

        Register("boss", Alliance.BossLevel, () => OpenPanel(bossPanel), a =>
            a.boss.maxHp > 0 ? $"{LocalAllianceService.BossName(a.boss.tier)}  ·  {Pct(a.boss.hp, a.boss.maxHp)}% HP  ·  {S.BossAttacksLeft} attacks" : "A new boss is coming");
    }

    /// <summary>On the button of an activity the player began with another alliance.</summary>
    const string OtherAlliance = "WITH ANOTHER ALLIANCE";

    static int Pct(long v, long max) => max <= 0 ? 0 : (int)Math.Ceiling(100.0 * v / max);

    partial void RefreshPhase3(AllianceInfo a)
    {
        if (!bossPanel.overlay.activeSelf) return;
        var b = a.boss;
        bossFace.Show(Hero(LocalAllianceService.BossLook(b.tier)));
        bossName.text = LocalAllianceService.BossName(b.tier);
        bossBar.Value = b.maxHp > 0 ? b.hp / (float)b.maxHp : 0f;
        bossHp.text = $"HP {b.hp:N0} / {b.maxHp:N0}";
        var now = GameClock.UtcNow;
        int toMonday = ((int)DayOfWeek.Monday - (int)now.DayOfWeek + 7) % 7;
        var reset = now.Date.AddDays(toMonday == 0 ? 7 : toMonday);
        bossEnds.text = $"new boss in {Buildings.Duration((reset - now).TotalSeconds)}";
        int left = S.BossAttacksLeft;
        string tied = S.TiedElsewhere("boss");
        bossDesc.text = tied ?? bossRules;
        Look(bossAttack, St.orange, left > 0 && tied == null);
        bossAttackLabel.text = tied != null ? OtherAlliance : left > 0 ? $"ATTACK  ·  {left} LEFT" : "NO ATTACKS LEFT TODAY";

        Clear(bossRanking);
        var list = b.hits.Where(h => h.damage > 0).OrderByDescending(h => h.damage).ToList();
        for (int i = 0; i < list.Count; i++)
        {
            var h = list[i];
            var m = a.Member(h.memberId);
            bool me = h.memberId == S.PlayerId;
            var row = NewRow(bossRanking, 72f, me ? MineTint : RowTint);
            row.GetComponent<HorizontalLayoutGroup>().spacing = 8;
            Show(row.number, (i + 1).ToString(), i < 3 ? Gold : Muted);
            Face(row.avatar, m != null ? m.hero : null, 56f);
            Show(row.title, me ? "You" : m != null ? m.name : "Former member").fontSize = 19;
            var v = Show(row.value, $"{h.damage:N0}", Ink);
            v.fontSize = 19;
            AllianceRowView.Size(v, 110f, 32f);
        }
        if (list.Count == 0) Note(bossRanking, "No hits yet this week.", 18f);
    }
}
