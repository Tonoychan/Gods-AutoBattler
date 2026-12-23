using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Kubera's Wheel (boards "Kubera's Wheel" 1 to 3 on the phase 5 canvas). Prefab: Screens/KuberasWheel.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Kubera's Wheel", priority = 46)]
    public static void RebuildKuberasWheel()
    {
        var reg = Screens();
        BuildKuberasWheel(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildKuberasWheel(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.kuberasWheel = SavePrefab<KuberasWheelView>(MakeKuberasWheel(reg.rewardTile), ScreenDir, "KuberasWheel", overwrite);
    }

    /// <summary>A white shape with a soft edge, baked once; inside: how many pixels a point lies inside of it.</summary>
    static Sprite SmoothShape(string name, int w, int h, System.Func<float, float, float> inside)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(inside(x + 0.5f, y + 0.5f) + 0.5f)));
        tex.Apply();
        var baked = Baked(name, Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f)));
        Object.DestroyImmediate(tex);
        return baked;
    }

    static GameObject MakeKuberasWheel(RewardTileView tile)
    {
        const float head = 116f, side = 20f, P = 24f, leftW = 440f, rightW = 580f, gap = 20f, size = 740f;
        var ink = ParchmentKit.Ink;
        var root = PRoot("KuberasWheel");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<KuberasWheelView>();
        v.tilePrefab = tile;
        v.coins = GameIcon("CoinStack");
        v.gems = GameIcon("GemPile");
        v.heroShard = GameIcon("HeroShard");
        v.skillShard = tile.skillShard;
        v.pot = GameIcon("CoinPouch");
        v.chestArt = tile.chests;
        var header = PHeader(root.transform, "Kubera's Wheel");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(760f, 76f);
        (v.tokens, v.tokensText) = TokenPill(root.transform);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-378f, -30f), new Vector2(340f, 58f));
        v.timer = PText(timer.transform, "Text", "Ends in 4d 09h", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ---------------------------------------------------------------- Kubera
        var left = SideColumn(panel.transform, "Kubera", ParchmentKit.Hex("5A2A6B"), 0f, 0f, P, P + leftW);
        var clip = PClip(left.transform, "Clip", 0f, 24f);
        SunRays(clip, new Vector2(0f, 190f), 1100f);
        var art = PImage(left.transform, "Art", "Card", TC, new Vector2(0f, -16f), new Vector2(380f, 400f));
        art.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/HeroUi/Kubera_Portrait.png");
        art.type = Image.Type.Simple;
        art.preserveAspect = true;
        var line = PText(left.transform, "Line", "The god of wealth shares his treasure", 38, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        line.textWrappingMode = TextWrappingModes.Normal;
        TopStrip(line.rectTransform, 20, 428, 20, 100);
        v.rules = Fit(PText(left.transform, "Rules", "One free spin every day.", 27, Color.white, TextAlignmentOptions.TopLeft, PFont.Black), 18f);
        v.rules.textWrappingMode = TextWrappingModes.Normal;
        TopStrip(v.rules.rectTransform, 26, 546, 20, 200);
        (v.chances, _) = PButton(left.transform, "Chances", "Button_Teal", "All chances", 34, BC, new Vector2(0f, 22f), new Vector2(leftW - 44f, 84f));

        // ---------------------------------------------------------------- the wheel
        var mid = NewUI("Middle", panel.transform);
        Stretch((RectTransform)mid.transform, P + leftW + gap, P, P + rightW + gap, P);
        var room = NewUI("Room", mid.transform);
        v.room = (RectTransform)room.transform;
        Stretch(v.room, 0, 0, 0, 148);
        var frame = NewUI("Frame", room.transform);
        v.frame = (RectTransform)frame.transform;
        Pin(v.frame, MC, Vector2.zero, new Vector2(size, size + 20f));
        var disc = SmoothShape("Wheel_Disc", 768, 768, (x, y) => 382f - Mathf.Sqrt((x - 384f) * (x - 384f) + (y - 384f) * (y - 384f)));   // the kit's circle is too small for this size
        Image Disc(Transform parent, string name, float d, Color c, Vector2 pos = default)
        {
            var i = PImage(parent, name, "Circle", MC, pos, new Vector2(d, d));
            i.sprite = disc;
            i.type = Image.Type.Simple;
            i.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            i.color = c;
            return i;
        }
        var cream = ParchmentKit.Hex("FFF3D6");
        var rimColor = ParchmentKit.Hex("8A5410");
        var center = new Vector2(0f, -10f);
        Disc(frame.transform, "Rim", size, rimColor, center);
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI / 8f;
            Disc(frame.transform, "Lamp" + i, 16f, cream, center + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (size * 0.5f - 13f));
        }
        var wheel = Disc(frame.transform, "Wheel", size - 52f, cream, center);
        v.wheel = wheel.rectTransform;
        string[] colors = { "F2C14E", "7FB069", "6FA8DC", "B07CC6", "D9925B", "5FB7B2", "4C78B5", "C0392B" };
        for (int i = 0; i < colors.Length; i++)
        {
            var s = Disc(wheel.transform, "Slice" + (i + 1), size - 58f, ParchmentKit.Hex(colors[i]));
            s.type = Image.Type.Filled;
            s.fillMethod = Image.FillMethod.Radial360;
            s.fillOrigin = (int)Image.Origin360.Top;
            s.fillClockwise = true;
            s.fillAmount = 1f / 8f;
            s.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 22.5f - i * 45f);   // its middle at i x 45 degrees, clockwise from the top
        }
        v.slices = new KuberasWheelView.Slice[colors.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            var edge = PImage(wheel.transform, "Edge" + (i + 1), "Card", MC, Vector2.zero, new Vector2(6f, size * 0.5f - 29f));
            edge.type = Image.Type.Simple;
            edge.sprite = null;
            edge.color = cream;
            edge.rectTransform.pivot = new Vector2(0.5f, 0f);
            edge.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 22.5f - i * 45f);
            var arm = NewUI("Prize" + (i + 1), wheel.transform);
            var art2 = (RectTransform)arm.transform;
            Pin(art2, MC, Vector2.zero, new Vector2(150f, 150f));
            art2.pivot = new Vector2(0.5f, 0.5f);
            art2.localRotation = Quaternion.Euler(0f, 0f, -i * 45f);
            art2.anchoredPosition = (Vector2)(art2.localRotation * Vector3.up) * 228f;
            var icon = PImage(arm.transform, "Icon", "Card", MC, new Vector2(0f, 8f), new Vector2(128f, 118f));
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var amount = Fit(PText(arm.transform, "Amount", "2,000", 34, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, MC, new Vector2(0f, -62f), new Vector2(170f, 44f)), 20f);
            v.slices[i] = new KuberasWheelView.Slice { icon = icon, amount = amount };
        }
        Disc(frame.transform, "Hub", 150f, rimColor, center);
        Disc(frame.transform, "HubFace", 126f, ParchmentKit.Hex("F0A92E"), center);
        PIcon(frame.transform, "HubToken", UiTheme.Instance.eventTokenIcon, MC, center, 104f, Color.white).rectTransform.pivot = new Vector2(0.5f, 0.5f);
        var wedge = SmoothShape("Wheel_Pointer", 128, 144, (x, y) => (y * 0.44f - Mathf.Abs(x - 64f)) * 0.915f);   // its tip is at the bottom
        foreach (var (name, w, h, color, y) in new[] { ("PointerEdge", 86f, 100f, cream, 10f), ("Pointer", 62f, 74f, ParchmentKit.Hex("B5382D"), 4f) })
        {
            var p = PImage(frame.transform, name, "Card", TC, new Vector2(0f, y), new Vector2(w, h));
            p.sprite = wedge;
            p.type = Image.Type.Simple;
            p.color = color;
        }

        v.gain = Fit(PText(mid.transform, "Gain", "+2,000 coins", 34, ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Center, PFont.Black), 20f);
        BottomStrip(v.gain.rectTransform, 0, 104, 0, 44);
        var buttons = NewUI("Buttons", mid.transform);
        BottomStrip((RectTransform)buttons.transform, 10, 0, 10, 100);
        (Button, TextMeshProUGUI, GameObject) Half(string name, string look, string text, float a0, float a1)
        {
            var (b, l) = PButton(buttons.transform, name, look, text, 40, MC, Vector2.zero, new Vector2(300f, 100f));
            var rt = (RectTransform)b.transform;
            rt.anchorMin = new Vector2(a0, 0f);
            rt.anchorMax = new Vector2(a1, 1f);
            rt.offsetMin = new Vector2(6f, 0f);
            rt.offsetMax = new Vector2(-6f, 0f);
            var token = PIcon(b.transform, "Token", UiTheme.Instance.eventTokenIcon, MC, new Vector2(name == "Spin" ? 100f : 140f, 5f), 50f, Color.white);
            token.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            l.rectTransform.anchoredPosition += new Vector2(-26f, 0f);
            return (b, l, token.gameObject);
        }
        TextMeshProUGUI label;
        (v.spin, label, v.spinToken) = Half("Spin", "Button_Gold", "Free spin", 0f, 0.5f);
        v.spinLabel = label;
        (v.spinMany, label, _) = Half("SpinMany", "Button_Teal", "Spin x5  150", 0.5f, 1f);
        v.spinManyLabel = label;

        // ---------------------------------------------------------------- the chests
        var right = NewUI("Chests", panel.transform);
        var rrt = (RectTransform)right.transform;
        rrt.anchorMin = new Vector2(1f, 0f);
        rrt.anchorMax = Vector2.one;
        rrt.offsetMin = new Vector2(-(P + rightW), P);
        rrt.offsetMax = new Vector2(-P, -P);
        v.spins = PText(right.transform, "Spins", "9 spins", 44, ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.spins.rectTransform, 6, 0, 340, 56);
        v.toNext = Fit(PText(right.transform, "ToNext", "6 more to the next chest", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black), 18f);
        TopStrip(v.toNext.rectTransform, 220, 8, 6, 44);
        v.bar = PBar(right.transform, "Bar", "Bar_Fill_Gold", 5f);
        TopStrip((RectTransform)v.bar.transform, 0, 62, 0, 38);
        v.reached = ParchmentKit.Hex("CFE3C4");
        v.notReached = ParchmentKit.Card;
        v.chests = new KuberasWheelView.ChestRow[5];
        var list = NewUI("Rows", right.transform);
        Stretch((RectTransform)list.transform, 0, 112, 0, 86);
        var vl = VList(list, 12f);
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = vl.childForceExpandHeight = true;
        for (int i = 0; i < v.chests.Length; i++)
        {
            var b = PImage(list.transform, "Chest" + (i + 1), "Card");
            CornerRadius(b, 20f);
            var l = PText(b.transform, "Label", "15 spins", 31, ink, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(20f, 0f), new Vector2(150f, 50f));
            var tiles = TileRow(b.transform, "Tiles");
            Stretch(tiles, 176, 14, 170, 14);
            var st = PText(b.transform, "State", "Claimed", 26, ParchmentKit.Hex("2C6B3E"), TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-20f, 0f), new Vector2(150f, 44f));
            var (claim, _) = PButton(b.transform, "Claim", "Button_Gold", "Claim", 30, MR, new Vector2(-16f, 0f), new Vector2(150f, 76f));
            v.chests[i] = new KuberasWheelView.ChestRow { root = b.gameObject, back = b, label = l, state = st, tiles = tiles, claim = claim };
        }
        var note = PImage(right.transform, "Note", "Card");
        CornerRadius(note, 18f);
        note.color = ParchmentKit.Hex("E6D3B4");
        BottomStrip(note.rectTransform, 0, 0, 0, 74);
        Stretch(Fit(PText(note.transform, "Text", "Chests you don't open come by Mail at the end.", 25, ink, TextAlignmentOptions.Center, PFont.Black), 16f).rectTransform, 16, 0, 16, 2);

        v.callout = PCallout(root.transform);

        // ---------------------------------------------------------------- all chances
        var odds = NewUI("AllChances", root.transform);
        Stretch((RectTransform)odds.transform, 0, 0, 0, 0);
        v.odds = odds;
        var box = PModal(odds, new Vector2(1180f, 1010f), "All chances", out _, out v.oddsClose, out _);
        v.oddsRows = new KuberasWheelView.OddsRow[colors.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            var b = PImage(box, "Prize" + (i + 1), "Card");
            CornerRadius(b, 18f);
            b.color = i == colors.Length - 1 ? ParchmentKit.Hex("FFD877") : ParchmentKit.Card;
            TopStrip(b.rectTransform, 20, 16 + i * 98, 20, 90);
            var icon = PImage(b.transform, "Icon", "Card", ML, new Vector2(16f, 0f), new Vector2(76f, 76f));
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            var l = PText(b.transform, "Label", "2,000 coins", 31, ink, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(112f, 0f), new Vector2(480f, 50f));
            var n = Fit(PText(b.transform, "Note", "", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-190f, 0f), new Vector2(400f, 44f)), 17f);
            var c = PText(b.transform, "Chance", "30%", 37, ink, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-24f, 0f), new Vector2(160f, 50f));
            v.oddsRows[i] = new KuberasWheelView.OddsRow { back = b, icon = icon, label = l, note = n, chance = c };
        }
        var same = PText(box, "Same", "Free spins and spins for tokens have the same chances. The slices look equal; these numbers count.", 25, ink, TextAlignmentOptions.Left, PFont.Black);
        same.textWrappingMode = TextWrappingModes.Normal;
        BottomStrip(same.rectTransform, 28, 8, 28, 72);
        odds.SetActive(false);
        return root;
    }
}
