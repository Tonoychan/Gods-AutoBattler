using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Settings and member tools (leader and officers), shard donations, lending heroes, the alliance shop.</summary>
public partial class AllianceScreen
{
    // settings
    Panel settingsPanel;
    TMP_InputField setNotice, setPower;
    readonly List<EmblemView> setEmblems = new List<EmblemView>();
    readonly List<Image> setEmblemRings = new List<Image>(), setColorRings = new List<Image>();
    Chip setAnyone, setApproval;
    RectTransform applicantList, perkList;
    TMP_Text setRankNote;
    int setEmblem, setColor;
    bool setApprovalOn, settingsLoaded;
    Button settingsBtn;

    // one member
    Panel memberPanel;
    string memberId;
    AvatarIconView memberFace;
    TMP_Text memberName, memberInfo, promoteLabel, kickLabel;
    Button promoteBtn, demoteBtn, kickBtn;
    float kickArmedUntil;

    // donations and lending
    Panel donationsPanel;
    List<Chip> donationTabs;
    int donationTab;
    GameObject shardsView, lendView, lentFaceRoot;
    AvatarIconView lentFace;
    RectTransform myShardBox, shardList, offerList;
    Button requestBtn;
    TMP_Text requestLabel, shardFooter, lendInfo, lendFooter;

    // shop
    Panel shopPanel;
    RectTransform shopGrid;
    TMP_Text shopHead;

    partial void BuildPhase2(RectTransform r)
    {
        BuildPicker(r);

        // ---------------------------------------------------------------- settings
        settingsPanel = MakePanel(r, "SettingsPanel");
        var s = settingsPanel.r;
        setRankNote = s.Text("rankNote");
        setNotice = s.Get<TMP_InputField>("notice");
        setPower = s.Get<TMP_InputField>("power");
        setPower.contentType = TMP_InputField.ContentType.IntegerNumber;
        for (int i = 0; i < AllianceArt.EmblemNames.Length; i++)
        {
            int k = i;
            setEmblems.Add(s.Get<EmblemView>("emblemView" + i));
            setEmblemRings.Add(s.Image("emblem" + i));
            s.Button("emblem" + i).onClick.AddListener(() => { setEmblem = k; RefreshSettingsPicks(); });
        }
        for (int i = 0; i < AllianceArt.ColorNames.Length; i++)
        {
            int k = i;
            setColorRings.Add(s.Image("colour" + i));
            s.Button("colour" + i).onClick.AddListener(() => { setColor = k; RefreshSettingsPicks(); });
        }
        setAnyone = MakeChip(s, "anyone", () => { setApprovalOn = false; RefreshSettingsPicks(); });
        setApproval = MakeChip(s, "approval", () => { setApprovalOn = true; RefreshSettingsPicks(); });
        s.Button("save").onClick.AddListener(() =>
        {
            int.TryParse(setPower.text, out int p);
            Act(S.UpdateSettings(setNotice.text, setEmblem, setColor, setApprovalOn, p), "Settings saved");
        });
        applicantList = s.Rect("applicants");
        perkList = s.Rect("perks");

        // the members panel's SETTINGS button
        settingsBtn = membersPanel.r.Button("settings");
        settingsBtn.onClick.AddListener(() => { settingsLoaded = false; OpenPanel(settingsPanel); });

        // ---------------------------------------------------------------- one member
        memberPanel = MakePanel(r, "MemberPanel");
        var m = memberPanel.r;
        memberFace = m.Get<AvatarIconView>("face");
        memberName = m.Text("name");
        memberInfo = m.Text("info");
        promoteBtn = m.Button("promote");
        promoteLabel = m.Text("promoteLabel");
        promoteBtn.onClick.AddListener(() => Act(S.Promote(memberId)));
        demoteBtn = m.Button("demote");
        demoteBtn.onClick.AddListener(() => Act(S.Demote(memberId)));
        kickBtn = m.Button("kick");
        kickLabel = m.Text("kickLabel");
        kickBtn.onClick.AddListener(() =>
        {
            if (Time.unscaledTime > kickArmedUntil) { kickArmedUntil = Time.unscaledTime + 3f; RefreshMember(); return; }
            var err = S.Kick(memberId);
            if (err == null) memberPanel.overlay.SetActive(false);
            Act(err, "Member removed");
        });

        // ---------------------------------------------------------------- donations and lending
        donationsPanel = MakePanel(r, "DonationsPanel");
        var d = donationsPanel.r;
        donationTabs = Tabs(d, "tab", 2, i => { donationTab = i; Refresh(); });
        shardsView = d.Go("shardsView");
        requestBtn = d.Button("request");
        requestLabel = d.Text("requestLabel");
        requestBtn.onClick.AddListener(OpenShardPicker);
        myShardBox = d.Rect("mine");
        shardList = d.Rect("shards");
        shardFooter = d.Text("shardFooter");
        lendView = d.Go("lendView");
        lentFace = d.Get<AvatarIconView>("lentFace");
        lentFaceRoot = lentFace.gameObject;
        lendInfo = d.Text("lendInfo");
        d.Button("chooseLend").onClick.AddListener(OpenLendPicker);
        offerList = d.Rect("offers");
        lendFooter = d.Text("lendFooter");

        // ---------------------------------------------------------------- shop
        shopPanel = MakePanel(r, "ShopPanel");
        shopHead = shopPanel.r.Text("head");
        shopGrid = shopPanel.r.Rect("grid");

        Register("donations", 1, () => OpenPanel(donationsPanel), a =>
        {
            int open = a.shardRequests.Count(x => x.memberId != S.PlayerId);
            return $"{open} shard request{(open == 1 ? "" : "s")}  ·  lend a hero";
        });
        Register("shop", 1, () => OpenPanel(shopPanel), a => $"Spend alliance coins  ·  {Alliance.ShopSlots(a.level)} items");
    }

