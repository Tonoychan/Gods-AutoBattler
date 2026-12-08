using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// The upgrade panel shown when a Town building is tapped (design "A · Showcase"):
/// left, a big glowing picture of the building's next look with a "III → IV" badge; right, its name and level, what it
/// does, a NOW → NEXT benefit table, chips for the Town Hall requirement, the coin cost and the build time, and the
/// UPGRADE button (a progress bar and the time left while building). Upgrades only: the building's own screen opens
/// from the Open / Upgrade menu (BuildingMenu).
/// </summary>
public class BuildingPanel
{
    static readonly Color Panel = new Color(0.1f, 0.05f, 0.22f, 0.99f);
    static readonly Color Green = new Color(0.49f, 0.88f, 0.56f);
    static readonly Color GreenDark = new Color(0.18f, 0.54f, 0.26f);
    static readonly Color Soft = new Color(0.89f, 0.85f, 1f);
    static readonly Color Muted = new Color(0.8f, 0.72f, 0.94f);
    static readonly Color Bad = new Color(1f, 0.6f, 0.52f);

    const float W = 1500f, H = 840f, Pad = 44f, ArtW = 570f, Gap = 48f;
    const float RightW = W - Pad * 2f - ArtW - Gap;

    readonly UiKit ui;
    readonly Action<string> toast;
    readonly GameObject overlay;

    // left: the next look
    readonly Image art, glow;
    readonly RectTransform artRt;
    readonly TMP_Text fromLevel, toLevel, artTag;
    readonly GameObject toBadge, levelArrow;

    // right
    readonly TMP_Text title, levelPill, description, nextHead;
    readonly RectTransform table, box, chips;
    readonly Image reqBg, reqIcon;
    readonly TMP_Text reqText, costText, timeText;
    readonly Button upgradeBtn;
    readonly TMP_Text buildLabel, buildLeft;
    readonly RectTransform buildGroup, buildFill;

    string id;
    int shownLevel = -1;

    public bool IsOpen => overlay.activeSelf;

