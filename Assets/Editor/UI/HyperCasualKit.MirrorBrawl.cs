using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Mirror Brawl screen (phase 4 design board), the ladder and the team. Prefab: Screens/MirrorBrawl.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Mirror Brawl", priority = 46)]
    public static void RebuildMirrorBrawl()
    {
        var reg = Screens();
        BuildMirrorBrawl(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildMirrorBrawl(UiScreens reg, bool overwrite) =>
        reg.mirrorBrawl = SavePrefab<MirrorBrawlView>(MakeMirrorBrawl(), ScreenDir, "MirrorBrawl", overwrite);

    static readonly Color BrawlTeal = ParchmentKit.Hex("1F4E5F");

    static AvatarIconView BrawlFace(Transform parent, string name, Vector2 anchor, Vector2 pos, float size)
    {
        var go = NestItem(AvatarIconPrefab(), parent, name);
        Pin((RectTransform)go.transform, anchor, pos, new Vector2(size, size));
        foreach (var g in go.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;   // what it stands on takes the taps
        return go.GetComponent<AvatarIconView>();
    }

    /// <summary>A skill's picture on a dark square.</summary>
    static Image BrawlSkill(Transform parent, string name, Vector2 anchor, Vector2 pos, float size, out Image back)
    {
        back = PImage(parent, name, "Card", anchor, pos, new Vector2(size, size), true);
        CornerRadius(back, 16f);
        back.color = ParchmentKit.Ink;
        var clip = PClip(back.transform, "Clip", 5f, 12f);
        var icon = AddImage(NewUI("Icon", clip), null, false);
        icon.raycastTarget = false;
        Stretch(icon.rectTransform, 0, 0, 0, 0);
        return icon;
    }

    /// <summary>The 4x4 grid a FormationBoard works on.</summary>
    static MirrorBrawlView.Cell[] FormationCells(Transform card, Vector2 size, float face, Color empty)
    {
        var cells = new MirrorBrawlView.Cell[FormationGrid.Columns * FormationGrid.Rows];
        for (int i = 0; i < cells.Length; i++)
        {
            int c = i % FormationGrid.Columns, r = i / FormationGrid.Columns;
            var back = PImage(card, "Cell" + (i + 1), "Card", TL, new Vector2(24f + c * (size.x + 10f), -70f - r * (size.y + 10f)), size, true);
            CornerRadius(back, 22f);
            back.color = empty;
            cells[i] = new MirrorBrawlView.Cell { back = back, face = BrawlFace(back.transform, "Face", MC, Vector2.zero, face), button = PTap(back.gameObject, back, null, 1.02f), drag = back.gameObject.AddComponent<DragHandle>() };
        }
        return cells;
    }

    static GameObject MakeMirrorBrawl()
    {
        const float head = 116f, side = 20f;
        var ink = ParchmentKit.Ink;
        var root = PRoot("MirrorBrawl");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<MirrorBrawlView>();
        var header = PHeader(root.transform, "Mirror Brawl");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(760f, 76f);
        (v.tokens, v.tokensText) = TokenPill(root.transform);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-378f, -30f), new Vector2(340f, 58f));
        v.timer = PText(timer.transform, "Text", "New heroes in 3d 09h", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);
        GameObject Page(string name) { var p = NewUI(name, panel.transform); Stretch((RectTransform)p.transform, 0, 0, 0, 0); return p; }
        v.ladderPage = Page("Ladder");
        v.teamPage = Page("Team");
        MakeBrawlLadder(v, v.ladderPage.transform);
        MakeBrawlTeam(v, v.teamPage.transform);
        v.teamPage.SetActive(false);

        var ghost = NewUI("Ghost", root.transform);
        v.ghost = (RectTransform)ghost.transform;
        v.ghost.sizeDelta = new Vector2(150f, 150f);
        v.ghostFace = BrawlFace(ghost.transform, "Face", MC, Vector2.zero, 150f);
        ghost.SetActive(false);
        v.callout = PCallout(root.transform);
        return root;
    }

    static void MakeBrawlLadder(MirrorBrawlView v, Transform page)
    {
        const float P = 24f, leftW = 560f, rightW = 500f, gap = 20f;
        var ink = ParchmentKit.Ink;
        var soft = ParchmentKit.InkSoft;
        var gold = ParchmentKit.Hex("FFD877");

        // ---------------------------------------------------------------- the week
        var left = SideColumn(page, "Week", BrawlTeal, 0f, 0f, P, P + leftW).transform;
        TopStrip(PText(left, "Title", "This week's heroes", 42, Color.white, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 14, 24, 54);
        v.weekSub = Fit(PText(left, "Sub", "The same for everyone: level 30, 3 stars", 26, gold, TextAlignmentOptions.Left, PFont.Black), 18f);
        TopStrip(v.weekSub.rectTransform, 24, 68, 24, 36);
        v.heroes = new AvatarIconView[5];
        v.heroTaps = new Button[5];
        v.roles = new TMP_Text[5];
        for (int i = 0; i < 5; i++)
        {
            var hit = PImage(left, "Hero" + (i + 1), "Card", TL, new Vector2(24f + i * 104f, -114f), new Vector2(96f, 134f), true);
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            v.heroes[i] = BrawlFace(hit.transform, "Face", TC, Vector2.zero, 96f);
            v.roles[i] = Fit(PText(hit.transform, "Role", "Attacker", 22, Color.white, TextAlignmentOptions.Center, PFont.Black), 15f);
            BottomStrip(v.roles[i].rectTransform, 0, 0, 0, 32);
            v.heroTaps[i] = PTap(hit.gameObject, hit, null, 1.03f);
        }
        TopStrip(PText(left, "Skills", "This week's skills", 36, Color.white, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 260, 24, 48);
        v.skills = new MirrorBrawlView.SkillTile[10];
        for (int i = 0; i < 10; i++)
        {
            var icon = BrawlSkill(left, "Skill" + (i + 1), TL, new Vector2(24f + i % 5 * 104f, -316f - i / 5 * 106f), 96f, out var back);
            var b = PTap(back.gameObject, back, null, 1.03f);
            var hold = back.gameObject.AddComponent<HoldButton>();
            hold.button = b;
            v.skills[i] = new MirrorBrawlView.SkillTile { hold = hold, icon = icon, back = back };
        }
        var box = PImage(left, "Defence", "Card");
        CornerRadius(box, 18f);
        box.color = ParchmentKit.Hex("163B48");
        BottomStrip(box.rectTransform, 24, 150, 24, 116);
        v.defence = Fit(PText(box.transform, "Text", "Your defence held 4 of 6 attacks", 27, Color.white, TextAlignmentOptions.Left, PFont.Black), 18f);
        TopStrip(v.defence.rectTransform, 20, 14, 20, 42);
        v.defenceSub = Fit(PText(box.transform, "Sub", "Rating from it: +40. Held +20, lost -20.", 24, ParchmentKit.Hex("CFE6EC"), TextAlignmentOptions.Left, PFont.Black), 16f);
        TopStrip(v.defenceSub.rectTransform, 20, 58, 20, 38);
        (v.changeTeam, _) = PButton(left, "ChangeTeam", "Button_Gold", "Change my team", 42, BL, Vector2.zero, new Vector2(300f, 106f));
        BottomStrip((RectTransform)v.changeTeam.transform, 24, 22, 24, 106);

        // ---------------------------------------------------------------- the ladder
        var midGo = NewUI("Middle", page);
        Stretch((RectTransform)midGo.transform, P + leftW + gap, P, P + rightW + gap, P);
        var mid = midGo.transform;
        Image Half(string name, bool first)
        {
            var c = PImage(mid, name, "Card");
            CornerRadius(c, 22f);
            c.color = ParchmentKit.Card;
            var rt = c.rectTransform;
            rt.anchorMin = new Vector2(first ? 0f : 0.5f, 1f);
            rt.anchorMax = new Vector2(first ? 0.5f : 1f, 1f);
            rt.offsetMin = new Vector2(first ? 0f : 8f, -122f);
            rt.offsetMax = new Vector2(first ? -8f : 0f, 0f);
            return c;
        }
        var a = Half("Rating", true).transform;
        TopStrip(PText(a, "Label", "Your rating", 24, soft, TextAlignmentOptions.Left, PFont.Black).rectTransform, 24, 12, 24, 34);
        v.rating = PText(a, "Value", "1,240", 54, ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.rating.rectTransform, 24, 44, 24, 66);
        var place = PImage(a, "Place", "Card", TR, new Vector2(-16f, -14f), new Vector2(210f, 44f));
        CornerRadius(place, 22f);
        place.color = ParchmentKit.Hex("E6D3B4");
        v.place = Fit(PText(place.transform, "Text", "Your place: #14", 23, ink, TextAlignmentOptions.Center, PFont.Black), 15f);
        Stretch(v.place.rectTransform, 10, 0, 10, 2);
        var f = Half("Fights", false).transform;
        TopStrip(PText(f, "Label", "Fights today", 24, soft, TextAlignmentOptions.Left, PFont.Black).rectTransform, 24, 12, 100, 34);
        v.fightsLeft = PText(f, "Left", "3 left", 27, ParchmentKit.Hex("8A4B00"), TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-24f, -10f), new Vector2(130f, 38f));
        v.dotFull = ParchmentKit.Hex("F5A623");
        v.dotUsed = ParchmentKit.Hex("E6D3B4");
        v.fightDots = new Image[5];
        for (int i = 0; i < 5; i++)
        {
            v.fightDots[i] = PImage(f, "Dot" + (i + 1), "Card", TL, new Vector2(24f + i * 48f, -62f), new Vector2(38f, 38f));
            CornerRadius(v.fightDots[i], 19f);
        }

        TopStrip(Fit(PText(mid, "Choose", "Choose an opponent", 38, ink, TextAlignmentOptions.Left, PFont.Title), 26f).rectTransform, 4, 134, 190, 40);
        v.last = Fit(PText(mid, "Last", "Won against Meera. +20 rating", 24, ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Left, PFont.Black), 16f);
        TopStrip(v.last.rectTransform, 4, 174, 190, 32);
        (v.reroll, _) = PButton(mid, "Reroll", "Button_Teal", "Reroll", 30, TR, new Vector2(0f, -136f), new Vector2(176f, 68f));
        v.foes = new MirrorBrawlView.Foe[3];
        for (int i = 0; i < 3; i++)
        {
            var row = PImage(mid, "Opponent" + (i + 1), "Card");
            CornerRadius(row, 22f);
            row.color = ParchmentKit.Card;
            TopStrip(row.rectTransform, 0, 212 + i * 132, 0, 122);
            var face = BrawlFace(row.transform, "Face", ML, new Vector2(16f, 0f), 92f);
            var title = Fit(PText(row.transform, "Name", "Meera [LG]", 32, ink, TextAlignmentOptions.Left, PFont.Black), 18f);
            Stretch(title.rectTransform, 124, 18, 330, 58);
            var rating = Fit(PText(row.transform, "Rating", "Rating 1,268", 25, soft, TextAlignmentOptions.Left, PFont.Black), 16f);
            Stretch(rating.rectTransform, 124, 64, 330, 20);
            var win = PText(row.transform, "Win", "Win +20", 25, ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-212f, -24f), new Vector2(130f, 36f));
            var lose = PText(row.transform, "Lose", "Lose -20", 25, ParchmentKit.Hex("A8322A"), TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-212f, -60f), new Vector2(130f, 36f));
            var (fight, label) = PButton(row.transform, "Fight", "Button_Gold", "Fight", 36, MR, new Vector2(-16f, 0f), new Vector2(180f, 86f));
            v.foes[i] = new MirrorBrawlView.Foe { root = row.gameObject, face = face, title = title, rating = rating, win = win, lose = lose, fight = fight, fightLabel = label };
        }

        var mile = PImage(mid, "Wins", "Card");
        CornerRadius(mile, 22f);
        mile.color = ParchmentKit.Card;
        BottomStrip(mile.rectTransform, 0, 0, 0, 280);
        v.wins = PText(mile.transform, "Title", "Wins: 7", 38, ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.wins.rectTransform, 24, 12, 300, 50);
        v.toNext = Fit(PText(mile.transform, "ToNext", "3 more to the next chest", 24, soft, TextAlignmentOptions.Right, PFont.Black), 16f);
        TopStrip(v.toNext.rectTransform, 260, 18, 24, 40);
        v.bar = PBar(mile.transform, "Bar", "Bar_Fill_Gold", 5f);
        TopStrip((RectTransform)v.bar.transform, 24, 70, 24, 36);
        v.chestArt = new[] { GameIcon("Chest_Common"), GameIcon("Chest_Rare"), GameIcon("Chest_Epic") };
        v.openChest = GameIcon("Chest_Common_Open");
        v.chests = new PowerSurgeView.Chest[3];
        for (int i = 0; i < 3; i++)
        {
            var cell = NewUI("Chest" + (i + 1), mile.transform);
            var rt = (RectTransform)cell.transform;
            rt.anchorMin = new Vector2(i / 3f, 0f);
            rt.anchorMax = new Vector2((i + 1) / 3f, 0f);
            rt.offsetMin = new Vector2(10f, 14f);
            rt.offsetMax = new Vector2(-4f, 162f);
            var hit = cell.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            var art = PImage(cell.transform, "Art", "Card", ML, new Vector2(4f, 0f), new Vector2(100f, 100f));
            art.type = Image.Type.Simple;
            art.preserveAspect = true;
            var text = Fit(PText(cell.transform, "Points", "10 wins", 28, ink, TextAlignmentOptions.Left, PFont.Black), 18f);
            TopStrip(text.rectTransform, 112, 24, 0, 42);
            var state = Fit(PText(cell.transform, "State", "Not yet", 24, soft, TextAlignmentOptions.Left, PFont.Black), 16f);
            TopStrip(state.rectTransform, 112, 68, 0, 40);
            var (claim, _) = PButton(cell.transform, "Claim", "Button_Gold", "Claim", 26, TL, new Vector2(110f, -68f), new Vector2(116f, 60f));
            v.chests[i] = new PowerSurgeView.Chest { root = cell, tap = PTap(cell, hit, null, 1.02f), art = art, points = text, state = state, claim = claim };
        }

        // ---------------------------------------------------------------- the board
        var right = SideColumn(page, "Board", ParchmentKit.Hex("E6D3B4"), 1f, 1f, -(P + rightW), -P).transform;
        TopStrip(PText(right, "Title", "This week", 42, ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 14, 24, 54);
        v.rows = VerticalScroll(right, "Rows", 18, 80, 18, 210, out _);
        var vl = v.rows.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 8f;
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        v.rowTemplate = MakeBoardRow(v.rows);
        v.rowTemplate.gameObject.SetActive(false);
        v.mine = MakeBoardRow(right);
        BottomStrip((RectTransform)v.mine.transform, 18, 124, 18, 72);
        (v.rankRewards, _) = PButton(right, "RankRewards", "Button_Teal", "Rank rewards", 34, BC, new Vector2(0f, 20f), new Vector2(rightW - 36f, 90f));
    }

    static void MakeBrawlTeam(MirrorBrawlView v, Transform page)
    {
        const float P = 24f, gridW = 790f, poolW = 500f, gap = 20f, cellSize = 178f;
        var ink = ParchmentKit.Ink;
        var soft = ParchmentKit.InkSoft;

        // ---------------------------------------------------------------- the grid
        var left = SideColumn(page, "Formation", BrawlTeal, 0f, 0f, P, P + gridW).transform;
        TopStrip(PText(left, "Title", "Formation", 42, Color.white, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 10, 300, 54);
        TopStrip(PText(left, "Hint", "Drag heroes to move them", 25, ParchmentKit.Hex("CFE6EC"), TextAlignmentOptions.Right, PFont.Black).rectTransform, 330, 18, 24, 40);
        v.cellEmpty = ParchmentKit.Hex("2F6476");
        v.cellTaken = ParchmentKit.Hex("DCEBEF");
        v.cellPicked = ParchmentKit.Hex("FFC95C");
        v.cells = FormationCells(left, new Vector2(cellSize, cellSize), 148f, v.cellEmpty);
        BottomStrip(PText(left, "Back", "Back", 27, Color.white, TextAlignmentOptions.Left, PFont.Black).rectTransform, 24, 14, 500, 42);
        BottomStrip(PText(left, "Front", "Front: meets the enemy first", 27, ParchmentKit.Hex("FFD877"), TextAlignmentOptions.Right, PFont.Black).rectTransform, 200, 14, 24, 42);

        // ---------------------------------------------------------------- the five
        var midGo = NewUI("Heroes", page);
        Stretch((RectTransform)midGo.transform, P + gridW + gap, P, P + poolW + gap, P);
        v.rowNormal = ParchmentKit.Card;
        v.rowPicked = ParchmentKit.Hex("FFE3A0");
        v.slotNormal = ink;
        v.slotPicked = ParchmentKit.Hex("F28C00");
        v.team = new MirrorBrawlView.HeroRow[5];
        for (int i = 0; i < 5; i++)
        {
            var row = PImage(midGo.transform, "Hero" + (i + 1), "Card", true);
            CornerRadius(row, 24f);
            row.color = v.rowNormal;
            var rt = row.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f - (i + 1) / 5f);
            rt.anchorMax = new Vector2(1f, 1f - i / 5f);
            rt.offsetMin = new Vector2(0f, i == 4 ? 0f : 6f);
            rt.offsetMax = new Vector2(0f, i == 0 ? 0f : -6f);
            var h = new MirrorBrawlView.HeroRow { back = row, button = PTap(row.gameObject, row, null, 1.01f), slots = new Button[2], icons = new Image[2], slotBacks = new Image[2], plus = new GameObject[2] };
            h.face = BrawlFace(row.transform, "Face", ML, new Vector2(16f, 0f), 108f);
            h.title = Fit(PText(row.transform, "Name", "Hanuman", 34, ink, TextAlignmentOptions.BottomLeft, PFont.Black), 18f);
            Stretch(h.title.rectTransform, 138, 20, 250, 84);
            h.role = Fit(PText(row.transform, "Role", "Tank", 25, soft, TextAlignmentOptions.TopLeft, PFont.Black), 16f);
            Stretch(h.role.rectTransform, 138, 88, 250, 20);
            for (int k = 0; k < 2; k++)
            {
                h.icons[k] = BrawlSkill(row.transform, "Slot" + (k + 1), MR, new Vector2(k == 0 ? -134f : -16f, 0f), 108f, out h.slotBacks[k]);
                h.slots[k] = PTap(h.slotBacks[k].gameObject, h.slotBacks[k], null, 1.03f);
                var plus = PImage(h.slotBacks[k].transform, "Empty", "Card");
                CornerRadius(plus, 12f);
                plus.color = ParchmentKit.Hex("FFF4D6");
                plus.raycastTarget = false;
                Stretch(plus.rectTransform, 6, 6, 6, 6);
                Stretch(PText(plus.transform, "Plus", "+", 58, ParchmentKit.Hex("8A4B00"), TextAlignmentOptions.Center, PFont.Title).rectTransform, 0, 0, 0, 4);
                h.plus[k] = plus.gameObject;
            }
            v.team[i] = h;
        }

        // ---------------------------------------------------------------- the pool
        var right = SideColumn(page, "Pool", ParchmentKit.Hex("E6D3B4"), 1f, 1f, -(P + poolW), -P).transform;
        v.poolTitle = Fit(PText(right, "Title", "Pick a skill for Shiva", 37, ink, TextAlignmentOptions.Left, PFont.Title), 22f);
        TopStrip(v.poolTitle.rectTransform, 22, 10, 22, 50);
        v.poolFree = Color.white;
        v.poolUsed = ParchmentKit.Parchment;
        v.pool = new MirrorBrawlView.SkillTile[10];
        for (int i = 0; i < 10; i++)
        {
            var t = PImage(right, "Skill" + (i + 1), "Card", TL, new Vector2(18f + i % 2 * 235f, -66f - i / 2 * 130f), new Vector2(229f, 122f), true);
            CornerRadius(t, 18f);
            var icon = BrawlSkill(t.transform, "Icon", ML, new Vector2(10f, 0f), 84f, out var iconBack);
            iconBack.raycastTarget = false;
            var name = Fit(PText(t.transform, "Name", "Armour Breaker", 25, ink, TextAlignmentOptions.BottomLeft, PFont.Black), 16f);
            name.textWrappingMode = TextWrappingModes.Normal;
            Stretch(name.rectTransform, 102, 10, 6, 46);
            var sub = Fit(PText(t.transform, "On", "On Hanuman", 21, soft, TextAlignmentOptions.TopLeft, PFont.Black), 14f);
            Stretch(sub.rectTransform, 102, 78, 6, 10);
            var b = PTap(t.gameObject, t, null, 1.02f);
            var hold = t.gameObject.AddComponent<HoldButton>();
            hold.button = b;
            v.pool[i] = new MirrorBrawlView.SkillTile { hold = hold, icon = icon, back = t, title = name, sub = sub };
        }
        var note = Fit(PText(right, "Note", "Each skill can be on one hero. A used one changes places. Hold a skill to read what it does.", 22, soft, TextAlignmentOptions.Left, PFont.Black), 15f);
        note.textWrappingMode = TextWrappingModes.Normal;
        BottomStrip(note.rectTransform, 22, 116, 18, 62);
        (v.save, v.saveLabel) = PButton(right, "Save", "Button_Gold", "Save team", 42, BL, Vector2.zero, new Vector2(300f, 92f));
        BottomStrip((RectTransform)v.save.transform, 18, 18, 18, 92);
    }
}
