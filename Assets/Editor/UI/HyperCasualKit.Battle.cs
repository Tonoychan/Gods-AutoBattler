using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Battle scene: header and end-of-battle result panel.</summary>
public static partial class HyperCasualKit
{
    static void BuildBattle(UiScreens reg, bool overwrite)
    {
        reg.battleHeader = SavePrefab<BattleHeaderView>(MakeBattleHeader(), ScreenDir, "BattleHeader", overwrite);
        reg.battleResult = SavePrefab<BattleResultView>(MakeBattleResult(), ScreenDir, "BattleResult", overwrite);
    }

    [UnityEditor.MenuItem("Tools/UI/Parchment/Rebuild Battle HUD", priority = 44)]
    public static void RebuildBattleHud()
    {
        var reg = Screens();
        reg.battleHeader = SavePrefab<BattleHeaderView>(MakeBattleHeader(), ScreenDir, "BattleHeader", true);
        UnityEditor.EditorUtility.SetDirty(reg);
        UnityEditor.AssetDatabase.SaveAssets();
    }

    /// <summary>One bottom corner: recent skills above, active effects below, rows collapse when hidden (mirrored on the right).</summary>
    static BattleSideView MakeBattleSide(Transform parent, bool right)
    {
        const float W = 520f, H = 60f;   // phone-readable (about 7 cm tall screen = 1080 units)
        var root = NewUI(right ? "EnemySide" : "PlayerSide", parent);
        var rt = (RectTransform)root.transform;
        Pin(rt, right ? BR : BL, new Vector2(right ? -24f : 24f, 24f), new Vector2(W, 0f));
        var layout = root.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 6f;
        layout.childAlignment = right ? TextAnchor.LowerRight : TextAnchor.LowerLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fit = root.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var v = root.AddComponent<BattleSideView>();

        BattleSideView.Row Row(string name, bool withInfo)
        {
            var r = new BattleSideView.Row();
            var bg = PImage(root.transform, name, "Pill_Dark");
            bg.color = new Color(1f, 1f, 1f, 0.78f);
            r.root = bg.gameObject;
            var le = r.root.AddComponent<LayoutElement>();
            le.preferredHeight = H;
            r.group = r.root.AddComponent<CanvasGroup>();
            r.group.blocksRaycasts = false;
            var side = right ? MR : ML;
            float dir = right ? -1f : 1f;
            r.frame = PSolid(bg.transform, "Frame", Color.white);
            Pin(r.frame.rectTransform, side, new Vector2(4f * dir, 0f), new Vector2(52f, 52f));
            r.icon = PSolid(r.frame.transform, "Icon", Color.white);
            r.icon.preserveAspect = true;
            Stretch(r.icon.rectTransform, 2, 2, 2, 2);
            if (withInfo)
            {
                // rounds left in the icon's corner, as the badges over the heroes
                r.rounds = PText(r.frame.transform, "Rounds", "2", 26, Color.white, TextAlignmentOptions.BottomRight, PFont.TitleOutlined);
                Stretch(r.rounds.rectTransform, 0, 0, -3, -4);
            }
            var align = right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
            r.title = PText(bg.transform, "Title", "War Cry", 28, Color.white, align, PFont.Black, side, new Vector2(66f * dir, 1f), new Vector2(withInfo ? 250f : W - 80f, 44f));
            r.title.overflowMode = TextOverflowModes.Ellipsis;
            if (withInfo)
            {
                r.info = PText(bg.transform, "Info", "5 heroes", 24, ParchmentKit.Hex("E8D9B8"), right ? TextAlignmentOptions.Left : TextAlignmentOptions.Right,
                               PFont.Black, right ? ML : MR, new Vector2(-14f * dir, 1f), new Vector2(180f, 40f));
                r.info.overflowMode = TextOverflowModes.Ellipsis;
            }
            r.root.SetActive(false);
            return r;
        }

        v.feed = new BattleSideView.Row[1];   // the latest skill; more would climb into the heroes
        for (int i = 0; i < v.feed.Length; i++) v.feed[i] = Row("Skill" + i, false);
        var gap = NewUI("Gap", root.transform);
        gap.AddComponent<LayoutElement>().preferredHeight = 6f;
        v.effects = new BattleSideView.Row[3];
        for (int i = 0; i < v.effects.Length; i++) v.effects[i] = Row("Effect" + i, true);
        v.more = PText(root.transform, "More", "+2 more", 26, ParchmentKit.Hex("FFD877"), right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left, PFont.TitleOutlined);
        v.more.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
        v.more.gameObject.SetActive(false);
        return v;
    }

