using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Writes Screens/TierRewards: rewards by rank (Design board "ArenaRewards"), used by the Arena and Ranked.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Tier Rewards", priority = 50)]
    public static void RebuildTierRewards()
    {
        var reg = Screens();
        reg.tierRewards = SavePrefab<TierRewardsView>(MakeTierRewards(), ScreenDir, "TierRewards", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Tier rewards rebuilt.");
    }

    static GameObject MakeTierRewards()
    {
        const float W = 1440f, H = 940f, RowH = 100f;
        var root = NewUI("TierRewards");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<TierRewardsView>();
        var panel = PModal(root, new Vector2(W, H), "Weekly chest", out _, out v.close, out var title);
        v.title = title;
        v.chests = new[] { GameIcon("Chest_Common"), GameIcon("Chest_Rare"), GameIcon("Chest_Epic"), GameIcon("Chest_Divine") };
        v.rowColor = ParchmentKit.Hex("FBF3E2");
        v.mineColor = ParchmentKit.Hex("FFE3C2");

        v.note = PText(panel, "Note", "", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, TC, new Vector2(0f, -16f), new Vector2(W - 120f, 40f));
        v.footer = PText(panel, "Footer", "", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, 14f), new Vector2(W - 120f, 36f));

        var list = NewUI("Rows", panel);
        var lrt = (RectTransform)list.transform;
        Stretch(lrt, 36, 70, 36, 60);
        var vl = list.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 10f;
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        v.rows = lrt;

        var row = PImage(list.transform, "Row", "Card");
        CornerRadius(row, 20f);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = RowH;
        var r = row.gameObject.AddComponent<TierRowView>();
        r.background = row;
        r.rank = PText(row.transform, "Rank", "#1", 40, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title, ML, new Vector2(10f, 8f), new Vector2(180f, 54f));
        r.you = PText(row.transform, "You", "YOU", 20, ParchmentKit.Hex("C9641D"), TextAlignmentOptions.Center, PFont.Black, ML, new Vector2(10f, -30f), new Vector2(180f, 28f));
        r.chest = PIcon(row.transform, "Chest", null, ML, new Vector2(200f, 0f), 92f, Color.white);
        var items = NewUI("Items", row.transform);
        var irt = (RectTransform)items.transform;
        Stretch(irt, 320, 6, 16, 6);
        var hl = HRow(items, 14f, TextAnchor.MiddleLeft);
        hl.childControlWidth = hl.childControlHeight = true;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        r.items = irt;
        v.rowTemplate = r;
        row.gameObject.SetActive(false);

        root.SetActive(false);
        return root;
    }
}
