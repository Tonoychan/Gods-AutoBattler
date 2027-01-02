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

    static GameObject MakeTownHud()
    {
        var t = UiTheme.Instance;
        var root = NewUI("TownHud");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var view = root.AddComponent<TownHudView>();
        var so = new SerializedObject(view);
        void Ref(string field, Object value) => so.FindProperty(field).objectReferenceValue = value;

        // ---------------------------------------------------------------- player (top left)
        // the same avatar icon as the Profile and the face grid (backdrop, face crop, frame), so they always match
        var icon = NestItem(AvatarIconPrefab(), root.transform, "Avatar");
        Pin((RectTransform)icon.transform, TL, new Vector2(24f, -20f), new Vector2(132f, 132f));
        var avatarHit = icon.GetComponent<Image>();   // the icon's rounded mask: make it the tap target
        avatarHit.raycastTarget = true;
        Ref("profile", PTap(icon, avatarHit, null, 1.04f));
        Ref("avatarIcon", icon.GetComponent<AvatarIconView>());

        var powerPill = PImage(root.transform, "Power", "Pill_DarkSolid", TL, new Vector2(170f, -72f), new Vector2(330f, 50f));
        var bolt = NewUI("Bolt", powerPill.transform);
        Pin((RectTransform)bolt.transform, ML, new Vector2(14f, 0f), new Vector2(38f, 38f));
        var bi = AddImage(bolt, HudIcon("Bolt"), false);
        bi.color = ParchmentKit.Hex("9FE0FF");
        bi.raycastTarget = false;
        var power = PText(powerPill.transform, "Value", "0", 28, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(power.rectTransform, 62, 0, 14, 3);
        Ref("power", power);

        var namePill = PImage(root.transform, "Name", "Card_Outlined", TL, new Vector2(170f, -20f), new Vector2(330f, 46f));
        var name = PText(namePill.transform, "Text", "Town Hall I · Player", 23, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
        Stretch(name.rectTransform, 12, 0, 12, 2);
        name.enableAutoSizing = true;
        name.fontSizeMin = 16;
        name.fontSizeMax = 23;
        Ref("playerName", name);
        // (the player level is only on the Profile; the HUD shows name · Town Hall, then power)

        // ---------------------------------------------------------------- gems (top right) then coins to its left; settings will live in the profile
        var gemPill = PImage(root.transform, "Gems", "Pill_DarkSolid", TR, new Vector2(-24f, -30f), new Vector2(300f, 62f));
        var gem = NewUI("Gem", gemPill.transform);
        Pin((RectTransform)gem.transform, ML, new Vector2(10f, 0f), new Vector2(46f, 46f));
        var gemSprite = t.gemIcon != null ? t.gemIcon : GameIcon("GemPile");
        AddImage(gem, gemSprite, false).raycastTarget = false;
        var gems = PText(gemPill.transform, "Value", "0", 30, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(gems.rectTransform, 66, 0, 66, 3);
        (var gemMore, _) = PButton(gemPill.transform, "More", "Bar_Fill_Green", "+", 40, MR, new Vector2(-8f, 0f), new Vector2(48f, 48f));
        Ref("gems", gems);
        Ref("gemStore", gemMore);

        var coinPill = PImage(root.transform, "Coins", "Pill_DarkSolid", TR, new Vector2(-334f, -30f), new Vector2(300f, 62f));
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
        foreach (var x in new[] { foodText, woodText, stoneText }) x.transform.parent.GetComponent<Image>().sprite = ParchmentKit.S("Pill_DarkSolid");   // the town shows through the other one
        Button More(TMP_Text pillText) => pillText.transform.parent.Find("More").GetComponent<Button>();
        Ref("foodStore", More(foodText));
        Ref("woodStore", More(woodText));
        Ref("stoneStore", More(stoneText));
        Ref("stone", stoneText);
        Ref("stonePill", stoneText.transform.parent.gameObject);

        // the event banner is now a callout over the Events tab (bottom bar, below)

        // ---------------------------------------------------------------- the castle burns (top middle, under the toast line)
        var burn = PImage(root.transform, "Burning", "Pill_DarkSolid", TC, new Vector2(0f, -170f), new Vector2(720f, 92f), true);
        var burnText = PText(burn.transform, "Text", "Your town is burning · 59:59", 26, ParchmentKit.Hex("FF9A6B"), TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(30f, -12f), new Vector2(440f, 36f));
        PText(burn.transform, "Sub", "It eats your Food, Wood and Stone", 20, Color.white, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(30f, -48f), new Vector2(440f, 28f));
        (var douse, var douseLabel) = DouseButton(burn.transform, MR, new Vector2(-16f, 0f), new Vector2(214f, 62f));
        Ref("burning", burn.gameObject);
        Ref("burningText", burnText);
        Ref("douse", douse);
        Ref("douseLabel", douseLabel);
        burn.gameObject.SetActive(false);

        // ---------------------------------------------------------------- upgrading tracker (left)
        var trackers = Trackers(root.transform, new Vector2(24f, -176f));
        Ref("trackers", trackers);

        // ---------------------------------------------------------------- idle chest (RetentionPlan step 2), under the tracker
        // fills while away (8 h cap): a gold glow when full, a fill bar and the time under it; tap = the server pays it
        var idleRoot = NewUI("IdleChest", root.transform);
        Pin((RectTransform)idleRoot.transform, TL, new Vector2(30f, -262f), new Vector2(132f, 176f));
        var glow = PSolid(idleRoot.transform, "Glow", new Color(1f, 0.82f, 0.3f, 0.55f));
        Pin(glow.rectTransform, TC, new Vector2(0f, 10f), new Vector2(150f, 150f));
        CornerRadius(glow, 40f);
        glow.raycastTarget = false;
        glow.gameObject.SetActive(false);
        var chestBtn = PImage(idleRoot.transform, "Button", "Button_Square", TC, Vector2.zero, new Vector2(124f, 124f), true);
        var chestIcon = NewUI("Icon", chestBtn.transform);
        Pin((RectTransform)chestIcon.transform, MC, new Vector2(0f, 4f), new Vector2(100f, 100f));
        AddImage(chestIcon, GameIcon("Chest_Divine"), false).raycastTarget = false;
        Ref("idle", PTap(chestBtn.gameObject, chestBtn, null, 1.05f));
        var track = PSolid(idleRoot.transform, "Track", new Color(0.12f, 0.08f, 0.05f, 0.85f));
        Pin(track.rectTransform, TC, new Vector2(0f, -130f), new Vector2(124f, 16f));
        CornerRadius(track, 8f);
        var fill = PImage(track.transform, "Fill", "Card");   // a sprite: Filled needs one
        fill.color = ParchmentKit.Hex("FFD24A");
        Stretch(fill.rectTransform, 2, 2, 2, 2);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillAmount = 0.4f;
        var idleText = PText(idleRoot.transform, "Label", "3h 12m", 26, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, TC, new Vector2(0f, -144f), new Vector2(170f, 34f));
        Ref("idleRoot", idleRoot);
        Ref("idleFill", fill);
        Ref("idleLabel", idleText);
        Ref("idleGlow", glow.gameObject);
        idleRoot.SetActive(false);   // shown once the server has answered

        // ---------------------------------------------------------------- next goal (RetentionPlan 5b), right of the idle chest
        // "NEXT GOAL" / the goal / a bar with "2 / 5" (or CLAIM! with a gold rim when reached); tap = claim or go there
        var goalRoot = NewUI("NextGoal", root.transform);
        Pin((RectTransform)goalRoot.transform, TL, new Vector2(176f, -262f), new Vector2(470f, 124f));
        var goalBg = PImage(goalRoot.transform, "Button", "Pill_Dark", true);
        Stretch(goalBg.rectTransform, 0, 0, 0, 0);
        Ref("goal", PTap(goalBg.gameObject, goalBg, null, 1.03f));
        // the solid backing inside the button, so the two scale together on hover / press (they drifted apart)
        var goalBack = PSolid(goalBg.transform, "Back", new Color(0.17f, 0.11f, 0.07f, 1f));   // the pill is see-through: town labels showed
        Stretch(goalBack.rectTransform, 4, 4, 4, 4);
        CornerRadius(goalBack, 28f);
        goalBack.raycastTarget = false;
        goalBack.transform.SetAsFirstSibling();
        var ready = PImage(goalBg.transform, "Ready", "Outline");
        Stretch(ready.rectTransform, -4, -4, -4, -4);
        ready.color = ParchmentKit.Hex("FFD24A");
        ready.raycastTarget = false;
        ready.gameObject.SetActive(false);
        PText(goalBg.transform, "Title", "NEXT GOAL", 20, ParchmentKit.Hex("FFD24A"), TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(24f, -10f), new Vector2(300f, 26f));
        var goalText = PText(goalBg.transform, "Goal", "Get a hero to level 10", 28, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined, TL, new Vector2(24f, -36f), new Vector2(422f, 40f));
        goalText.enableAutoSizing = true;
        goalText.fontSizeMin = 18;
        goalText.fontSizeMax = 28;
        var goalTrack = PSolid(goalBg.transform, "Track", new Color(0.12f, 0.08f, 0.05f, 0.85f));
        Pin(goalTrack.rectTransform, TL, new Vector2(24f, -86f), new Vector2(200f, 18f));
        CornerRadius(goalTrack, 9f);
        var goalFill = PImage(goalTrack.transform, "Fill", "Card");   // a sprite: Filled needs one
        goalFill.color = ParchmentKit.Hex("7BD34A");
        Stretch(goalFill.rectTransform, 2, 2, 2, 2);
        goalFill.type = Image.Type.Filled;
        goalFill.fillMethod = Image.FillMethod.Horizontal;
        goalFill.fillAmount = 0.6f;
        var goalProgress = PText(goalBg.transform, "Progress", "6 / 10", 24, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined, TL, new Vector2(234f, -78f), new Vector2(110f, 32f));
        // finish it now for gems (two taps: TownController asks again before spending)
        var skip = PImage(goalBg.transform, "Skip", "Button_Teal", TR, new Vector2(-14f, -76f), new Vector2(112f, 38f), true);
        var skipGem = PIcon(skip.transform, "Gem", gemSprite, ML, new Vector2(10f, 1f), 28f, Color.white);
        skipGem.raycastTarget = false;
        var skipLabel = PText(skip.transform, "Label", "50", 22, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined);
        Stretch(skipLabel.rectTransform, 42, 0, 8, 3);
        Ref("goalSkip", PTap(skip.gameObject, skip, null, 1.05f));
        Ref("goalSkipLabel", skipLabel);
        Ref("goalRoot", goalRoot);
        Ref("goalText", goalText);
        Ref("goalProgress", goalProgress);
        Ref("goalFill", goalFill);
        Ref("goalReady", ready.gameObject);
        goalRoot.SetActive(false);   // shown once the server has answered
        // the tracker's list opens downward over the idle chest and the goal: drawn after them, or they'd hide it
        trackers.transform.SetSiblingIndex(goalRoot.transform.GetSiblingIndex());

        // ---------------------------------------------------------------- side buttons (right)
        void Side(string field, string label, string icon, float y, float x = -32f)
        {
            // five buttons above the World button: 104 px squares, 146 px apart, labels just under each
            var b = PImage(root.transform, label, "Button_Square", TR, new Vector2(x, y), new Vector2(104f, 104f), true);
            var ic = NewUI("Icon", b.transform);
            Pin((RectTransform)ic.transform, MC, new Vector2(0f, 4f), new Vector2(82f, 82f));
            AddImage(ic, GameIcon(icon), false).raycastTarget = false;
            var l = PText(b.transform, "Label", label, 26, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, -34f), new Vector2(180f, 38f));
            Ref(field, PTap(b.gameObject, b, null, 1.05f));
            if (field == "quests" || field == "mail")
            {
                var dot = PDot(b.transform, TR, new Vector2(12f, 12f), 46f);
                var n = PText(dot.transform, "Count", "1", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
                Stretch(n.rectTransform, 0, 0, 0, 3);
                Ref(field + "Dot", dot);
                Ref(field + "Count", n);
                dot.SetActive(false);
            }
            if (field == "calendar" || field == "deals" || field == "firstDays" || field == "divinePath")
            {
                // today's sign-in is waiting
                var dot = PDot(b.transform, TR, new Vector2(8f, 8f), 34f);
                Ref(field + "Dot", dot);
                dot.SetActive(false);
            }
        }
        // a dark cover with a lock (icon set at runtime from HudIcons) over a button that isn't open yet
        void HudLock(Transform parent, string field, float labelRoom)
        {
            var lk = PSolid(parent, "Lock", new Color(0.12f, 0.08f, 0.05f, 0.74f));
            Stretch(lk.rectTransform, -4, -4, -4, labelRoom);
            CornerRadius(lk, 18f);
            lk.raycastTarget = false;   // the button still takes the tap and says why it's locked
            var icon = NewUI("LockIcon", lk.transform);
            Pin((RectTransform)icon.transform, MC, new Vector2(0f, -labelRoom * 0.5f), new Vector2(56f, 56f));
            var img = icon.AddComponent<Image>();
            img.color = PCream;
            img.raycastTarget = false;
            Ref(field + "Lock", lk.gameObject);
            lk.gameObject.SetActive(false);
        }
        // canvas design (2026-12-23): Events and PvP went to the bar, Lineup and the 30-day Calendar came here; Deals is named Shop
        Side("quests", "Quests", "Tile_Quests", -128f);
        Side("deals", "Shop", "Tile_Gifts", -274f);
        Side("mail", "Mail", "Nav_Mail", -420f);   // no Summon here: the Summon Shrine is one tap away on the map
        Side("lineup", "Lineup", "Tile_War", -566f);
        Side("calendar", "Calendar", "Chest_Epic", -712f);
        // a second column left of it (user 2027-01-02): the first 7 days' tasks and Divine Path, out of Events
        Side("firstDays", "7 Days", "Chest_Rare", -128f, -176f);
        Side("divinePath", "Divine Path", "Chest_Divine", -274f, -176f);

        // ---------------------------------------------------------------- chat ticker (above the bar)
        var ticker = ChatTicker(root.transform, new Vector2(302f, 150f));   // right of the Campaign button
        Ref("chat", ticker.GetComponent<Button>());
        Ref("ticker", ticker);

        // ---------------------------------------------------------------- bottom bar
        const float barH = 128f, bigW = 260f;
        var bar = PImage(root.transform, "Bar", "Panel", true);
        BottomStrip(bar.rectTransform, -40, -40, -40, barH + 40);
        var edge = PSolid(root.transform, "BarEdge", ParchmentKit.Hex("8A6A4C"));
        BottomStrip(edge.rectTransform, 0, barH - 2, 0, 6);
        var tabs = NewUI("Tabs", root.transform);
        BottomStrip((RectTransform)tabs.transform, bigW + 20, 0, bigW + 20, barH - 4);
        var hl = HRow(tabs, 0f, TextAnchor.MiddleCenter);
        hl.childControlWidth = hl.childControlHeight = true;
        hl.childForceExpandWidth = hl.childForceExpandHeight = true;
        (string field, string label, string icon, string dot)[] items =
        {
            ("heroes", "Heroes", "Nav_Heroes", "heroesDot"),
            ("skills", "Skills", "SkillBook", "skillsDot"),
            ("backpack", "Backpack", "Nav_Backpack", "backpackDot"),
            ("events", "Events", "Nav_Events", "eventsDot"),
            ("alliance", "Alliance", "Nav_Alliance", null),
            ("pvp", "PvP", "Research_Arena", "pvpDot"),
        };
        // the dividers sit on their own layer behind the tabs: a tab grows on hover, its neighbours' dividers don't
        var seps = NewUI("Separators", root.transform);
        BottomStrip((RectTransform)seps.transform, bigW + 20, 0, bigW + 20, barH - 4);
        seps.transform.SetSiblingIndex(tabs.transform.GetSiblingIndex());
        for (int i = 0; i < items.Length; i++)
        {
            var it = items[i];
            var tab = NewUI(it.label, tabs.transform);
            var hit = tab.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            var ic = NewUI("Icon", tab.transform);
            Pin((RectTransform)ic.transform, TC, new Vector2(0f, -6f), new Vector2(80f, 80f));
            AddImage(ic, GameIcon(it.icon), false).raycastTarget = false;
            PText(tab.transform, "Label", it.label, 28, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title, BC, new Vector2(0f, 6f), new Vector2(200f, 36f));
            if (i > 0)
            {
                var sep = PSolid(seps.transform, "Separator", ParchmentKit.Hex("D8C4A4"));
                var srt = sep.rectTransform;
                srt.anchorMin = srt.anchorMax = new Vector2((float)i / items.Length, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.sizeDelta = new Vector2(4f, 84f);
                srt.anchoredPosition = Vector2.zero;
                sep.raycastTarget = false;
            }
            if (it.dot != null)
                Ref(it.dot, PDot(tab.transform, TC, new Vector2(44f, -4f), 30f));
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
                var hat = PText(ha.transform, "Label", "Help all", 24, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
                Stretch(hat.rectTransform, 46, 0, 10, 6);
                Ref("helpAll", PTap(ha.gameObject, ha, null, 1.08f));
                ha.gameObject.SetActive(false);
            }
            if (it.field == "events")
            {
                // the running event's callout points down at this tab (canvas design); on the dividers' layer, which has no layout
                var callout = EventBanner(seps.transform);
                var crt = callout.GetComponent<RectTransform>();
                crt.anchorMin = crt.anchorMax = new Vector2((i + 0.5f) / items.Length, 1f);
                crt.pivot = new Vector2(0.4f, 0f);   // the tail sits 40% along, as drawn
                crt.anchoredPosition = new Vector2(0f, 6f);   // the tail's tip just over the tab, as on the canvas (it floated 53 above)
                Ref("eventBanner", callout);
            }
        }

        // the big Campaign button (bottom left)
        var big = PImage(root.transform, "Campaign", "Button_Gold", BL, new Vector2(22f, 4f), new Vector2(bigW, 188f), true);   // lower (canvas)
        var map = NewUI("Icon", big.transform);
        Pin((RectTransform)map.transform, TC, new Vector2(0f, -6f), new Vector2(112f, 104f));
        AddImage(map, GameIcon("Nav_Campaign"), false).raycastTarget = false;
        PText(big.transform, "Label", "Campaign", 40, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 38f), new Vector2(bigW, 48f));
        var lvl = PText(big.transform, "Level", "Level 1-1", 22, ParchmentKit.Hex("5B3A12"), TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, 12f), new Vector2(bigW, 30f));
        var fightBtn = PTap(big.gameObject, big, null, 1.05f);
        var fxo = new SerializedObject(big.GetComponent<UiButtonFx>());
        fxo.FindProperty("idlePulse").boolValue = false;   // reacts on hover only
        fxo.ApplyModifiedPropertiesWithoutUndo();
        Ref("fight", fightBtn);
        Ref("fightLevel", lvl);

        // the big World Map button (bottom right, where Campaign was)
        var world = PImage(root.transform, "WorldMap", "Button_Gold", BR, new Vector2(-22f, 4f), new Vector2(bigW, 188f), true);   // Campaign's style (canvas)
        var worldIcon = NewUI("Icon", world.transform);
        Pin((RectTransform)worldIcon.transform, TC, new Vector2(0f, -10f), new Vector2(120f, 120f));
        AddImage(worldIcon, GameIcon("Tile_Expedition"), false).raycastTarget = false;
        PText(world.transform, "Label", "World", 40, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 38f), new Vector2(bigW, 48f));
        HudLock(world.transform, "worldMap", 0f);   // the World Map opens with the Town Hall (TownFeatures.WorldMap)
        Ref("worldMap", PTap(world.gameObject, world, null, 1.05f));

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
        var fold = PImage(column.transform, "Fold", "Pill_DarkSolid");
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
            var p = PImage(body.transform, name, "Pill_DarkSolid");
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
        var chat = PImage(root, "Chat", "Pill_DarkSolid", BL, pos, new Vector2(780f, 92f), true);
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
            var tab = PImage(chat.transform, label + "Tab", "Button_Gold", TL, new Vector2(x, 50f), new Vector2(160f, 50f), true);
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
