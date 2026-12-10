using System;
using UnityEngine;

/// <summary>
/// The upgrade panel shown when a Town building is tapped (design "A · Showcase"):
/// left, a big glowing picture of the building's next look with a "III → IV" badge; right, its name and level, what it
/// does, a NOW → NEXT benefit table, chips for the Town Hall requirement, the coin cost and the build time, and the
/// UPGRADE button (a progress bar and the time left while building). Upgrades only: the building's own screen opens
/// from the Open / Upgrade menu (BuildingMenu).
/// Layout: the BuildingPanel and BenefitRow prefabs (Assets/UI/Prefabs); this class fills them in.
/// </summary>
public class BuildingPanel
{
    static readonly Color Green = new Color(0.49f, 0.95f, 0.56f);
    static readonly Color Bad = new Color(1f, 0.6f, 0.52f);
    const float RowH = 60f, BoxTop = 236f;

    readonly Action<string> toast;
    readonly BuildingPanelView v;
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
        v.dim.onClick.AddListener(Close);
        v.close.onClick.AddListener(Close);
        v.upgrade.onClick.AddListener(Upgrade);
        v.gameObject.SetActive(false);
    }

    /// <summary>Opens the panel for a building; <paramref name="picture"/> is its sprite in the Town.</summary>
    public void Open(string buildingId, Sprite picture)
    {
        id = buildingId;
        v.artImage.sprite = picture;
        v.artImage.enabled = picture != null;
        shownLevel = -1;
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Refresh();
    }

    public void Close() => v.gameObject.SetActive(false);

    /// <summary>Call every frame: the glow and bob, the timer, the coin chip.</summary>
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

        if (level != shownLevel) { BuildRows(level, max); shownLevel = level; }

        v.title.text = Buildings.Name(id);
        v.levelPill.text = $"LEVEL {Buildings.Roman(level)}";
        v.description.text = Buildings.Description(id);

        // the picture's badges
        v.artTag.text = max ? "MAX LEVEL" : "NEXT LOOK";
        v.fromLevel.text = Buildings.Roman(level);
        v.toLevel.text = max ? "" : Buildings.Roman(level + 1);
        v.toBadge.SetActive(!max);
        v.levelArrow.SetActive(!max);

        // requirement chip
        bool needsHall = !max && !building && id != Buildings.TownHall && level + 1 > pb.Level(Buildings.TownHall);
        if (max) SetReq(true, "Max level");
        else if (id == Buildings.TownHall) SetReq(true, "No requirement");
        else SetReq(!needsHall, $"Town Hall {Buildings.Roman(level + 1)}");

        // cost and time chips
        int coins = PlayerInventory.Current.coins;
        if (max) { v.costText.text = "—"; v.timeText.text = "—"; }
        else
        {
            int cost = Buildings.UpgradeCost(id, level + 1);
            string have = $"<color=#{(coins >= cost ? UiKit.Hex(HyperColors.Muted) : "ff9a85")}><size=70%> / {coins:N0}</size></color>";
            v.costText.text = $"{cost:N0}{have}";
            v.timeText.text = Buildings.Duration(Buildings.UpgradeSeconds(level + 1));
        }

        // bottom: upgrade, or the build's progress
        v.upgrade.gameObject.SetActive(!building);
        v.buildGroup.SetActive(building);
        v.upgrade.interactable = pb.CanUpgrade(id);
        v.upgradeLabel.text = max ? "MAX LEVEL" : "UPGRADE";
        if (building)
        {
            v.buildLabel.text = $"Upgrading to level {Buildings.Roman(level + 1)}";
            v.buildLeft.text = $"{Buildings.Duration(pb.BuildSecondsLeft(id))} left";
            v.buildBar.Value = Mathf.Max(0.04f, pb.BuildProgress(id));
        }
    }

    void SetReq(bool ok, string text)
    {
        v.reqIcon.sprite = ok ? HudIcons.Check : HudIcons.Lock;
        v.reqIcon.color = ok ? Green : Bad;
        v.reqBg.color = ok ? new Color(0.18f, 0.6f, 0.3f, 0.45f) : new Color(0.8f, 0.3f, 0.25f, 0.4f);
        v.reqText.text = text;
        v.reqText.color = ok ? Color.white : Bad;
    }

    /// <summary>One row per benefit: label, the value now, an arrow, the value at the next level (green).</summary>
    void BuildRows(int level, bool max)
    {
        foreach (Transform c in v.benefitRows) UnityEngine.Object.Destroy(c.gameObject);
        v.nextHead.text = max ? "" : $"LEVEL {Buildings.Roman(level + 1)}";
        var now = Buildings.Benefits(id, level);
        var next = max ? null : Buildings.Benefits(id, level + 1);
        for (int i = 0; i < now.Length; i++)
        {
            var row = UnityEngine.Object.Instantiate(UiScreens.Instance.benefitRow, v.benefitRows, false);
            row.label.text = now[i].label;
            row.now.text = now[i].value;
            row.arrow.SetActive(next != null);
            row.next.text = next != null ? next[i].value : "MAX";
            row.next.color = next != null ? Green : HyperColors.Muted;
        }
        // the box hugs its rows; the chips sit just under it
        float boxH = 56f + now.Length * RowH + 14f;
        v.benefitBox.sizeDelta = new Vector2(v.benefitBox.sizeDelta.x, boxH);
        v.chips.anchoredPosition = new Vector2(0f, -(BoxTop + boxH + 22f));
    }

    void Upgrade()
    {
        var err = PlayerBuildings.Current.StartUpgrade(id);
        if (err != null) toast?.Invoke(err);
        else toast?.Invoke($"{Buildings.Name(id)}: upgrading to level {Buildings.Roman(PlayerBuildings.Current.Level(id) + 1)}");
        Refresh();
    }
}
