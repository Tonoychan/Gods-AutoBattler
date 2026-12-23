using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The upgrade panel shown when a Town building is tapped (parchment popup):
/// left, a big glowing picture of the building's next look with a "III → IV" badge; right, its level, what it does,
/// a NOW → NEXT benefit table, chips for the Town Hall requirement and the build time, and the gold Upgrade button
/// with its coin cost (a progress bar and the time left while building). Messages show in the speech bubble.
/// Layout: the BuildingPanel and BenefitRow prefabs (Assets/UI/Prefabs); this class fills them in.
/// </summary>
public class BuildingPanel
{
    static readonly Color Green = new Color(0.24f, 0.61f, 0.31f);
    static readonly Color Bad = new Color(0.82f, 0.27f, 0.23f);
    static readonly Color Soft = new Color(0.42f, 0.32f, 0.25f);
    const float RowH = 60f, RowH4 = 45f, HeadH = 56f;   // 4 rows: shorter, so the box stays clear of the chips

    readonly Action<string> toast;
    readonly BuildingPanelView v;
    readonly List<BenefitRowView> rows = new List<BenefitRowView>();
    readonly float chipsGap;
    string id;
    int shownLevel = -1;
    float nextRefresh;

    public bool IsOpen => v.gameObject.activeSelf;

