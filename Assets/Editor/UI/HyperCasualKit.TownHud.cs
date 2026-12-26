using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Town HUD in the parchment look (Design sketch board "Main"). Writes Screens/TownHud.prefab and assigns it to
/// the Town scene.   Tools > UI > Parchment > Rebuild Town HUD
/// </summary>
public static partial class HyperCasualKit
{
    const string GameIconDir = IconDir + "/Game";

    static Sprite GameIcon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{GameIconDir}/{name}.png");

    [MenuItem("Tools/UI/Parchment/Rebuild Town HUD", priority = 41)]
    public static void RebuildTownHud() => BuildTownHud(true);

    // Glass look (2026-12-27, design canvas page G): D's layout with E's frosted glass; the avatar keeps its framed square
    static GameObject MakeTownHud()
    {
        GlassFonts = true;
        HudPill = "Glass_Pill";
        try { return MakeTownHudGlass(); }
        finally { GlassFonts = false; HudPill = "Pill_DarkSolid"; }
    }

    static Image GlassRound(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var img = PImage(parent, name, "Glass_Round", anchor, pos, size, true);
        img.type = Image.Type.Simple;   // a true circle at any size
        return img;
    }

    static GameObject MakeTownHudGlass()
    {
        var t = UiTheme.Instance;
        var root = NewUI("TownHud");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var view = root.AddComponent<TownHudView>();
        var so = new SerializedObject(view);
        void Ref(string field, Object value) => so.FindProperty(field).objectReferenceValue = value;

        // ---------------------------------------------------------------- the glass top bar: player left, resources right
        var topBar = PImage(root.transform, "TopBar", "Glass_Bar");
        TopStrip(topBar.rectTransform, -6, -4, -6, 104);   // the board's 50 of 540

        // ---------------------------------------------------------------- player (top left)
        // the same avatar icon as the Profile and the face grid (backdrop, face crop, frame), so they always match
        var icon = NestItem(AvatarIconPrefab(), root.transform, "Avatar");
        Pin((RectTransform)icon.transform, TL, new Vector2(16f, -10f), new Vector2(82f, 82f));
        var avatarHit = icon.GetComponent<Image>();   // the icon's rounded mask: make it the tap target
        avatarHit.raycastTarget = true;
        Ref("profile", PTap(icon, avatarHit, null, 1.04f));
        Ref("avatarIcon", icon.GetComponent<AvatarIconView>());

        var name = PText(root.transform, "Name", "Player · Town Hall I", 30, GlassKit.Text, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(114f, -12f), new Vector2(440f, 40f));
        name.enableAutoSizing = true;
        name.fontSizeMin = 24;
        name.fontSizeMax = 30;
        Ref("playerName", name);
        var bolt = NewUI("Bolt", root.transform);
        Pin((RectTransform)bolt.transform, TL, new Vector2(114f, -58f), new Vector2(30f, 30f));
        var bi = AddImage(bolt, HudIcon("Bolt"), false);
        bi.color = GlassKit.Cyan;
        bi.raycastTarget = false;
        PText(root.transform, "PowerLabel", "Power", 24, GlassKit.Text, TextAlignmentOptions.Left, PFont.Body, TL, new Vector2(150f, -54f), new Vector2(80f, 36f));
        var power = PText(root.transform, "Power", "0", 26, GlassKit.Gold, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(230f, -54f), new Vector2(260f, 36f));
        Ref("power", power);
        // (the player level is only on the Profile; the HUD shows name · Town Hall, then power)

        // ---------------------------------------------------------------- gems (top right) then coins to its left; settings will live in the profile
        var gemPill = PImage(root.transform, "Gems", "Glass_Pill", TR, new Vector2(-24f, -22f), new Vector2(300f, 60f));
        var gem = NewUI("Gem", gemPill.transform);
        Pin((RectTransform)gem.transform, ML, new Vector2(10f, 0f), new Vector2(46f, 46f));
        var gemSprite = t.gemIcon != null ? t.gemIcon : GameIcon("GemPile");
        AddImage(gem, gemSprite, false).raycastTarget = false;
        var gems = PText(gemPill.transform, "Value", "0", 30, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(gems.rectTransform, 66, 0, 66, 3);
        (var gemMore, _) = PButton(gemPill.transform, "More", "Bar_Fill_Green", "+", 40, MR, new Vector2(-8f, 0f), new Vector2(48f, 48f));
        Ref("gems", gems);
        Ref("gemStore", gemMore);

        var coinPill = PImage(root.transform, "Coins", "Glass_Pill", TR, new Vector2(-334f, -22f), new Vector2(300f, 60f));
        var coin = NewUI("Coin", coinPill.transform);
        Pin((RectTransform)coin.transform, ML, new Vector2(10f, 0f), new Vector2(46f, 46f));
        AddImage(coin, t.coinIcon, false).raycastTarget = false;
        var coins = PText(coinPill.transform, "Value", "0", 30, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(coins.rectTransform, 66, 0, 66, 3);
        Ref("coins", coins);
        (var plus, _) = PButton(coinPill.transform, "More", "Bar_Fill_Green", "+", 40, MR, new Vector2(-8f, 0f), new Vector2(48f, 48f));
        Ref("coinStore", plus);

        // Town resources left of the coins: Food, Wood, then Stone (hidden until the Quarry opens, so no gap)
        EnsureResourceIcons();
        var foodText = ResourcePill(root.transform, "Food", t.foodIcon, -644f, true);
        var woodText = ResourcePill(root.transform, "Wood", t.woodIcon, -864f, true);
        Ref("food", foodText);
        Ref("wood", woodText);
        var stoneText = ResourcePill(root.transform, "Stone", t.stoneIcon, -1084f, true);
        foreach (var x in new[] { foodText, woodText, stoneText })
        {
            x.transform.parent.GetComponent<Image>().sprite = ParchmentKit.S("Glass_Pill");
            var prt = (RectTransform)x.transform.parent;
            prt.anchoredPosition = new Vector2(prt.anchoredPosition.x, -22f);   // centred in the top bar
            prt.sizeDelta = new Vector2(prt.sizeDelta.x, 60f);
        }
        Button More(TMP_Text pillText) => pillText.transform.parent.Find("More").GetComponent<Button>();
        Ref("foodStore", More(foodText));
        Ref("woodStore", More(woodText));
        Ref("stoneStore", More(stoneText));
        Ref("stone", stoneText);
        Ref("stonePill", stoneText.transform.parent.gameObject);

        // the event banner is now a callout over the Events tab (bottom bar, below)

        // ---------------------------------------------------------------- the castle burns (top middle, under the toast line)
        var burn = PImage(root.transform, "Burning", HudPill, TC, new Vector2(0f, -126f), new Vector2(720f, 92f), true);
        var burnText = PText(burn.transform, "Text", "Your town is burning · 59:59", 26, ParchmentKit.Hex("FF9A6B"), TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(30f, -12f), new Vector2(440f, 36f));
        PText(burn.transform, "Sub", "It eats your Food, Wood and Stone", 20, Color.white, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(30f, -48f), new Vector2(440f, 28f));
        (var douse, var douseLabel) = DouseButton(burn.transform, MR, new Vector2(-16f, 0f), new Vector2(214f, 62f));
        Ref("burning", burn.gameObject);
        Ref("burningText", burnText);
        Ref("douse", douse);
        Ref("douseLabel", douseLabel);
        burn.gameObject.SetActive(false);

        // ---------------------------------------------------------------- upgrading tracker (left)
        Ref("trackers", Trackers(root.transform, new Vector2(20f, -120f)));

        // a dark cover with a lock (icon set at runtime from HudIcons) over a button that isn't open yet
        void HudLock(Transform parent, string field, float labelRoom, float radius = 18f)
        {
            var lk = PSolid(parent, "Lock", new Color(0.04f, 0.04f, 0.05f, 0.72f));
            Stretch(lk.rectTransform, -4, -4, -4, labelRoom);
            CornerRadius(lk, radius);
            lk.raycastTarget = false;   // the button still takes the tap and says why it's locked
            var icon = NewUI("LockIcon", lk.transform);
            Pin((RectTransform)icon.transform, MC, new Vector2(0f, -labelRoom * 0.5f), new Vector2(56f, 56f));
            var img = icon.AddComponent<Image>();
            img.color = PCream;
            img.raycastTarget = false;
            Ref(field + "Lock", lk.gameObject);
            lk.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- right: round glass buttons, 2 a row (design board G · Town)
        // TownHudView.LayoutSide hides the ones not open yet and closes up the rest in this order (its numbers match these)
        void Side(string field, string label, string icon)
        {
            var b = GlassRound(root.transform, label, TR, new Vector2(-24f, -120f), new Vector2(TownHudView.SideSize, TownHudView.SideSize));
            var ic = NewUI("Icon", b.transform);
            Pin((RectTransform)ic.transform, MC, new Vector2(0f, 2f), new Vector2(72f, 72f));
            var ii = AddImage(ic, GameIcon(icon), false);
            ii.preserveAspect = true;
            ii.raycastTarget = false;
            // a plain label with a soft shadow under the button (design: no plate behind it)
            PText(b.transform, "Label", label, 22, GlassKit.Text, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, -32f), new Vector2(140f, 32f));
            Ref(field, PTap(b.gameObject, b, null, 1.05f));
            if (field == "quests" || field == "mail")
            {
                var dot = PDot(b.transform, TR, new Vector2(10f, 10f), 42f);
                var n = PText(dot.transform, "Count", "1", 22, Color.white, TextAlignmentOptions.Center, PFont.Black);
                Stretch(n.rectTransform, 0, 0, 0, 3);
                Ref(field + "Dot", dot);
                Ref(field + "Count", n);
                dot.SetActive(false);
            }
            else
            {
                var dot = PDot(b.transform, TR, new Vector2(6f, 6f), 32f);
                Ref(field + "Dot", dot);
                dot.SetActive(false);
            }
        }
        Side("quests", "Quests", "Tile_Quests");
        Side("deals", "Deals", "Tile_Gifts");   // named as the screen it opens (UX review)
        Side("mail", "Mail", "Nav_Mail");
        Side("calendar", "Calendar", "Chest_Epic");
        Side("events", "Events", "Nav_Events");
        Side("pvp", "PvP", "Research_Arena");

        // ---------------------------------------------------------------- bottom: glass bar, Campaign as its gold end, World in the corner
        const float barH = 124f, worldD = 196f, campW = 330f;
        var bar = PImage(root.transform, "Bar", "Glass_Bar", true);
        BottomStrip(bar.rectTransform, -6, -6, -6, barH + 6);
        var tabs = NewUI("Tabs", root.transform);
        BottomStrip((RectTransform)tabs.transform, 0, 0, campW + worldD + 30, barH - 4);
        var hl = HRow(tabs, 0f, TextAnchor.MiddleCenter);
        hl.childControlWidth = hl.childControlHeight = true;
        hl.childForceExpandWidth = hl.childForceExpandHeight = true;
        (string field, string label, string icon, string dot)[] items =
        {
            ("heroes", "Heroes", "Nav_Heroes", "heroesDot"),
            ("skills", "Skills", "SkillBook", "skillsDot"),
            ("backpack", "Backpack", "Nav_Backpack", "backpackDot"),
            ("lineup", "Lineup", "Tile_War", null),
            ("alliance", "Alliance", "Nav_Alliance", null),
        };
        // the dividers sit on their own layer behind the tabs: a tab grows on hover, its neighbours' dividers don't
        var seps = NewUI("Separators", root.transform);
        BottomStrip((RectTransform)seps.transform, 0, 0, campW + worldD + 30, barH - 4);
        seps.transform.SetSiblingIndex(tabs.transform.GetSiblingIndex());
        for (int i = 0; i < items.Length; i++)
        {
            var it = items[i];
            var tab = NewUI(it.label, tabs.transform);
            var hit = tab.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            var ic = NewUI("Icon", tab.transform);
            Pin((RectTransform)ic.transform, TC, new Vector2(0f, -8f), new Vector2(72f, 72f));
            var ti = AddImage(ic, GameIcon(it.icon), false);
            ti.preserveAspect = true;
            ti.raycastTarget = false;
            PText(tab.transform, "Label", it.label, 24, GlassKit.Text, TextAlignmentOptions.Center, PFont.Title, BC, new Vector2(0f, 8f), new Vector2(200f, 34f));
            if (i > 0)
            {
                var sep = PSolid(seps.transform, "Separator", new Color(1f, 1f, 1f, 0.22f));
                var srt = sep.rectTransform;
                srt.anchorMin = srt.anchorMax = new Vector2((float)i / items.Length, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.sizeDelta = new Vector2(2f, 80f);
                srt.anchoredPosition = Vector2.zero;
                sep.raycastTarget = false;
            }
            if (it.dot != null)
                Ref(it.dot, PDot(tab.transform, TC, new Vector2(42f, -6f), 30f));
            HudLock(tab.transform, it.field, 0f);
            Ref(it.field, PTap(tab, hit, null, 1.06f));
            if (it.field == "alliance")
            {
                // one tap helps every ally request (canvas design): a teal button riding on the tab's top edge
                var ha = PImage(tab.transform, "HelpAll", "Button_Teal", TC, new Vector2(0f, 40f), new Vector2(170f, 52f), true);
                var hai = NewUI("Icon", ha.transform);
                Pin((RectTransform)hai.transform, ML, new Vector2(14f, 3f), new Vector2(30f, 30f));
                var haImg = AddImage(hai, GameIcon("Nav_Alliance"), false);
                haImg.preserveAspect = true;
                haImg.raycastTarget = false;
                var hat = PText(ha.transform, "Label", "Help all", 24, Color.white, TextAlignmentOptions.Center, PFont.Title);
                Stretch(hat.rectTransform, 46, 0, 10, 6);
                Ref("helpAll", PTap(ha.gameObject, ha, null, 1.08f));
                ha.gameObject.SetActive(false);
            }
        }

        // the running event's callout: above the bar, left of the World button
        var callout = EventBanner(root.transform);
        var crt = callout.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(1f, 0f);
        crt.pivot = new Vector2(1f, 0f);
        crt.anchoredPosition = new Vector2(-(worldD + 40f), barH + 14f);
        Ref("eventBanner", callout);

        // Campaign: the gold end of the bar (the one main action)
        var big = PImage(root.transform, "Campaign", "Glass_Gold", BR, new Vector2(-(worldD + 26f), 8f), new Vector2(campW, barH - 16f), true);
        var map = NewUI("Icon", big.transform);
        Pin((RectTransform)map.transform, ML, new Vector2(16f, 0f), new Vector2(84f, 84f));
        var mi = AddImage(map, GameIcon("Nav_Campaign"), false);
        mi.preserveAspect = true;
        mi.raycastTarget = false;
        PText(big.transform, "Label", "Campaign", 36, GlassKit.GoldInk, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(110f, 14f), new Vector2(210f, 44f));
        var lvl = PText(big.transform, "Level", "Level 1-1", 22, ParchmentKit.Hex("5B3A12"), TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(110f, -22f), new Vector2(210f, 30f));
        var fightBtn = PTap(big.gameObject, big, null, 1.04f);
        var fxo = new SerializedObject(big.GetComponent<UiButtonFx>());
        fxo.FindProperty("idlePulse").boolValue = false;   // reacts on hover only
        fxo.ApplyModifiedPropertiesWithoutUndo();
        Ref("fight", fightBtn);
        Ref("fightLevel", lvl);

        // World: a big round bright glass button in the corner, over the bar's end
        var world = PImage(root.transform, "WorldMap", "Glass_Bright", BR, new Vector2(-14f, 10f), new Vector2(worldD, worldD), true);
        world.type = Image.Type.Simple;
        var worldIcon = NewUI("Icon", world.transform);
        Pin((RectTransform)worldIcon.transform, TC, new Vector2(0f, -22f), new Vector2(110f, 110f));
        var wi = AddImage(worldIcon, GameIcon("Tile_Expedition"), false);
        wi.preserveAspect = true;
        wi.raycastTarget = false;
        PText(world.transform, "Label", "World", 32, GlassKit.Text, TextAlignmentOptions.Center, PFont.Title, BC, new Vector2(0f, 26f), new Vector2(worldD, 40f));
        HudLock(world.transform, "worldMap", 0f, worldD * 0.5f);   // the World Map opens with the Town Hall (TownFeatures.WorldMap)
        Ref("worldMap", PTap(world.gameObject, world, null, 1.05f));

        // ---------------------------------------------------------------- chat ticker (above the bar, bottom left)
        var ticker = ChatTicker(root.transform, new Vector2(16f, barH + 14f));
        Ref("chat", ticker.GetComponent<Button>());
        Ref("ticker", ticker);

        // every Glass_* panel (not the gold button) frosts: it shows the blurred town behind it
        foreach (var img in root.GetComponentsInChildren<Image>(true))
            if (img.sprite != null && img.sprite.name.StartsWith("Glass_") && img.sprite.name != "Glass_Gold")
            {
                img.material = GlassKit.Frosted;
                if (img.GetComponent<GlassPanel>() == null) img.gameObject.AddComponent<GlassPanel>();
            }

        so.ApplyModifiedPropertiesWithoutUndo();
        return root;
    }

    /// <summary>"Put out · 21" and a gem: the Town's burning banner and your castle's card on the World Map.</summary>
    static (Button, TextMeshProUGUI) DouseButton(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        (var b, var label) = PButton(parent, "Douse", "Button_Teal", "Put out · 30", 24, anchor, pos, size);
        label.rectTransform.offsetMax = new Vector2(-48f, label.rectTransform.offsetMax.y);
        var gem = NewUI("Gem", b.transform);
        Pin((RectTransform)gem.transform, MR, new Vector2(-16f, 2f), new Vector2(34f, 34f));
        var img = AddImage(gem, UiTheme.Instance.gemIcon, false);
        img.preserveAspect = true;
        img.raycastTarget = false;
        return (b, label);
    }

    /// <summary>The tracker column at the top left (Town HUD and World Map HUD): the Builders pill, the Research pill and the
    /// Marches pill under it, each growing with its rows.</summary>
    static JobTrackersView Trackers(Transform root, Vector2 pos)
    {
        var column = NewUI("Trackers", root);
        Pin((RectTransform)column.transform, TL, pos, new Vector2(540f, 100f));
        VList(column, 12f);
        column.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var v = column.AddComponent<JobTrackersView>();
        var so = new SerializedObject(v);
        void Ref(string field, Object value) => so.FindProperty(field).objectReferenceValue = value;

        // one bar that folds the three pills away (user, canvas 2026-12-23): tap it to open, again to close
        var fold = PImage(column.transform, "Fold", HudPill);
        fold.gameObject.AddComponent<LayoutElement>().preferredHeight = 58f;
        fold.raycastTarget = true;   // the whole bar is the button: without this taps went through it
        var foldText = PText(fold.transform, "Title", "Builders · Research · Marches", 26, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined);
        Stretch(foldText.rectTransform, 22, 0, 70, 0);
        var ab = PImage(fold.transform, "Arrow", "Button_Gold", MR, new Vector2(-10f, 0f), new Vector2(46f, 46f));
        ab.raycastTarget = false;
        var arrowGo = NewUI("Chevron", ab.transform);
        Pin((RectTransform)arrowGo.transform, MC, new Vector2(0f, 2f), new Vector2(24f, 24f));
        var arrowImg = AddImage(arrowGo, Baked("Hud_Chevron", SummonArt.Chevron), false);
        arrowImg.preserveAspect = true;
        arrowImg.color = ParchmentKit.Ink;
        arrowImg.raycastTarget = false;
        Ref("fold", PTap(fold.gameObject, fold, null, 1.02f));
        Ref("foldArrow", (RectTransform)arrowGo.transform);
        var body = NewUI("Body", column.transform);
        VList(body, 12f);
        body.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Ref("body", body);

        // one dark pill: a "Title  n/m" header, then its rows
        (Image pill, TextMeshProUGUI count) Pill(string name, string title)
        {
            var p = PImage(body.transform, name, HudPill);
            var vl = VList(p.gameObject, 10f);
            vl.padding = new RectOffset(18, 18, 16, 16);
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            var head = NewUI("Header", p.transform);
            head.AddComponent<LayoutElement>().preferredHeight = 34f;
            PText(head.transform, "Title", title, 26, Color.white, TextAlignmentOptions.Left, PFont.Black).rectTransform.Fill();
            var c = PText(head.transform, "Count", "0/1", 26, ParchmentKit.Hex("F2D27A"), TextAlignmentOptions.Right, PFont.Black);
            c.rectTransform.Fill();
            return (p, c);
        }

        var (jobs, count) = Pill("Upgrading", "Builders");
        (var buildersPlus, _) = PButton(jobs.transform.Find("Header"), "More", "Bar_Fill_Green", "+", 34, MR, Vector2.zero, new Vector2(42f, 42f));
        Ref("buildersPlus", buildersPlus);
        Ref("jobs", jobs.gameObject);
        Ref("jobsCount", count);
        Ref("jobsList", jobs.rectTransform);
        Ref("jobTemplate", MakeJobRow(jobs.transform));
        Ref("researchIcon", GameIcon("SkillBook"));

        // "Research 0/1" once the Academy stands
        var (rj, rcount) = Pill("Researching", "Research");
        Ref("researchJobs", rj.gameObject);
        Ref("researchCount", rcount);
        Ref("researchList", rj.rectTransform);

        // "Marches 1/2" once the World Map opens: each squad that is out, what it is doing and for how long
        var (mj, mcount) = Pill("Marching", "Marches");
        Ref("marchJobs", mj.gameObject);
        Ref("marchCount", mcount);
        // the rows scroll inside the pill once there are too many (JobTrackersView.SizeMarches sets the height)
        var scrollGo = NewUI("Scroll", mj.transform);
        var size = scrollGo.AddComponent<LayoutElement>();
        size.preferredHeight = 56f;
        scrollGo.AddComponent<RectMask2D>();
        var scroll = scrollGo.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.scrollSensitivity = 45;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var content = NewUI("Content", scrollGo.transform);
        var crt = (RectTransform)content.transform;
        crt.anchorMin = new Vector2(0f, 1f);
        crt.anchorMax = Vector2.one;
        crt.pivot = new Vector2(0.5f, 1f);
        crt.sizeDelta = Vector2.zero;
        VList(content, 10f);
        content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = (RectTransform)scrollGo.transform;
        scroll.content = crt;
        Ref("marchList", crt);
        Ref("marchScroll", scroll);
        Ref("marchScrollSize", size);
        Ref("squadTemplate", MakeRallySquad(content.transform));

        so.ApplyModifiedPropertiesWithoutUndo();
        return v;
    }

    static TownJobRowView MakeJobRow(Transform parent)
    {
        var go = NewUI("JobTemplate", parent);
        go.AddComponent<LayoutElement>().preferredHeight = 56f;
        var hit = go.AddComponent<Image>();
        hit.color = new Color(1f, 1f, 1f, 0f);
        var row = go.AddComponent<TownJobRowView>();
        var back = PImage(go.transform, "IconBack", "Card", ML, Vector2.zero, new Vector2(56f, 56f));
        CornerRadius(back, 12f);
        var ic = NewUI("Icon", back.transform);
        Stretch((RectTransform)ic.transform, 4, 4, 4, 4);
        row.icon = AddImage(ic, null, false);
        row.icon.raycastTarget = false;
        row.title = PText(go.transform, "Title", "Town Hall → II", 22, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(row.title.rectTransform, 70, 0, 170, 24);
        row.title.overflowMode = TextOverflowModes.Ellipsis;
        row.bar = PBar(go.transform, "Bar", "Bar_Fill_Green", 3f);
        BottomStrip((RectTransform)row.bar.transform, 70, 4, 170, 16);
        row.time = PText(go.transform, "Time", "00:00", 21, ParchmentKit.Hex("BFE9FF"), TextAlignmentOptions.Right, PFont.Black);
        Stretch(row.time.rectTransform, 340, 0, 62, 0);
        // ask the alliance for help with this job (the alliance banner on a teal button)
        var help = PImage(go.transform, "Help", "Button_Teal", MR, Vector2.zero, new Vector2(52f, 52f), true);
        var hi = NewUI("Icon", help.transform);
        Stretch((RectTransform)hi.transform, 7, 9, 7, 5);
        var hImg = AddImage(hi, GameIcon("Nav_Alliance"), false);
        hImg.preserveAspect = true;
        hImg.raycastTarget = false;
        row.help = PTap(help.gameObject, help, null, 1.1f);
        row.button = PTap(go, hit, null, 1.02f);
        // a rally's row: X calls it off, the arrow lists its squads (TownJobRowView.ShowRally)
        (row.cancel, _) = PButton(go.transform, "Cancel", "Button_Red", "X", 26, MR, Vector2.zero, new Vector2(48f, 48f));
        var ex = PImage(go.transform, "Expand", "Button_Grey", MR, new Vector2(-56f, 0f), new Vector2(48f, 48f), true);
        var arrow = NewUI("Arrow", ex.transform);
        Pin((RectTransform)arrow.transform, MC, new Vector2(0f, 2f), new Vector2(26f, 26f));
        var aImg = AddImage(arrow, Baked("Hud_Chevron", SummonArt.Chevron), false);
        aImg.preserveAspect = true;
        aImg.raycastTarget = false;
        row.expandArrow = (RectTransform)arrow.transform;
        row.expand = PTap(ex.gameObject, ex, null, 1.1f);
        row.cancel.gameObject.SetActive(false);
        row.expand.gameObject.SetActive(false);
        return row;
    }

    /// <summary>A squad under a rally's row: whose it is, its power (or when it joins) and its heroes.</summary>
    static RallySquadView MakeRallySquad(Transform parent)
    {
        var back = PImage(parent, "SquadTemplate", "Card");
        CornerRadius(back, 12f);
        back.color = new Color(1f, 1f, 1f, 0.12f);
        back.raycastTarget = true;   // so the list can be dragged by it
        back.gameObject.AddComponent<LayoutElement>().preferredHeight = 62f;
        var v = back.gameObject.AddComponent<RallySquadView>();
        v.group = back.gameObject.AddComponent<CanvasGroup>();
        v.title = PText(back.transform, "Name", "Arjun99", 20, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.title.rectTransform, 14, 4, 276, 30);
        v.title.overflowMode = TextOverflowModes.Ellipsis;
        v.info = PText(back.transform, "Info", "Power 2,300", 18, ParchmentKit.Hex("F2D27A"), TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.info.rectTransform, 14, 31, 276, 4);
        v.faces = new AvatarIconView[5];
        for (int i = 0; i < 5; i++) v.faces[i] = PvFace(back.transform, "Hero" + i, MR, new Vector2(-8f - (4 - i) * 52f, 0f), 48f);
        return v;
    }

    /// <summary>The chat strip (last two lines) with World / Alliance tabs on top, pinned bottom left at pos. Town and World Map HUDs.</summary>
    static ChatTickerView ChatTicker(Transform root, Vector2 pos)
    {
        var chat = PImage(root, "Chat", HudPill, BL, pos, new Vector2(780f, 92f), true);
        var lines = PText(chat.transform, "Lines", "[Alliance] Hello", 22, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(lines.rectTransform, 20, 10, 20, 12);
        lines.textWrappingMode = TextWrappingModes.NoWrap;
        lines.overflowMode = TextOverflowModes.Ellipsis;
        PTap(chat.gameObject, chat, null, 1.01f);
        var view = chat.gameObject.AddComponent<ChatTickerView>();
        var so = new SerializedObject(view);
        so.FindProperty("lines").objectReferenceValue = lines;
        void Tab(string field, string label, float x)
        {
            var tab = PImage(chat.transform, label + "Tab", GlassFonts ? "Glass_Pill" : "Button_Gold", TL, new Vector2(x, 50f), new Vector2(160f, 50f), true);
            var tl = PText(tab.transform, "Label", label, 24, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
            Stretch(tl.rectTransform, 0, 0, 0, 3);
            so.FindProperty(field).objectReferenceValue = PTap(tab.gameObject, tab, null, 1.04f);
        }
        Tab("worldTab", "World", 12f);
        Tab("allianceTab", "Alliance", 180f);
        so.ApplyModifiedPropertiesWithoutUndo();
        return view;
    }
}