    /// <summary>
    /// The battle HUD (full screen, clicks pass through): pause, stage and round at the top left, the team-health bar
    /// in the middle, the speed button at the top right, and the pause panel.
    /// </summary>
    static GameObject MakeBattleHeader()
    {
        var go = NewUI("BattleHeader");
        Stretch((RectTransform)go.transform, 0, 0, 0, 0);
        var v = go.AddComponent<BattleHeaderView>();
        var dark = ParchmentKit.Hex("2E2118");
        var rim = ParchmentKit.Hex("C9A97E");

        // ---- 3, 2, 1, Fight! before every fight: first, so the buttons stay on top of it
        var count = NewUI("Countdown", go.transform);
        Stretch((RectTransform)count.transform, 0, 0, 0, 0);
        var veil = count.AddComponent<Image>();
        veil.color = new Color(0f, 0f, 0f, 0.35f);
        v.countdown = count.AddComponent<Button>();
        v.countdown.transition = Selectable.Transition.None;
        v.countdownText = PText(count.transform, "Number", "3", 260, ParchmentKit.Hex("FFD877"), TextAlignmentOptions.Center, PFont.TitleOutlined, MC, new Vector2(0f, 20f), new Vector2(1400f, 340f));
        v.countdownText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        var hint = PText(count.transform, "Hint", "Tap to start now", 36, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 70f), new Vector2(900f, 56f));
        v.countdownHint = hint.gameObject;
        count.SetActive(false);

        // ---- top left: pause + stage plate
        var pause = PImage(go.transform, "Pause", "Button_Square", TL, new Vector2(24f, -20f), new Vector2(84f, 84f), true);
        var bars = NewUI("Bars", pause.transform);
        Pin((RectTransform)bars.transform, MC, new Vector2(0f, 3f), new Vector2(30f, 32f));
        for (int i = 0; i < 2; i++)
        {
            var bar = PSolid(bars.transform, "Bar" + i, ParchmentKit.Ink);
            Pin(bar.rectTransform, i == 0 ? ML : MR, Vector2.zero, new Vector2(10f, 32f));
        }
        v.pause = PTap(pause.gameObject, pause, null, 1.05f);

        var plate = PImage(go.transform, "Stage", "Pill_Dark", TL, new Vector2(120f, -22f), new Vector2(330f, 80f));
        plate.color = new Color(1f, 1f, 1f, 0.92f);
        v.title = PText(plate.transform, "Title", "Stage 1-4 · Temple Guardians", 30, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined,
                        TL, new Vector2(22f, -6f), new Vector2(296f, 40f));
        v.title.enableAutoSizing = true;
        v.title.fontSizeMin = 18;
        v.title.fontSizeMax = 30;
        v.round = PText(plate.transform, "Round", "Round 1 / 50", 22, ParchmentKit.Hex("FFD877"), TextAlignmentOptions.Left, PFont.Black,
                        BL, new Vector2(22f, 6f), new Vector2(296f, 30f));

