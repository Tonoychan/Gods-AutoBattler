using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// Two round icon buttons that pop up over a tapped Town building: OPEN (the building's own screen; a lock and the
/// Town Hall level it needs while its feature is locked) and UPGRADE (the upgrade panel; a green dot when an upgrade
/// is possible, the time left while one runs). Tapping anywhere else closes them.
/// </summary>
public class BuildingMenu
{
    static readonly Color Violet = new Color(0.36f, 0.22f, 0.72f, 0.97f);
    static readonly Color Orange = new Color(1f, 0.54f, 0.17f, 0.97f);
    static readonly Color Dim = new Color(0.22f, 0.16f, 0.36f, 0.97f);
    static readonly Color Ring = new Color(1f, 0.9f, 0.66f, 0.9f);
    static readonly Color Green = new Color(0.24f, 0.79f, 0.35f);

    const float Size = 84f, Spacing = 120f;

    readonly RectTransform canvasRoot, group;
    readonly GameObject overlay;
    readonly Image openBg, openIcon, upBg, upIcon, readyDot;
    readonly TMP_Text openLabel, upLabel;
    readonly Action<string> onOpen, onUpgrade;

    TownBuilding building;

    public bool IsOpen => overlay.activeSelf;

    public BuildingMenu(UiKit ui, RectTransform canvasRoot, Action<string> onOpen, Action<string> onUpgrade)
    {
        this.canvasRoot = canvasRoot;
        this.onOpen = onOpen;
        this.onUpgrade = onUpgrade;

        // invisible full-screen catcher: a tap anywhere else closes the buttons
        var o = UiKit.Make("BuildingMenu", canvasRoot);
        UiKit.Stretch(o);
        var catcher = UiKit.Img(o, null, new Color(0f, 0f, 0f, 0.001f));
        var cb = o.gameObject.AddComponent<Button>();
        cb.transition = Selectable.Transition.None;
        cb.targetGraphic = catcher;
        cb.onClick.AddListener(Close);
        overlay = o.gameObject;

        group = UiKit.Make("Buttons", o);
        group.anchorMin = group.anchorMax = Vector2.zero;
        group.pivot = new Vector2(0.5f, 0f);
        group.sizeDelta = new Vector2(Spacing + Size, Size + 34f);

        MakeButton(ui, "Open", -Spacing * 0.5f, HudIcons.Enter, () => Pick(true), out openBg, out openIcon, out openLabel);
        MakeButton(ui, "Upgrade", Spacing * 0.5f, HudIcons.Up, () => Pick(false), out upBg, out upIcon, out upLabel);

        var dot = UiKit.Make("Ready", (RectTransform)upBg.transform);
        At(dot, TopRight, new Vector2(2f, 2f), new Vector2(26f, 26f));
        readyDot = dot.gameObject.AddComponent<Image>();
        readyDot.sprite = SummonArt.Circle;
        readyDot.color = Green;
        readyDot.raycastTarget = false;
        var check = SummonArt.Deco(dot, "Up", HudIcons.Up, Color.white, new Vector2(18f, 18f), Vector2.zero);
        check.raycastTarget = false;

        overlay.SetActive(false);
    }

    void MakeButton(UiKit ui, string name, float x, Sprite icon, Action click, out Image bg, out Image iconImg, out TMP_Text label)
    {
        var b = GachaScreen.RoundButton(group, name, Violet, Size, () => click());
        At(b, Top, new Vector2(x, 0f), new Vector2(Size, Size));
        GachaScreen.AddRing(b, Ring);
        bg = b.GetComponent<Image>();
        iconImg = SummonArt.Deco(b, "Icon", icon, Color.white, new Vector2(42f, 42f), Vector2.zero);
        iconImg.raycastTarget = false;

        // the caption sits on a dark pill so it reads over the town art
        var pill = UiKit.Make(name + "Label", group);
        At(pill, Top, new Vector2(x, -Size - 4f), new Vector2(108f, 30f));
        Rounded(pill, new Color(0.05f, 0.02f, 0.13f, 0.8f), 15f).raycastTarget = false;
        label = ui.Text(pill, name, 18, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(label.rectTransform, 0, 0, 0, 2);
        label.raycastTarget = false;
    }

    public void Open(TownBuilding b)
    {
        building = b;
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        Tick();
    }

    public void Close() => overlay.SetActive(false);

    /// <summary>Follows the building on screen and keeps the icons current.</summary>
    public void Tick()
    {
        if (!IsOpen || building == null) return;
        var pb = PlayerBuildings.Current;
        string id = building.id;

        string feature = TownFeatures.ForBuilding(id);
        bool locked = feature != null && !TownFeatures.IsUnlocked(feature);
        openBg.color = locked ? Dim : Violet;
        openIcon.sprite = locked ? HudIcons.Lock : HudIcons.Enter;
        openLabel.text = locked ? $"Town Hall {Buildings.Roman(TownFeatures.RequiredTownHall(feature))}" : "Open";

        bool upgrading = pb.IsBuilding(id);
        bool max = pb.Level(id) >= Buildings.MaxLevel;
        upBg.color = max ? Dim : Orange;
        upIcon.sprite = upgrading ? HudIcons.Clock : HudIcons.Up;
        upLabel.text = upgrading ? Buildings.Duration(pb.BuildSecondsLeft(id)) : max ? "Max level" : "Upgrade";
        readyDot.transform.parent.gameObject.SetActive(!upgrading && pb.CanUpgrade(id));

        // above the building's outline, kept on screen
        var cam = Camera.main;
        if (cam == null) return;
        var col = building.GetComponent<Collider2D>();
        var top = col != null ? new Vector3(col.bounds.center.x, col.bounds.max.y, 0f) : building.transform.position;
        float scale = canvasRoot.GetComponentInParent<Canvas>().scaleFactor;
        Vector2 p = (Vector2)cam.WorldToScreenPoint(top) / scale;
        var size = canvasRoot.rect.size;
        var gs = group.sizeDelta;
        p.x = Mathf.Clamp(p.x, gs.x * 0.5f + 20f, size.x - gs.x * 0.5f - 20f);
        p.y = Mathf.Clamp(p.y - 60f, 130f, size.y - gs.y - 110f);
        group.anchoredPosition = p;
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