    public BuildingPanel(UiKit ui, RectTransform canvasRoot, Action<string> toast)
    {
        this.ui = ui;
        this.toast = toast;

        var win = ui.Popup(canvasRoot, "BuildingPanel", new Vector2(W, H), Close, out overlay);
        var bg = win.GetComponent<Image>();
        bg.sprite = SummonArt.SoftPill;
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = 24f / 34f;
        bg.color = Panel;
        Frame(win, new Color(1f, 0.82f, 0.48f, 0.65f), 34f);

        // ---------------------------------------------------------------- left: the next look
        var left = UiKit.Make("NextLook", win);
        At(left, TopLeft, new Vector2(Pad, -Pad), new Vector2(ArtW, H - Pad * 2f));
        Rounded(left, new Color(0.17f, 0.09f, 0.35f), 28f);
        var inner = SummonArt.Deco(left, "Haze", SummonArt.Glow, new Color(0.45f, 0.29f, 0.78f, 0.9f), new Vector2(ArtW * 1.3f, ArtW * 1.3f), new Vector2(0f, -30f));
        inner.raycastTarget = false;
        glow = SummonArt.Deco(left, "Glow", SummonArt.Glow, new Color(1f, 0.84f, 0.47f, 0.6f), new Vector2(480f, 480f), new Vector2(0f, -10f));
        artRt = UiKit.Make("Building", left);
        At(artRt, Center, new Vector2(0f, 10f), new Vector2(500f, 500f));
        art = artRt.gameObject.AddComponent<Image>();
        art.preserveAspect = true;
        art.raycastTarget = false;

        var tag = UiKit.Make("Tag", left);
        At(tag, TopLeft, new Vector2(24f, -24f), new Vector2(190f, 44f));
        Rounded(tag, new Color(0.05f, 0.02f, 0.13f, 0.85f), 22f);
        Frame(tag, new Color(1f, 0.82f, 0.48f, 0.6f), 22f);
        artTag = ui.Text(tag, "NEXT LOOK", 19, Gold, TextAlignmentOptions.Center, true);
        UiKit.Stretch(artTag.rectTransform, 0, 0, 0, 2);
        artTag.characterSpacing = 8f;

        // "III -> IV" badge at the bottom of the picture
        var badges = UiKit.Make("Levels", left);
        At(badges, Bottom, new Vector2(0f, 26f), new Vector2(360f, 56f));
        var from = UiKit.Make("From", badges);
        At(from, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(130f, 56f));
        Rounded(from, new Color(0.05f, 0.02f, 0.13f, 0.85f), 16f);
        fromLevel = ui.Text(from, "", 30, Muted, TextAlignmentOptions.Center, true);
        UiKit.Stretch(fromLevel.rectTransform, 0, 0, 0, 3);
        var arrow = SummonArt.Deco(badges, "Arrow", HudIcons.Arrow, Green, new Vector2(44f, 44f), Vector2.zero);
        levelArrow = arrow.gameObject;
        var to = UiKit.Make("To", badges);
        At(to, new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(130f, 56f));
        Rounded(to, GreenDark, 16f);
        Frame(to, Green, 16f);
        toBadge = to.gameObject;
        toLevel = ui.Text(to, "", 30, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(toLevel.rectTransform, 0, 0, 0, 3);

        // ---------------------------------------------------------------- right: the details
        var right = UiKit.Make("Details", win);
        At(right, TopLeft, new Vector2(Pad + ArtW + Gap, -Pad), new Vector2(RightW, H - Pad * 2f));

        title = ui.Text(right, "", 60, TitleGold, TextAlignmentOptions.Left, true);
        At(title.rectTransform, TopLeft, Vector2.zero, new Vector2(RightW - 90f, 70f));
        var pill = UiKit.Make("Level", right);
        At(pill, TopLeft, new Vector2(0f, -80f), new Vector2(190f, 42f));
        Rounded(pill, new Color(1f, 0.82f, 0.48f, 0.16f), 21f);
        levelPill = ui.Text(pill, "", 21, Gold, TextAlignmentOptions.Center, true);
        UiKit.Stretch(levelPill.rectTransform, 0, 0, 0, 2);
        levelPill.characterSpacing = 8f;

        var close = GachaScreen.RoundButton(right, "Close", new Color(0.05f, 0.02f, 0.13f, 0.85f), 72f, Close);
        At(close, TopRight, new Vector2(0f, 0f), new Vector2(72f, 72f));
        GachaScreen.AddRing(close, new Color(1f, 0.82f, 0.48f, 0.6f));
        var x = ui.Text(close, "X", 32, Gold, TextAlignmentOptions.Center, true);
        UiKit.Stretch(x.rectTransform, 0, 0, 0, 2);

        description = ui.Text(right, "", 25, Soft, TextAlignmentOptions.TopLeft);
        At(description.rectTransform, TopLeft, new Vector2(0f, -144f), new Vector2(RightW, 76f));
        description.textWrappingMode = TextWrappingModes.Normal;

        // benefit table: header + one row per benefit (rows are rebuilt when the building / level changes)
        box = UiKit.Make("Benefits", right);
        At(box, TopLeft, new Vector2(0f, -236f), new Vector2(RightW, 250f));
        Rounded(box, new Color(1f, 1f, 1f, 0.05f), 24f);
        var head = UiKit.Make("Head", box);
        At(head, TopLeft, new Vector2(28f, -18f), new Vector2(RightW - 56f, 30f));
        Cell(head, "BENEFIT", 0f, 300f, TextAlignmentOptions.Left, 18, Muted, 6f);
        Cell(head, "NOW", 330f, 160f, TextAlignmentOptions.Right, 18, Muted, 6f);
        nextHead = Cell(head, "", 540f, RightW - 56f - 540f, TextAlignmentOptions.Right, 18, Green, 6f);
        table = UiKit.Make("Rows", box);
        At(table, TopLeft, new Vector2(28f, -56f), new Vector2(RightW - 56f, 190f));

        // chips: requirement, cost, time
        chips = UiKit.Make("Chips", right);
        At(chips, TopLeft, new Vector2(0f, -508f), new Vector2(RightW, 76f));
        float cw = (RightW - 32f) / 3f;
        var req = Chip(chips, 0f, cw, out reqBg);
        reqIcon = SummonArt.Deco(req, "Icon", HudIcons.Check, Green, new Vector2(34f, 34f), Vector2.zero);
        At(reqIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(34f, 34f));
        reqText = ChipText(req, 62f, 22);
        var cost = Chip(chips, cw + 16f, cw, out _);
        var coin = SummonArt.Deco(cost, "Coin", HudIcons.Coin, Color.white, new Vector2(38f, 38f), Vector2.zero);
        At(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(38f, 38f));
        costText = ChipText(cost, 64f, 26);
        var time = Chip(chips, (cw + 16f) * 2f, cw, out _);
        var clock = SummonArt.Deco(time, "Clock", HudIcons.Clock, Gold, new Vector2(36f, 36f), Vector2.zero);
        At(clock.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(36f, 36f));
        timeText = ChipText(time, 64f, 26);

        // bottom: UPGRADE, or the build in progress
        var bottom = UiKit.Make("Bottom", right);
        At(bottom, BottomLeft, Vector2.zero, new Vector2(RightW, 104f));
        upgradeBtn = ActionButton(ui, bottom, "UPGRADE", true, Upgrade, 38f);
        At((RectTransform)upgradeBtn.transform, BottomRight, Vector2.zero, new Vector2(RightW, 104f));
        upgradeBtn.GetComponentInChildren<TMP_Text>().characterSpacing = 10f;

        buildGroup = UiKit.Make("Building", bottom);
        At(buildGroup, BottomRight, Vector2.zero, new Vector2(RightW, 104f));
        buildLabel = ui.Text(buildGroup, "", 24, Green, TextAlignmentOptions.Left, true);
        At(buildLabel.rectTransform, TopLeft, new Vector2(0f, -4f), new Vector2(RightW * 0.6f, 36f));
        buildLeft = ui.Text(buildGroup, "", 24, Color.white, TextAlignmentOptions.Right, true);
        At(buildLeft.rectTransform, TopRight, new Vector2(0f, -4f), new Vector2(RightW * 0.4f, 36f));
        var bar = UiKit.Make("Bar", buildGroup);
        At(bar, BottomLeft, new Vector2(0f, 18f), new Vector2(RightW, 34f));
        Rounded(bar, new Color(0f, 0f, 0f, 0.45f), 17f);
        buildFill = UiKit.Make("Fill", bar);
        buildFill.anchorMin = Vector2.zero;
        buildFill.anchorMax = new Vector2(0f, 1f);
        buildFill.offsetMin = new Vector2(4f, 4f);
        buildFill.offsetMax = new Vector2(0f, -4f);
        Rounded(buildFill, new Color(0.3f, 0.78f, 0.4f), 13f);

        overlay.SetActive(false);
    }

    TMP_Text Cell(RectTransform row, string text, float x, float w, TextAlignmentOptions align, float size, Color color, float spacing = 0f)
    {
        var t = ui.Text(row, text, size, color, align, true);
        At(t.rectTransform, TopLeft, new Vector2(x, 0f), new Vector2(w, row.sizeDelta.y));
        t.characterSpacing = spacing;
        return t;
    }

    static RectTransform Chip(RectTransform parent, float x, float w, out Image bg)
    {
        var c = UiKit.Make("Chip", parent);
        At(c, TopLeft, new Vector2(x, 0f), new Vector2(w, 76f));
        bg = Rounded(c, new Color(1f, 1f, 1f, 0.07f), 20f);
        return c;
    }

    TMP_Text ChipText(RectTransform chip, float left, float size)
    {
        var t = ui.Text(chip, "", size, Color.white, TextAlignmentOptions.Left, true);
        UiKit.Stretch(t.rectTransform, left, 0, 10, 3);
        t.enableAutoSizing = true;
        t.fontSizeMin = 14;
        t.fontSizeMax = size;
        return t;
    }

    /// <summary>Opens the panel for a building; <paramref name="picture"/> is its sprite in the Town.</summary>
    public void Open(string buildingId, Sprite picture)
    {
        id = buildingId;
        art.sprite = picture;
        art.enabled = picture != null;
        shownLevel = -1;
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        Refresh();
    }

    public void Close() => overlay.SetActive(false);

    /// <summary>Call every frame: the glow and bob, the timer, the coin chip.</summary>
    public void Tick()
    {
        if (!IsOpen) return;
        float t = Time.unscaledTime;
        glow.color = new Color(1f, 0.84f, 0.47f, 0.45f + 0.25f * Mathf.Sin(t * 2.2f));
        glow.rectTransform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(t * 2.2f));
        artRt.anchoredPosition = new Vector2(0f, 10f + 7f * Mathf.Sin(t * 2f));
        if (t < nextRefresh) return;   // the animation runs every frame, the texts 5 times a second
        nextRefresh = t + 0.2f;
        Refresh();
    }

