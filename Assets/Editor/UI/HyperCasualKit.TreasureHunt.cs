using TMPro;
using UnityEngine;

/// <summary>The Treasure Hunt's banner on the World Map (phase 3 design board). Part of the World Map HUD prefab.</summary>
public static partial class HyperCasualKit
{
    static HuntBannerView MakeHuntBanner(Transform root)
    {
        var gold = ParchmentKit.Hex("FFD877");
        var box = PImage(root, "Hunt", "Card", TC, new Vector2(0f, -88f), new Vector2(880f, 100f));
        CornerRadius(box, 24f);
        box.color = ParchmentKit.Hex("3D2E22");
        box.raycastTarget = false;   // the map under it stays tappable, but for the button
        var v = box.gameObject.AddComponent<HuntBannerView>();
        v.title = Fit(PText(box.transform, "Title", "Treasure Hunt", 32, Color.white, TextAlignmentOptions.Left, PFont.Title), 20f);
        TopStrip(v.title.rectTransform, 28, 8, 610, 44);
        v.timer = Fit(PText(box.transform, "Timer", "2d 04h", 27, gold, TextAlignmentOptions.Left, PFont.Black), 18f);
        TopStrip(v.timer.rectTransform, 278, 8, 470, 44);
        v.sites = Fit(PText(box.transform, "Sites", "34 sites left, 10 new ones in 09:41:20", 24, Color.white, TextAlignmentOptions.Left, PFont.Black), 16f);
        BottomStrip(v.sites.rectTransform, 28, 10, 190, 36);
        v.digFull = ParchmentKit.Hex("F5A623");
        v.digUsed = new Color(1f, 1f, 1f, 0.18f);
        v.digs = new UnityEngine.UI.Image[5];
        for (int i = 0; i < v.digs.Length; i++)
        {
            v.digs[i] = PImage(box.transform, "Dig" + (i + 1), "Card", TL, new Vector2(424f + i * 32f, -17f), new Vector2(26f, 26f));
            CornerRadius(v.digs[i], 13f);
            v.digs[i].raycastTarget = false;
        }
        v.left = PText(box.transform, "Left", "3 left", 25, gold, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.left.rectTransform, 592, 8, 180, 44);
        foreach (var t in new[] { v.title, v.timer, v.sites, v.left }) t.raycastTarget = false;
        (v.next, _) = PButton(box.transform, "Next", "Button_Gold", "Next site", 26, MR, new Vector2(-14f, 0f), new Vector2(160f, 74f));
        box.gameObject.SetActive(false);
        return v;
    }
}