    partial void RefreshPhase2(AllianceInfo a)
    {
        var rank = S.MyRank;
        settingsBtn.gameObject.SetActive(rank != AllianceRank.Member);
        if (a.applicants.Count > 0 && rank != AllianceRank.Member) membersSub.text += $"  ·  {a.applicants.Count} applying";
        if (settingsPanel.overlay.activeSelf) RefreshSettings(a);
        if (memberPanel.overlay.activeSelf) RefreshMember();
        if (donationsPanel.overlay.activeSelf) RefreshDonations(a);
        if (shopPanel.overlay.activeSelf) RefreshShop(a);
    }

    // ================================================================ settings

    void RefreshSettings(AllianceInfo a)
    {
        if (!settingsLoaded)
        {
            settingsLoaded = true;
            setNotice.text = a.notice;
            setPower.text = a.minPower.ToString();
            setEmblem = a.emblem;
            setColor = a.color;
            setApprovalOn = a.approval;
        }
        var rank = S.MyRank;
        setRankNote.text = rank == AllianceRank.Leader ? "You are the Leader" : "You are an Officer: you can change the notice";
        RefreshSettingsPicks();

        Clear(applicantList);
        if (a.applicants.Count == 0) Note(applicantList, a.approval ? "No one is applying right now." : "Anyone can join, so no applications.", 19f);
        foreach (var ap in a.applicants.Take(4))
        {
            var row = NewRow(applicantList, 76f);
            Face(row.avatar, ap.hero, 64f);
            Show(row.title, ap.name).fontSize = 21;
            Show(row.sub, $"Power {ap.power:N0}{(ap.power < a.minPower ? "  · below minimum" : "")}", ap.power < a.minPower ? Red : Muted);
            string id = ap.id;
            SetButton(row.button2, row.button2Label, "REJECT", St.red, true, () => Act(S.Reject(id)), 112f, 52f);
            RowButton(row, "ACCEPT", St.green, true, () => Act(S.Accept(id)), 120f, 52f);
        }

        Clear(perkList);
        foreach (var (level, text) in Alliance.Perks)
        {
            bool has = a.level >= level;
            Note(perkList, $"Lv {level}{(level == 7 ? "+" : "")}   {text}", 18f, has ? Green : a.level + 1 == level ? Gold : LockedInk);
        }
    }

    void RefreshSettingsPicks()
    {
        for (int i = 0; i < setEmblems.Count; i++)
        {
            setEmblems[i].Set(i, setColor);
            setEmblemRings[i].sprite = i == setEmblem ? St.ringOn : St.ringOff;
        }
        for (int i = 0; i < setColorRings.Count; i++) setColorRings[i].color = i == setColor ? Ink : Faint;
        StyleChip(setAnyone, !setApprovalOn);
        StyleChip(setApproval, setApprovalOn);
    }

    // ================================================================ one member

    void OpenMember(string id)
    {
        memberId = id;
        kickArmedUntil = 0f;
        OpenPanel(memberPanel);
        RefreshMember();
    }