    float nextRefresh;

    void Refresh()
    {
        var pb = PlayerBuildings.Current;
        int level = pb.Level(id);
        bool max = level >= Buildings.MaxLevel, building = pb.IsBuilding(id);

        if (level != shownLevel) { BuildRows(level, max); shownLevel = level; }

        title.text = Buildings.Name(id);
        levelPill.text = $"LEVEL {Buildings.Roman(level)}";
        description.text = Buildings.Description(id);

        // the picture's badges
        artTag.text = max ? "MAX LEVEL" : "NEXT LOOK";
        fromLevel.text = Buildings.Roman(level);
        toLevel.text = max ? "" : Buildings.Roman(level + 1);
        toBadge.SetActive(!max);
        levelArrow.SetActive(!max);

        // requirement chip
        string block = pb.Blocker(id);
        bool needsHall = !max && !building && id != Buildings.TownHall && level + 1 > pb.Level(Buildings.TownHall);
        if (max) SetReq(true, "Max level");
        else if (id == Buildings.TownHall) SetReq(true, "No requirement");
        else SetReq(!needsHall, $"Town Hall {Buildings.Roman(level + 1)}");

        // cost and time chips
        int coins = PlayerInventory.Current.coins;
        if (max) { costText.text = "—"; timeText.text = "—"; }
        else
        {
            int cost = Buildings.UpgradeCost(id, level + 1);
            string have = coins >= cost ? $"<color=#cbb8f0><size=70%> / {coins:N0}</size></color>"
                                        : $"<color=#ff9a85><size=70%> / {coins:N0}</size></color>";
            costText.text = $"{cost:N0}{have}";
            timeText.text = Buildings.Duration(Buildings.UpgradeSeconds(level + 1));
        }

        // bottom: upgrade, or the build's progress
        upgradeBtn.gameObject.SetActive(!building);
        buildGroup.gameObject.SetActive(building);
        upgradeBtn.interactable = pb.CanUpgrade(id);
        upgradeBtn.GetComponentInChildren<TMP_Text>().text = max ? "MAX LEVEL" : "UPGRADE";
        if (building)
        {
            buildLabel.text = $"Upgrading to level {Buildings.Roman(level + 1)}";
            buildLeft.text = $"{Buildings.Duration(pb.BuildSecondsLeft(id))} left";
            buildFill.anchorMax = new Vector2(Mathf.Max(0.04f, pb.BuildProgress(id)), 1f);
        }
    }