    public BuildingPanel(UiKit ui, RectTransform canvasRoot, Action<string> toast)
    {
        this.toast = toast;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.buildingPanel, canvasRoot, false);
        v.name = "BuildingPanel";
        UiKit.Stretch((RectTransform)v.transform);
        if (v.dim != null) v.dim.onClick.AddListener(Close);
        v.close.onClick.AddListener(Close);
        v.upgrade.onClick.AddListener(Upgrade);
        if (v.speedUp != null) v.speedUp.onClick.AddListener(SpeedUp);
        // the chips sit this far under the benefit box, whatever its height
        chipsGap = -v.chips.anchoredPosition.y - (-v.benefitBox.anchoredPosition.y + v.benefitBox.sizeDelta.y);
        v.gameObject.SetActive(false);
    }

    /// <summary>Opens the panel for a building; <paramref name="picture"/> is its sprite in the Town.</summary>
    public void Open(string buildingId, Sprite picture)
    {
        bool other = buildingId != id;
        id = buildingId;
        picture0 = picture;
        shownLevel = -1;
        v.callout.Hide();
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Refresh();
        if (other && PlayerBuildings.Current.IsBuilding(id)) v.buildBar.SetInstant(Mathf.Max(0.04f, PlayerBuildings.Current.BuildProgress(id)));
    }

    public void Close() => v.gameObject.SetActive(false);

    Sprite picture0;   // the building's sprite in the Town: used when it has no tier art

    /// <summary>The picture: how the building looks at the next level (its own level at max).</summary>
    void ShowArt(int level, bool max)
    {
        var art = TownBuildingArt.Instance;
        var tier = art != null ? art.For(id, max ? level : level + 1) : null;
        var s = tier != null && tier.sprite != null ? tier.sprite : picture0;
        v.artImage.sprite = s;
        v.artImage.enabled = s != null;
    }

    /// <summary>Call every frame: the glow and bob, the timer.</summary>
    public void Tick()
    {
        if (!IsOpen) return;
        float t = Time.unscaledTime;
        v.glow.color = new Color(1f, 0.84f, 0.47f, 0.45f + 0.25f * Mathf.Sin(t * 2.2f));
        v.glow.rectTransform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(t * 2.2f));
        v.art.anchoredPosition = new Vector2(0f, 10f + 7f * Mathf.Sin(t * 2f));
        if (t < nextRefresh) return;   // the animation runs every frame, the texts 5 times a second
        nextRefresh = t + 0.2f;
        Refresh();
    }

    void Refresh()
    {
        var pb = PlayerBuildings.Current;
        int level = pb.Level(id);
        bool max = level >= Buildings.MaxLevel, building = pb.IsBuilding(id);

        if (level != shownLevel) { FillRows(level, max); ShowArt(level, max); shownLevel = level; }

        v.title.text = Buildings.Name(id);
        v.levelPill.text = $"Level {level}";
        v.description.text = Buildings.Description(id);

        // the picture's badges
        v.artTag.text = max ? "Max level" : TownBuildingArt.TierOf(level + 1) != TownBuildingArt.TierOf(level) ? "New look!" : "Next look";
        v.fromLevel.text = level.ToString();
        v.toLevel.text = max ? "" : (level + 1).ToString();
        v.toBadge.SetActive(!max);
        v.levelArrow.SetActive(!max);
        // at max level the one badge sits in the middle, not on the left of an empty row (canvas)
        var fromChip = (RectTransform)v.fromLevel.transform.parent;
        float ax = max ? 0.5f : 0f;
        fromChip.anchorMin = fromChip.anchorMax = fromChip.pivot = new Vector2(ax, 0.5f);
        fromChip.anchoredPosition = Vector2.zero;

        // requirement and time chips
        bool needsHall = !max && !building && id != Buildings.TownHall && level + 1 > pb.Level(Buildings.TownHall);
        if (max) SetReq(true, "Max level");
        else if (id == Buildings.TownHall) SetReq(true, "No requirement");
        else SetReq(!needsHall, $"Town Hall {level + 1}");
        v.timeText.text = max ? "—" : Buildings.Duration(Buildings.UpgradeSeconds(level + 1));
        int cut = Buildings.WorkshopCut(Buildings.WorkshopLevel);
        if (v.timeTag != null) v.timeTag.text = max || cut == 0 ? "" : $"Workshop -{cut}%";

        // bottom: upgrade with its cost, or the build's progress
        v.upgrade.gameObject.SetActive(!building);
        v.buildGroup.SetActive(building);
        bool can = pb.CanUpgrade(id);
        v.upgradeImage.sprite = can ? v.upgradeSprite : v.disabledSprite;
        v.upgradeLabel.text = max ? "Max level" : "Upgrade";
        v.costRow.SetActive(!max);
        if (!max)
        {
            v.costChips.Show(Buildings.UpgradeCost(id, level + 1));
        }
        if (building)
        {
            v.buildLabel.text = $"Upgrading to level {level + 1}";
            v.buildLeft.text = $"{Buildings.Duration(pb.BuildSecondsLeft(id))} left";
            v.buildBar.Value = Mathf.Max(0.04f, pb.BuildProgress(id));
            if (v.speedUpText != null) v.speedUpText.text = $"Speed up\n{Research.SpeedUpGems(pb.BuildSecondsLeft(id))} gems";
        }
    }

    void SpeedUp()
    {
        var err = PlayerBuildings.Current.SpeedUpWithGems(id);
        Refresh();
        if (err != null) v.callout.Say(err, (RectTransform)v.speedUp.transform);
    }

    void SetReq(bool ok, string text)
    {
        v.reqIcon.sprite = ok ? HudIcons.Check : HudIcons.Lock;
        v.reqIcon.color = ok ? Green : Bad;
        v.reqText.text = text;
        v.reqText.color = ok ? Green : Bad;
    }

    /// <summary>One row per benefit: label, the value now, an arrow, the value at the next level (green). Rows are reused.</summary>
    void FillRows(int level, bool max)
    {
        v.nextHead.text = max ? "" : $"Level {level + 1}";
        var now = Buildings.Benefits(id, level);
        var next = max ? null : Buildings.Benefits(id, level + 1);
        while (rows.Count < now.Length) rows.Add(UnityEngine.Object.Instantiate(UiScreens.Instance.benefitRow, v.benefitRows, false));
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            bool on = i < now.Length;
            if (row.gameObject.activeSelf != on) row.gameObject.SetActive(on);
            if (!on) continue;
            float h = now.Length > 3 ? RowH4 : RowH;
            var le = row.GetComponent<UnityEngine.UI.LayoutElement>();
            if (le != null) le.preferredHeight = le.minHeight = h;
            row.label.text = now[i].label;
            row.now.text = now[i].value;
            row.arrow.SetActive(next != null);
            row.next.text = next != null ? next[i].value : "Max";
            row.next.color = next != null ? Green : Soft;
        }
        // the box hugs its rows; the chips sit just under it
        float boxH = HeadH + now.Length * (now.Length > 3 ? RowH4 : RowH) + 14f;
        v.benefitBox.sizeDelta = new Vector2(v.benefitBox.sizeDelta.x, boxH);
        v.chips.anchoredPosition = new Vector2(v.chips.anchoredPosition.x, v.benefitBox.anchoredPosition.y - boxH - chipsGap);
    }

    void Upgrade()
    {
        var pb = PlayerBuildings.Current;
        var err = pb.StartUpgrade(id);
        Refresh();
        if (err != null) { v.callout.Say(err, (RectTransform)v.upgrade.transform); return; }
        v.buildBar.SetInstant(Mathf.Max(0.04f, pb.BuildProgress(id)));   // the bar and its label say the rest
    }
}
