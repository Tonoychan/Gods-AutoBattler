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
        var p = PImage(parent, "FindPanel", "Panel", BC, new Vector2(0f, 24f), new Vector2(1240f, 400f), true);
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

        // ---- left: the open tab's types
        v.typeWord = PText(p.transform, "TypeWord", "BEAST TYPE", 22, soft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(40f, -34f), new Vector2(340f, 30f));
        // the types scroll: the Resource tab has four (Coin Depot, Food, Wood, Stone)
        var area = NewUI("TypesArea", p.transform);
        Pin((RectTransform)area.transform, TL, new Vector2(40f, -72f), new Vector2(340f, 290f));
        var list = VerticalScroll(area.transform, "Types", 0, 0, 0, 0, out _).gameObject;
        v.typeList = (RectTransform)list.transform;
        var vl = list.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 8f;
        vl.childControlWidth = true; vl.childControlHeight = false;
        vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        v.typeTemplate = MakeFindTypeRow(list.transform);
        v.typeTemplate.gameObject.SetActive(false);
        v.typeIcons = new[] { GameIcon("Tile_War"), GameIcon("Tile_Expedition"), GameIcon("CoinStack") };

        // ---- middle: the level
        v.levelWord = PText(p.transform, "LevelWord", "Beast level", 32, ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(420f, -30f), new Vector2(260f, 40f));
        v.onMap = PText(p.transform, "OnMap", "12 on the map", 22, soft, TextAlignmentOptions.Right, PFont.Black, TL, new Vector2(680f, -36f), new Vector2(190f, 30f));
        (v.minus, _) = PButton(p.transform, "Minus", "Button_Teal", "−", 52, TL, new Vector2(420f, -104f), new Vector2(96f, 96f));
        (v.plus, _) = PButton(p.transform, "Plus", "Button_Teal", "+", 52, TL, new Vector2(774f, -104f), new Vector2(96f, 96f));
        v.level = PText(p.transform, "Level", "12", 64, ink, TextAlignmentOptions.Center, PFont.Title, TL, new Vector2(526f, -92f), new Vector2(238f, 70f));
        v.bar = PBar(p.transform, "Bar", "Bar_Fill_Gold", 4f);
        Pin((RectTransform)v.bar.transform, TL, new Vector2(526f, -170f), new Vector2(238f, 26f));
        v.min = PText(p.transform, "Min", "1", 22, soft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(526f, -202f), new Vector2(110f, 28f));
        v.max = PText(p.transform, "Max", "30", 22, soft, TextAlignmentOptions.Right, PFont.Black, TL, new Vector2(654f, -202f), new Vector2(110f, 28f));

        // ---- right: Find, then the result
        var search = NewUI("Search", p.transform);
        Stretch((RectTransform)search.transform, 0, 0, 0, 0);
        v.searchGroup = search;
        (v.find, _) = PButton(search.transform, "Find", "Button_Gold", "Find", 46, TL, new Vector2(910f, -96f), new Vector2(290f, 120f));
        v.hint = PText(search.transform, "Hint", "Nearest to your castle first", 22, soft, TextAlignmentOptions.Center, PFont.Black, TL, new Vector2(910f, -226f), new Vector2(290f, 60f));
        var res = NewUI("Result", p.transform);
        Stretch((RectTransform)res.transform, 0, 0, 0, 0);
        v.resultGroup = res;
        v.result = PText(res.transform, "Line", "1 of 12 · 6 tiles away", 24, ink, TextAlignmentOptions.Center, PFont.Black, TL, new Vector2(900f, -88f), new Vector2(300f, 60f));   // under the close button
        (v.prev, _) = PButton(res.transform, "Prev", "Button_Brown", "Prev", 30, TL, new Vector2(900f, -158f), new Vector2(145f, 76f));
        (v.next, _) = PButton(res.transform, "Next", "Button_Brown", "Next", 30, TL, new Vector2(1055f, -158f), new Vector2(145f, 76f));
        (v.action, v.actionLabel) = PButton(res.transform, "Action", "Button_Teal", "March", 34, TL, new Vector2(900f, -248f), new Vector2(300f, 96f));
        res.SetActive(false);

        p.gameObject.SetActive(false);
        return v;
    }

    static FindTypeRowView MakeFindTypeRow(Transform parent)
    {
        var back = PImage(parent, "Type", "Button_Square", true);
        ((RectTransform)back.transform).sizeDelta = new Vector2(340f, 64f);   // four fit the list (the Resource tab has four types)
        var v = back.gameObject.AddComponent<FindTypeRowView>();
        v.back = back;
        var ic = NewUI("Icon", back.transform);
        Pin((RectTransform)ic.transform, ML, new Vector2(16f, 1f), new Vector2(44f, 44f));   // inside the row's frame
        v.icon = AddImage(ic, GameIcon("Tile_War"), false);
        v.icon.preserveAspect = true;
        v.icon.raycastTarget = false;
        v.title = PText(back.transform, "Title", "Beast", 26, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(72f, 10f), new Vector2(250f, 32f));
        v.range = PText(back.transform, "Range", "Level 1–30", 18, ParchmentKit.Hex("8A5A2B"), TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(72f, -14f), new Vector2(250f, 24f));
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
