using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// FIGHT in the Town opens this. Two views:
///  - Area select: one sideways-scrolling row of tall area cards (art from <see cref="CampaignAreas"/>),
///    open, locked ("Clear Area N-1 first") or not built yet ("Coming soon").
///  - Area map: the area's 10 levels on a winding dashed path, your marker bobbing over the next level, and a
///    panel for the selected level (enemy heroes, coin / XP rewards, FIGHT or REPLAY, Edit lineup).
/// Starting a battle remembers the area, so coming back to the Town reopens its map (<see cref="ReopenArea"/>).
/// </summary>
public class CampaignScreen : IDisposable
{
    /// <summary>Set when leaving for a battle or the Lineup from a map; the Town reopens that map on return.</summary>
    public static int ReopenArea = -1;

    static readonly Color MapInk = new Color(0.42f, 0.27f, 0.13f);
    static readonly Color Parchment = new Color(0.93f, 0.83f, 0.6f);
    static readonly Color PinRed = new Color(0.88f, 0.27f, 0.16f);
    static readonly Color Cleared = new Color(0.88f, 0.64f, 0.23f);

    readonly UiKit ui;
    readonly Action<string> toast;
    readonly RectTransform root, areaView, mapView;
    readonly RectTransform areaRow, mapArea, mapContent, enemyGrid, actions;
    readonly TMP_Text coinsLabel, mapTitle, mapProgress, levelId, levelTag, levelName, enemyCount, coinValue, coinNote, xpValue;
    readonly Image mapBackground, tagBg, mapArt, mapVignette;
    readonly AspectRatioFitter mapArtFit;
    ScrollRect areaScroll;
    int area = -1, selected;

    public bool IsOpen => root.gameObject.activeSelf;
    public bool MapOpen => IsOpen && mapView.gameObject.activeSelf;

