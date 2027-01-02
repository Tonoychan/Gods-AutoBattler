using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The civilization choice (Docs/Civilizations.md): four cards side by side, a line under them, CHOOSE.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Civilization Choice", priority = 46)]
    public static void RebuildCivChoice()
    {
        var reg = Screens();
        reg.civChoice = SavePrefab<CivChoiceView>(MakeCivChoice(), ScreenDir, "CivChoice", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static GameObject MakeCivChoice()
    {
        var root = NewUI("CivChoice");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<CivChoiceView>();
        var p = PModal(root, new Vector2(1880f, 990f), "Choose your civilization", out _, out v.close, out var title);
        v.title = title;

        const float W = 440f, H = 610f, Gap = 20f;   // four cards inside a window that fits 1920 wide
        v.cards = new CivChoiceView.Card[4];
        for (int i = 0; i < 4; i++)
        {
            float x = (i - 1.5f) * (W + Gap);
            var bg = PImage(p, "Card" + i, "Card_Outlined", TC, new Vector2(x, -22f), new Vector2(W, H), true);
            var c = new CivChoiceView.Card { background = bg };
            c.button = PTap(bg.gameObject, bg, null, 1.02f);

            var rim = PImage(bg.transform, "Picked", "Outline");
            Stretch(rim.rectTransform, -6, -6, -6, -6);
            rim.color = ParchmentKit.Hex("FFC83A");
            rim.raycastTarget = false;
            rim.gameObject.SetActive(false);
            c.picked = rim.gameObject;

            // the civ's colour across the top, its name on it
            var band = PSolid(bg.transform, "Band", ParchmentKit.Hex("E8872A"));
            TopStrip(band.rectTransform, 6, 6, 6, 96);
            CornerRadius(band, 18f);
            band.raycastTarget = false;
            c.band = band;
            c.name = PText(band.transform, "Name", "Bharata", 48, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
            Stretch(c.name.rectTransform, 10, 0, 10, 4);
            c.line = PText(bg.transform, "Line", "Dharma and endurance", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, TC, new Vector2(0f, -112f), new Vector2(W - 40f, 36f));

            // its three starting heroes
            c.faces = new Image[3];
            for (int f = 0; f < 3; f++)
            {
                // a gold ring, then a round mask just inside it: the portrait never shows past the circle
                var ring = PImage(bg.transform, "Face" + f, "Circle", TC, new Vector2((f - 1) * 136f, -160f), new Vector2(124f, 124f));
                ring.color = ParchmentKit.Hex("E0B04A");
                ring.raycastTarget = false;
                var disc = PImage(ring.transform, "Mask", "Circle", MC, Vector2.zero, new Vector2(114f, 114f));
                disc.color = ParchmentKit.Hex("3B2A1E");
                disc.raycastTarget = false;
                disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                var face = NewUI("Art", disc.transform);
                Stretch((RectTransform)face.transform, -4, -2, -4, -6);   // a little past the mask: the circle is filled, no gap at the rim
                c.faces[f] = AddImage(face, null, false);
                c.faces[f].preserveAspect = true;
                c.faces[f].raycastTarget = false;
            }
            PText(bg.transform, "Heroes", "STARTING HEROES", 20, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, TC, new Vector2(0f, -290f), new Vector2(W - 40f, 28f));

            // its perks
            c.perks = PText(bg.transform, "Perks", "• +5% HP for Bharata heroes\n• Yagna blessings last 25% longer\n• +10% food", 25, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Black);
            Stretch(c.perks.rectTransform, 26, 334, 22, 18);
            c.perks.textWrappingMode = TextWrappingModes.Normal;
            c.perks.enableAutoSizing = true;
            c.perks.fontSizeMin = 18;
            c.perks.fontSizeMax = 25;
            v.cards[i] = c;
        }

        v.note = PText(p, "Note", "It picks your first three heroes, gives more of its heroes in summons, and three small perks.", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, 146f), new Vector2(1780f, 40f));
        (v.choose, v.chooseLabel) = PButton(p, "Choose", "Button_Gold", "Pick one", 42, BC, new Vector2(0f, 24f), new Vector2(560f, 110f));
        root.SetActive(false);
        return root;
    }
}