    void RefreshMember()
    {
        var a = S.Mine;
        var m = a?.Member(memberId);
        if (m == null) { memberPanel.overlay.SetActive(false); return; }
        memberFace.Show(Hero(m.hero));
        string cardId = "m:" + a.id + ":" + m.id;   // the same id their chat lines use
        PlayerCardPopup.Tap(memberFace, m.isPlayer ? (Action)null : () => PlayerCardPopup.OpenPerson(canvasRoot, cardId, m.name, m.hero, a.tag, m.power));
        memberName.text = m.name;
        memberInfo.text = $"{m.rank}  ·  Power {m.power:N0}  ·  {m.weeklyPoints:N0} pts this week\n{Seen(m)}";
        var me = S.MyRank;
        promoteBtn.gameObject.SetActive(me == AllianceRank.Leader);
        promoteLabel.text = m.rank == AllianceRank.Officer ? "MAKE LEADER" : "MAKE OFFICER";
        demoteBtn.gameObject.SetActive(me == AllianceRank.Leader && m.rank == AllianceRank.Officer);
        kickBtn.gameObject.SetActive(me > m.rank);
        kickLabel.text = Time.unscaledTime < kickArmedUntil ? "TAP AGAIN TO REMOVE" : "REMOVE FROM ALLIANCE";
    }

    // ================================================================ donations

    void RefreshDonations(AllianceInfo a)
    {
        StyleTabs(donationTabs, donationTab);
        shardsView.SetActive(donationTab == 0);
        lendView.SetActive(donationTab == 1);
        var inv = PlayerInventory.Current;
        if (donationTab == 0)
        {
            Clear(myShardBox);
            var mine = a.shardRequests.Find(x => x.memberId == S.PlayerId);
            double cd = S.ShardRequestCooldown;
            Look(requestBtn, St.orange, cd <= 0);
            requestLabel.text = cd > 0 ? $"NEXT IN {Buildings.Duration(cd)}" : "REQUEST SHARDS";
            if (mine == null)
                Note(myShardBox, cd > 0 ? "Your last request is complete." : "Ask your allies for shards of a hero or skill you are collecting.");
            else
            {
                var row = NewRow(myShardBox, 96f, MineTint);
                ItemIcon(row, mine.item, mine.skill);
                Show(row.title, $"{ItemName(mine.item, mine.skill)} shards");
                ShowBar(row, mine.got / (float)mine.max, Green);
                Show(row.sub2, $"{mine.got} / {mine.max} received  ·  they go straight to your backpack");
            }

            Clear(shardList);
            var others = a.shardRequests.Where(x => x.memberId != S.PlayerId).ToList();
            foreach (var rq in others)
            {
                var m = a.Member(rq.memberId);
                int have = rq.skill ? inv.SkillShards(rq.item) : inv.HeroShards(rq.item);
                var row = NewRow(shardList, 96f);
                ItemIcon(row, rq.item, rq.skill);
                Show(row.title, $"{(m != null ? m.name : "?")}  <color={SoftHex}>· {ItemName(rq.item, rq.skill)} {(rq.skill ? "skill" : "hero")} shards</color>");
                ShowBar(row, rq.got / (float)rq.max, Gold);
                Show(row.sub2, $"{rq.got} / {rq.max}  ·  you have {have}", have > 0 ? Green : Muted);
                string id = rq.id;
                double wait = S.DonateCooldown;
                RowButton(row, have <= 0 ? "NONE SPARE" : wait > 0 ? Buildings.Duration(wait) : "DONATE 1", St.green, have > 0 && wait <= 0,
                          () => Act(S.Donate(id), $"Donated: +{Alliance.CoinsPerDonation} alliance coins"), 210f, 64f);
            }
            if (others.Count == 0) Note(shardList, "No one is asking for shards right now.");
            double next = S.DonateCooldown;
            shardFooter.text = $"{(next > 0 ? $"Next donation in {Buildings.Duration(next)}" : "You can donate 1 shard now")} (1 every {Alliance.DonateHours:0} hours)  ·  each donation: +{Alliance.CoinsPerDonation} alliance coins, +{Alliance.PointsPerDonation} points  ·  one request every {Alliance.ShardRequestHours:0} hours";
            return;
        }

        // lending
        string lent = S.LentHero;
        lentFaceRoot.SetActive(lent != null);
        if (lent != null)
        {
            lentFace.Show(Hero(lent));
            var e = PlayerHeroes.Current.Hero(lent);
            lendInfo.text = $"{ItemName(lent, false)}  Lv {e.level} {e.rarity}\nUsed {S.LentUsesToday} / {Alliance.LendUsesPerDay} times today\n<color={GreenHex}>+{Alliance.LendCoins} alliance coins each use</color>";
        }
        else lendInfo.text = "Lend one of your heroes: each time an ally fights with it you earn alliance coins.";

        Clear(offerList);
        var borrowed = S.Borrowed;
        foreach (var o in S.LoanOffers())
        {
            var row = NewRow(offerList, 90f, borrowed != null && borrowed.memberId == o.memberId ? DoneTint : RowTint);
            ItemIcon(row, o.hero, false);
            Show(row.title, $"{ItemName(o.hero, false)}  Lv {o.level} {(Rarity)o.rarity}");
            Show(row.sub, $"from {o.memberName}");
            string id = o.memberId;
            RowButton(row, "BORROW", St.green, borrowed == null && S.BorrowsLeftToday > 0,
                      () => Act(S.Borrow(id), "Borrowed: it joins your next campaign battle"), 170f, 60f);
        }
        lendFooter.text = borrowed != null
            ? $"<color={GreenHex}>{ItemName(borrowed.hero, false)} (from {borrowed.memberName}) joins your next campaign battle.</color>"
            : $"Borrows left today: {S.BorrowsLeftToday} / {Alliance.BorrowsPerDay}. A borrowed hero fights in your next campaign battle only, in a free cell.";
    }

