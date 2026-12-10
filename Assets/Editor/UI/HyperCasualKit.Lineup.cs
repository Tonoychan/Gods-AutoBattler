using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Lineup scene: formation grid, hero details with equip slots, roster strip.</summary>
public static partial class HyperCasualKit
{
    static void BuildLineup(UiScreens reg, bool overwrite)
    {
        reg.lineupCell = SavePrefab<LineupCellView>(MakeLineupCell(), ItemDir, "LineupCell", overwrite);
        reg.rosterCard = SavePrefab<RosterCardView>(MakeRosterCard(), ItemDir, "RosterCard", overwrite);
        reg.lineup = SavePrefab<LineupView>(MakeLineup(), ScreenDir, "Lineup", overwrite);
    }

    static Button TapSurface(GameObject go, Image target, float hover)
    {
        var b = go.AddComponent<Button>();
        b.targetGraphic = target;
        go.AddComponent<UiButtonFx>().HoverScale = hover;
        return b;
    }

    static GameObject MakeLineupCell()
    {
        var go = MakeSurface(UiTheme.Instance.slotSprite, new Vector2(148f, 148f), true);
        go.name = "LineupCell";
        var v = go.AddComponent<LineupCellView>();
        v.background = go.GetComponent<Image>();
        v.button = TapSurface(go, v.background, 1.04f);
        var pr = NewUI("Portrait", go.transform);
        Stretch((RectTransform)pr.transform, 8, 6, 8, 30);
        v.portrait = AddImage(pr, null, false);
        v.portrait.raycastTarget = false;
        v.heroName = Child(go, "Name", "", 18, true, TextAlignmentOptions.Bottom, Ink);
        Stretch(v.heroName.rectTransform, 4, 0, 4, 8);
        v.heroName.enableAutoSizing = true;
        v.heroName.fontSizeMin = 11;
        v.heroName.fontSizeMax = 18;
        v.cellLabel = Child(go, "Cell", "A1", 15, true, TextAlignmentOptions.TopLeft, new Color(1f, 1f, 1f, 0.55f));
        Stretch(v.cellLabel.rectTransform, 12, 8, 6, 6);
        return go;
    }

    static GameObject MakeRosterCard()
    {
        var go = MakeSurface(UiTheme.Instance.blueSprite, new Vector2(132f, 158f), true);
        go.name = "RosterCard";
        Flex(go, 132f, 158f);
        var v = go.AddComponent<RosterCardView>();
        v.background = go.GetComponent<Image>();
        v.button = TapSurface(go, v.background, 1.05f);
        var pr = NewUI("Face", go.transform);
        Stretch((RectTransform)pr.transform, 14, 12, 14, 40);
        v.face = AddImage(pr, null, false);
        v.face.raycastTarget = false;
        v.heroName = Child(go, "Name", "Hero", 17, true, TextAlignmentOptions.Bottom, Ink);
        Stretch(v.heroName.rectTransform, 4, 0, 4, 12);
        v.heroName.enableAutoSizing = true;
        v.heroName.fontSizeMin = 11;
        v.heroName.fontSizeMax = 17;
        v.cellTag = Child(go, "Cell", "", 16, true, TextAlignmentOptions.TopRight, HyperColors.Title);
        Stretch(v.cellTag.rectTransform, 4, 8, 12, 4);
        return go;
    }

