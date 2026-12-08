using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>Settings and member tools (leader and officers), shard donations, lending heroes, the alliance shop.</summary>
public partial class AllianceScreen
{
    // settings
    Panel settingsPanel;
    TMP_InputField setNotice, setPower;
    readonly List<(Image shield, Image icon)> setEmblems = new List<(Image, Image)>();
    readonly List<Image> setEmblemRings = new List<Image>(), setColorRings = new List<Image>();
    Chip setAnyone, setApproval;
    RectTransform applicantList, perkList;
    TMP_Text setRankNote;
    int setEmblem, setColor;
    bool setApprovalOn;
    Button settingsBtn;

    // one member
    Panel memberPanel;
    string memberId;
    Image memberFace;
    TMP_Text memberName, memberInfo;
    Button promoteBtn, demoteBtn, kickBtn;
    float kickArmedUntil;

    // donations and lending
    Panel donationsPanel;
    List<Chip> donationTabs;
    int donationTab;
    GameObject shardsView, lendView;
    RectTransform myShardBox, shardList, offerList;
    Button requestBtn;
    TMP_Text shardFooter, lendInfo, lendFooter;
    RectTransform lentFace;

    // shop
    Panel shopPanel;
    RectTransform shopGrid;
    TMP_Text shopHead;

    partial void BuildPhase2(RectTransform r)
    {
        BuildPicker(r);

        // ---------------------------------------------------------------- settings
        settingsPanel = MakePanel(r, "SETTINGS", out var sw);
        setRankNote = T(sw, "", 20, Muted, TopLeft, new Vector2(330f, -48f), new Vector2(600f, 30f));
        var left = Box(sw, new Vector2(40f, -110f), new Vector2(620f, 710f), new Color(0f, 0f, 0f, 0.2f));
        Label(left, "Notice", new Vector2(24f, -20f));
        setNotice = Field(left, new Vector2(24f, -56f), new Vector2(572f, 130f), "Welcome! Help each other and have fun.", 140, true);
        Label(left, "Emblem (leader)", new Vector2(24f, -206f));
        for (int i = 0; i < AllianceArt.EmblemNames.Length; i++)
        {
            int k = i;
            var cell = At(UiKit.Make("E", left), TopLeft, new Vector2(24f + i * 70f, -242f), new Vector2(62f, 62f));
            setEmblemRings.Add(Rounded(cell, new Color(1f, 1f, 1f, 0.06f), 14f));
            Clickable(cell, () => { setEmblem = k; RefreshSettingsPicks(); }, 1.05f);
            setEmblems.Add(AllianceArt.Emblem(cell, Center, Vector2.zero, 44f));
        }
        Label(left, "Colour (leader)", new Vector2(24f, -322f));
        for (int i = 0; i < 6; i++)
        {
            int k = i;
            var dot = At(UiKit.Make("C", left), TopLeft, new Vector2(24f + i * 70f, -358f), new Vector2(56f, 56f));
            setColorRings.Add(Rounded(dot, Color.white, 28f));
            var inner = At(UiKit.Make("Fill", dot), Center, Vector2.zero, new Vector2(46f, 46f));
            Rounded(inner, AllianceArt.ColorOf(i), 23f);
            Clickable(dot, () => { setColor = k; RefreshSettingsPicks(); }, 1.05f);
        }
        Label(left, "Who can join (leader)", new Vector2(24f, -434f));
        setAnyone = MakeChip(left, "Anyone", Vector2.zero, new Vector2(270f, 50f), () => { setApprovalOn = false; RefreshSettingsPicks(); }, 20f, TopLeft, new Vector2(24f, -470f));
        setApproval = MakeChip(left, "Approval", Vector2.zero, new Vector2(270f, 50f), () => { setApprovalOn = true; RefreshSettingsPicks(); }, 20f, TopLeft, new Vector2(310f, -470f));
        Label(left, "Minimum power (leader)", new Vector2(24f, -540f));
        setPower = Field(left, new Vector2(24f, -576f), new Vector2(240f, 60f), "0", 7, false);
        setPower.contentType = TMP_InputField.ContentType.IntegerNumber;
        Btn(left, "SAVE", true, () =>
        {
            int.TryParse(setPower.text, out int p);
            Act(S.UpdateSettings(setNotice.text, setEmblem, setColor, setApprovalOn, p), "Settings saved");
        }, TopLeft, new Vector2(300f, -572f), new Vector2(296f, 68f), 24f);

        var right = Box(sw, new Vector2(680f, -110f), new Vector2(580f, 710f), new Color(0f, 0f, 0f, 0.2f));
        T(right, "APPLICANTS", 18, Muted, TopLeft, new Vector2(24f, -18f), new Vector2(400f, 28f), TextAlignmentOptions.Left, true);
        applicantList = At(UiKit.Make("Applicants", right), TopLeft, new Vector2(20f, -54f), new Vector2(540f, 330f));
        Vertical(applicantList, 8);
        T(right, "LEVEL PERKS", 18, Muted, TopLeft, new Vector2(24f, -400f), new Vector2(400f, 28f), TextAlignmentOptions.Left, true);
        perkList = At(UiKit.Make("Perks", right), TopLeft, new Vector2(20f, -436f), new Vector2(540f, 260f));
        Vertical(perkList, 2);

        // the members panel gets a SETTINGS button
        settingsBtn = Btn(membersPanel.win, "SETTINGS", true, () => { settingsLoaded = false; OpenPanel(settingsPanel); }, TopRight, new Vector2(-110f, -26f), new Vector2(230f, 60f), 22f);

        // ---------------------------------------------------------------- one member
        memberPanel = MakePanel(r, "MEMBER", out var mw, new Vector2(760f, 520f));
        memberFace = AllianceArt.Face(mw, TopLeft, new Vector2(40f, -110f), 120f, Gold, out _);
        memberName = T(mw, "", 34, Color.white, TopLeft, new Vector2(186f, -116f), new Vector2(520f, 46f), TextAlignmentOptions.Left, true);
        memberInfo = T(mw, "", 20, Muted, TopLeft, new Vector2(186f, -168f), new Vector2(520f, 70f));
        promoteBtn = Btn(mw, "PROMOTE", true, () => Act(S.Promote(memberId)), TopLeft, new Vector2(40f, -280f), new Vector2(330f, 70f));
        demoteBtn = Btn(mw, "DEMOTE", false, () => Act(S.Demote(memberId)), TopLeft, new Vector2(390f, -280f), new Vector2(330f, 70f));
        kickBtn = Btn(mw, "REMOVE FROM ALLIANCE", false, () =>
        {
            if (Time.unscaledTime > kickArmedUntil) { kickArmedUntil = Time.unscaledTime + 3f; RefreshMember(); return; }
            var err = S.Kick(memberId);
            if (err == null) memberPanel.overlay.SetActive(false);
            Act(err, "Member removed");
        }, TopLeft, new Vector2(40f, -370f), new Vector2(680f, 70f));
        T(mw, "Leader: promote, demote, remove anyone, hand over leadership.  Officers: remove Members, accept applicants, edit the notice.", 17, Muted, BottomLeft, new Vector2(40f, 20f), new Vector2(680f, 50f));

        // ---------------------------------------------------------------- donations and lending
        donationsPanel = MakePanel(r, "DONATIONS", out var dw);
        donationTabs = Tabs(dw, new[] { "SHARDS", "LEND A HERO" }, i => { donationTab = i; Refresh(); }, -56f);
        shardsView = UiKit.Make("Shards", dw).gameObject;
        UiKit.Stretch((RectTransform)shardsView.transform);
        var sv = (RectTransform)shardsView.transform;
        T(sv, "Your request", 24, Gold, TopLeft, new Vector2(40f, -110f), new Vector2(500f, 34f), TextAlignmentOptions.Left, true);
        requestBtn = Btn(sv, "REQUEST SHARDS", true, OpenShardPicker, TopRight, new Vector2(-40f, -100f), new Vector2(300f, 60f));
        myShardBox = At(UiKit.Make("Mine", sv), TopLeft, new Vector2(40f, -172f), new Vector2(1220f, 96f));
        T(sv, "Allies need shards", 24, Gold, TopLeft, new Vector2(40f, -290f), new Vector2(500f, 34f), TextAlignmentOptions.Left, true);
        shardList = ListArea(sv, 40, 336, 40, 70);
        shardFooter = T(sv, "", 19, Muted, BottomLeft, new Vector2(40f, 22f), new Vector2(1220f, 30f));

        lendView = UiKit.Make("Lend", dw).gameObject;
        UiKit.Stretch((RectTransform)lendView.transform);
        var lv = (RectTransform)lendView.transform;
        var lbox = Box(lv, new Vector2(40f, -110f), new Vector2(420f, 680f), new Color(0f, 0f, 0f, 0.2f));
        T(lbox, "YOUR LOAN", 18, Muted, TopLeft, new Vector2(24f, -18f), new Vector2(370f, 28f), TextAlignmentOptions.Left, true);
        lentFace = At(UiKit.Make("LentFace", lbox), Top, new Vector2(0f, -60f), new Vector2(170f, 170f));
        lendInfo = T(lbox, "", 21, Color.white, Top, new Vector2(0f, -250f), new Vector2(370f, 150f), TextAlignmentOptions.Top);
        Btn(lbox, "CHOOSE HERO TO LEND", true, OpenLendPicker, Bottom, new Vector2(0f, 30f), new Vector2(370f, 66f), 20f);
        T(lv, "BORROW FOR YOUR NEXT CAMPAIGN BATTLE", 18, Muted, TopLeft, new Vector2(490f, -110f), new Vector2(770f, 28f), TextAlignmentOptions.Left, true);
        offerList = ListArea(lv, 490, 150, 40, 70);
        lendFooter = T(lv, "", 19, Muted, BottomLeft, new Vector2(490f, 22f), new Vector2(770f, 40f));

        // ---------------------------------------------------------------- shop
        shopPanel = MakePanel(r, "ALLIANCE SHOP", out var pw);
        shopHead = T(pw, "", 20, Muted, TopLeft, new Vector2(40f, -96f), new Vector2(1100f, 30f));
        shopGrid = At(UiKit.Make("Grid", pw), TopLeft, new Vector2(40f, -146f), new Vector2(1220f, 680f));
        var g = shopGrid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(290f, 320f);
        g.spacing = new Vector2(20f, 20f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 4;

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

    bool settingsLoaded;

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
        if (a.applicants.Count == 0)
            UiKit.Height(T(applicantList, a.approval ? "No one is applying right now." : "Anyone can join, so no applications.", 19, Muted, Center, Vector2.zero, new Vector2(500f, 30f)).rectTransform, 40f);
        foreach (var ap in a.applicants)
        {
            var row = ListRow(applicantList, 74f);
            var f = AllianceArt.Face(row, new Vector2(0f, 0.5f), new Vector2(12f, 0f), 54f, Gold, out _);
            f.sprite = AllianceArt.FaceOf(ap.hero);
            T(row, ap.name, 21, Color.white, TopLeft, new Vector2(78f, -8f), new Vector2(220f, 30f), TextAlignmentOptions.Left, true);
            T(row, $"Power {ap.power:N0}{(ap.power < a.minPower ? "  · below minimum" : "")}", 16, ap.power < a.minPower ? new Color(1f, 0.6f, 0.5f) : Muted, TopLeft, new Vector2(78f, -40f), new Vector2(230f, 26f));
            string id = ap.id;
            var acc = Btn(row, "ACCEPT", false, () => Act(S.Accept(id)), new Vector2(1f, 0.5f), new Vector2(-124f, 0f), new Vector2(110f, 50f), 17f);
            GreenBtnLook(acc, true);
            Btn(row, "REJECT", false, () => Act(S.Reject(id)), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(110f, 50f), 17f);
        }

        Clear(perkList);
        foreach (var (level, text) in Alliance.Perks)
        {
            bool has = a.level >= level;
            var t = T(perkList, $"<b>Lv {level}{(level == 7 ? "+" : "")}</b>   {text}", 18, has ? Green : a.level + 1 == level ? Gold : LockedInk, TopLeft, Vector2.zero, new Vector2(520f, 30f));
            UiKit.Height(t.rectTransform, 32f);
        }
    }

    void RefreshSettingsPicks()
    {
        bool leader = S.MyRank == AllianceRank.Leader;
        for (int i = 0; i < setEmblems.Count; i++)
        {
            AllianceArt.SetEmblem(setEmblems[i], i, setColor);
            setEmblemRings[i].color = i == setEmblem ? Gold : new Color(1f, 1f, 1f, leader ? 0.06f : 0.02f);
        }
        for (int i = 0; i < setColorRings.Count; i++) setColorRings[i].color = i == setColor ? Color.white : new Color(1f, 1f, 1f, 0.12f);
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
        memberFace.sprite = AllianceArt.FaceOf(m.hero);
        memberName.text = m.name;
        memberInfo.text = $"{m.rank}  ·  Power {m.power:N0}  ·  {m.weeklyPoints:N0} pts this week\n{Seen(m)}";
        var me = S.MyRank;
        bool above = me > m.rank;
        promoteBtn.gameObject.SetActive(me == AllianceRank.Leader);
        promoteBtn.GetComponentInChildren<TMP_Text>().text = m.rank == AllianceRank.Officer ? "MAKE LEADER" : "MAKE OFFICER";
        demoteBtn.gameObject.SetActive(me == AllianceRank.Leader && m.rank == AllianceRank.Officer);
        kickBtn.gameObject.SetActive(above);
        kickBtn.GetComponentInChildren<TMP_Text>().text = Time.unscaledTime < kickArmedUntil ? "TAP AGAIN TO REMOVE" : "REMOVE FROM ALLIANCE";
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
            requestBtn.interactable = cd <= 0;
            requestBtn.GetComponentInChildren<TMP_Text>().text = cd > 0 ? $"NEXT IN {Buildings.Duration(cd)}" : "REQUEST SHARDS";
            var box = At(UiKit.Make("Box", myShardBox), TopLeft, Vector2.zero, new Vector2(1220f, 92f));
            Rounded(box, new Color(1f, 0.54f, 0.17f, 0.12f), 20f);
            if (mine == null)
                T(box, cd > 0 ? "Your last request is complete." : "Ask your allies for shards of a hero or skill you are collecting.", 20, Muted, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(1100f, 34f));
            else
            {
                ItemIcon(box, new Vector2(0f, 0.5f), new Vector2(16f, 0f), 64f, mine.item, mine.skill);
                T(box, $"{ItemName(mine.item, mine.skill)} shards", 22, Color.white, TopLeft, new Vector2(96f, -10f), new Vector2(600f, 32f), TextAlignmentOptions.Left, true);
                Bar(box, TopLeft, new Vector2(96f, -48f), new Vector2(560f, 12f), mine.got / (float)mine.max, Green);
                T(box, $"{mine.got} / {mine.max} received  ·  they go straight to your backpack", 17, Muted, TopLeft, new Vector2(96f, -62f), new Vector2(800f, 26f));
            }

            Clear(shardList);
            var others = a.shardRequests.Where(x => x.memberId != S.PlayerId).ToList();
            foreach (var r in others)
            {
                var m = a.Member(r.memberId);
                int have = r.skill ? inv.SkillShards(r.item) : inv.HeroShards(r.item);
                var row = ListRow(shardList, 92f);
                ItemIcon(row, new Vector2(0f, 0.5f), new Vector2(16f, 0f), 64f, r.item, r.skill);
                T(row, $"{(m != null ? m.name : "?")}  <color=#cbb8f0>· {ItemName(r.item, r.skill)} {(r.skill ? "skill" : "hero")} shards</color>", 22, Color.white, TopLeft, new Vector2(96f, -10f), new Vector2(820f, 32f), TextAlignmentOptions.Left, true);
                Bar(row, TopLeft, new Vector2(96f, -48f), new Vector2(560f, 12f), r.got / (float)r.max, new Color(0.65f, 0.55f, 1f));
                T(row, $"{r.got} / {r.max}  ·  you have {have}", 17, have > 0 ? Green : Muted, TopLeft, new Vector2(96f, -62f), new Vector2(700f, 26f));
                string id = r.id;
                var b = Btn(row, have > 0 ? "DONATE 1" : "NONE SPARE", false, () => Act(S.Donate(id), $"Donated: +{Alliance.CoinsPerDonation} alliance coins"), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(200f, 64f), 20f);
                GreenBtnLook(b, have > 0 && S.DonationsLeftToday > 0);
            }
            if (others.Count == 0) UiKit.Height(T(shardList, "No one is asking for shards right now.", 20, Muted, Center, Vector2.zero, new Vector2(800f, 30f)).rectTransform, 40f);
            shardFooter.text = $"Donations left today: {S.DonationsLeftToday} / {Alliance.DonationsPerDay}  ·  each donation: +{Alliance.CoinsPerDonation} alliance coins, +{Alliance.PointsPerDonation} points  ·  one request every {Alliance.ShardRequestHours:0} hours";
            return;
        }

        // lending
        Clear(lentFace);
        string lent = S.LentHero;
        if (lent != null)
        {
            var f = AllianceArt.Face(lentFace, Center, Vector2.zero, 170f, Gold, out _);
            f.sprite = AllianceArt.FaceOf(lent);
            var e = PlayerHeroes.Current.Hero(lent);
            lendInfo.text = $"<b>{ItemName(lent, false)}</b>  Lv {e.level} {e.rarity}\nUsed {S.LentUsesToday} / {Alliance.LendUsesPerDay} times today\n<color=#7ee08f>+{Alliance.LendCoins} alliance coins each use</color>";
        }
        else lendInfo.text = "Lend one of your heroes: each time an ally fights with it you earn alliance coins.";

        Clear(offerList);
        var borrowed = S.Borrowed;
        foreach (var o in S.LoanOffers())
        {
            var row = ListRow(offerList, 88f, borrowed != null && borrowed.memberId == o.memberId ? new Color(0.18f, 0.54f, 0.26f, 0.25f) : (Color?)null);
            ItemIcon(row, new Vector2(0f, 0.5f), new Vector2(14f, 0f), 64f, o.hero, false);
            T(row, $"{ItemName(o.hero, false)}  Lv {o.level} {(Rarity)o.rarity}", 22, Color.white, TopLeft, new Vector2(92f, -12f), new Vector2(460f, 32f), TextAlignmentOptions.Left, true);
            T(row, $"from {o.memberName}", 17, Muted, TopLeft, new Vector2(92f, -48f), new Vector2(460f, 26f));
            string id = o.memberId;
            var b = Btn(row, "BORROW", false, () => Act(S.Borrow(id), "Borrowed: it joins your next campaign battle"), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(170f, 60f), 20f);
            GreenBtnLook(b, borrowed == null && S.BorrowsLeftToday > 0);
        }
        lendFooter.text = borrowed != null
            ? $"<color=#7ee08f>{ItemName(borrowed.hero, false)} (from {borrowed.memberName}) joins your next campaign battle.</color>"
            : $"Borrows left today: {S.BorrowsLeftToday} / {Alliance.BorrowsPerDay}. A borrowed hero fights in your next campaign battle only, in a free cell.";
    }

