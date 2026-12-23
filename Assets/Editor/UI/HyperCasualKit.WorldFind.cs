using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The World Map's Find panel (approved design "World Map: Find beasts &amp; bigger map"): tabs Beasts / High Beasts /
/// Resource Points over a parchment body; left the tab's types, middle a level stepper, right Find, then the result
/// with Prev / Next and the action. Part of the World Map HUD (Tools > UI > Parchment > Rebuild World Map).
/// </summary>
public static partial class HyperCasualKit
{
    const string FindIconPath = GameIconDir + "/Find.png";

    static FindPanelView MakeFindPanel(Transform parent)
    {
        var p = PImage(parent, "FindPanel", "Panel", BC, new Vector2(0f, 24f), new Vector2(1240f, 430f), true);
        var v = p.gameObject.AddComponent<FindPanelView>();
        var ink = ParchmentKit.Ink;
        var soft = ParchmentKit.Hex("8A5A2B");

        // tabs sit on the panel's top edge, as on the Chat and Events screens
        string[] names = { "Beasts", "High Beasts", "Resource Points" };
        v.tabs = new Button[names.Length];
        v.tabImages = new Image[names.Length];
        v.tabLabels = new TMP_Text[names.Length];
        v.tabOn = ParchmentKit.S("Tab_Active");
        v.tabOff = ParchmentKit.S("Tab_Inactive");
        v.tabOnText = ink;
        v.tabOffText = Color.white;
        for (int i = 0; i < names.Length; i++)
        {
            var tab = PImage(p.transform, names[i] + "Tab", i == 0 ? "Tab_Active" : "Tab_Inactive", TL, new Vector2(40f + i * 296f, 76f), new Vector2(280f, 84f), true);
            v.tabImages[i] = tab;
            v.tabLabels[i] = PText(tab.transform, "Label", names[i], 30, i == 0 ? v.tabOnText : v.tabOffText, TextAlignmentOptions.Center, PFont.Title);
            Stretch(v.tabLabels[i].rectTransform, 6, 0, 6, 6);
            v.tabs[i] = PTap(tab.gameObject, tab, null, 1.03f);
        }
        var close = PImage(p.transform, "Close", "Button_Square", TR, new Vector2(-18f, -18f), new Vector2(64f, 64f), true);
        var ci = NewUI("Icon", close.transform);
        Stretch((RectTransform)ci.transform, 14, 14, 14, 14);
        AddImage(ci, UiTheme.Instance.closeIcon, false).raycastTarget = false;
        v.close = PTap(close.gameObject, close, null, 1.06f);

        // ---- left: the open tab's types as a grid of tiles (canvas WorldMap_Find)
        v.typeWord = PText(p.transform, "TypeWord", "BEAST TYPE", 20, soft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(36f, -22f), new Vector2(340f, 30f));
        var area = NewUI("TypesArea", p.transform);
        Pin((RectTransform)area.transform, TL, new Vector2(36f, -62f), new Vector2(668f, 308f));
        var list = VerticalScroll(area.transform, "Types", 0, 0, 0, 0, out _).gameObject;
        v.typeList = (RectTransform)list.transform;
        var grid = list.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(124f, 148f);
        grid.spacing = new Vector2(12f, 12f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 5;
        v.typeTemplate = MakeFindTypeRow(list.transform);
        v.typeTemplate.gameObject.SetActive(false);
        v.typeIcons = new[] { GameIcon("Tile_War"), GameIcon("Tile_Expedition"), GameIcon("CoinStack") };
        var divider = PSolid(p.transform, "Divider", ParchmentKit.Hex("DCC7A6"));
        Pin(divider.rectTransform, TL, new Vector2(730f, -30f), new Vector2(3f, 370f));
        divider.raycastTarget = false;

        // ---- right: the chosen type on top, a big level stepper, then a full-width Find
        const float X = 760f, W = 436f;
        v.chosenIcon = PIcon(p.transform, "ChosenIcon", GameIcon("Tile_War"), TL, new Vector2(X, -26f), 72f, Color.white);
        v.chosenName = PText(p.transform, "ChosenName", "Rakshasa", 36, ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(X + 88f, -26f), new Vector2(W - 88f, 40f));
        v.onMap = PText(p.transform, "OnMap", "6 on the map · nearest first", 18, soft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(X + 88f, -68f), new Vector2(W - 88f, 26f));
        v.levelWord = PText(p.transform, "LevelWord", "LEVEL", 20, soft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(X, -116f), new Vector2(200f, 28f));
        (v.minus, _) = PButton(p.transform, "Minus", "Button_Teal", "−", 52, TL, new Vector2(X, -150f), new Vector2(88f, 88f));
        (v.plus, _) = PButton(p.transform, "Plus", "Button_Teal", "+", 52, TL, new Vector2(X + W - 88f, -150f), new Vector2(88f, 88f));
        var box = PImage(p.transform, "LevelBox", "Card", TL, new Vector2(X + 100f, -150f), new Vector2(236f, 80f));
        CornerRadius(box, 18f);
        box.color = ParchmentKit.Hex("F8EFDF");
        box.raycastTarget = false;
        v.level = PText(box.transform, "Level", "1", 58, ink, TextAlignmentOptions.Center, PFont.Title);
        v.level.rectTransform.Fill();

        var search = NewUI("Search", p.transform);
        Stretch((RectTransform)search.transform, 0, 0, 0, 0);
        v.searchGroup = search;
        v.bar = PBar(search.transform, "Bar", "Bar_Fill_Gold", 3f);
        Pin((RectTransform)v.bar.transform, TL, new Vector2(X, -256f), new Vector2(W, 18f));
        v.min = PText(search.transform, "Min", "1", 17, soft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(X, -276f), new Vector2(110f, 26f));
        v.max = PText(search.transform, "Max", "30", 17, soft, TextAlignmentOptions.Right, PFont.Black, TL, new Vector2(X + W - 110f, -276f), new Vector2(110f, 26f));
        (v.find, _) = PButton(search.transform, "Find", "Button_Gold", "Find", 44, TL, new Vector2(X, -314f), new Vector2(W, 92f));

        // after a search the bar and Find give way to the result: where it is, Prev / Next and the action
        var res = NewUI("Result", p.transform);
        Stretch((RectTransform)res.transform, 0, 0, 0, 0);
        v.resultGroup = res;
        v.result = PText(res.transform, "Line", "1 of 12 · 6 tiles away", 20, ink, TextAlignmentOptions.Center, PFont.Black, TL, new Vector2(X, -248f), new Vector2(W, 60f));
        (v.prev, _) = PButton(res.transform, "Prev", "Button_Brown", "Prev", 28, TL, new Vector2(X, -314f), new Vector2(104f, 92f));
        (v.next, _) = PButton(res.transform, "Next", "Button_Brown", "Next", 28, TL, new Vector2(X + 114f, -314f), new Vector2(104f, 92f));
        (v.action, v.actionLabel) = PButton(res.transform, "Action", "Button_Teal", "March", 34, TL, new Vector2(X + 228f, -314f), new Vector2(W - 228f, 92f));
        res.SetActive(false);

        p.gameObject.SetActive(false);
        return v;
    }

    static FindTypeRowView MakeFindTypeRow(Transform parent)
    {
        var back = PImage(parent, "Type", "Button_Square", true);
        ((RectTransform)back.transform).sizeDelta = new Vector2(124f, 148f);
        var v = back.gameObject.AddComponent<FindTypeRowView>();
        v.back = back;
        v.icon = PIcon(back.transform, "Icon", GameIcon("Tile_War"), TC, new Vector2(0f, -10f), 80f, Color.white);
        v.title = PText(back.transform, "Title", "Beast", 23, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title, TC, new Vector2(0f, -90f), new Vector2(116f, 28f));
        v.title.enableAutoSizing = true;
        v.title.fontSizeMin = 14;
        v.title.fontSizeMax = 23;
        v.range = PText(back.transform, "Range", "Lv 1–30", 15, ParchmentKit.Hex("8A5A2B"), TextAlignmentOptions.Center, PFont.Black, TC, new Vector2(0f, -116f), new Vector2(116f, 22f));
        v.button = PTap(back.gameObject, back, null, 1.03f);
        return v;
    }

    /// <summary>The Find button's magnifier: the game's icons have none, so it is drawn once (gold lens, brown rim).</summary>
    static void EnsureFindIcon()
    {
        if (File.Exists(FindIconPath)) return;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var rim = new Color32(0x5b, 0x3a, 0x1e, 255);
        var gold = new Color32(0xff, 0xc8, 0x3d, 255);
        var glass = new Color32(0xbf, 0xe8, 0xf2, 255);
        Vector2 c = new Vector2(52f, 76f);   // lens centre (texture y goes up)
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var px = new Vector2(x + 0.5f, y + 0.5f);
                float d = Vector2.Distance(px, c);
                // handle: a thick segment from the lens down-right
                Vector2 a = new Vector2(78f, 50f), b = new Vector2(112f, 16f);
                float t = Mathf.Clamp01(Vector2.Dot(px - a, b - a) / (b - a).sqrMagnitude);
                float h = Vector2.Distance(px, a + t * (b - a));
                Color32 col = new Color32(0, 0, 0, 0);
                if (h <= 13f) col = rim;
                if (h <= 8f) col = gold;
                if (d <= 44f) col = rim;
                if (d <= 37f) col = gold;
                if (d <= 27f) col = glass;
                if (d <= 27f && px.x < c.x - 6f && px.y > c.y + 4f && d > 14f) col = new Color32(0xff, 0xff, 0xff, 255);   // shine
                tex.SetPixel(x, y, col);
            }
        Directory.CreateDirectory(Path.GetDirectoryName(FindIconPath));
        File.WriteAllBytes(FindIconPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(FindIconPath);
        var imp = (TextureImporter)AssetImporter.GetAtPath(FindIconPath);
        imp.textureType = TextureImporterType.Sprite;
        imp.alphaIsTransparency = true;
        imp.SaveAndReimport();
    }
}