    void OpenShardPicker()
    {
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;
        var items = inv.OwnedHeroes(cat)   // only heroes and skills the player owns (the server checks it too)
            .Select(h => new PickItem { id = h.name, label = $"{h.displayName}  <size=75%><color={SoftHex}>hero</color></size>", sub = $"For star-ups  ·  you have {inv.HeroShards(h.name)} shards", enabled = true })
            .OrderByDescending(p => inv.HeroShards(p.id))
            .Concat(inv.OwnedSkills(cat)
                .Select(x => new PickItem { id = x.name, skill = true, label = $"{x.DisplayName}  <size=75%><color={SoftHex}>skill</color></size>", sub = $"For upgrades  ·  you have {inv.SkillShards(x.name)} shards", enabled = true })
                .OrderByDescending(p => inv.SkillShards(p.id)))
            .ToList();
        if (items.Count == 0) { toast?.Invoke("You have no heroes or skills yet"); return; }
        OpenPicker("REQUEST SHARDS", $"Allies send up to {Alliance.ShardRequestSize} shards. Your heroes first, then your skills.", items,
            id => Act(S.RequestShards(id, cat.Hero(id) == null), "Request posted"));
    }

    void OpenLendPicker()
    {
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;
        var items = inv.OwnedHeroes(cat)
            .Select(h => { var e = PlayerHeroes.Current.Hero(h.name); return new PickItem { id = h.name, label = h.displayName, sub = $"Lv {e.level}  ·  {e.rarity}", stars = (int)e.rarity + 1, enabled = true }; })
            .ToList();
        if (items.Count == 0) { toast?.Invoke("You have no heroes to lend yet"); return; }
        OpenPicker("LEND A HERO", "Allies can borrow this hero for one battle at a time.", items, id => Act(S.Lend(id), "Hero lent"));
    }

    // ================================================================ shop

    void RefreshShop(AllianceInfo a)
    {
        var now = DateTime.UtcNow;
        shopHead.text = $"New stock in {Buildings.Duration((now.Date.AddDays(1) - now).TotalSeconds)}  ·  you have <color={GreenHex}>{S.Coins:N0} alliance coins</color>  ·  more items at alliance levels {Alliance.ExpeditionLevel} and {Alliance.TempleLevel}";
        Clear(shopGrid);
        foreach (var it in S.Shop())
        {
            bool locked = a.level < it.unlockLevel, sold = it.bought >= it.stock;
            var card = Reuse(shopGrid, UiScreens.Instance.shopCard);
            card.background.color = locked ? new Color(1f, 1f, 1f, 0.5f) : Color.white;
            bool skill = it.kind == "skillShards";
            bool hero = !string.IsNullOrEmpty(it.item) && !skill;
            card.avatar.gameObject.SetActive(hero);
            card.icon.gameObject.SetActive(!hero);
            if (hero) card.avatar.Show(Hero(it.item), !locked);
            else if (skill && !string.IsNullOrEmpty(it.item)) SkillsScreen.SetIcon(card.icon, GameCatalog.Instance.Skill(it.item), !locked);
            else
            {
                card.icon.sprite = it.kind == "coins" ? St.coinIcon : it.kind == "skillShards" ? St.skillShardIcon : St.heroShardIcon;
                card.icon.color = locked ? new Color(1f, 1f, 1f, 0.5f) : Color.white;
            }
            card.itemName.text = it.name;
            card.itemName.color = locked ? LockedInk : Ink;
            card.note.text = locked ? $"Alliance level {it.unlockLevel}" : $"{it.note}\n{it.stock - it.bought} left today";
            string id = it.id;
            SetButton(card.button, card.buttonLabel, locked ? "LOCKED" : sold ? "SOLD OUT" : $"{it.price:N0} AC", St.orange,
                      !locked && !sold && S.Coins >= it.price, () => Act(S.Buy(id), $"Bought {it.name}"), 250f, 60f);
        }
    }
}
