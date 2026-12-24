using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Mail screen in the Town (MailView prefab). System: game messages and rewards to claim. Alliance: wars, bosses and
/// members. Reports: Arena and PvP fights, with a Details popup per fight. Rows are pooled; the list rebuilds in place.
/// </summary>
public class MailScreen
{
    static readonly Color Green = new Color32(0x3E, 0x9B, 0x4F, 0xFF);
    static readonly Color Red = new Color32(0xD2, 0x45, 0x39, 0xFF);
    static readonly Color Teal = new Color32(0x2F, 0x8F, 0xA0, 0xFF);
    static readonly Color Grey = new Color32(0x8A, 0x7C, 0x6A, 0xFF);
    static readonly Color Orange = new Color32(0xD9, 0x86, 0x2F, 0xFF);
    static readonly Color Purple = new Color32(0x7A, 0x4F, 0xC8, 0xFF);
    static readonly Color RowNormal = Color.white;
    static readonly Color RowPicked = new Color32(0xFF, 0xF1, 0xCF, 0xFF);

    readonly MailView v;
    readonly RectTransform canvasRoot;
    readonly List<MailRowView> rows = new List<MailRowView>();
    readonly List<RewardTileView> tiles = new List<RewardTileView>(), reportTiles = new List<RewardTileView>();
    MailKind tab = MailKind.System;
    string picked;
    bool refreshing;

    public bool IsOpen => v.gameObject.activeSelf;
    public bool PopupOpen => v.popup.activeSelf;

