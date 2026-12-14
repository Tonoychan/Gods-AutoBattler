using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Player card popup (Design board "Player card"): another player's face + level badge, alliance, Town Hall,
/// status, Power / Honor / Arena pills, most used heroes, "You vs ..." and the Message / Invite / Scout / Attack row.
/// Tools > UI > Parchment > Rebuild Player Card
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Player Card", priority = 61)]
    public static void RebuildPlayerCard()
    {
        var reg = Screens();
        reg.playerCard = SavePrefab<PlayerCardView>(MakePlayerCard(), ScreenDir, "PlayerCard", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    /// <summary>The blue round player-level badge (Town HUD look) on a corner of an avatar; returns its number.</summary>
    static TextMeshProUGUI PLevelBadge(Transform parent, Vector2 anchor, Vector2 pos, float size)
    {
        // the avatar is a Mask: the badge goes on a same-size frame laid over it (next sibling), so it isn't clipped
        var av = (RectTransform)parent;
        var over = (RectTransform)NewUI(parent.name + "Badge", av.parent).transform;
        over.anchorMin = av.anchorMin; over.anchorMax = av.anchorMax; over.pivot = av.pivot;
        over.anchoredPosition = av.anchoredPosition; over.sizeDelta = av.sizeDelta;
        over.SetSiblingIndex(av.GetSiblingIndex() + 1);
        var ring = PImage(over, "LevelBadge", "Circle", anchor, pos, new Vector2(size, size));
        ring.type = Image.Type.Simple;
        ring.color = ParchmentKit.Ink;
        ring.raycastTarget = false;
        var fill = PImage(ring.transform, "Fill", "Circle", MC, Vector2.zero, new Vector2(size - 8f, size - 8f));
        fill.type = Image.Type.Simple;
        fill.color = ParchmentKit.Hex("2E80D1");
        fill.raycastTarget = false;
        var n = PText(ring.transform, "Value", "1", size * 0.46f, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(n.rectTransform, 0, 0, 0, 3);
        n.raycastTarget = false;
        return n;
    }

    static GameObject MakePlayerCard()
    {
        var root = NewUI("PlayerCard");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<PlayerCardView>();
        var p = PModal(root, new Vector2(1400f, 900f), "Player profile", out _, out v.close, out v.title);
        v.star = ParchmentKit.S("Star");
        v.starOff = ParchmentKit.S("Star_Off");

        // ---------------------------------------------------------------- who
        var av = NestItem(AvatarIconPrefab(), p, "Avatar");
        Pin((RectTransform)av.transform, TL, new Vector2(30f, -30f), new Vector2(200f, 200f));
        v.avatar = av.GetComponent<AvatarIconView>();
        v.level = PLevelBadge(av.transform, BR, new Vector2(14f, -14f), 64f);

        // name big beside the face, the alliance chip right after it (placed at runtime), as on the design board
        v.playerName = PText(p, "Name", "Player", 52, ParchmentKit.Ink, TextAlignmentOptions.MidlineLeft, PFont.Title, TL, new Vector2(264f, -26f), new Vector2(560f, 66f));
        v.playerName.textWrappingMode = TextWrappingModes.NoWrap;
        v.playerName.overflowMode = TextOverflowModes.Ellipsis;
        v.playerName.enableAutoSizing = true;   // a long name shrinks (to 36) before it is cut
        v.playerName.fontSizeMin = 36f;
        v.playerName.fontSizeMax = 52f;
        var chip = PImage(p, "Alliance", "Button_Square", TL, new Vector2(600f, -32f), new Vector2(460f, 54f));
        var chipIcon = NewUI("Icon", chip.transform);
        Pin((RectTransform)chipIcon.transform, ML, new Vector2(14f, 2f), new Vector2(22f, 24f));
        var chipImg = AddImage(chipIcon, HudIcon("Shield"), false);
        chipImg.color = ParchmentKit.Hex("8A5A2B");
        chipImg.raycastTarget = false;
        v.tagText = PText(chip.transform, "Text", "[TAG] Alliance", 26, ParchmentKit.Ink, TextAlignmentOptions.MidlineLeft, PFont.Black);
        Stretch(v.tagText.rectTransform, 46, 0, 14, 4);
        v.tagText.textWrappingMode = TextWrappingModes.NoWrap;
        v.tagText.overflowMode = TextOverflowModes.Ellipsis;
        v.tagChip = chip.gameObject;

        v.sub = PText(p, "Sub", "Town Hall I", 28, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black, TL, new Vector2(264f, -104f), new Vector2(800f, 40f));

        var st = PImage(p, "Status", "Card_Outlined", TL, new Vector2(264f, -160f), new Vector2(440f, 54f));
        v.statusDot = PImage(st.transform, "Dot", "Circle", ML, new Vector2(18f, 1f), new Vector2(16f, 16f));
        v.statusDot.type = Image.Type.Simple;
        v.status = PText(st.transform, "Text", "Peaceful", 24, ParchmentKit.Ink, TextAlignmentOptions.MidlineLeft, PFont.Black);
        Stretch(v.status.rectTransform, 46, 0, 12, 3);
        v.status.textWrappingMode = TextWrappingModes.NoWrap;

        // ---------------------------------------------------------------- how strong
        TMP_Text Stat(string name, Sprite icon, string tint, float x, string label)
        {
            var pill = PImage(p, name, "Pill_Dark", TL, new Vector2(x, -262f), new Vector2(420f, 66f));
            pill.color = ParchmentKit.Hex("6E5A48");
            var ic = NewUI("Icon", pill.transform);
            Pin((RectTransform)ic.transform, ML, new Vector2(18f, 1f), new Vector2(38f, 38f));
            var im = AddImage(ic, icon, false);
            im.color = tint != null ? ParchmentKit.Hex(tint) : Color.white;
            im.preserveAspect = true;
            im.raycastTarget = false;
            var val = PText(pill.transform, "Value", "0", 32, Color.white, TextAlignmentOptions.MidlineLeft, PFont.Black);
            Stretch(val.rectTransform, 70, 0, 130, 3);
            var l = PText(pill.transform, "Label", label, 18, ParchmentKit.Hex("CFC4B6"), TextAlignmentOptions.MidlineRight, PFont.Black);
            Stretch(l.rectTransform, 200, 0, 22, 2);
            return val;
        }
        v.power = Stat("Power", HudIcon("Bolt"), "9FE0FF", 30f, "POWER");
        v.honor = Stat("Honor", HudIcon("Swords"), "FFD36B", 474f, "HONOR");
        v.arena = Stat("Arena", GameIcon("Tile_Rankings"), null, 918f, "ARENA");

        // ---------------------------------------------------------------- most used heroes
        PText(p, "HeroesTitle", "MOST USED HEROES", 20, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black, TL, new Vector2(30f, -356f), new Vector2(500f, 30f));
        v.heroes = new PlayerCardView.HeroSlot[PlayerCardInfo.TopHeroes];
        for (int i = 0; i < v.heroes.Length; i++)
        {
            var slot = new PlayerCardView.HeroSlot();
            var go = NewUI("Hero" + (i + 1), p);
            Pin((RectTransform)go.transform, TL, new Vector2(30f + i * 168f, -396f), new Vector2(150f, 230f));
            slot.root = go;
            var face = NestItem(AvatarIconPrefab(), go.transform, "Avatar");
            Pin((RectTransform)face.transform, TC, Vector2.zero, new Vector2(150f, 150f));
            slot.face = face.GetComponent<AvatarIconView>();
            var bar = PSolid(face.transform, "LevelBar", new Color(0.23f, 0.16f, 0.12f, 0.82f));
            Pin(bar.rectTransform, BC, new Vector2(0f, 6f), new Vector2(136f, 30f));
            CornerRadius(bar, 8f);
            bar.raycastTarget = false;
            slot.level = PText(bar.transform, "Text", "Lv 1", 20, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(slot.level.rectTransform, 0, 0, 0, 2);
            var stars = NewUI("Stars", go.transform);
            Pin((RectTransform)stars.transform, TC, new Vector2(0f, -158f), new Vector2(150f, 24f));
            var row = HRow(stars, 1f, TextAnchor.MiddleCenter);
            row.childControlWidth = row.childControlHeight = false;
            slot.stars = new Image[6];
            for (int s = 0; s < slot.stars.Length; s++)
            {
                var sgo = NewUI("Star" + (s + 1), stars.transform);
                Size(sgo, 23f, 23f);
                slot.stars[s] = AddImage(sgo, v.starOff, false);
                slot.stars[s].preserveAspect = true;
                slot.stars[s].raycastTarget = false;
            }
            slot.fights = PText(go.transform, "Fights", "0 fights", 20, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, TC, new Vector2(0f, -188f), new Vector2(160f, 30f));
            v.heroes[i] = slot;
        }
        v.heroesEmpty = PText(p, "HeroesEmpty", "No fights yet", 26, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black, TL, new Vector2(30f, -420f), new Vector2(700f, 40f));
        v.heroesEmpty.gameObject.SetActive(false);

        // ---------------------------------------------------------------- you vs them
        v.vsTitle = PText(p, "VsTitle", "YOU VS PLAYER", 20, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black, TL, new Vector2(900f, -356f), new Vector2(438f, 30f));
        v.vsTitle.textWrappingMode = TextWrappingModes.NoWrap;
        v.vsTitle.overflowMode = TextOverflowModes.Ellipsis;
        var vs = PImage(p, "Vs", "Card_Outlined", TL, new Vector2(900f, -396f), new Vector2(438f, 124f));
        v.vsRecord = PText(vs.transform, "Record", "No fights yet", 30, ParchmentKit.Ink, TextAlignmentOptions.MidlineLeft, PFont.Black, TL, new Vector2(24f, -18f), new Vector2(400f, 44f));
        v.vsLast = PText(vs.transform, "Last", "", 22, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black, TL, new Vector2(24f, -66f), new Vector2(400f, 34f));

        // ---------------------------------------------------------------- buttons
        var line = PSolid(p, "Line", new Color(0.23f, 0.16f, 0.12f, 0.15f));
        Pin(line.rectTransform, BC, new Vector2(0f, 128f), new Vector2(1308f, 3f));
        (v.message, _) = PButton(p, "Message", "Button_Brown", "Message", 30, BL, new Vector2(30f, 24f), new Vector2(250f, 88f));
        (v.invite, _) = PButton(p, "Invite", "Button_Brown", "Invite to alliance", 30, BL, new Vector2(300f, 24f), new Vector2(340f, 88f));
        (v.attack, _) = PButton(p, "Attack", "Button_Teal", "Attack", 34, BR, new Vector2(-30f, 24f), new Vector2(240f, 88f));
        TextMeshProUGUI scoutLabel;
        (v.scout, scoutLabel) = PButton(p, "Scout", "Button_Gold", "Scout", 32, BR, new Vector2(-290f, 24f), new Vector2(210f, 88f));
        scoutLabel.rectTransform.offsetMin = new Vector2(52f, scoutLabel.rectTransform.offsetMin.y);
        var eye = NewUI("Eye", v.scout.transform);
        Pin((RectTransform)eye.transform, ML, new Vector2(22f, 4f), new Vector2(42f, 28f));
        var eyeImg = AddImage(eye, HudIcon("Eye"), false);
        eyeImg.preserveAspect = true;
        eyeImg.raycastTarget = false;
        return root;
    }
}
