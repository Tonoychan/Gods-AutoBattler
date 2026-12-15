using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Academy research screen in the parchment look: header with the research slot and coins; left, the research
/// tree on the parchment panel (ResearchScreen places the rows, lines and nodes); right, the selected research's
/// details (icon, name, tag, level pips, bonus now → next, requirements, time, gold Research button with its cost).
///   Tools > UI > Parchment > Rebuild Research
/// Writes Items/ResearchNode and Screens/Research (overwriting them).
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Research", priority = 54)]
    public static void RebuildResearch()
    {
        var reg = Screens();
        reg.researchNode = SavePrefab<ResearchNodeView>(MakeResearchNode(), ItemDir, "ResearchNode", true);
        reg.research = SavePrefab<ResearchView>(MakeResearch(), ScreenDir, "Research", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Research rebuilt (parchment).");
    }

    static GameObject MakeResearchNode()
    {
        const float D = 112f;
        var go = NewUI("ResearchNode");
        Size(go, D, D);
        var v = go.AddComponent<ResearchNodeView>();
        Image Round(Transform parent, string name, float size, Color c)
        {
            var img = PImage(parent, name, "Circle", MC, Vector2.zero, new Vector2(size, size));
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            img.color = c;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            return img;
        }
        var sel = Round(go.transform, "Selected", D + 30f, new Color(ParchmentKit.Teal.r, ParchmentKit.Teal.g, ParchmentKit.Teal.b, 0.55f));
        v.selection = sel.gameObject;
        v.ring = Round(go.transform, "Ring", D, ParchmentKit.Gold);
        v.fill = Round(v.ring.transform, "Fill", D - 16f, ParchmentKit.Hex("1F7F86"));
        v.icon = PIcon(v.ring.transform, "Icon", Baked("Hud_Swords", HudIcons.Swords), MC, Vector2.zero, 58f, Color.white);
        v.icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.button = PTap(v.ring.gameObject, v.ring, null, 1.06f);
        v.ring.raycastTarget = true;
        var lockBg = PImage(go.transform, "Lock", "Circle", BR, new Vector2(8f, -8f), new Vector2(44f, 44f));
        lockBg.color = ParchmentKit.Frame;
        v.lockBadge = lockBg.gameObject;
        var li = PIcon(lockBg.transform, "Icon", UiTheme.Instance.lockIcon, MC, Vector2.zero, 26f, Color.white);
        li.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.researchName = PText(go.transform, "Name", "Research", 26, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title, BC, new Vector2(0f, -50f), new Vector2(260f, 36f));
        v.researchName.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.researchName.enableAutoSizing = true;
        v.researchName.fontSizeMin = 16;
        v.researchName.fontSizeMax = 26;
        var lvl = PChip(go.transform, "Level", "0/5", 22, BC, new Vector2(0f, -82f), new Vector2(92f, 34f));
        lvl.chip.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.levelBg = lvl.chip;
        v.level = lvl.text;
        return go;
    }

    static GameObject MakeResearch()
    {
        const float detailW = 720f, P = 32f, IW = detailW - P * 2f;
        var root = PRoot("Research");
        var v = root.AddComponent<ResearchView>();
        (v.back, _) = PHeader(root.transform, "Research");
        v.subtitle = PText(root.transform, "Subtitle", "", 26, PCream, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(400f, -38f), new Vector2(660f, 44f));
        v.subtitle.enableAutoSizing = true;
        v.subtitle.fontSizeMin = 16;
        v.subtitle.fontSizeMax = 26;

        // top right: research slot, coins
        v.coins = PCoinPill(root.transform, TR, new Vector2(-28f, -26f));
        var slot = PImage(root.transform, "Slot", "Pill_Dark", TR, new Vector2(-348f, -26f), new Vector2(460f, 64f));
        PIcon(slot.transform, "Clock", Baked("Hud_Clock", HudIcons.Clock), ML, new Vector2(18f, 0f), 36f, ParchmentKit.Hex("8FD19E"));
        v.slotText = PText(slot.transform, "Text", "Research slot free", 26, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.slotText.rectTransform, 66, 0, 18, 2);
        v.slotText.enableAutoSizing = true;
        v.slotText.fontSizeMin = 14;
        v.slotText.fontSizeMax = 26;

        // ---------------------------------------------------------------- tree (left)
        var panel = PImage(root.transform, "Panel", "Panel");
        Stretch(panel.rectTransform, 24, 116, 24 + detailW + 20, -40);
        v.treeContent = VerticalScroll(panel.transform, "Tree", 16, 16, 16, 40 + 16, out v.treeScroll);
        Object.DestroyImmediate(v.treeContent.GetComponent<ContentSizeFitter>());
        v.rowLabelTemplate = PText(panel.transform, "RowLabel", "Academy I", 36, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        v.rowLabelTemplate.gameObject.SetActive(false);
        v.rowSubTemplate = PText(panel.transform, "RowSub", "Open", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        v.rowSubTemplate.gameObject.SetActive(false);

        // ---------------------------------------------------------------- details (right)
        var info = PImage(root.transform, "Detail", "Panel");
        var irt = info.rectTransform;
        irt.anchorMin = new Vector2(1f, 0f);
        irt.anchorMax = Vector2.one;
        irt.pivot = new Vector2(1f, 0.5f);
        irt.offsetMin = new Vector2(-24f - detailW, -40f);
        irt.offsetMax = new Vector2(-24f, -116f);
        var content = NewUI("Content", irt);
        Stretch((RectTransform)content.transform, 0, 0, 0, 40);
        var d = content.transform;

        v.iconBg = PImage(d, "Icon", "Circle", TL, new Vector2(P, -P), new Vector2(150f, 150f));
        v.iconBg.type = Image.Type.Simple;
        v.iconBg.color = ParchmentKit.Hex("1F7F86");
        v.icon = PIcon(v.iconBg.transform, "Glyph", Baked("Hud_Swords", HudIcons.Swords), MC, Vector2.zero, 80f, Color.white);
        v.icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.researchName = PText(d, "Name", "Research", 44, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(P + 176f, -P), new Vector2(IW - 176f, 58f));
        v.researchName.enableAutoSizing = true;
        v.researchName.fontSizeMin = 26;
        v.researchName.fontSizeMax = 44;
        v.what = PText(d, "What", "", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(P + 176f, -P - 62f), new Vector2(IW - 176f, 36f));
        var tag = PChip(d, "Tag", "Ready", 24, TL, new Vector2(P + 176f, -P - 108f), new Vector2(190f, 44f));
        v.tagBg = tag.chip;
        v.tagBg.color = ParchmentKit.Teal;
        v.tagText = tag.text;

        // level pips (pooled from the hidden template)
        var pips = NewUI("Pips", d);
        v.pips = (RectTransform)pips.transform;
        TopStrip(v.pips, P, 206, P, 18);
        var ph = HRow(pips, 10f, TextAnchor.MiddleLeft);
        ph.childControlWidth = ph.childControlHeight = true;
        ph.childForceExpandWidth = ph.childForceExpandHeight = true;
        v.pipTemplate = PImage(v.pips, "Pip", "Card");
        CornerRadius(v.pipTemplate, 9f);
        v.pipTemplate.color = ParchmentKit.Line;

        // bonus now → next
        var box = PImage(d, "Bonus", "Card_Outlined");
        TopStrip(box.rectTransform, P, 246, P, 130);
        var b = box.transform;
        PText(b, "BonusHead", "Bonus", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(24f, -16f), new Vector2(200f, 30f));
        PText(b, "NowHead", "Now", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Title, TL, new Vector2(IW - 330f, -16f), new Vector2(120f, 30f));
        v.nextHead = PText(b, "NextHead", "Level 1", 22, BGreen, TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(-24f, -16f), new Vector2(150f, 30f));
        v.stat = PText(b, "Stat", "Attack", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(24f, -60f), new Vector2(IW - 360f, 50f));
        v.now = PText(b, "Now", "0%", 34, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, TL, new Vector2(IW - 330f, -60f), new Vector2(120f, 50f));
        PArrow(b, "Arrow", BGreen, 180f, TL, new Vector2(IW - 196f, -70f), new Vector2(30f, 30f));
        v.next = PText(b, "Next", "+2%", 34, BGreen, TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(-24f, -60f), new Vector2(150f, 50f));

        // requirements (pooled rows)
        TopStrip(PText(d, "ReqHead", "Requires", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, P, 400, P, 40);
        var reqs = NewUI("Requirements", d);
        v.requirements = (RectTransform)reqs.transform;
        TopStrip(v.requirements, P, 446, P, 150);
        var rl = VList(reqs, 6f);
        rl.childAlignment = TextAnchor.UpperLeft;
        var req = NewUI("Req", v.requirements);
        Size(req, IW, 42f);
        req.AddComponent<LayoutElement>().preferredHeight = 42f;
        var rv = req.AddComponent<ReqRowView>();
        rv.icon = PIcon(req.transform, "Icon", Baked("Hud_Check", HudIcons.Check), ML, Vector2.zero, 32f, BGreen);
        rv.text = PText(req.transform, "Text", "Academy I", 28, BGreen, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(46f, 0f), new Vector2(IW - 50f, 40f));
        rv.text.enableAutoSizing = true;
        rv.text.fontSizeMin = 16;
        rv.text.fontSizeMax = 28;
        v.reqTemplate = rv;

        // time, then Research (or the research in progress)
        var time = PImage(d, "Time", "Card_Outlined", BL, new Vector2(P, 172f), new Vector2(IW, 72f));
        PIcon(time.transform, "Clock", Baked("Hud_Clock", HudIcons.Clock), ML, new Vector2(20f, 0f), 38f, ParchmentKit.InkSoft);
        PText(time.transform, "Label", "Research time", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(72f, 0f), new Vector2(300f, 50f));
        v.time = PText(time.transform, "Text", "1m", 30, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, MR, new Vector2(-24f, 0f), new Vector2(IW - 400f, 50f));

        v.research = PUpgradeButton(d, BL, new Vector2(P, 32f), new Vector2(IW, 124f), out v.researchImage, out var label, out v.costRow, out var cost);
        EnsureResourceIcons();
        v.costChips = ResourceCostChips(v.costRow);   // Food / Wood / Stone (Docs/TownResources.md)
        cost = null;
        label.text = "Research";
        v.researchLabel = label;
        v.cost = cost;
        v.researchSprite = ParchmentKit.S("Button_Gold");
        v.disabledSprite = ParchmentKit.S("Button_Disabled");

        var busy = NewUI("Busy", d);
        Pin((RectTransform)busy.transform, BL, new Vector2(P, 32f), new Vector2(IW, 124f));
        v.busy = busy;
        v.busyLabel = PText(busy.transform, "Label", "Researching", 30, BGreen, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(0f, -6f), new Vector2(IW * 0.6f, 44f));
        v.busyLeft = PText(busy.transform, "Left", "", 30, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(0f, -6f), new Vector2(IW * 0.4f, 44f));
        v.busyBar = PBar(busy.transform, "Bar", "Bar_Fill_Green", 6f);
        Pin((RectTransform)v.busyBar.transform, BL, new Vector2(0f, 14f), new Vector2(IW, 46f));
        busy.SetActive(false);

        v.callout = PCallout(root.transform);
        return root;
    }
}