        // ---- top middle: team health on a dark plate, your side green from the left, theirs red from the right
        var hp = PImage(go.transform, "TeamHealth", "Pill_Dark", TC, new Vector2(0f, -16f), new Vector2(980f, 100f));
        hp.color = new Color(1f, 1f, 1f, 0.92f);
        // two bars, each side out of its own full health, with VS between (a boss's huge health no longer drowns yours)
        var trackP = PImage(hp.transform, "PlayerTrack", "Bar_Track", ML, new Vector2(136f, 0f), new Vector2(318f, 50f));
        var trackE = PImage(hp.transform, "EnemyTrack", "Bar_Track", MR, new Vector2(-136f, 0f), new Vector2(318f, 50f));
        var pf = PImage(trackP.transform, "Player", "Bar_Fill_Green");
        v.playerFill = pf.rectTransform;
        v.playerFill.anchorMin = Vector2.zero; v.playerFill.anchorMax = Vector2.one;
        v.playerFill.offsetMin = new Vector2(5f, 5f); v.playerFill.offsetMax = new Vector2(-5f, -5f);
        var ef = PImage(trackE.transform, "Enemy", "Bar_Fill_Red");
        v.enemyFill = ef.rectTransform;
        v.enemyFill.anchorMin = Vector2.zero; v.enemyFill.anchorMax = Vector2.one;
        v.enemyFill.offsetMin = new Vector2(5f, 5f); v.enemyFill.offsetMax = new Vector2(-5f, -5f);
        // round ends sized to the bar's height (no squashed caps)
        foreach (var (img, h) in new[] { (pf, 40f), (ef, 40f), (trackP, 50f), (trackE, 50f) })
            if (img.sprite != null) img.pixelsPerUnitMultiplier = img.sprite.rect.height / h * (100f / img.sprite.pixelsPerUnit);
        v.leftLabel = PText(trackP.transform, "You", "YOU", 24, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined, ML, new Vector2(16f, 1f), new Vector2(280f, 40f));
        v.rightLabel = PText(trackE.transform, "Foe", "ENEMY", 24, Color.white, TextAlignmentOptions.Right, PFont.TitleOutlined, MR, new Vector2(-16f, 1f), new Vector2(280f, 40f));
        v.leftLabel.overflowMode = v.rightLabel.overflowMode = TextOverflowModes.Ellipsis;   // a replay shows names
        PText(hp.transform, "Vs", "VS", 30, ParchmentKit.Hex("FFD877"), TextAlignmentOptions.Center, PFont.TitleOutlined, MC, new Vector2(0f, 2f), new Vector2(60f, 50f));
        v.playerTotal = PText(hp.transform, "PlayerTotal", "612", 40, ParchmentKit.Hex("7CF0AE"), TextAlignmentOptions.Center, PFont.TitleOutlined,
                              ML, new Vector2(6f, 2f), new Vector2(124f, 56f));
        v.enemyTotal = PText(hp.transform, "EnemyTotal", "441", 40, ParchmentKit.Hex("FF8A7E"), TextAlignmentOptions.Center, PFont.TitleOutlined,
                             MR, new Vector2(-6f, 2f), new Vector2(124f, 56f));

