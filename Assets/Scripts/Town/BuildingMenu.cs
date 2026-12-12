using System;
using UnityEngine;

/// <summary>
/// Two icon buttons that pop up over a tapped Town building: OPEN (the building's own screen; a lock and the
/// Town Hall level it needs while its feature is locked) and UPGRADE (the upgrade panel; a green dot when an upgrade
/// is possible, the time left while one runs). Tapping anywhere else closes them.
/// Layout: the BuildingMenu prefab (Assets/UI/Prefabs/Screens); this class fills it in and keeps it over the building.
/// </summary>
public class BuildingMenu
{
    readonly RectTransform canvasRoot;
    readonly BuildingMenuView v;
    readonly Action<string> onOpen, onUpgrade;

    TownBuilding building;

    public bool IsOpen => v.gameObject.activeSelf;

    public BuildingMenu(UiKit ui, RectTransform canvasRoot, Action<string> onOpen, Action<string> onUpgrade)
    {
        this.canvasRoot = canvasRoot;
        this.onOpen = onOpen;
        this.onUpgrade = onUpgrade;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.buildingMenu, canvasRoot, false);
        v.name = "BuildingMenu";
        UiKit.Stretch((RectTransform)v.transform);
        v.catcher.onClick.AddListener(Close);
        v.open.onClick.AddListener(() => Pick(true));
        v.upgrade.onClick.AddListener(() => Pick(false));
        v.gameObject.SetActive(false);
    }

    public void Open(TownBuilding b)
    {
        building = b;
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Tick();
    }

    public void Close() => v.gameObject.SetActive(false);

    /// <summary>Follows the building on screen and keeps the icons current.</summary>
    public void Tick()
    {
        if (!IsOpen || building == null) return;
        var pb = PlayerBuildings.Current;
        string id = building.id;

        bool ruined = pb.IsRuined(id);
        v.open.gameObject.SetActive(!ruined);   // a ruin has nothing to open: only Rebuild
        v.openLabel.transform.parent.gameObject.SetActive(!ruined);   // the label's dark pill, not just its text
        // the lone Rebuild button sits in the middle; Open + Upgrade stand either side of it
        float x = ruined ? 0f : -((RectTransform)v.open.transform).anchoredPosition.x;
        foreach (var rt in new[] { (RectTransform)v.upgrade.transform, (RectTransform)v.upgradeLabel.transform.parent })
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
        if (ruined)
        {
            string feature = TownFeatures.ForBuilding(id);
            bool locked = feature != null && !TownFeatures.IsUnlocked(feature);
            bool rebuilding = pb.IsBuilding(id);
            v.upgrade.image.sprite = !locked && !rebuilding && pb.BuilderBusy(id) == null && PlayerInventory.Current.coins >= PlayerBuildings.RebuildCost(id) ? v.upgradeSprite : v.offSprite;
            v.upgradeIcon.sprite = locked ? HudIcons.Lock : rebuilding ? HudIcons.Clock : HudIcons.Up;
            v.upgradeLabel.text = locked ? $"Town Hall {Buildings.Roman(TownFeatures.RequiredTownHall(feature))}"
                                : rebuilding ? Buildings.Duration(pb.BuildSecondsLeft(id)) : $"Rebuild {PlayerBuildings.RebuildCost(id):N0}";
            v.readyDot.SetActive(false);
        }
        else Fill(pb, id);
        Place();
    }

    void Fill(PlayerBuildings pb, string id)
    {
        string feature = TownFeatures.ForBuilding(id);
        bool locked = feature != null && !TownFeatures.IsUnlocked(feature);
        v.open.image.sprite = locked ? v.offSprite : v.openSprite;
        v.openIcon.sprite = locked ? HudIcons.Lock : HudIcons.Enter;
        v.openLabel.text = locked ? $"Town Hall {Buildings.Roman(TownFeatures.RequiredTownHall(feature))}" : "Open";

        bool upgrading = pb.IsBuilding(id);
        bool max = pb.Level(id) >= Buildings.MaxLevel;
        v.upgrade.image.sprite = max ? v.offSprite : v.upgradeSprite;
        v.upgradeIcon.sprite = upgrading ? HudIcons.Clock : HudIcons.Up;
        v.upgradeLabel.text = upgrading ? Buildings.Duration(pb.BuildSecondsLeft(id)) : max ? "Max level" : "Upgrade";
        v.readyDot.SetActive(!upgrading && pb.CanUpgrade(id));
    }

    void Place()
    {
        // above the building's outline, kept on screen
        var cam = Camera.main;
        if (cam == null) return;
        var col = building.GetComponent<Collider2D>();
        var top = col != null ? new Vector3(col.bounds.center.x, col.bounds.max.y, 0f) : building.transform.position;
        float scale = canvasRoot.GetComponentInParent<Canvas>().scaleFactor;
        Vector2 p = (Vector2)cam.WorldToScreenPoint(top) / scale;
        var size = canvasRoot.rect.size;
        var gs = v.group.sizeDelta;
        p.x = Mathf.Clamp(p.x, gs.x * 0.5f + 20f, size.x - gs.x * 0.5f - 20f);
        p.y = Mathf.Clamp(p.y - 60f, 130f, size.y - gs.y - 110f);
        v.group.anchoredPosition = p;
    }

    void Pick(bool open)
    {
        string id = building != null ? building.id : null;
        Close();
        if (id == null) return;
        if (open) onOpen?.Invoke(id);
        else onUpgrade?.Invoke(id);
    }
}
