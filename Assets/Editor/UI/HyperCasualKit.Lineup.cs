using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lineup scene in the parchment look: formation grid (left), hero details with stats and skills (right), roster
/// strip (bottom). Tools > UI > Parchment > Rebuild Lineup. Writes Items/LineupCell, Items/RosterCard, Screens/Lineup.
/// </summary>
public static partial class HyperCasualKit
{
    public const float LineupCellSize = 148f, LineupCellGap = 10f;

    [MenuItem("Tools/UI/Parchment/Rebuild Lineup", priority = 51)]
    public static void RebuildLineup()
    {
        var reg = Screens();
        BuildLineup(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Lineup rebuilt (parchment).");
    }

    static void BuildLineup(UiScreens reg, bool overwrite)
    {
        reg.lineupCell = SavePrefab<LineupCellView>(MakeLineupCell(), ItemDir, "LineupCell", overwrite);
        reg.rosterCard = SavePrefab<RosterCardView>(MakeRosterCard(), ItemDir, "RosterCard", overwrite);
        reg.lineup = SavePrefab<LineupView>(MakeLineup(), ScreenDir, "Lineup", overwrite);
    }

    static GameObject MakeLineupCell()
    {
        var go = NewUI("LineupCell");
        Size(go, LineupCellSize, LineupCellSize);
        var v = go.AddComponent<LineupCellView>();
        v.background = AddImage(go, ParchmentKit.S("Card_Outlined"), true);
        v.button = PTap(go, v.background, null, 1.04f);
        v.cellLabel = PText(go.transform, "Cell", "A1", 24, ParchmentKit.Line, TextAlignmentOptions.Center, PFont.Title);
        v.cellLabel.rectTransform.Fill();
        // the hero's face fills the cell (no name: the face says who it is)
        var icon = NestItem(AvatarIconPrefab(), go.transform, "Avatar");
        Stretch((RectTransform)icon.transform, 8, 8, 8, 8);
        v.avatar = icon.GetComponent<AvatarIconView>();
        v.role = PRole(go.transform, TL, new Vector2(4f, -4f), 42f);
        v.rank = FaceRank(go.transform, 8f, 8f);
        (v.dutyTag, v.dutyText) = DutyTag(go.transform, BC, new Vector2(0f, 14f), 124f);
        return go;
    }

    /// <summary>Level and stars along the bottom of a face, on a dark fade so they read over any art.</summary>
    static FaceRankView FaceRank(Transform face, float side, float bottom)
    {
        var go = NewUI("Rank", face);
        BottomStrip((RectTransform)go.transform, side, bottom, side, 38);
        var fade = go.AddComponent<Image>();
        fade.color = new Color(0f, 0f, 0f, 0.45f);
        fade.raycastTarget = false;
        var v = go.AddComponent<FaceRankView>();
        // two lines (side by side they ran into each other on small cards): the level in the strip, the stars above it
        v.level = PText(go.transform, "Level", "Lv.1", 22, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.level.rectTransform, 4, 0, 4, 0);
        var row = NewUI("Stars", go.transform);
        var rowRt = (RectTransform)row.transform;
        rowRt.anchorMin = rowRt.anchorMax = new Vector2(0.5f, 1f); rowRt.pivot = new Vector2(0.5f, 0f);
        rowRt.anchoredPosition = new Vector2(0f, 1f); rowRt.sizeDelta = new Vector2(100f, 22f);
        var h = HRow(row, -6f, TextAnchor.MiddleCenter);
        h.childControlWidth = h.childControlHeight = false;
        v.stars = new Image[RarityNames.Length];
        for (int i = 0; i < v.stars.Length; i++)
        {
            var s = NewUI("Star" + (i + 1), row.transform);
            Size(s, 20f, 20f);
            v.stars[i] = AddImage(s, ParchmentKit.S("Star"), false);
            v.stars[i].raycastTarget = false;
        }
        return v;
    }

    /// <summary>"TRAINING" / "AWAY" / "SQUAD 2" over a hero's face.</summary>
    static (GameObject, TMP_Text) DutyTag(Transform parent, Vector2 anchor, Vector2 pos, float width)
    {
        var pill = PImage(parent, "Duty", "Role_Badge", anchor, pos, new Vector2(width, 30f));
        pill.color = ParchmentKit.Hex("E08A1E");
        var text = PText(pill.transform, "Text", "TRAINING", 18, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(text.rectTransform, 4, 0, 4, 2);
        pill.gameObject.SetActive(false);
        return (pill.gameObject, text);
    }

    static GameObject MakeRosterCard()
    {
        var go = NewUI("RosterCard");
        Size(go, 150f, 178f);
        Flex(go, 150f, 178f);
        var v = go.AddComponent<RosterCardView>();
        v.background = AddImage(go, ParchmentKit.S("Card_Outlined"), true);
        v.button = PTap(go, v.background, null, 1.05f);
        var icon = NestItem(AvatarIconPrefab(), go.transform, "Avatar");
        Pin((RectTransform)icon.transform, TC, new Vector2(0f, -10f), new Vector2(124f, 124f));
        v.avatar = icon.GetComponent<AvatarIconView>();
        v.heroName = PText(go.transform, "Name", "Hero", 21, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, 6f), new Vector2(142f, 32f));
        v.heroName.enableAutoSizing = true;
        v.heroName.fontSizeMin = 12;
        v.heroName.fontSizeMax = 21;
        v.role = PRole(go.transform, TL, new Vector2(4f, -4f), 40f);
        v.rank = FaceRank(go.transform, 13f, 44f);
        (v.dutyTag, v.dutyText) = DutyTag(go.transform, TC, new Vector2(0f, -100f), 116f);
        var tag = PImage(go.transform, "CellTag", "Pill_Dark", TR, new Vector2(-6f, -6f), new Vector2(64f, 38f));
        v.cellTag = tag.gameObject;
        v.cellText = PText(tag.transform, "Text", "B2", 22, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.cellText.rectTransform, 0, 0, 0, 2);
        return go;
    }

    static GameObject MakeLineup()
    {
        var root = PRoot("Lineup");
        var v = root.AddComponent<LineupView>();
        v.cellNormal = ParchmentKit.S("Card_Outlined");
        v.cellSelected = ParchmentKit.S("Card_Highlight");
        (v.back, _) = PHeader(root.transform, "Lineup");
        v.count = PText(root.transform, "Count", "0 / 5 heroes", 28, PCream, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(370f, -36f), new Vector2(420f, 48f));
        (v.copyCampaign, _) = PButton(root.transform, "CopyCampaign", "Button_Teal", "Copy campaign", 24, TR, new Vector2(-852f, -14f), new Vector2(220f, 72f));   // Arena / PvP teams only, left of the modes (the header fits 1920 wide)
        (v.auto, _) = PButton(root.transform, "Auto", "Button_Gold", "Auto", 32, TR, new Vector2(-24f, -18f), new Vector2(200f, 70f));
        var powerPill = PImage(root.transform, "TeamPower", "Pill_DarkSolid", TL, new Vector2(560f, -28f), new Vector2(280f, 60f));
        var bolt = PIcon(powerPill.transform, "Bolt", HudIcon("Bolt"), ML, new Vector2(14f, 0f), 40f, ParchmentKit.Hex("9FE0FF"));
        PText(powerPill.transform, "Label", "Team power", 22, PCream, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(62f, 0f), new Vector2(140f, 50f));
        v.power = PText(powerPill.transform, "Power", "0", 30, Color.white, TextAlignmentOptions.Right, PFont.Title, MR, new Vector2(-16f, 0f), new Vector2(80f, 50f));

        // which team: chips like the Heroes screen's filters, left of Copy campaign
        v.chipOn = ParchmentKit.S("Card_Highlight");
        v.chipOff = ParchmentKit.S("Bar_Track");
        var chips = NewUI("Modes", root.transform);
        Pin((RectTransform)chips.transform, TR, new Vector2(-240f, -18f), new Vector2(600f, 64f));
        var ch = HRow(chips, 12f, TextAnchor.MiddleRight);
        ch.childControlWidth = ch.childControlHeight = false;
        string[] modeNames = { "Campaign", "Unranked", "Ranked", "Arena" };
        v.modes = new Button[modeNames.Length];
        for (int i = 0; i < modeNames.Length; i++)
        {
            var chip = PImage(chips.transform, modeNames[i], "Bar_Track", true);
            chip.rectTransform.sizeDelta = new Vector2(i == 0 ? 150f : 135f, 64f);
            var label = PText(chip.transform, "Label", modeNames[i], 26, PCream, TextAlignmentOptions.Center, PFont.Black);
            label.rectTransform.Fill();
            v.modes[i] = PTap(chip.gameObject, chip);
        }

        const float top = 116f, rosterH = 214f, bottom = 24f + rosterH + 18f;
        float grid = 4 * LineupCellSize + 3 * LineupCellGap;

        // ---------------------------------------------------------------- formation (left)
        var form = PImage(root.transform, "Formation", "Panel");
        var frt = form.rectTransform;
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = new Vector2(0f, 1f);
        frt.offsetMin = new Vector2(24f, bottom);
        frt.offsetMax = new Vector2(24f + grid + 64f, -top);
        PText(form.transform, "Title", "Your formation", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(32f, -18f), new Vector2(400f, 44f));
        var front = PText(form.transform, "Front", "Front line", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-70f, -24f), new Vector2(240f, 36f));
        front.raycastTarget = false;
        PArrow(form.transform, "FrontArrow", ParchmentKit.InkSoft, 180f, TR, new Vector2(-34f, -30f), new Vector2(28f, 22f));
        var g = NewUI("Grid", form.transform);
        v.grid = (RectTransform)g.transform;
        Pin(v.grid, TC, new Vector2(0f, -74f), new Vector2(grid, grid));

        // ---------------------------------------------------------------- details (right)
        var det = PImage(root.transform, "Details", "Panel");
        var drt = det.rectTransform;
        drt.anchorMin = Vector2.zero;
        drt.anchorMax = Vector2.one;
        drt.offsetMin = new Vector2(24f + grid + 64f + 24f, bottom);
        drt.offsetMax = new Vector2(-24f, -top);

        var hero = NewUI("Hero", det.transform);
        Stretch((RectTransform)hero.transform, 0, 0, 0, 0);
        v.heroPart = hero;
        var big = NestItem(AvatarIconPrefab(), hero.transform, "Avatar");
        Pin((RectTransform)big.transform, TL, new Vector2(32f, -26f), new Vector2(150f, 150f));
        v.avatar = big.GetComponent<AvatarIconView>();
        v.heroName = PText(hero.transform, "Name", "Hero", 46, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.heroName.rectTransform, 206, 34, 330, 58);
        v.heroInfo = PText(hero.transform, "Info", "", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.heroInfo.rectTransform, 208, 100, 330, 72);
        v.heroInfo.textWrappingMode = TextWrappingModes.Normal;
        (v.remove, _) = PButton(hero.transform, "Remove", "Button_Brown", "Remove", 32, TR, new Vector2(-30f, -30f), new Vector2(260f, 88f));

        var sg = NewUI("Stats", hero.transform);
        v.statsGrid = TopStrip((RectTransform)sg.transform, 32, 196, 32, 140);
        var gl = sg.AddComponent<GridLayoutGroup>();
        gl.cellSize = new Vector2(248f, 64f);
        gl.spacing = new Vector2(12f, 12f);
        gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        gl.constraintCount = 4;

        var sl = NewUI("Skills", hero.transform);
        v.skillsList = TopStrip((RectTransform)sl.transform, 32, 352, 32, 324);
        var vl = VList(sl, 12f);
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;

        var empty = NewUI("Empty", det.transform);
        Stretch((RectTransform)empty.transform, 0, 0, 0, 0);
        v.emptyPart = empty;
        TopStrip(PText(empty.transform, "Title", "Build your team", 46, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 40, 36, 40, 60);
        var steps = PText(empty.transform, "Steps",
            "1.  Tap a hero in the roster below.\n" +
            "2.  Tap a cell on your grid to place them.\n" +
            "3.  Tap a placed hero to see their skills, or tap an empty cell to move them.\n\n" +
            $"The right-hand column is your front line: enemies hit the front-most column first. Up to {FormationGrid.MaxUnits} heroes; each equip skill can be on one hero.",
            28, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black);
        TopStrip(steps.rectTransform, 40, 120, 40, 420);
        steps.textWrappingMode = TextWrappingModes.Normal;
        steps.lineSpacing = 12f;
        empty.SetActive(false);

        // ---------------------------------------------------------------- roster (bottom)
        var roster = PImage(root.transform, "Roster", "Panel");
        BottomStrip(roster.rectTransform, 24, 24, 24, rosterH);
        var area = NewUI("Area", roster.transform);
        Stretch((RectTransform)area.transform, 22, 18, 22, 18);
        var scroll = area.AddComponent<ScrollRect>();
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.scrollSensitivity = 45;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var viewport = NewUI("Viewport", area.transform);
        Stretch((RectTransform)viewport.transform, 0, 0, 0, 0);
        viewport.AddComponent<RectMask2D>();
        viewport.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
        var content = NewUI("Content", viewport.transform);
        v.rosterContent = (RectTransform)content.transform;
        v.rosterContent.anchorMin = Vector2.zero;
        v.rosterContent.anchorMax = new Vector2(0f, 1f);
        v.rosterContent.pivot = new Vector2(0f, 0.5f);
        v.rosterContent.sizeDelta = Vector2.zero;
        var h = content.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 14;
        h.padding = new RectOffset(4, 4, 0, 0);
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        content.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = (RectTransform)viewport.transform;
        scroll.content = v.rosterContent;
        var emptyRoster = PText(roster.transform, "Empty", "No heroes yet. Go back to the Town and summon some at the shrine.",
                                28, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        emptyRoster.rectTransform.Fill();
        v.rosterEmpty = emptyRoster.gameObject;

        v.callout = PCallout(root.transform);
        v.callout.gameObject.SetActive(false);
        return root;
    }
}