        // ---- top right: speed, and skip on its left
        // as the design: teal face, pale teal rim, soft drop shadow
        (Button, TMP_Text) Corner(string name, string text, float size, float x, float width)
        {
            var spRoot = NewUI(name, go.transform);
            Pin((RectTransform)spRoot.transform, TR, new Vector2(x, -20f), new Vector2(width, 86f));
            var shadow = PImage(spRoot.transform, "Shadow", "Card");
            shadow.color = new Color(0f, 0f, 0f, 0.35f);
            Stretch(shadow.rectTransform, 0, 7, 0, -7);
            var rimImg = PImage(spRoot.transform, "Rim", "Card", true);
            rimImg.color = ParchmentKit.Hex("BFF3F5");
            Stretch(rimImg.rectTransform, 0, 0, 0, 0);
            var face = PImage(rimImg.transform, "Face", "Card");
            face.color = ParchmentKit.Teal;
            Stretch(face.rectTransform, 5, 5, 5, 5);
            var label = PText(face.transform, "Label", text, size, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
            Stretch(label.rectTransform, 0, 0, 0, 2);
            return (PTap(rimImg.gameObject, rimImg, label, 1.05f), label);
        }
        (v.speed, v.speedLabel) = Corner("Speed", "1×", 44f, -24f, 124f);
        (v.skip, _) = Corner("Skip", "Skip", 38f, -160f, 140f);

        // ---- bottom corners: the skills each side just used and the effects on it (your team left, the enemy right)
        v.leftSide = MakeBattleSide(go.transform, false);
        v.rightSide = MakeBattleSide(go.transform, true);

        // ---- pause panel
        var panelRoot = NewUI("PausePanel", go.transform);
        Stretch((RectTransform)panelRoot.transform, 0, 0, 0, 0);
        var dim = panelRoot.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.6f);
        var box = PImage(panelRoot.transform, "Box", "Panel", MC, Vector2.zero, new Vector2(560f, 380f));
        PText(box.transform, "Title", "Paused", 56, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, TC, new Vector2(0f, -30f), new Vector2(500f, 70f));
        (v.resume, _) = PButton(box.transform, "Resume", "Button_Teal", "Resume", 34, TC, new Vector2(0f, -130f), new Vector2(360f, 92f));
        (v.back, _) = PButton(box.transform, "Leave", "Button_Red", "Leave battle", 30, TC, new Vector2(0f, -246f), new Vector2(360f, 84f));
        v.pausePanel = panelRoot;
        panelRoot.SetActive(false);
        return go;
    }

    [UnityEditor.MenuItem("Tools/UI/Parchment/Rebuild Level End", priority = 45)]
    public static void RebuildLevelEnd()
    {
        var reg = Screens();
        reg.battleResult = SavePrefab<BattleResultView>(MakeBattleResult(), ScreenDir, "BattleResult", true);
        UnityEditor.EditorUtility.SetDirty(reg);
        UnityEditor.AssetDatabase.SaveAssets();
    }

    /// <summary>One hero row: portrait, name, damage bar, XP gained with the level bar.</summary>
    static GameObject MakeResultRow()
    {
        const float H = 96f;
        var go = NewUI("ResultRow");
        Size(go, 1100f, H);
        Flex(go, -1f, H).minHeight = H;
        var v = go.AddComponent<BattleResultRowView>();
        v.background = AddImage(go, ParchmentKit.S("Card"), true);
        v.background.raycastTarget = false;
        v.background.color = v.normalRow;

        v.frame = PImage(go.transform, "Frame", "Rarity_Common", ML, new Vector2(10f, 0f), new Vector2(78f, 78f));
        v.rarityFrames = System.Array.ConvertAll(System.Enum.GetNames(typeof(Rarity)), n => ParchmentKit.S("Rarity_" + n));
        var mask = NewUI("Mask", v.frame.transform);
        Stretch((RectTransform)mask.transform, 4, 4, 4, 4);
        mask.AddComponent<RectMask2D>();
        var face = NewUI("Face", mask.transform);
        v.face = face.AddComponent<Image>();
        v.face.raycastTarget = false;
        v.face.preserveAspect = true;
        Stretch(v.face.rectTransform, -6, -2, -6, -10);

        v.heroName = PText(go.transform, "Name", "Durga", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(104f, 0f), new Vector2(300f, 50f));
        v.heroName.enableAutoSizing = true;
        v.heroName.fontSizeMin = 18;
        v.heroName.fontSizeMax = 30;

        v.damageBar = PBar(go.transform, "Damage", "Bar_Fill_Red", 4f);
        Pin((RectTransform)v.damageBar.transform, ML, new Vector2(420f, 0f), new Vector2(380f, 26f));
        v.damage = PText(go.transform, "DamageValue", "0", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, ML, new Vector2(806f, 0f), new Vector2(104f, 44f));

        v.xp = PText(go.transform, "Xp", "+40 · Lv.12", 24, ParchmentKit.Hex("3D9A5A"), TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-16f, 14f), new Vector2(200f, 34f));
        v.levelBar = PBar(go.transform, "Level", "Bar_Fill_Green", 3f);
        Pin((RectTransform)v.levelBar.transform, MR, new Vector2(-16f, -20f), new Vector2(170f, 16f));
        return go;
    }

    /// <summary>
    /// The end-of-battle screen, as the Level End board: stars over the result ribbon, the team panel (damage and XP per
    /// hero) on the left, rewards and the buttons on the right. The battle stays visible through the dark backdrop.
    /// </summary>
    static GameObject MakeBattleResult()
    {
        var root = NewUI("BattleResult");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<BattleResultView>();
        var dim = root.AddComponent<Image>();
        dim.color = new Color(0.08f, 0.05f, 0.02f, 0.72f);
        v.panel = (RectTransform)root.transform;

        // ---- stars and ribbon
        v.starOn = ParchmentKit.S("Star");
        v.starOff = ParchmentKit.S("Star_Off");
        v.stars = new Image[3];
        float[] sx = { -195f, 0f, 195f }, ss = { 170f, 210f, 170f }, sy = { -30f, 0f, -30f };   // bigger than the word (canvas)
        for (int i = 0; i < 3; i++)
        {
            v.stars[i] = PImage(root.transform, "Star" + i, "Star", TC, new Vector2(sx[i], sy[i]), new Vector2(ss[i], ss[i]));
            v.stars[i].preserveAspect = true;
        }
        // a flat ribbon with a dark edge and a shine line (canvas): a title, not a button; LevelBattleController colours it
        v.ribbon = PImage(root.transform, "Ribbon", "Card", TC, new Vector2(0f, -182f), new Vector2(620f, 90f));
        CornerRadius(v.ribbon, 12f);
        v.ribbon.color = ParchmentKit.Hex("5A3510");
        v.ribbon.raycastTarget = false;
        v.ribbonFill = PImage(v.ribbon.transform, "RibbonFill", "Card");
        CornerRadius(v.ribbonFill, 8f);
        v.ribbonFill.color = ParchmentKit.Hex("E9A52D");
        v.ribbonFill.raycastTarget = false;
        Stretch(v.ribbonFill.rectTransform, 9, 6, 9, 6);
        var shine = PSolid(v.ribbon.transform, "RibbonShine", new Color(1f, 0.93f, 0.71f, 0.7f));
        TopStrip(shine.rectTransform, 50, 12, 50, 4);
        shine.raycastTarget = false;
        v.ribbon.transform.SetAsFirstSibling();
        var tint = PSolid(root.transform, "DefeatTint", new Color(0.27f, 0.03f, 0.03f, 0.4f));
        tint.rectTransform.Fill();
        tint.raycastTarget = false;
        tint.transform.SetAsFirstSibling();
        v.defeatTint = tint.gameObject;
        dim.transform.SetAsFirstSibling();
        foreach (var st in v.stars) st.transform.SetAsLastSibling();   // stars overlap the ribbon's top edge
        v.head = PText(v.ribbon.transform, "Head", "VICTORY", 62, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.head.rectTransform, 10, 0, 10, 0);
        v.head.characterSpacing = 6f;
        v.subtitle = PText(root.transform, "Subtitle", "Stage 1-2 · River Crossing · Round 12", 30, PCream, TextAlignmentOptions.Center, PFont.Black,
                           TC, new Vector2(0f, -276f), new Vector2(1200f, 44f));

        // ---- team panel (left)
        const float Top = 340f, Bottom = 36f, Side = 48f, RightW = 600f, Gap = 32f;
        var team = PImage(root.transform, "Team", "Panel");
        var trt = team.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(Side, Bottom);
        trt.offsetMax = new Vector2(-(Side + RightW + Gap), -Top);
        Color label = ParchmentKit.Hex("8A6A4C");
        PText(team.transform, "TeamLabel", "TEAM", 24, label, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(30f, -14f), new Vector2(200f, 36f));
        PText(team.transform, "DamageLabel", "DAMAGE", 24, label, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(444f, -14f), new Vector2(200f, 36f));
        PText(team.transform, "XpLabel", "XP", 24, label, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-34f, -14f), new Vector2(200f, 36f));
        var list = NewUI("Rows", team.transform);
        v.rows = (RectTransform)list.transform;
        Stretch(v.rows, 18, 56, 18, 14);
        var col = VList(list, 8, 0);
        col.childAlignment = TextAnchor.UpperCenter;
        col.childControlWidth = col.childControlHeight = true;
        col.childForceExpandWidth = true;
        col.childForceExpandHeight = false;
        v.levelUps = PText(team.transform, "Note", "", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, 10f), new Vector2(1000f, 34f));
        v.levelUps.gameObject.SetActive(false);

        // ---- right column: rewards panel, then the buttons
        var right = NewUI("Right", root.transform);
        var rrt = (RectTransform)right.transform;
        rrt.anchorMin = new Vector2(1f, 0f); rrt.anchorMax = Vector2.one; rrt.pivot = new Vector2(1f, 0.5f);
        rrt.offsetMin = new Vector2(-(Side + RightW), Bottom);
        rrt.offsetMax = new Vector2(-Side, -Top);

        var rp = PImage(right.transform, "Rewards", "Panel");
        var rprt = rp.rectTransform;
        rprt.anchorMin = Vector2.zero; rprt.anchorMax = Vector2.one;
        rprt.offsetMin = new Vector2(0f, 264f); rprt.offsetMax = Vector2.zero;
        PText(rp.transform, "Label", "REWARDS", 24, label, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(30f, -14f), new Vector2(300f, 36f));

        (GameObject tile, TMP_Text value) Tile(string name, string sprite, string edge, float x)
        {
            var t = PImage(rp.transform, name, sprite, TL, new Vector2(x, -62f), new Vector2(128f, 128f));
            var rim = PImage(t.transform, "Edge", "Outline");
            Stretch(rim.rectTransform, 0, 0, 0, 0);
            rim.color = ParchmentKit.Hex(edge);
            var val = PText(t.transform, "Value", "0", 30, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 4f), new Vector2(124f, 40f));
            return (t.gameObject, val);
        }
        (v.coinTile, v.coinValue) = Tile("Coins", "Rarity_Legendary", "6B3F0A", 30f);
        var coin = Icon(v.coinTile.transform, "Icon", UiTheme.Instance.coinIcon, MC, new Vector2(0f, 14f), 70f, Color.white);
        coin.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        coin.rectTransform.anchoredPosition = new Vector2(0f, 14f);
        (v.xpTile, v.xpValue) = Tile("Xp", "Rarity_Uncommon", "1E5230", 174f);
        var scroll = PImage(v.xpTile.transform, "Icon", "Card", MC, new Vector2(0f, 14f), new Vector2(80f, 80f));
        scroll.type = Image.Type.Simple;
        scroll.sprite = GameIcon("XpScroll");
        scroll.color = Color.white;
        scroll.preserveAspect = true;
        scroll.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        scroll.rectTransform.anchoredPosition = new Vector2(0f, 14f);
        (v.gemTile, v.gemValue) = Tile("Gems", "Rarity_Epic", "3A2470", 318f);
        var gem = Icon(v.gemTile.transform, "Icon", UiTheme.Instance.gemIcon != null ? UiTheme.Instance.gemIcon : GameIcon("GemPile"), MC, new Vector2(0f, 14f), 70f, Color.white);
        gem.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        gem.rectTransform.anchoredPosition = new Vector2(0f, 14f);
        foreach (var tile in new[] { v.coinTile, v.xpTile, v.gemTile }) tile.transform.Find("Value").SetAsLastSibling();

        v.rewards = PText(rp.transform, "Lines", "First clear bonus included · replays give 50% coins", 22, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black);
        var lrt = v.rewards.rectTransform;
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(30f, 20f); lrt.offsetMax = new Vector2(-30f, -206f);
        v.rewards.textWrappingMode = TextWrappingModes.Normal;
        v.endNote = PText(rp.transform, "EndNote", "", 22, ParchmentKit.Hex("C07A1A"), TextAlignmentOptions.BottomLeft, PFont.Black, BL, new Vector2(30f, 16f), new Vector2(540f, 34f));
        v.endNote.gameObject.SetActive(false);

        // defeat advice (RetentionPlan step 6): HOW TO WIN, two tips with a GO each, at the bottom of the panel (a loss pays
        // only XP, so the space is free); the reward lines above it stop short of it
        var tips = NewUI("Tips", rp.transform);
        var tipsRt = (RectTransform)tips.transform;
        tipsRt.anchorMin = Vector2.zero; tipsRt.anchorMax = new Vector2(1f, 0f); tipsRt.pivot = new Vector2(0.5f, 0f);
        tipsRt.offsetMin = new Vector2(20f, 14f); tipsRt.offsetMax = new Vector2(-20f, 14f + 164f);   // label 30 + two rows of 64 + a gap
        PText(tips.transform, "Label", "HOW TO WIN", 22, label, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(10f, 0f), new Vector2(300f, 30f));
        v.tips = tips;
        v.tipRows = new GameObject[2];
        v.tipTexts = new TMP_Text[2];
        v.tipGo = new Button[2];
        for (int i = 0; i < 2; i++)
        {
            var row = PImage(tips.transform, "Tip" + i, "Card");
            var rrt2 = row.rectTransform;
            rrt2.anchorMin = new Vector2(0f, 1f); rrt2.anchorMax = new Vector2(1f, 1f); rrt2.pivot = new Vector2(0.5f, 1f);
            rrt2.offsetMin = new Vector2(0f, -30f - 70f * i - 64f); rrt2.offsetMax = new Vector2(0f, -30f - 70f * i);
            row.color = ParchmentKit.Hex("E8D3A6");
            var text = PText(row.transform, "Text", "Your heroes are level 8, the enemy's 12: level them up in Heroes.", 22, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
            Stretch(text.rectTransform, 16, 4, 132, 4);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true;
            text.fontSizeMin = 16;
            text.fontSizeMax = 22;
            var (go, _) = PButton(row.transform, "Go", "Button_Teal", "GO", 28, MR, new Vector2(-8f, 0f), new Vector2(104f, 54f));
            v.tipRows[i] = row.gameObject;
            v.tipTexts[i] = text;
            v.tipGo[i] = go;
        }
        tips.SetActive(false);

        // buttons: Battle Log / Town, then the big teal one
        float bw = (RightW - 14f) / 2f;
        TMP_Text lbl;
        (v.log, v.logLabel) = PButton(right.transform, "BattleLog", "Button_Grey", "Battle Log", 30, BL, new Vector2(0f, 136f), new Vector2(bw, 100f));
        (v.town, v.townLabel) = PButton(right.transform, "Town", "Button_Grey", "Town", 32, BL, new Vector2(bw + 14f, 136f), new Vector2(bw, 100f));
        (v.primary, lbl) = PButton(right.transform, "Primary", "Button_Teal", "Next Stage", 46, BL, new Vector2(0f, 0f), new Vector2(RightW, 120f));
        v.primaryLabel = lbl;

        v.rowPrefab = SavePrefab<BattleResultRowView>(MakeResultRow(), ItemDir, "ResultRow", true);
        return root;
    }
}