    void OpenShardPicker()
    {
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;
        var items = cat.heroes.Where(h => h != null)
            .Select(h => new PickItem { id = h.name, label = $"{h.displayName}  <size=75%><color=#cbb8f0>hero</color></size>", sub = $"{(inv.OwnsHero(h.name) ? "Owned · shards for star-ups" : "Not owned yet")}  ·  you have {inv.HeroShards(h.name)} shards", enabled = true })
            .OrderByDescending(p => inv.HeroShards(p.id))
            .Concat(cat.equipSkills.Where(x => x != null)
                .Select(x => new PickItem { id = x.name, skill = true, label = $"{x.DisplayName}  <size=75%><color=#cbb8f0>skill</color></size>", sub = $"{(inv.OwnsSkill(x.name) ? "Owned" : "Not owned yet")}  ·  you have {inv.SkillShards(x.name)} shards", enabled = true })
                .OrderByDescending(p => inv.SkillShards(p.id)))
            .ToList();
        OpenPicker("REQUEST SHARDS", $"Allies send up to {Alliance.ShardRequestSize} shards. Heroes first, then skills.", items,
            id => Act(S.RequestShards(id, cat.Hero(id) == null), "Request posted"));
    }

    void OpenLendPicker()
    {
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;
        var items = inv.OwnedHeroes(cat)
            .Select(h => { var e = PlayerHeroes.Current.Hero(h.name); return new PickItem { id = h.name, label = h.displayName, sub = $"Lv {e.level} {e.rarity}", enabled = true }; })
            .ToList();
        if (items.Count == 0) { toast?.Invoke("You have no heroes to lend yet"); return; }
        OpenPicker("LEND A HERO", "Allies can borrow this hero for one battle at a time.", items, id => Act(S.Lend(id), "Hero lent"));
    }

