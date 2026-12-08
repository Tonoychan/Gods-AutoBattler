using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>The alliance boss panel: the shared HP bar, ATTACK (a real battle), and this week's damage ranking.</summary>
public partial class AllianceScreen
{
    Panel bossPanel;
    Image bossFace;
    TMP_Text bossName, bossHp, bossEnds, bossAttackLabel;
    RectTransform bossBarHost, bossRanking;
    Button bossAttack;

    partial void BuildPhase3(RectTransform r)
    {
        bossPanel = MakePanel(r, "ALLIANCE BOSS", out var w);
        var left = Box(w, new Vector2(40f, -110f), new Vector2(760f, 710f), new Color(0.36f, 0.08f, 0.12f, 0.45f));
        var glow = SummonArt.Deco(left, "Glow", SummonArt.Glow, new Color(1f, 0.25f, 0.3f, 0.55f), new Vector2(420f, 420f), Vector2.zero);
        At(glow.rectTransform, Top, new Vector2(0f, 10f), new Vector2(420f, 420f));
        bossFace = AllianceArt.Face(left, Top, new Vector2(0f, -40f), 250f, new Color(1f, 0.45f, 0.4f), out _);
        bossFace.color = new Color(1f, 0.75f, 0.75f);
        bossName = T(left, "", 40, TitleGold, Top, new Vector2(0f, -304f), new Vector2(700f, 54f), TextAlignmentOptions.Center, true);
        bossBarHost = At(UiKit.Make("Bar", left), Top, new Vector2(0f, -370f), new Vector2(680f, 26f));
        bossHp = T(left, "", 20, Muted, TopLeft, new Vector2(40f, -404f), new Vector2(400f, 30f));
        bossEnds = T(left, "", 20, Muted, TopRight, new Vector2(-40f, -404f), new Vector2(300f, 30f), TextAlignmentOptions.Right);
        T(left, $"Your Lineup fights the boss for {Alliance.BossRounds} rounds. Every point of damage comes off the alliance's shared HP. Beat it and the next, stronger tier appears.",
            19, new Color(0.95f, 0.88f, 0.9f), Top, new Vector2(0f, -450f), new Vector2(680f, 80f), TextAlignmentOptions.Center);
        bossAttack = Btn(left, "ATTACK", true, () =>
        {
            var err = S.StartBossAttack();
            if (err != null) { Act(err); return; }
            SceneManager.LoadScene(GameScenes.Battle);
        }, Bottom, new Vector2(0f, 34f), new Vector2(420f, 84f), 28f);
        bossAttackLabel = bossAttack.GetComponentInChildren<TMP_Text>();

        var right = Box(w, new Vector2(820f, -110f), new Vector2(440f, 710f), new Color(0f, 0f, 0f, 0.2f));
        T(right, "DAMAGE THIS WEEK", 18, Muted, TopLeft, new Vector2(24f, -18f), new Vector2(380f, 28f), TextAlignmentOptions.Left, true);
        var ra = UiKit.Make("Ranking", right);
        UiKit.Stretch(ra, 14, 54, 14, 200);
        bossRanking = UiKit.ScrollArea(ra, false, out _);
        Vertical(bossRanking, 6);
        T(right, $"<b>REWARDS</b>\nEach attack: 20 alliance coins + 1 per 10 damage (up to 300).\nBoss defeated: +{Alliance.BossDefeatCoins} alliance coins and a gift chest for everyone who hit it.\n{Alliance.BossAttacksPerDay} attacks a day; a new boss every Monday.",
            16, Muted, BottomLeft, new Vector2(24f, 18f), new Vector2(392f, 176f));

        Register("boss", Alliance.BossLevel, () => OpenPanel(bossPanel), a =>
            a.boss.maxHp > 0 ? $"{LocalAllianceService.BossName(a.boss.tier)}  ·  {Pct(a.boss.hp, a.boss.maxHp)}% HP  ·  {S.BossAttacksLeft} attacks" : "A new boss is coming");
    }

    static int Pct(long v, long max) => max <= 0 ? 0 : (int)Math.Ceiling(100.0 * v / max);

    partial void RefreshPhase3(AllianceInfo a)
    {
        if (!bossPanel.overlay.activeSelf) return;
        var b = a.boss;
        bossFace.sprite = AllianceArt.FaceOf(LocalAllianceService.BossLook(b.tier));
        bossName.text = LocalAllianceService.BossName(b.tier);
        Clear(bossBarHost);
        Bar(bossBarHost, Center, Vector2.zero, new Vector2(680f, 26f), b.maxHp > 0 ? b.hp / (float)b.maxHp : 0f, new Color(1f, 0.36f, 0.36f));
        bossHp.text = $"HP {b.hp:N0} / {b.maxHp:N0}";
        var now = DateTime.UtcNow;
        int toMonday = ((int)DayOfWeek.Monday - (int)now.DayOfWeek + 7) % 7;
        var reset = now.Date.AddDays(toMonday == 0 ? 7 : toMonday);
        bossEnds.text = $"new boss in {Buildings.Duration((reset - now).TotalSeconds)}";
        int left = S.BossAttacksLeft;
        bossAttack.interactable = left > 0;
        bossAttackLabel.text = left > 0 ? $"ATTACK  ·  {left} LEFT" : "NO ATTACKS LEFT TODAY";

        Clear(bossRanking);
        var list = b.hits.Where(h => h.damage > 0).OrderByDescending(h => h.damage).ToList();
        for (int i = 0; i < list.Count; i++)
        {
            var h = list[i];
            var m = a.Member(h.memberId);
            bool me = h.memberId == S.PlayerId;
            var row = ListRow(bossRanking, 64f, me ? new Color(1f, 0.82f, 0.48f, 0.14f) : (Color?)null);
            T(row, (i + 1).ToString(), 20, Gold, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(34f, 30f), TextAlignmentOptions.Center, true);
            var f = AllianceArt.Face(row, new Vector2(0f, 0.5f), new Vector2(46f, 0f), 46f, Gold, out _);
            f.sprite = AllianceArt.FaceOf(m != null ? m.hero : "");
            T(row, me ? "You" : m != null ? m.name : "Former member", 19, Color.white, new Vector2(0f, 0.5f), new Vector2(102f, 0f), new Vector2(170f, 30f), TextAlignmentOptions.Left, true);
            T(row, $"{h.damage:N0}", 19, Color.white, new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(130f, 30f), TextAlignmentOptions.Right, true);
        }
        if (list.Count == 0) UiKit.Height(T(bossRanking, "No hits yet this week.", 18, Muted, Center, Vector2.zero, new Vector2(380f, 30f)).rectTransform, 40f);
    }
}