    static GameObject MakeLineup()
    {
        var t = UiTheme.Instance;
        var root = ScreenRoot("Lineup", new Color(0.35f, 0.85f, 0.85f, 0.3f));
        var v = root.AddComponent<LineupView>();
        (v.back, _) = Header(root.transform, "LINEUP");
        v.toast = Label(root.transform, "Toast", "", 24, true, TextAlignmentOptions.Center, HyperColors.Title, TC, new Vector2(0f, -50f), new Vector2(900f, 48f));
        var countPill = Kit("Pill", root.transform);
        countPill.name = "Count";
        Pin((RectTransform)countPill.transform, TR, new Vector2(-36f, -30f), new Vector2(330f, 88f));
        countPill.transform.Find("Icon").GetComponent<Image>().sprite = Baked("Hud_Heroes", HudIcons.Heroes);
        v.count = countPill.transform.Find("Value").GetComponent<TMP_Text>();
        v.count.text = "Heroes 0/5";
        v.count.enableAutoSizing = true;
        v.count.fontSizeMin = 18;

        // ---------------------------------------------------------------- formation grid
        const float Top = 146f, PanelH = 714f;
        var gridPanel = MakeSurface(t.panelSprite, new Vector2(700f, PanelH), false);
        gridPanel.name = "Formation";
        gridPanel.transform.SetParent(root.transform, false);
        Pin((RectTransform)gridPanel.transform, TL, new Vector2(30f, -Top), new Vector2(700f, PanelH));
        Label(gridPanel.transform, "Head", $"YOUR FORMATION  <size=75%><color=#{UiKit.Hex(HyperColors.Muted)}>front line →</color></size>",
              24, true, TextAlignmentOptions.Left, HyperColors.Title, TL, new Vector2(36f, -22f), new Vector2(640f, 40f));
        v.grid = Box(gridPanel.transform, "Grid", TL, new Vector2(39f, -72f), new Vector2(622f, 622f));

        // ---------------------------------------------------------------- details
        var det = MakeSurface(t.panelSprite, new Vector2(1000f, PanelH), false);
        det.name = "Details";
        det.transform.SetParent(root.transform, false);
        var drt = (RectTransform)det.transform;
        drt.anchorMin = new Vector2(0f, 1f);
        drt.anchorMax = Vector2.one;
        drt.pivot = new Vector2(0.5f, 1f);
        drt.offsetMin = new Vector2(760f, -Top - PanelH);
        drt.offsetMax = new Vector2(-30f, -Top);
        var d = det.transform;
        var portraitSlot = MakeSurface(t.slotSprite, new Vector2(160f, 160f), false);
        portraitSlot.name = "PortraitSlot";
        portraitSlot.transform.SetParent(d, false);
        Pin((RectTransform)portraitSlot.transform, TL, new Vector2(30f, -28f), new Vector2(160f, 160f));
        var pr = NewUI("Portrait", portraitSlot.transform);
        Stretch((RectTransform)pr.transform, 10, 10, 10, 10);
        v.detailsPortrait = AddImage(pr, null, false);
        v.detailsPortrait.raycastTarget = false;
        v.detailsTitle = Label(d, "Title", "Build your team", 40, true, TextAlignmentOptions.Left, HyperColors.Title, TL, new Vector2(214f, -28f), new Vector2(700f, 160f));
        v.detailsTitle.textWrappingMode = TextWrappingModes.Normal;
        var body = Area(d, "Body", 30f, 204f, 30f, 330f);
        v.detailsBody = AddText(body.gameObject, "", 24, false, TextAlignmentOptions.TopLeft, Ink);
        v.detailsBody.textWrappingMode = TextWrappingModes.Normal;
        v.detailsBody.enableAutoSizing = true;
        v.detailsBody.fontSizeMin = 14;
        v.detailsBody.fontSizeMax = 24;

        var slots = Area(d, "Slots", 30f, PanelH - 312f, 30f, 112f);
        v.slotsRoot = slots.gameObject;
        Label(slots, "Head", "EQUIP SKILLS", 20, true, TextAlignmentOptions.Left, HyperColors.Muted, TL, new Vector2(0f, 0f), new Vector2(400f, 30f)).characterSpacing = 4f;
        int n = SkillLoadout.EquipSlotCount;
        v.slotButtons = new Button[n];
        v.slotIcons = new Image[n];
        v.slotLabels = new TMP_Text[n];
        v.slotClear = new Button[n];
        for (int i = 0; i < n; i++)
        {
            var row = NewUI("Slot" + (i + 1), slots);
            var rrt = (RectTransform)row.transform;
            rrt.anchorMin = new Vector2(0f, 1f);
            rrt.anchorMax = Vector2.one;
            rrt.pivot = new Vector2(0.5f, 1f);
            rrt.offsetMin = new Vector2(0f, -40f - (i + 1) * 80f + 6f);
            rrt.offsetMax = new Vector2(0f, -40f - i * 80f);
            var sb = MakeSurface(t.slotSprite, new Vector2(100f, 74f), true);
            sb.name = "Button";
            sb.transform.SetParent(row.transform, false);
            Stretch((RectTransform)sb.transform, 0, 0, 90, 0);
            var img = sb.GetComponent<Image>();
            img.raycastTarget = true;
            v.slotButtons[i] = TapSurface(sb, img, 1.02f);
            var iconSlot = IconSlot(sb.transform, "Icon", ML, new Vector2(8f, 0f), 60f, 4f);
            v.slotIcons[i] = iconSlot;
            v.slotLabels[i] = Child(sb, "Label", "Slot", 26, true, TextAlignmentOptions.Left, Ink);
            Stretch(v.slotLabels[i].rectTransform, 84, 4, 12, 6);
            var x = Kit("IconButton_Close", row.transform);
            x.name = "Clear";
            Pin((RectTransform)x.transform, MR, Vector2.zero, new Vector2(74f, 74f));
            v.slotClear[i] = x.GetComponent<Button>();
        }
        (v.remove, _) = KitButton(d, "Button_Red", "Remove", "REMOVE FROM LINEUP", 26, BC, new Vector2(0f, 26f), new Vector2(560f, 76f));

        // ---------------------------------------------------------------- roster
        var roster = MakeSurface(t.panelSprite, new Vector2(1800f, 190f), false);
        roster.name = "Roster";
        roster.transform.SetParent(root.transform, false);
        var rrt2 = (RectTransform)roster.transform;
        rrt2.anchorMin = Vector2.zero;
        rrt2.anchorMax = new Vector2(1f, 0f);
        rrt2.pivot = new Vector2(0.5f, 0f);
        rrt2.offsetMin = new Vector2(30f, 18f);
        rrt2.offsetMax = new Vector2(-30f, 18f + 196f);
        var area = Area(roster.transform, "Area", 22f, 18f, 22f, 18f);
        var scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.scrollSensitivity = 45;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var viewport = Area(area, "Viewport", 0, 0, 0, 0);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
        var content = NewUI("Content", viewport);
        v.rosterContent = (RectTransform)content.transform;
        v.rosterContent.anchorMin = Vector2.zero;
        v.rosterContent.anchorMax = new Vector2(0f, 1f);
        v.rosterContent.pivot = new Vector2(0f, 0.5f);
        v.rosterContent.sizeDelta = Vector2.zero;
        var h = content.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 12;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        content.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = v.rosterContent;
        var empty = Label(roster.transform, "Empty", $"No heroes yet.  Go back to the <color=#{UiKit.Hex(HyperColors.Title)}>Town</color> and summon some at the shrine.",
                          26, true, TextAlignmentOptions.Center, HyperColors.Muted, MC, Vector2.zero, new Vector2(1400f, 60f));
        empty.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.rosterEmpty = empty.gameObject;
        return root;
    }
}