    // ================================================================ shop

    void RefreshShop(AllianceInfo a)
    {
        var now = DateTime.UtcNow;
        shopHead.text = $"New stock in {Buildings.Duration((now.Date.AddDays(1) - now).TotalSeconds)}  ·  you have <color=#7ee08f>{S.Coins:N0} alliance coins</color>  ·  more items at alliance levels {Alliance.ExpeditionLevel} and {Alliance.TempleLevel}";
        Clear(shopGrid);
        foreach (var it in S.Shop())
        {
            bool locked = a.level < it.unlockLevel, sold = it.bought >= it.stock;
            var card = UiKit.Make("Item", shopGrid);
            Rounded(card, locked ? new Color(1f, 1f, 1f, 0.03f) : new Color(0.27f, 0.18f, 0.11f, 0.9f), 24f);
            Frame(card, new Color(1f, 0.82f, 0.48f, locked ? 0.15f : 0.5f), 24f);
            var icon = it.kind == "coins" ? HudIcons.Coin : it.kind == "skillShards" ? HudIcons.Skills : HudIcons.Heroes;
            if (!string.IsNullOrEmpty(it.item)) ItemIcon(card, Top, new Vector2(0f, -22f), 96f, it.item, it.kind == "skillShards");
            else { var d = SummonArt.Deco(card, "Icon", icon, locked ? LockedInk : Gold, new Vector2(80f, 80f), Vector2.zero); At(d.rectTransform, Top, new Vector2(0f, -30f), new Vector2(80f, 80f)); }
            T(card, it.name, 22, locked ? LockedInk : Color.white, Top, new Vector2(0f, -130f), new Vector2(260f, 60f), TextAlignmentOptions.Top, true);
            T(card, locked ? $"Alliance level {it.unlockLevel}" : $"{it.note}\n{it.stock - it.bought} left today", 16, Muted, Top, new Vector2(0f, -190f), new Vector2(260f, 50f), TextAlignmentOptions.Top);
            string id = it.id;
            var b = Btn(card, locked ? "LOCKED" : sold ? "SOLD OUT" : $"{it.price:N0} AC", true, () => Act(S.Buy(id), $"Bought {it.name}"), Bottom, new Vector2(0f, 16f), new Vector2(250f, 58f), 22f);
            b.interactable = !locked && !sold && S.Coins >= it.price;
        }
    }
}