    void SetReq(bool ok, string text)
    {
        reqIcon.sprite = ok ? HudIcons.Check : HudIcons.Lock;
        reqIcon.color = ok ? Green : Bad;
        reqBg.color = ok ? new Color(0.18f, 0.54f, 0.26f, 0.25f) : new Color(0.8f, 0.3f, 0.25f, 0.2f);
        reqText.text = text;
        reqText.color = ok ? Color.white : Bad;
    }

    /// <summary>One row per benefit: label, the value now, an arrow, the value at the next level (green).</summary>
    void BuildRows(int level, bool max)
    {
        foreach (Transform c in table) UnityEngine.Object.Destroy(c.gameObject);
        nextHead.text = max ? "" : $"LEVEL {Buildings.Roman(level + 1)}";
        var now = Buildings.Benefits(id, level);
        var next = max ? null : Buildings.Benefits(id, level + 1);
        float y = 0f, rowH = 60f, w = RightW - 56f;
        for (int i = 0; i < now.Length; i++)
        {
            var row = UiKit.Make("Row", table);
            At(row, TopLeft, new Vector2(0f, -y), new Vector2(w, rowH));
            var line = UiKit.Make("Line", row);
            At(line, TopLeft, Vector2.zero, new Vector2(w, 2f));
            UiKit.Img(line, null, new Color(1f, 1f, 1f, 0.08f)).raycastTarget = false;
            Cell(row, now[i].label, 0f, 320f, TextAlignmentOptions.Left, 27, Color.white);
            Cell(row, now[i].value, 330f, 160f, TextAlignmentOptions.Right, 27, Color.white);
            if (next != null)
            {
                var a = SummonArt.Deco(row, "Arrow", HudIcons.Arrow, Green, new Vector2(30f, 30f), Vector2.zero);
                At(a.rectTransform, new Vector2(0f, 0.5f), new Vector2(505f, 0f), new Vector2(30f, 30f));
                Cell(row, next[i].value, 540f, w - 540f, TextAlignmentOptions.Right, 27, Green);
            }
            else Cell(row, "MAX", 540f, w - 540f, TextAlignmentOptions.Right, 22, Muted);
            y += rowH;
        }
        // the box hugs its rows; the chips sit just under it
        float boxH = 56f + y + 14f;
        box.sizeDelta = new Vector2(RightW, boxH);
        chips.anchoredPosition = new Vector2(0f, -(236f + boxH + 22f));
    }

    void Upgrade()
    {
        var err = PlayerBuildings.Current.StartUpgrade(id);
        if (err != null) toast?.Invoke(err);
        else toast?.Invoke($"{Buildings.Name(id)}: upgrading to level {Buildings.Roman(PlayerBuildings.Current.Level(id) + 1)}");
        Refresh();
    }
}