    public CampaignScreen(UiKit ui, RectTransform canvasRoot, Action<string> toast)
    {
        this.ui = ui;
        this.toast = toast;
        root = UiKit.Make("CampaignScreen", canvasRoot);
        UiKit.Stretch(root);

        // ================================================================ area select
        areaView = UiKit.Make("AreaSelect", root);
        UiKit.Stretch(areaView);
        UiKit.Img(areaView, null, new Color(0.04f, 0.02f, 0.1f, 1f));
        SummonArt.Deco(areaView, "Glow", SummonArt.Glow, new Color(0.45f, 0.26f, 0.85f, 0.45f), new Vector2(2000f, 1300f), new Vector2(0f, -40f));
        BackButton(areaView, Back);
        var title = ScreenTitle(ui, areaView, "CHOOSE AN AREA");
        title.rectTransform.sizeDelta = new Vector2(800f, 72f);

        var pill = At(UiKit.Make("Coins", areaView), TopRight, new Vector2(-36f, -32f), new Vector2(230f, 66f));
        Rounded(pill, new Color(0.05f, 0.02f, 0.14f, 0.8f), 33f);
        Frame(pill, new Color(1f, 1f, 1f, 0.2f), 33f);
        var coin = At(UiKit.Make("Coin", pill), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(46f, 46f));
        coin.pivot = new Vector2(0f, 0.5f);
        var ci = coin.gameObject.AddComponent<Image>();
        ci.sprite = HudIcons.Coin;
        ci.preserveAspect = true;
        ci.raycastTarget = false;
        coinsLabel = ui.Text(pill, "0", 28, Color.white, TextAlignmentOptions.Left, true);
        UiKit.Stretch(coinsLabel.rectTransform, 68, 0, 14, 2);

        var rowArea = UiKit.Make("Areas", areaView);
        rowArea.anchorMin = new Vector2(0f, 0f);
        rowArea.anchorMax = new Vector2(1f, 1f);
        rowArea.offsetMin = new Vector2(0f, 110f);
        rowArea.offsetMax = new Vector2(0f, -140f);
        areaRow = UiKit.ScrollArea(rowArea, true, out areaScroll);
        var h = areaRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 30;
        h.padding = new RectOffset(80, 80, 16, 16);
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        areaRow.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        areaScroll.horizontalScrollbar = Scrollbar(rowArea);
        areaScroll.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        var hint = ui.Text(areaView, "Scroll sideways for more areas  ·  Clear every level of an area to unlock the next one",
                           22, Lilac, TextAlignmentOptions.Center);
        At(hint.rectTransform, Bottom, new Vector2(0f, 40f), new Vector2(1400f, 36f));

        // ================================================================ area map
        mapView = UiKit.Make("AreaMap", root);
        UiKit.Stretch(mapView);
        UiKit.Img(mapView, null, new Color(0.16f, 0.1f, 0.05f, 1f));

        mapArea = UiKit.Make("Map", mapView);
        mapArea.anchorMin = new Vector2(0f, 0f);
        mapArea.anchorMax = new Vector2(1f, 1f);
        mapArea.offsetMin = new Vector2(24f, 24f);
        mapArea.offsetMax = new Vector2(-480f, -24f);
        mapBackground = Rounded(mapArea, Parchment, 26f);
        // the area's painting: fills the map, cropped (never stretched) to keep its shape
        var clip = UiKit.Make("ArtClip", mapArea);
        UiKit.Stretch(clip, 3, 3, 3, 3);
        clip.gameObject.AddComponent<RectMask2D>();
        var artRt = UiKit.Make("Art", clip);
        mapArt = artRt.gameObject.AddComponent<Image>();
        mapArt.raycastTarget = false;
        mapArtFit = artRt.gameObject.AddComponent<AspectRatioFitter>();
        mapArtFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        clip.gameObject.SetActive(false);
        mapVignette = SummonArt.Deco(mapArea, "Vignette", SummonArt.Glow, new Color(1f, 0.97f, 0.85f, 0.55f), Vector2.zero, Vector2.zero);
        UiKit.Stretch(mapVignette.rectTransform, 80, 80, 80, 80);
        Frame(mapArea, new Color(0.42f, 0.27f, 0.13f, 0.8f), 26f);
        mapContent = UiKit.Make("Path", mapArea);
        UiKit.Stretch(mapContent, 40, 40, 40, 40);

        // the map's title, over its top-left corner
        var back = GachaScreen.RoundButton(mapView, "Back", Parchment, 70f, Back);
        At(back, TopLeft, new Vector2(48f, -44f), new Vector2(70f, 70f));
        GachaScreen.AddRing(back, MapInk);
        SummonArt.Deco(back, "Chevron", SummonArt.Chevron, MapInk, new Vector2(36f, 36f), new Vector2(-3f, 0f));
        // a dark pill behind the title so it reads over any painting
        var titlePill = UiKit.Make("TitlePill", mapView);
        At(titlePill, TopLeft, new Vector2(124f, -30f), new Vector2(640f, 98f));
        Rounded(titlePill, new Color(0.06f, 0.03f, 0.14f, 0.78f), 30f).raycastTarget = false;
        mapTitle = ui.Text(mapView, "", 46, new Color(1f, 0.9f, 0.66f), TextAlignmentOptions.Left, true);
        At(mapTitle.rectTransform, TopLeft, new Vector2(146f, -36f), new Vector2(600f, 56f));
        mapProgress = ui.Text(mapView, "", 22, new Color(0.85f, 0.78f, 0.96f), TextAlignmentOptions.Left, true);
        At(mapProgress.rectTransform, TopLeft, new Vector2(148f, -90f), new Vector2(600f, 30f));

        // the level panel (right)
        var panel = UiKit.Make("LevelPanel", mapView);
        panel.anchorMin = new Vector2(1f, 0f);
        panel.anchorMax = new Vector2(1f, 1f);
        panel.pivot = new Vector2(1f, 0.5f);
        panel.offsetMin = new Vector2(-456f, 24f);
        panel.offsetMax = new Vector2(-24f, -24f);
        Rounded(panel, new Color(0.11f, 0.06f, 0.26f, 1f), 24f);
        Frame(panel, new Color(1f, 0.82f, 0.48f, 0.55f), 24f);

        levelId = ui.Text(panel, "", 44, Gold, TextAlignmentOptions.Left, true);
        At(levelId.rectTransform, TopLeft, new Vector2(28f, -22f), new Vector2(200f, 56f));
        var tag = At(UiKit.Make("Tag", panel), TopRight, new Vector2(-26f, -32f), new Vector2(130f, 36f));
        tagBg = Rounded(tag, PinRed, 18f);
        levelTag = ui.Text(tag, "", 18, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(levelTag.rectTransform, 0, 0, 0, 2);
        levelName = ui.Text(panel, "", 30, Color.white, TextAlignmentOptions.Left, true);
        At(levelName.rectTransform, TopLeft, new Vector2(28f, -86f), new Vector2(380f, 40f));
        levelName.enableAutoSizing = true;
        levelName.fontSizeMin = 20;
        levelName.fontSizeMax = 30;

        var enemyLabel = ui.Text(panel, "ENEMY LINEUP", 19, Lilac, TextAlignmentOptions.Left, true);
        At(enemyLabel.rectTransform, TopLeft, new Vector2(28f, -146f), new Vector2(250f, 28f));
        enemyCount = ui.Text(panel, "", 19, new Color(1f, 0.6f, 0.54f), TextAlignmentOptions.Right, true);
        At(enemyCount.rectTransform, TopRight, new Vector2(-28f, -146f), new Vector2(160f, 28f));
        enemyGrid = At(UiKit.Make("Enemies", panel), TopLeft, new Vector2(22f, -182f), new Vector2(390f, 300f));
        var g = enemyGrid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(118f, 140f);
        g.spacing = new Vector2(8f, 10f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 3;
        g.childAlignment = TextAnchor.UpperLeft;

        var rewardLabel = ui.Text(panel, "REWARDS", 19, Lilac, TextAlignmentOptions.Left, true);
        At(rewardLabel.rectTransform, TopLeft, new Vector2(28f, -490f), new Vector2(250f, 28f));
        (coinValue, coinNote) = RewardBox(panel, new Vector2(24f, -526f), true);
        (xpValue, _) = RewardBox(panel, new Vector2(222f, -526f), false);

        actions = At(UiKit.Make("Actions", panel), Bottom, new Vector2(0f, 24f), new Vector2(384f, 160f));
        var v = actions.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 12;
        v.childAlignment = TextAnchor.LowerCenter;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        PlayerInventory.Changed += Refresh;
        root.gameObject.SetActive(false);
    }

    (TMP_Text value, TMP_Text note) RewardBox(RectTransform panel, Vector2 pos, bool coins)
    {
        var box = At(UiKit.Make(coins ? "CoinReward" : "XpReward", panel), TopLeft, pos, new Vector2(186f, 84f));
        Rounded(box, new Color(1f, 1f, 1f, 0.07f), 16f);
        var icon = At(UiKit.Make("Icon", box), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(42f, 42f));
        icon.pivot = new Vector2(0f, 0.5f);
        if (coins)
        {
            var ii = icon.gameObject.AddComponent<Image>();
            ii.sprite = HudIcons.Coin;
            ii.preserveAspect = true;
            ii.raycastTarget = false;
        }
        else
        {
            Rounded(icon, new Color(0.24f, 0.79f, 0.35f), 10f);
            var xp = ui.Text(icon, "XP", 17, new Color(0.05f, 0.23f, 0.09f), TextAlignmentOptions.Center, true);
            UiKit.Stretch(xp.rectTransform, 0, 0, 0, 1);
        }
        var value = ui.Text(box, "", 28, Color.white, TextAlignmentOptions.Left, true);
        UiKit.Stretch(value.rectTransform, 66, 36, 6, 6);
        var note = ui.Text(box, coins ? "" : "each hero", 15, Lilac, TextAlignmentOptions.Left);
        UiKit.Stretch(note.rectTransform, 66, 6, 6, 48);
        note.enableAutoSizing = true;
        note.fontSizeMin = 11;
        note.fontSizeMax = 15;
        return (value, note);
    }

    Scrollbar Scrollbar(RectTransform parent)
    {
        var track = At(UiKit.Make("Scrollbar", parent), Bottom, new Vector2(0f, -14f), new Vector2(0f, 10f));
        track.anchorMin = new Vector2(0f, 0f);
        track.anchorMax = new Vector2(1f, 0f);
        track.offsetMin = new Vector2(80f, -14f);
        track.offsetMax = new Vector2(-80f, -4f);
        Rounded(track, new Color(1f, 1f, 1f, 0.08f), 5f);
        var area = UiKit.Make("Sliding", track);
        UiKit.Stretch(area);
        var handle = UiKit.Make("Handle", area);
        UiKit.Stretch(handle);
        var hImg = Rounded(handle, new Color(1f, 0.82f, 0.48f, 0.7f), 5f);
        var bar = track.gameObject.AddComponent<Scrollbar>();
        bar.direction = UnityEngine.UI.Scrollbar.Direction.LeftToRight;
        bar.handleRect = handle;
        bar.targetGraphic = hImg;
        return bar;
    }

    public void Dispose() => PlayerInventory.Changed -= Refresh;

    // ================================================================ open / close

    public void Open()
    {
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        ShowAreas();
    }

    public void OpenArea(int index)
    {
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        ShowMap(index);
    }

    public void Close() => root.gameObject.SetActive(false);

    /// <summary>Map → area select → closed.</summary>
    public void Back()
    {
        if (mapView.gameObject.activeSelf) ShowAreas();
        else Close();
    }

    void Refresh()
    {
        if (!IsOpen) return;
        coinsLabel.text = PlayerInventory.Current.coins.ToString("N0");
    }

    // ================================================================ area select

    void ShowAreas()
    {
        areaView.gameObject.SetActive(true);
        mapView.gameObject.SetActive(false);
        coinsLabel.text = PlayerInventory.Current.coins.ToString("N0");
        foreach (Transform c in areaRow) UnityEngine.Object.Destroy(c.gameObject);
        var cfg = CampaignAreas.Instance;
        int count = Mathf.Max(10, cfg != null ? cfg.areas.Count : 0);
        int focus = 0;
        for (int i = 0; i < count; i++)
        {
            AreaCard(i, cfg?.Get(i));
            if (CampaignAreas.IsOpen(i)) focus = i;
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(areaRow);
        // start scrolled so the furthest open area is in view
        areaScroll.horizontalNormalizedPosition = count <= 1 ? 0f : Mathf.Clamp01((focus - 1f) / (count - 3f));
    }

    void AreaCard(int index, CampaignAreas.Area a)
    {
        const float W = 400f, H = 640f;
        bool built = CampaignAreas.LevelCount(index) > 0;
        bool open = CampaignAreas.IsOpen(index);
        int cleared = CampaignAreas.Cleared(index), total = CampaignAreas.LevelCount(index);
        string name = a != null ? a.name : "Area " + (index + 1);

        var card = UiKit.Make("Area" + (index + 1), areaRow);
        var le = UiKit.Layout(card.gameObject);
        le.preferredWidth = le.minWidth = W;
        le.preferredHeight = le.minHeight = H;
        Rounded(card, new Color(0f, 0f, 0f, 0.4f), 28f);
        card.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(4, 4);

        // the art (or a placeholder: the area colour with a soft light)
        var art = UiKit.Make("Art", card);
        UiKit.Stretch(art);
        var artImg = art.gameObject.AddComponent<Image>();
        artImg.raycastTarget = false;
        if (a != null && a.cardArt != null)
        {
            artImg.sprite = a.cardArt;
            artImg.preserveAspect = false;
            var fit = art.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = a.cardArt.rect.width / a.cardArt.rect.height;
        }
        else
        {
            var tint = a != null ? a.tint : new Color(0.3f, 0.22f, 0.5f);
            artImg.color = tint;
            SummonArt.Deco(card, "Light", SummonArt.Glow, Color.Lerp(tint, Color.white, 0.55f), new Vector2(560f, 520f), new Vector2(0f, 120f));
        }
        if (!open) artImg.color = Color.Lerp(artImg.color, new Color(0.22f, 0.22f, 0.26f), 0.75f) * 0.75f;

        // a dark fade at the bottom for the text
        var fade = UiKit.Make("Fade", card);
        UiKit.Stretch(fade);
        var fi = fade.gameObject.AddComponent<Image>();
        fi.sprite = FadeSprite;
        fi.color = new Color(0.05f, 0.02f, 0.13f, open ? 0.95f : 0.98f);
        fi.raycastTarget = false;

        var badge = At(UiKit.Make("Badge", card), TopLeft, new Vector2(20f, -20f), new Vector2(150f, 42f));
        Rounded(badge, new Color(0.05f, 0.02f, 0.14f, 0.78f), 21f);
        Frame(badge, open ? new Color(1f, 0.82f, 0.48f, 0.7f) : new Color(1f, 1f, 1f, 0.25f), 21f);
        var bt = ui.Text(badge, "AREA " + (index + 1), 20, open ? Gold : Lilac, TextAlignmentOptions.Center, true);
        UiKit.Stretch(bt.rectTransform, 0, 0, 0, 2);

        var title = ui.Text(card, name, 38, open ? new Color(1f, 0.96f, 0.86f) : Lilac, TextAlignmentOptions.BottomLeft, true);
        At(title.rectTransform, BottomLeft, new Vector2(26f, open ? 150f : 110f), new Vector2(W - 52f, 96f));
        title.enableAutoSizing = true;
        title.fontSizeMin = 24;
        title.fontSizeMax = 38;
        var range = ui.Text(card, $"Levels {index + 1}-1 – {index + 1}-10", 21, open ? new Color(0.95f, 0.9f, 1f) : Lilac, TextAlignmentOptions.Left, true);
        At(range.rectTransform, BottomLeft, new Vector2(26f, open ? 112f : 72f), new Vector2(W - 52f, 30f));

        if (open)
        {
            var bar = At(UiKit.Make("Progress", card), BottomLeft, new Vector2(26f, 70f), new Vector2(W - 52f, 14f));
            Rounded(bar, new Color(0f, 0f, 0f, 0.5f), 7f);
            if (cleared > 0)
            {
                var fill = At(UiKit.Make("Fill", bar), new Vector2(0f, 0.5f), Vector2.zero, new Vector2((W - 52f) * cleared / CampaignAreas.LevelsPerArea, 14f));
                fill.pivot = new Vector2(0f, 0.5f);
                Rounded(fill, new Color(1f, 0.7f, 0.3f), 7f);
            }
            var done = ui.Text(card, cleared >= CampaignAreas.LevelsPerArea ? "All 10 cleared!" : $"{cleared} / 10 cleared", 21, new Color(1f, 0.9f, 0.66f), TextAlignmentOptions.Left, true);
            At(done.rectTransform, BottomLeft, new Vector2(26f, 26f), new Vector2(W - 52f, 32f));
            Frame(card, new Color(1f, 0.82f, 0.48f, 0.95f), 28f);
            Clickable(card, () => ShowMap(index), 1.025f);
        }
        else
        {
            var lockBg = At(UiKit.Make("Lock", card), Center, new Vector2(0f, 60f), new Vector2(110f, 110f));
            var lb = lockBg.gameObject.AddComponent<Image>();
            lb.sprite = SummonArt.Circle;
            lb.color = new Color(0.05f, 0.02f, 0.14f, 0.8f);
            lb.raycastTarget = false;
            SummonArt.Deco(lockBg, "Icon", HudIcons.Lock, new Color(0.9f, 0.86f, 1f), new Vector2(60f, 60f), Vector2.zero);
            string why = !built ? "Coming soon" : $"Clear Area {index} to unlock";
            var w = ui.Text(card, why, 20, new Color(0.85f, 0.8f, 0.95f), TextAlignmentOptions.Left, true);
            At(w.rectTransform, BottomLeft, new Vector2(26f, 28f), new Vector2(W - 52f, 32f));
            Frame(card, new Color(1f, 1f, 1f, 0.18f), 28f);
            Clickable(card, () => toast(why), 1.01f);
        }
    }

    static Sprite fadeSprite;

    /// <summary>Clear at the top, dark from about the middle down.</summary>
    static Sprite FadeSprite
    {
        get
        {
            if (fadeSprite != null) return fadeSprite;
            var tex = new Texture2D(4, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "CardFade" };
            for (int y = 0; y < 128; y++)
            {
                float t = y / 127f;                              // 0 bottom, 1 top
                float a = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.12f, 0.6f, t));
                for (int x = 0; x < 4; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return fadeSprite = Sprite.Create(tex, new Rect(0, 0, 4, 128), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    // ================================================================ area map

    void ShowMap(int index)
    {
        if (!CampaignAreas.IsOpen(index)) { ShowAreas(); return; }
        area = index;
        areaView.gameObject.SetActive(false);
        mapView.gameObject.SetActive(true);
        var cfg = CampaignAreas.Instance;
        var a = cfg?.Get(index);
        mapTitle.text = "AREA " + (index + 1) + (a != null ? $"  <size=60%><color=#f3e6ff>{a.name}</color></size>" : "");
        int cleared = CampaignAreas.Cleared(index), total = CampaignAreas.LevelCount(index);
        mapProgress.text = $"{cleared} / {total} levels cleared";

        bool hasArt = a != null && a.mapArt != null;
        mapArt.transform.parent.gameObject.SetActive(hasArt);
        mapVignette.gameObject.SetActive(!hasArt);
        if (hasArt)
        {
            mapArt.sprite = a.mapArt;
            var r = a.mapArt.rect;
            mapArtFit.aspectRatio = r.width / Mathf.Max(1f, r.height);
        }

        foreach (Transform c in mapContent) UnityEngine.Object.Destroy(c.gameObject);
        int first = CampaignAreas.FirstLevel(index);
        int next = Mathf.Clamp(PlayerProgress.HighestUnlocked - first, 0, total - 1);

        // the dashed path, drawn first so the markers sit on top
        for (int k = 0; k + 1 < total; k++) Dashes(Node(cfg, index, k), Node(cfg, index, k + 1));
        for (int k = 0; k < total; k++) LevelNode(first, k, next);
        Marker(Node(cfg, index, next));

        selected = Mathf.Clamp(next, 0, total - 1);
        ShowLevel();
    }

    static Vector2 Node(CampaignAreas cfg, int area, int k) => cfg != null ? cfg.Node(area, k) : CampaignAreas.DefaultNodes[k];

    void Dashes(Vector2 from, Vector2 to)
    {
        var size = mapContent.rect.size;
        if (size.x < 10f) size = new Vector2(1300f, 940f);   // before the first layout pass
        float len = Vector2.Scale(to - from, size).magnitude;
        int n = Mathf.Max(1, Mathf.RoundToInt(len / 24f));
        for (int i = 1; i < n; i++)
        {
            var p = Vector2.Lerp(from, to, i / (float)n);
            var dot = UiKit.Make("Dash", mapContent);
            dot.anchorMin = dot.anchorMax = p;
            dot.sizeDelta = new Vector2(9f, 9f);
            var img = dot.gameObject.AddComponent<Image>();
            img.sprite = SummonArt.Circle;
            img.color = new Color(0.55f, 0.18f, 0.11f, 0.85f);
            img.raycastTarget = false;
        }
    }

    readonly List<(int k, Image ring)> nodeRings = new List<(int, Image)>();

    void LevelNode(int first, int k, int next)
    {
        if (k == 0) nodeRings.Clear();
        int index = first + k;
        bool done = index <= PlayerProgress.HighestCleared, cur = k == next && !done, locked = !done && !cur;
        var pos = Node(CampaignAreas.Instance, area, k);

        var node = UiKit.Make("Level" + (k + 1), mapContent);
        node.anchorMin = node.anchorMax = pos;
        node.sizeDelta = new Vector2(92f, 92f);
        var ring = node.gameObject.AddComponent<Image>();
        ring.sprite = SummonArt.Circle;
        ring.color = new Color(1f, 1f, 1f, 0f);
        nodeRings.Add((k, ring));

        var disc = UiKit.Make("Disc", node);
        disc.anchorMin = disc.anchorMax = new Vector2(0.5f, 0.5f);
        disc.sizeDelta = new Vector2(80f, 80f);
        var di = disc.gameObject.AddComponent<Image>();
        di.sprite = SummonArt.Circle;
        di.color = done ? MapInk : cur ? PinRed : new Color(0.54f, 0.42f, 0.26f, 0.8f);
        di.raycastTarget = false;
        var face = UiKit.Make("Face", disc);
        face.anchorMin = face.anchorMax = new Vector2(0.5f, 0.5f);
        face.sizeDelta = new Vector2(68f, 68f);
        var fi = face.gameObject.AddComponent<Image>();
        fi.sprite = SummonArt.Circle;
        fi.color = done ? Cleared : cur ? new Color(1f, 0.96f, 0.86f) : new Color(0.78f, 0.66f, 0.47f);
        fi.raycastTarget = false;
        var t = ui.Text(face, $"{area + 1}-{k + 1}", 22, done ? new Color(0.29f, 0.16f, 0.06f) : cur ? new Color(0.55f, 0.18f, 0.11f) : new Color(0.48f, 0.35f, 0.2f), TextAlignmentOptions.Center, true);
        UiKit.Stretch(t.rectTransform, 0, 0, 0, 2);

        if (done)
        {
            var check = At(UiKit.Make("Check", node), new Vector2(1f, 0f), new Vector2(-6f, 6f), new Vector2(32f, 32f));
            var ci = check.gameObject.AddComponent<Image>();
            ci.sprite = SummonArt.Circle;
            ci.color = new Color(0.18f, 0.62f, 0.25f);
            ci.raycastTarget = false;
            SummonArt.Deco(check, "Tick", HudIcons.Check, Color.white, new Vector2(24f, 24f), Vector2.zero);
        }

        var b = node.gameObject.AddComponent<Button>();
        b.targetGraphic = ring;
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => { selected = k; ShowLevel(); });
        node.gameObject.AddComponent<UiButtonFx>().HoverScale = 1.08f;
    }

    void Marker(Vector2 pos)
    {
        var anchor = UiKit.Make("Marker", mapContent);
        anchor.anchorMin = anchor.anchorMax = pos;
        anchor.sizeDelta = Vector2.zero;
        var ping = At(UiKit.Make("Ping", anchor), Center, Vector2.zero, new Vector2(110f, 110f));
        var pi = ping.gameObject.AddComponent<Image>();
        pi.sprite = SummonArt.Ring;
        pi.color = PinRed;
        pi.raycastTarget = false;

        var pin = At(UiKit.Make("Pin", anchor), Center, new Vector2(0f, 98f), new Vector2(86f, 86f));
        var body = pin.gameObject.AddComponent<Image>();
        body.sprite = SummonArt.Circle;
        body.color = PinRed;
        body.raycastTarget = false;
        var tip = At(UiKit.Make("Tip", pin), Bottom, new Vector2(0f, -14f), new Vector2(30f, 30f));
        tip.localRotation = Quaternion.Euler(0f, 0f, 45f);
        var ti = tip.gameObject.AddComponent<Image>();
        ti.color = PinRed;
        ti.raycastTarget = false;
        tip.SetAsFirstSibling();
        var hole = At(UiKit.Make("Face", pin), Center, Vector2.zero, new Vector2(70f, 70f));
        var hi = hole.gameObject.AddComponent<Image>();
        hi.sprite = SummonArt.Circle;
        hi.color = new Color(0.23f, 0.13f, 0.5f);
        hi.raycastTarget = false;
        var hero = MarkerHero();
        if (hero != null && hero.FaceSprite != null)
        {
            var f = At(UiKit.Make("Hero", hole), Center, Vector2.zero, new Vector2(62f, 62f));
            var img = f.gameObject.AddComponent<Image>();
            img.sprite = hero.FaceSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }
        else
        {
            // no heroes yet: the player's initial
            var initial = ui.Text(hole, TownHud.PlayerName.Substring(0, 1).ToUpper(), 38, Color.white, TextAlignmentOptions.Center, true);
            UiKit.Stretch(initial.rectTransform, 0, 0, 0, 3);
        }
        anchor.gameObject.AddComponent<MapMarkerFx>().Setup(pin, ping);
    }

    static HeroDefinition MarkerHero()
    {
        var cat = GameCatalog.Instance;
        return PlayerLineup.Load().entries.Select(e => cat.Hero(e.hero)).FirstOrDefault(h => h != null)
               ?? PlayerInventory.Current.OwnedHeroes(cat).FirstOrDefault();
    }

    // ================================================================ the level panel

    void ShowLevel()
    {
        foreach (var (k, ring) in nodeRings) ring.color = k == selected ? new Color(1f, 0.92f, 0.6f, 0.95f) : new Color(1f, 1f, 1f, 0f);

        var db = LevelDatabase.Instance;
        int index = CampaignAreas.FirstLevel(area) + selected;
        var level = db != null ? db.Get(index) : null;
        if (level == null) return;
        bool done = index <= PlayerProgress.HighestCleared, open = PlayerProgress.IsUnlocked(index);

        levelId.text = level.Id;
        levelName.text = string.IsNullOrEmpty(level.title) ? "Level " + level.Id : level.title;
        levelTag.text = done ? "CLEARED" : open ? "NEXT" : "LOCKED";
        tagBg.color = done ? new Color(0.18f, 0.62f, 0.25f) : open ? PinRed : new Color(1f, 1f, 1f, 0.14f);

        foreach (Transform c in enemyGrid) UnityEngine.Object.Destroy(c.gameObject);
        var enemies = level.enemies.Where(u => u != null && u.hero != null).Take(FormationGrid.MaxUnits).ToList();
        enemyCount.text = enemies.Count + (enemies.Count == 1 ? " enemy" : " enemies");
        foreach (var u in enemies) EnemyTile(u.hero);

        int coins = Progression.FirstClearCoins(index);
        coinValue.text = (done ? Mathf.RoundToInt(coins * Progression.ReplayCoinFactor) : coins).ToString("N0");
        coinNote.text = done ? $"replay: 50% of {coins}" : "first clear";
        xpValue.text = Progression.LevelXp(index).ToString();

        foreach (Transform c in actions) UnityEngine.Object.Destroy(c.gameObject);
        if (open)
        {
            var fight = ActionButton(ui, actions, done ? "REPLAY" : "FIGHT", true, () => Fight(index), 30f);
            UiKit.Height((RectTransform)fight.transform, 76);
            var edit = ActionButton(ui, actions, "EDIT LINEUP", false, EditLineup, 22f);
            UiKit.Height((RectTransform)edit.transform, 58);
        }
        else
        {
            var lockText = ui.Text(actions, $"Locked  ·  clear {db.Get(PlayerProgress.HighestUnlocked)?.Id ?? "the previous level"} first", 22, Lilac, TextAlignmentOptions.Center, true);
            UiKit.Height(lockText.rectTransform, 70);
        }
    }

    void EnemyTile(HeroDefinition h)
    {
        var tile = UiKit.Make(h.name, enemyGrid);
        var pic = At(UiKit.Make("Face", tile), Top, Vector2.zero, new Vector2(104f, 104f));
        Rounded(pic, new Color(0.23f, 0.12f, 0.16f), 18f);
        Frame(pic, PinRed, 18f);
        var f = At(UiKit.Make("Img", pic), Center, Vector2.zero, new Vector2(92f, 92f));
        var img = f.gameObject.AddComponent<Image>();
        img.sprite = h.FaceSprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        var n = ui.Text(tile, h.displayName, 18, new Color(0.95f, 0.9f, 1f), TextAlignmentOptions.Center, true);
        At(n.rectTransform, Bottom, new Vector2(0f, 2f), new Vector2(118f, 28f));
        n.enableAutoSizing = true;
        n.fontSizeMin = 12;
        n.fontSizeMax = 18;
    }

    void Fight(int index)
    {
        if (!PlayerInventory.Current.OwnedHeroes(GameCatalog.Instance).Any()) { toast("Summon some heroes at the Summon Shrine first"); return; }
        if (PlayerLineup.Load().entries.Count == 0) { toast("Set up your team in the Lineup first"); return; }
        PlayerProgress.SelectedLevel = index;
        ReopenArea = area;
        SceneManager.LoadScene(GameScenes.Battle);
    }

    void EditLineup()
    {
        ReopenArea = area;
        SceneManager.LoadScene(GameScenes.Lineup);
    }
}

/// <summary>The map's player marker: the pin bobs and a ring pings out under it.</summary>
public class MapMarkerFx : MonoBehaviour
{
    RectTransform pin, ping;
    Image pingImg;
    Vector2 pinHome;

    public void Setup(RectTransform pin, RectTransform ping)
    {
        this.pin = pin;
        this.ping = ping;
        pingImg = ping.GetComponent<Image>();
        pinHome = pin.anchoredPosition;
    }

    void Update()
    {
        if (pin == null) return;
        float t = Time.unscaledTime;
        pin.anchoredPosition = pinHome + new Vector2(0f, Mathf.Sin(t * 4.5f) * 8f);
        float p = (t % 1.6f) / 1.6f;
        ping.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.8f, p);
        var c = pingImg.color;
        c.a = Mathf.Lerp(0.9f, 0f, p);
        pingImg.color = c;
    }
}