    public MailScreen(RectTransform canvasRoot)
    {
        this.canvasRoot = canvasRoot;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.mail, canvasRoot, false);
        v.name = "MailScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        for (int i = 0; i < v.tabs.Length; i++)
        {
            var k = (MailKind)i;
            v.tabs[i].onClick.AddListener(() => PickTab(k));
        }
        v.claimAll.onClick.AddListener(ClaimAll);
        v.deleteRead.onClick.AddListener(DeleteRead);
        v.claim.onClick.AddListener(ClaimPicked);
        v.delete.onClick.AddListener(DeletePicked);
        v.reportDelete.onClick.AddListener(DeletePicked);
        v.details.onClick.AddListener(OpenDetails);
        v.watch.onClick.AddListener(() =>
        {
            var r = PlayerMail.Current.Find(picked)?.report;
            if (r != null) Watch(r.replay, r.mineRight, (RectTransform)v.watch.transform);
        });
        if (v.scoutCard != null)
        {
            v.scoutCard.delete.onClick.AddListener(DeletePicked);
            v.scoutCard.open = (r, attack) => World.GoTo(r.target, attack);
        }
        v.popupClose.onClick.AddListener(CloseDetails);
        v.popup.SetActive(false);
        PlayerMail.Changed += OnChanged;
        v.gameObject.SetActive(false);
        if (reopen != null)   // back from watching a replay
        {
            string id = reopen;
            reopen = null;
            Open();
            tab = MailKind.Report;
            Pick(id);
        }
    }

    static string reopen;   // the report whose replay is being watched
    bool watching;

    async void Watch(string replay, bool mineRight, RectTransform button)
    {
        if (watching) return;
        watching = true;
        string id = picked;
        string error = await Replays.Watch(replay, mineRight);
        watching = false;
        if (error == null) reopen = id;
        else if (v != null) v.callout.Say(error, button);
    }

    public void Dispose() => PlayerMail.Changed -= OnChanged;

    void OnChanged() { if (IsOpen && !refreshing) Refresh(); }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        v.popup.SetActive(false);
        // start on a tab with something waiting
        var box = PlayerMail.Current;
        tab = box.Waiting(MailKind.System) > 0 ? MailKind.System
            : box.Waiting(MailKind.Alliance) > 0 ? MailKind.Alliance
            : box.Waiting(MailKind.Report) > 0 ? MailKind.Report : MailKind.System;
        picked = null;
        Refresh();
        v.scroll.verticalNormalizedPosition = 1f;
    }

    public void Close()
    {
        v.popup.SetActive(false);
        v.callout.Hide();
        v.gameObject.SetActive(false);
    }

    public void CloseDetails() => v.popup.SetActive(false);

    void PickTab(MailKind k)
    {
        if (k == tab) return;
        tab = k;
        picked = null;
        v.callout.Hide();
        Refresh();
        v.scroll.verticalNormalizedPosition = 1f;
    }

    void Pick(string id)
    {
        picked = id;
        var box = PlayerMail.Current;
        var m = box.Find(id);
        refreshing = true;
        box.MarkRead(m);   // saves: the badges update
        refreshing = false;
        Refresh();
    }

    // ---------------------------------------------------------------- drawing

    void Refresh()
    {
        var box = PlayerMail.Current;
        var list = box.List(tab);
        if (picked == null || list.Find(m => m.id == picked) == null)
        {
            picked = list.Count > 0 ? list[0].id : null;
            if (picked != null && !list[0].read)
            {
                refreshing = true;
                box.MarkRead(list[0]);
                refreshing = false;
            }
        }

        for (int i = 0; i < v.tabs.Length; i++)
        {
            bool on = (int)tab == i;
            v.tabImages[i].sprite = on ? v.tabOn : v.tabOff;
            v.tabLabels[i].color = on ? v.tabOnText : v.tabOffText;
            int n = box.Waiting((MailKind)i);
            v.tabBadges[i].SetActive(n > 0);
            v.tabBadgeTexts[i].text = n > 99 ? "99" : n.ToString();
        }

        while (rows.Count < list.Count)
        {
            var r = UnityEngine.Object.Instantiate(v.rowTemplate, v.list, false);
            r.gameObject.SetActive(true);
            rows.Add(r);
        }
        for (int i = 0; i < rows.Count; i++)
        {
            bool show = i < list.Count;
            if (rows[i].gameObject.activeSelf != show) rows[i].gameObject.SetActive(show);
            if (show) FillRow(rows[i], list[i]);
        }
        v.empty.gameObject.SetActive(list.Count == 0);
        v.empty.text = tab == MailKind.Report ? "No battle reports yet.\nArena and PvP fights show up here."
                     : tab == MailKind.Alliance ? "No alliance mail yet." : "No mail here.";

        int claimable = box.ClaimableCount(tab);
        v.claimAll.gameObject.SetActive(tab == MailKind.System);   // only system mail carries rewards
        v.claimAllLabel.text = claimable > 0 ? $"Claim all ({claimable})" : "Claim all";
        v.claimAllImage.sprite = claimable > 0 ? v.goldButton : v.greyButton;

        var open = picked != null ? box.Find(picked) : null;
        v.letter.SetActive(open != null && open.kind != MailKind.Report);
        bool scout = open != null && open.IsScout;
        v.reportCard.SetActive(open != null && open.kind == MailKind.Report && !scout);
        if (v.scoutCard != null) v.scoutCard.gameObject.SetActive(scout);
        if (open == null) return;
        if (scout) { if (v.scoutCard != null) v.scoutCard.Show(open.scout, open.Sent); }
        else if (open.kind == MailKind.Report) FillReport(open);
        else FillLetter(open);
    }

    void FillRow(MailRowView r, MailItem m)
    {
        r.button.onClick.RemoveAllListeners();
        string id = m.id;
        r.button.onClick.AddListener(() => Pick(id));
        bool sel = m.id == picked;
        r.background.color = sel ? RowPicked : RowNormal;
        r.group.alpha = !m.read || m.Claimable || sel ? 1f : 0.72f;
        r.title.text = m.title;
        r.unread.SetActive(!m.read);
        r.reward.SetActive(m.Claimable);

        var rep = m.report;
        bool isReport = m.kind == MailKind.Report && rep != null;
        r.face.gameObject.SetActive(isReport);
        r.iconBack.gameObject.SetActive(!isReport);
        bool loot = r.loot.Show(isReport && !m.IsScout ? rep.delta : "", isReport && rep.Good ? Green : Red);
        r.title.rectTransform.offsetMax = new Vector2(loot ? -240f : -206f, r.title.rectTransform.offsetMax.y);   // the chips are wider than a delta
        r.sub.rectTransform.offsetMax = new Vector2(loot ? -240f : -150f, r.sub.rectTransform.offsetMax.y);
        r.delta.gameObject.SetActive(isReport && !m.IsScout && !loot && !string.IsNullOrEmpty(rep.delta));
        if (m.IsScout)
        {
            r.face.gameObject.SetActive(true);
            r.iconBack.gameObject.SetActive(false);
            r.face.Show(GameCatalog.Instance != null ? GameCatalog.Instance.Hero("Hamsa") : null, true, "H");
            PlayerCardPopup.Tap(r.face, null);
            r.sub.text = $"SCOUT · {m.scout.kind} · {PlayerMail.Ago(m.Sent)}";
        }
        else if (isReport)
        {
            r.face.Show(GameCatalog.Instance != null ? GameCatalog.Instance.Hero(rep.opponentHero) : null, true, Initial(rep.opponent));
            var theirs = rep.theirs;
            PlayerCardPopup.TapPerson(r.face, rep.pve, rep.opponent, rep.opponent, rep.opponentHero, "", theirs?.power ?? 0,
                theirs?.heroes?.Select(h => new HeroUse { hero = h.hero, level = h.level }));
            r.sub.text = $"{Chip(rep).text} · {rep.mode} · {PlayerMail.Ago(m.Sent)}";
            r.delta.text = rep.delta;
            r.delta.color = rep.Good ? Green : rep.outcome == MailReport.Outcome.Draw ? Grey : Red;
        }
        else
        {
            ShowIcon(r.iconBack, r.icon, r.iconTag, m);
            r.sub.text = $"{m.from} · {PlayerMail.Ago(m.Sent)}";
        }
    }

    void ShowIcon(Image back, Image icon, TMPro.TMP_Text tag, MailItem m)
    {
        bool alliance = m.kind == MailKind.Alliance;
        tag.gameObject.SetActive(alliance);
        icon.gameObject.SetActive(!alliance);
        if (alliance)
        {
            tag.text = string.IsNullOrEmpty(m.tag) ? "ALLY" : m.tag;
            back.color = m.tag == "WAR" ? Red : m.tag == "BOSS" ? Orange : m.tag == "NEW" ? Green : Purple;
        }
        else
        {
            bool arena = m.from == "Arena";
            icon.sprite = arena ? v.iconArena : m.HasRewards ? v.iconChest : v.iconMail;
            back.color = arena ? Orange : m.HasRewards ? Purple : Teal;
        }
    }

    void FillLetter(MailItem m)
    {
        ShowIcon(v.letterIcon.transform.parent.GetComponent<Image>(), v.letterIcon, v.letterTag, m);
        v.letterTitle.text = m.title;
        v.letterSub.text = $"{m.from} · {PlayerMail.Ago(m.Sent)} · {PlayerMail.Expires(m.Sent)}";
        v.letterBody.text = m.body;

        v.attachments.SetActive(m.HasRewards);
        int n = m.HasRewards ? m.items.Count : 0;
        FillTiles(tiles, v.attachmentRow, m.items, n, 150f);
        v.attachmentsLabel.text = m.received ? "REWARDS RECEIVED" : m.claimed ? "CLAIMED" : "ATTACHED";
        if (m.HasRewards)
            for (int i = 0; i < n; i++)
            {
                var cg = Fade(tiles[i].gameObject);
                cg.alpha = m.claimed && !m.received ? 0.45f : 1f;
            }

        bool claimable = m.HasRewards && !m.received;
        v.claim.gameObject.SetActive(claimable);
        // no Claim button: Delete takes its place at the right edge
        var del = (RectTransform)v.delete.transform;
        del.anchoredPosition = new Vector2(claimable ? -364f : -24f, del.anchoredPosition.y);
        v.claimLabel.text = m.claimed ? "Claimed" : "Claim";
        v.claimImage.sprite = m.claimed ? v.greyButton : v.goldButton;
    }

    void FillTiles(List<RewardTileView> pool, RectTransform row, List<MailAttachment> items, int n, float size)
    {
        while (pool.Count < n) pool.Add(UnityEngine.Object.Instantiate(v.tilePrefab, row, false));
        for (int i = 0; i < pool.Count; i++)
        {
            bool show = i < n;
            if (pool[i].gameObject.activeSelf != show) pool[i].gameObject.SetActive(show);
            if (!show) continue;
            ((RectTransform)pool[i].transform).sizeDelta = new Vector2(size, size);
            pool[i].Show(items[i].ToItem());
            if (pool[i].label != null) pool[i].label.gameObject.SetActive(false);   // too small for names: the picture says it
        }
    }

    (string text, Color color) Chip(MailReport r) => r.outcome switch
    {
        MailReport.Outcome.Win => ("WIN", Green),
        MailReport.Outcome.Loss => ("LOSS", Red),
        MailReport.Outcome.Draw => ("DRAW", Grey),
        MailReport.Outcome.DefenceHeld => ("DEFENCE HELD", Teal),
        _ => ("DEFENCE LOST", Red),
    };

    /// <summary>A report saved before powers were kept: work them out from its replay, keep them, show them.</summary>
    async void PowersFromReplay(MailItem m)
    {
        var r = m.report;
        var rec = await Replays.Load(r.replay);
        if (rec == null || r.mine.power != 0 || r.theirs.power != 0) return;
        var mineTeam = r.mineRight ? rec.right : rec.left;
        var theirTeam = r.mineRight ? rec.left : rec.right;
        r.mine.power = mineTeam.Sum(OnlineWorldService.ReportPower);
        r.theirs.power = theirTeam.Sum(OnlineWorldService.ReportPower);
        PlayerMail.Current.Save();
        if (v != null && picked == m.id) FillReport(m);
    }

    void FillReport(MailItem m)
    {
        var r = m.report;
        if (r == null) return;
        var chip = Chip(r);
        v.reportChip.color = chip.color;
        v.reportChipText.text = chip.text;
        v.reportSub.text = $"{r.mode} · {PlayerMail.Ago(m.Sent)}";
        v.reportTitle.text = m.title;
        v.reportDelta.text = r.delta;
        v.reportDelta.color = r.Good ? Green : r.outcome == MailReport.Outcome.Draw ? Grey : Red;
        bool loot = v.reportLoot.Show(r.outcome == MailReport.Outcome.DefenceLost ? r.delta : "", v.reportDelta.color, 1);   // the row says "Lost in the raid"
        int won = r.rewards != null ? r.rewards.Count : 0;   // none in older mails
        v.reportDelta.gameObject.SetActive(!loot && won == 0);   // the tiles say it all
        v.reportRewards.SetActive(won > 0);
        FillTiles(reportTiles, v.reportRewardRow, r.rewards, won, 120f);
        v.reportNote.rectTransform.offsetMax = new Vector2(v.reportNote.rectTransform.offsetMax.x, won > 0 ? -596f : loot ? -524f : -390f);   // under the tiles or the loot row
        ShowSide(r.mine, v.mineName, v.minePower, v.mineFaces, "You");
        ShowSide(r.theirs, v.theirName, v.theirPower, v.theirFaces, r.opponent);
        if (r.mine.power == 0 && r.theirs.power == 0 && !string.IsNullOrEmpty(r.replay)) PowersFromReplay(m);
        v.reportNote.text = r.simulated
            ? (r.outcome == MailReport.Outcome.Win || r.outcome == MailReport.Outcome.Loss
                ? (r.pve ? "Your squad fought out on the map, so only the lineups are known." : "Your squad fought at their castle, so only the lineups are known.")
                : "This fight ran while you were away, so only the lineups are known.")
            : r.round > 0 ? $"The fight ended in round {r.round} of {r.maxRounds}. Tap Details for each hero's damage." : "";
        bool rally = r.rally != null && r.rally.Count > 0;
        v.rallySquads.gameObject.SetActive(rally);
        if (rally)
        {
            float top = won > 0 ? 602f : 390f;
            FillRally(r.rally, -top);
            v.reportNote.text = "";
            v.reportNote.rectTransform.offsetMax = new Vector2(v.reportNote.rectTransform.offsetMax.x, -top - Mathf.Ceil(r.rally.Count / 3f) * 92f - 6f);
        }
        if (!string.IsNullOrEmpty(r.info)) v.reportNote.text = r.info + "\n" + v.reportNote.text;
        v.details.gameObject.SetActive(!r.simulated);
        v.watch.gameObject.SetActive(!string.IsNullOrEmpty(r.replay));   // a rally has one per squad; none in older mails
        var del = (RectTransform)v.reportDelete.transform;
        del.anchoredPosition = new Vector2(r.simulated ? -24f : -364f, del.anchoredPosition.y);
    }

    readonly List<RallySquadView> rallyRows = new List<RallySquadView>();

    /// <summary>Who fought in the rally: avatar (opens their card), name and damage, three to a line.</summary>
    void FillRally(List<RallySquad> squads, float top)
    {
        v.rallySquads.anchoredPosition = new Vector2(v.rallySquads.anchoredPosition.x, top);
        v.rallySquadTemplate.gameObject.SetActive(false);
        while (rallyRows.Count < squads.Count) rallyRows.Add(UnityEngine.Object.Instantiate(v.rallySquadTemplate, v.rallySquads, false));
        var cat = GameCatalog.Instance;
        for (int i = 0; i < rallyRows.Count; i++)
        {
            var row = rallyRows[i];
            row.gameObject.SetActive(i < squads.Count);
            if (i >= squads.Count) continue;
            var q = squads[i];
            row.title.text = q.name;
            row.info.text = $"{q.damage:N0} damage";
            row.faces[0].Show(cat != null ? cat.Hero(q.hero) : null, true, Initial(q.name));
            PlayerCardPopup.TapPerson(row.faces[0], q.me, q.name, q.name, q.hero, "", q.power);
            row.play.gameObject.SetActive(!string.IsNullOrEmpty(q.replay));
            row.play.onClick.RemoveAllListeners();
            row.play.onClick.AddListener(() => Watch(q.replay, false, (RectTransform)row.play.transform));
        }
    }

    static void ShowSide(ReportSide s, TMPro.TMP_Text who, TMPro.TMP_Text power, AvatarIconView[] faces, string fallback)
    {
        var cat = GameCatalog.Instance;
        who.text = s != null && !string.IsNullOrEmpty(s.name) ? s.name : fallback;
        power.text = s != null && s.power > 0 ? $"Power {s.power:N0}" : "";
        for (int i = 0; i < faces.Length; i++)
        {
            var h = s != null && s.heroes != null && i < s.heroes.Count ? s.heroes[i] : null;
            faces[i].gameObject.SetActive(h != null);
            if (h == null) continue;
            faces[i].Show(cat != null ? cat.Hero(h.hero) : null, true, Initial(h.hero));
            var cg = Fade(faces[i].gameObject);
            cg.alpha = h.fell ? 0.4f : 1f;
        }
    }

    // ---------------------------------------------------------------- details popup

    void OpenDetails()
    {
        var m = picked != null ? PlayerMail.Current.Find(picked) : null;
        var r = m?.report;
        if (r == null) return;
        var chip = Chip(r);
        v.popupHeader.color = chip.color;
        v.popupTitle.text = r.outcome switch
        {
            MailReport.Outcome.Win => "Victory",
            MailReport.Outcome.Loss => "Defeat",
            MailReport.Outcome.Draw => "Draw",
            MailReport.Outcome.DefenceHeld => "Defence held",
            _ => "Defence lost",
        };
        v.popupSub.text = $"{m.title} · {r.mode} · {PlayerMail.Ago(m.Sent)}" + (r.round > 0 ? $" · round {r.round} of {r.maxRounds}" : "");
        v.popupDelta.text = string.IsNullOrEmpty(r.delta) ? "" : r.delta.EndsWith("ELO") ? r.delta : r.delta + " pts";
        v.popupDelta.color = r.Good ? Green : r.outcome == MailReport.Outcome.Draw ? Grey : Red;
        int best = 0;
        foreach (var h in r.mine.heroes) best = Mathf.Max(best, h.damage);
        foreach (var h in r.theirs.heroes) best = Mathf.Max(best, h.damage);
        FillColumn(r.mine, v.popupMineName, v.popupMinePower, v.popupMine, "You", best);
        FillColumn(r.theirs, v.popupTheirName, v.popupTheirPower, v.popupTheirs, r.opponent, best);
        v.popupNote.text = "Damage dealt by each hero. Faded heroes fell in the fight.";
        v.popup.SetActive(true);
        v.popup.transform.SetAsLastSibling();
    }

    static void FillColumn(ReportSide s, TMPro.TMP_Text who, TMPro.TMP_Text power, MailHeroRowView[] rows, string fallback, int best)
    {
        var cat = GameCatalog.Instance;
        who.text = !string.IsNullOrEmpty(s.name) ? s.name : fallback;
        power.text = s.power > 0 ? $"Power {s.power:N0}" : "";
        int mvp = 0;
        foreach (var h in s.heroes) mvp = Mathf.Max(mvp, h.damage);
        for (int i = 0; i < rows.Length; i++)
        {
            var h = i < s.heroes.Count ? s.heroes[i] : null;
            rows[i].gameObject.SetActive(h != null);
            if (h == null) continue;
            var def = cat != null ? cat.Hero(h.hero) : null;
            rows[i].face.Show(def, true, Initial(h.hero));
            rows[i].heroName.text = (def != null ? def.displayName : h.hero) + (h.level > 0 ? $" · Lv {h.level}" : "");
            rows[i].damage.text = h.damage.ToString("N0");
            rows[i].bar.SetInstant(best > 0 ? h.damage / (float)best : 0f);
            bool isMvp = mvp > 0 && h.damage == mvp;
            rows[i].tags.text = (isMvp ? "MVP" : "") + (isMvp && h.fell ? " · " : "") + (h.fell ? "<color=#B04A3A>fallen</color>" : "");
            rows[i].group.alpha = h.fell ? 0.6f : 1f;
        }
    }

    // ---------------------------------------------------------------- actions

    async void ClaimPicked()
    {
        var box = PlayerMail.Current;
        var m = picked != null ? box.Find(picked) : null;
        if (m == null || !m.HasRewards) return;
        if (m.claimed) { v.callout.Say("Already claimed", (RectTransform)v.claim.transform); return; }
        var got = await box.ClaimAsync(m);
        if (canvasRoot == null) return;
        if (got == null) { v.callout.Say("Couldn't reach the server", (RectTransform)v.claim.transform); return; }
        if (got.Count > 0) RewardsPopup.Show(canvasRoot, RewardItem.Merge(got), "Mail rewards");
        Refresh();
    }

    async void ClaimAll()
    {
        var got = await PlayerMail.Current.ClaimAllAsync(tab);
        if (canvasRoot == null) return;
        if (got == null) { v.callout.Say("Nothing to claim", (RectTransform)v.claimAll.transform); return; }
        RewardsPopup.Show(canvasRoot, RewardItem.Merge(got), "Mail rewards");
        Refresh();
    }

    void DeleteRead()
    {
        int n = PlayerMail.Current.DeleteRead(tab);
        v.callout.Say(n == 0 ? "No read mail to delete" : n == 1 ? "1 mail deleted" : $"{n} mails deleted", (RectTransform)v.deleteRead.transform);
        picked = null;
        Refresh();
    }

    void DeletePicked()
    {
        var box = PlayerMail.Current;
        var m = picked != null ? box.Find(picked) : null;
        if (m == null) return;
        if (m.Claimable) { v.callout.Say("Claim the rewards first", (RectTransform)v.delete.transform); return; }
        box.Delete(m);
        picked = null;
        Refresh();
    }

    static CanvasGroup Fade(GameObject go)
    {
        var cg = go.GetComponent<CanvasGroup>();
        return cg != null ? cg : go.AddComponent<CanvasGroup>();
    }

    static string Initial(string s) => string.IsNullOrEmpty(s) ? "?" : s.Substring(0, 1).ToUpperInvariant();
}
