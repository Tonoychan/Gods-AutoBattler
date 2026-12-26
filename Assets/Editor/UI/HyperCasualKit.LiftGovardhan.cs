using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Lift Govardhan window (design board "Lift Govardhan"). Prefab: Screens/LiftGovardhan. Art: Assets/Art/Events (Tools > UI > Import Map Pictures).</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Lift Govardhan", priority = 46)]
    public static void RebuildLiftGovardhan()
    {
        var reg = Screens();
        BuildLiftGovardhan(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildLiftGovardhan(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.liftGovardhan = SavePrefab<LiftGovardhanView>(MakeLiftGovardhan(reg.rewardTile), ScreenDir, "LiftGovardhan", overwrite);
    }

    static GameObject MakeLiftGovardhan(RewardTileView tile)
    {
        var root = NewUI("LiftGovardhan");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<LiftGovardhanView>();
        v.tilePrefab = tile;
        v.doneBack = ParchmentKit.Hex("D3EBD5");
        v.doneLine = ParchmentKit.Hex("8FC79A");
        v.nextBack = ParchmentKit.Hex("FFF1CF");
        v.nextLine = ParchmentKit.Hex("F2A623");
        v.laterBack = ParchmentKit.Card;
        v.laterLine = ParchmentKit.Line;
        var panel = PModal(root, new Vector2(1640f, 960f), "Lift Govardhan", out _, out v.close, out var title);
        v.title = title;
        v.message = PText(panel, "Message", "", 34, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.message.rectTransform, 40, 40, 40, 40);
        v.message.textWrappingMode = TextWrappingModes.Normal;
        var content = NewUI("Content", panel);
        Stretch((RectTransform)content.transform, 30, 30, 30, 30);
        v.content = content;

        // ---------------------------------------------------------------- Krishna and the hill (left)
        const float leftW = 560f;
        var sky = PImage(content.transform, "Sky", "Card");
        CornerRadius(sky, 26f);
        sky.color = ParchmentKit.Hex("6DB5E0");
        var srt = sky.rectTransform;
        srt.anchorMin = Vector2.zero;
        srt.anchorMax = new Vector2(0f, 1f);
        srt.offsetMin = Vector2.zero;
        srt.offsetMax = new Vector2(leftW, 0f);
        var clip = PClip(sky.transform, "Clip", 0f, 26f);
        for (int i = 0; i < 9; i++)   // rain
        {
            var drop = PSolid(clip, "Rain", new Color(1f, 1f, 1f, 0.5f));
            Pin(drop.rectTransform, TL, new Vector2(30f + i * 62f, i % 2 == 0 ? 10f : -50f), new Vector2(5f, 110f));
            drop.rectTransform.localEulerAngles = new Vector3(0f, 0f, -12f);
        }
        Image Blob(Transform parent, string name, string hex, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var b = AddImage(NewUI(name, parent), ParchmentKit.S("Circle"), false);
            Pin(b.rectTransform, anchor, pos, size);
            b.color = ParchmentKit.Hex(hex);
            b.preserveAspect = false;   // wide, flat circles make the hill
            b.raycastTarget = false;
            return b;
        }
        Blob(clip, "Ground", "79AF5C", BC, new Vector2(0f, -250f), new Vector2(1100f, 420f));
        // Krishna and the hill on his finger rise together
        Image Art(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var im = AddImage(NewUI(name, parent), AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Events/{name}.png"), false);
            im.preserveAspect = true;
            im.raycastTarget = false;
            Pin(im.rectTransform, BC, pos, size);
            return im;
        }
        var lift = NewUI("Hill", clip);
        v.hill = (RectTransform)lift.transform;
        v.hillLow = 0f;
        v.hillHigh = 90f;
        Pin(v.hill, BC, new Vector2(0f, v.hillLow), new Vector2(540f, 610f));
        Art(lift.transform, "GovardhanHill", new Vector2(0f, 358f), new Vector2(540f, 234f));
        Art(lift.transform, "KrishnaLifting", new Vector2(-92f, 0f), new Vector2(194f, 400f));   // his finger, at 97% of the picture's width, is under the hill's middle
        v.bar = PBar(sky.transform, "Bar", "Bar_Fill_Gold", 5f);
        BottomStrip((RectTransform)v.bar.transform, 22, 22, 22, 50);
        v.barText = PText(v.bar.transform, "Text", "58% lifted", 28, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.barText.rectTransform, 0, 0, 0, 2);

        // ---------------------------------------------------------------- the gifts (right)
        var side = NewUI("Side", content.transform);
        Stretch((RectTransform)side.transform, leftW + 30f, 0, 0, 0);
        var about = PText(side.transform, "About", "Every fight won, summon and building upgrade in the kingdom lifts the hill. Everyone gets the gifts.", 27, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black);
        TopStrip(about.rectTransform, 4, 4, 300, 76);
        about.textWrappingMode = TextWrappingModes.Normal;
        var timer = PImage(side.transform, "Timer", "Pill_Dark", TR, new Vector2(0f, -8f), new Vector2(270f, 56f));
        v.timer = PText(timer.transform, "Text", "2d 09h left", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 8, 0, 8, 3);
        v.tiers = new LiftGovardhanView.Tier[4];
        for (int i = 0; i < 4; i++)
        {
            var line = PImage(side.transform, "Tier" + (i + 1), "Card");
            CornerRadius(line, 22f);
            TopStrip(line.rectTransform, 0, 96 + i * 136, 0, 124);
            var back = PImage(line.transform, "Fill", "Card");
            CornerRadius(back, 18f);
            Stretch(back.rectTransform, 4, 4, 4, 4);
            var t = new LiftGovardhanView.Tier { root = line.gameObject, line = line, back = back };
            t.percent = PText(back.transform, "Percent", (i + 1) * 25 + "%", 42, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(26f, 0f), new Vector2(240f, 60f));
            // "12,500 pts" fits beside the gifts (user); a bigger goal shrinks the text instead of running under them
            t.percent.enableAutoSizing = true;
            (t.percent.fontSizeMin, t.percent.fontSizeMax) = (26f, 42f);
            t.tiles = TileRow(back.transform, "Tiles");
            Pin(t.tiles, ML, new Vector2(280f, 0f), new Vector2(400f, 94f));
            t.state = PText(back.transform, "State", "Sent by Mail", 26, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-26f, 0f), new Vector2(240f, 50f));
            v.tiers[i] = t;
        }
        var mine = PImage(side.transform, "Mine", "Card");
        CornerRadius(mine, 22f);
        mine.color = ParchmentKit.Hex("CFE2F2");
        BottomStrip(mine.rectTransform, 0, 0, 0, 118);
        v.mine = PText(mine.transform, "Points", "Your part: 420 points", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(28f, -18f), new Vector2(620f, 44f));
        v.toHelper = PText(mine.transform, "Helper", "80 more for the helper's bonus", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(28f, -64f), new Vector2(620f, 38f));
        v.helperTiles = TileRow(mine.transform, "Tiles");
        v.helperTiles.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
        Pin(v.helperTiles, MR, new Vector2(-24f, 0f), new Vector2(300f, 94f));
        return root;
    }

    /// <summary>The Town's event callout over the Events tab (canvas design): colour, hero, name, one line, time left and a
    /// thin bar, a tail pointing down at the tab, and a "–" that shrinks it to a small pill ("+" opens it again).
    /// The caller places the root (pivot at the tail).</summary>
    static EventBannerView EventBanner(Transform parent)
    {
        var dark = ParchmentKit.Hex("3A2A1E");
        var rootGo = NewUI("EventCallout", parent);
        ((RectTransform)rootGo.transform).sizeDelta = new Vector2(600f, 140f);
        var b = rootGo.AddComponent<EventBannerView>();
        // the tail: a square turned 45°, its two lower edges dark, under the card and the pill (drawn first)
        var tail = PSolid(rootGo.transform, "Tail", dark);
        Pin(tail.rectTransform, TL, new Vector2(226f, -86f), new Vector2(34f, 34f));
        tail.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
        tail.raycastTarget = false;
        b.tail = tail.rectTransform;
        var tailFill = PSolid(tail.transform, "Fill", Color.white);
        Stretch(tailFill.rectTransform, 0, 4, 4, 0);
        tailFill.raycastTarget = false;
        b.tailTint = tailFill;

        var frame = PImage(rootGo.transform, "EventCard", "Card", TL, Vector2.zero, new Vector2(600f, 100f), true);
        CornerRadius(frame, 24f);
        frame.color = dark;
        b.card = frame.gameObject;
        b.button = PTap(frame.gameObject, frame, null, 1.03f);
        b.tint = PImage(frame.transform, "Tint", "Card");
        CornerRadius(b.tint, 20f);
        Stretch(b.tint.rectTransform, 4, 4, 4, 4);
        var clip = PClip(frame.transform, "Clip", 4f, 20f);
        b.art = AddImage(NewUI("Art", clip), null, false);
        b.art.preserveAspect = true;
        b.art.raycastTarget = false;
        Pin(b.art.rectTransform, TL, new Vector2(6f, -4f), new Vector2(118f, 140f));   // cut at the waist
        b.title = PText(frame.transform, "Title", "Power Surge", 30, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined, TL, new Vector2(136f, -8f), new Vector2(290f, 38f));
        b.timer = PText(frame.transform, "Timer", "2d 09h", 22, Color.white, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-44f, -12f), new Vector2(150f, 32f));   // clear of the "–" on the corner
        b.sub = PText(frame.transform, "Sub", "Today: Summons and heroes", 20, Color.white, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(136f, -44f), new Vector2(440f, 26f));
        b.bar = PBar(frame.transform, "Bar", "Bar_Fill_Gold", 3f);
        Pin((RectTransform)b.bar.transform, BL, new Vector2(136f, 10f), new Vector2(360f, 18f));
        b.percent = PText(b.bar.transform, "Percent", "58%", 20, Color.white, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(88f, 0f), new Vector2(80f, 26f));
        (b.minimize, _) = PButton(frame.transform, "Minimize", "Button_Gold", "–", 30, TR, new Vector2(18f, 18f), new Vector2(48f, 48f));

        // small: name and "time · percent" in a pill, "+" opens the card again
        var pill = PImage(rootGo.transform, "EventPill", "Card", TL, new Vector2(99f, -40f), new Vector2(280f, 60f), true);
        CornerRadius(pill, 20f);
        pill.color = dark;
        b.pill = pill.gameObject;
        b.pillTint = PImage(pill.transform, "Tint", "Card");
        CornerRadius(b.pillTint, 16f);
        Stretch(b.pillTint.rectTransform, 4, 4, 4, 4);
        b.pillTitle = PText(pill.transform, "Title", "Battle Honors", 22, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined, TL, new Vector2(16f, -5f), new Vector2(196f, 28f));
        b.pillSub = PText(pill.transform, "Sub", "1d 06h · 0%", 18, Color.white, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(16f, -31f), new Vector2(196f, 24f));
        (b.expand, _) = PButton(pill.transform, "Expand", "Button_Gold", "+", 30, MR, new Vector2(-10f, 0f), new Vector2(48f, 48f));
        pill.gameObject.SetActive(false);
        rootGo.SetActive(false);
        return b;
    }
}
