using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// Opened from the Town HUD's avatar: the player's name (CHANGE NAME costs coins, see
/// <see cref="PlayerNamePrompt.RenameCost"/>), power, and a grid of every hero's face to pick an avatar from. Owned
/// heroes can be picked; the rest are shown dimmed with a lock.
/// </summary>
public class ProfileScreen
{
    static readonly Color Panel = new Color(0.1f, 0.05f, 0.22f, 0.99f);
    static readonly Color Green = new Color(0.49f, 0.88f, 0.56f);
    static readonly Color Muted = new Color(0.8f, 0.72f, 0.94f);

    const float W = 1500f, H = 880f, Pad = 44f, LeftW = 440f, Gap = 40f;
    const float RightW = W - Pad * 2f - LeftW - Gap;
    const float Cell = 132f, CellH = 176f;

    readonly UiKit ui;
    readonly GameObject overlay;
    readonly Image bigFace;
    readonly TMP_Text bigInitial, nameText, power, renameLabel, count;
    readonly RectTransform grid;
    readonly Action openRename;
    readonly List<Tile> tiles = new List<Tile>();

    class Tile
    {
        public HeroDefinition hero;
        public Image ring, face, lockIcon;
        public TMP_Text name;
        public Button button;
    }

    public bool IsOpen => overlay.activeSelf;

    public ProfileScreen(UiKit ui, RectTransform canvasRoot, Action openRename)
    {
        this.ui = ui;
        this.openRename = openRename;

        var win = ui.Popup(canvasRoot, "ProfileScreen", new Vector2(W, H), Close, out overlay);
        var bg = win.GetComponent<Image>();
        bg.sprite = SummonArt.SoftPill;
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = 24f / 34f;
        bg.color = Panel;
        Frame(win, new Color(1f, 0.82f, 0.48f, 0.65f), 34f);

        // ---------------------------------------------------------------- left: you
        var left = UiKit.Make("Player", win);
        At(left, TopLeft, new Vector2(Pad, -Pad), new Vector2(LeftW, H - Pad * 2f));
        Rounded(left, new Color(0.17f, 0.09f, 0.35f), 28f);

        var ring = At(UiKit.Make("Ring", left), Top, new Vector2(0f, -50f), new Vector2(260f, 260f));
        var ringImg = ring.gameObject.AddComponent<Image>();
        ringImg.sprite = SummonArt.Circle;
        ringImg.color = Gold;
        ringImg.raycastTarget = false;
        var hole = At(UiKit.Make("Mask", ring), Center, Vector2.zero, new Vector2(240f, 240f));
        var holeImg = hole.gameObject.AddComponent<Image>();
        holeImg.sprite = SummonArt.Circle;
        holeImg.color = new Color(0.23f, 0.13f, 0.5f);
        holeImg.raycastTarget = false;
        hole.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var face = At(UiKit.Make("Face", hole), Center, Vector2.zero, new Vector2(240f, 240f));
        bigFace = face.gameObject.AddComponent<Image>();
        bigFace.preserveAspect = true;
        bigFace.raycastTarget = false;
        bigInitial = ui.Text(hole, "?", 110, Muted, TextAlignmentOptions.Center, true);
        UiKit.Stretch(bigInitial.rectTransform, 0, 0, 0, 8);

        nameText = ui.Text(left, "", 44, TitleGold, TextAlignmentOptions.Center, true);
        At(nameText.rectTransform, Top, new Vector2(0f, -334f), new Vector2(LeftW - 40f, 56f));
        nameText.enableAutoSizing = true;
        nameText.fontSizeMin = 24;
        nameText.fontSizeMax = 44;

        var pw = UiKit.Make("Power", left);
        At(pw, Top, new Vector2(0f, -410f), new Vector2(300f, 56f));
        Rounded(pw, new Color(0f, 0f, 0f, 0.3f), 28f);
        var plabel = ui.Text(pw, "POWER", 18, Muted, TextAlignmentOptions.Left, true);
        At(plabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(110f, 30f));
        plabel.rectTransform.pivot = new Vector2(0f, 0.5f);
        plabel.characterSpacing = 6f;
        power = ui.Text(pw, "", 30, Color.white, TextAlignmentOptions.Right, true);
        At(power.rectTransform, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(170f, 40f));
        power.rectTransform.pivot = new Vector2(1f, 0.5f);

        var rename = ActionButton(ui, left, "CHANGE NAME", false, () => openRename?.Invoke(), 26f);
        At((RectTransform)rename.transform, Bottom, new Vector2(0f, 36f), new Vector2(LeftW - 64f, 86f));
        renameLabel = rename.GetComponentInChildren<TMP_Text>();

        // ---------------------------------------------------------------- right: pick a face
        var right = UiKit.Make("Avatars", win);
        At(right, TopLeft, new Vector2(Pad + LeftW + Gap, -Pad), new Vector2(RightW, H - Pad * 2f));
        var title = ui.Text(right, "Choose your avatar", 48, TitleGold, TextAlignmentOptions.Left, true);
        At(title.rectTransform, TopLeft, Vector2.zero, new Vector2(RightW - 100f, 60f));
        count = ui.Text(right, "", 22, Muted, TextAlignmentOptions.Left);
        At(count.rectTransform, TopLeft, new Vector2(2f, -64f), new Vector2(RightW - 100f, 30f));

        var close = GachaScreen.RoundButton(right, "Close", new Color(0.05f, 0.02f, 0.13f, 0.85f), 68f, Close);
        At(close, TopRight, Vector2.zero, new Vector2(68f, 68f));
        GachaScreen.AddRing(close, new Color(1f, 0.82f, 0.48f, 0.6f));
        var x = ui.Text(close, "X", 30, Gold, TextAlignmentOptions.Center, true);
        UiKit.Stretch(x.rectTransform, 0, 0, 0, 2);

        var area = UiKit.Make("Grid", right);
        At(area, TopLeft, new Vector2(0f, -112f), new Vector2(RightW, H - Pad * 2f - 112f));
        grid = UiKit.ScrollArea(area, false, out _);
        var g = grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(Cell, CellH);
        g.spacing = new Vector2((RightW - 16f - Cell * 6f) / 5f, 10f);
        g.padding = new RectOffset(8, 8, 8, 8);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 6;
        grid.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        foreach (var h in GameCatalog.Instance.heroes)
            if (h != null) tiles.Add(MakeTile(h));

        overlay.SetActive(false);
    }

    Tile MakeTile(HeroDefinition h)
    {
        var t = new Tile { hero = h };
        var rt = UiKit.Make(h.name, grid);
        var ring = At(UiKit.Make("Ring", rt), Top, Vector2.zero, new Vector2(Cell, Cell));
        t.ring = ring.gameObject.AddComponent<Image>();
        t.ring.sprite = SummonArt.Circle;
        var hole = At(UiKit.Make("Mask", ring), Center, Vector2.zero, new Vector2(Cell - 10f, Cell - 10f));
        var holeImg = hole.gameObject.AddComponent<Image>();
        holeImg.sprite = SummonArt.Circle;
        holeImg.color = new Color(0.23f, 0.13f, 0.5f);
        hole.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var f = At(UiKit.Make("Face", hole), Center, Vector2.zero, new Vector2(Cell - 10f, Cell - 10f));
        t.face = f.gameObject.AddComponent<Image>();
        t.face.sprite = h.FaceSprite;
        t.face.preserveAspect = true;
        t.face.raycastTarget = false;
        t.lockIcon = SummonArt.Deco(ring, "Lock", HudIcons.Lock, Color.white, new Vector2(44f, 44f), Vector2.zero);
        t.name = ui.Text(rt, h.displayName, 20, Color.white, TextAlignmentOptions.Center, true);
        At(t.name.rectTransform, Bottom, new Vector2(0f, 4f), new Vector2(Cell + 10f, 30f));
        t.button = Clickable(ring, () => Pick(t), 1.04f);
        return t;
    }

    public void Open()
    {
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        Refresh();
    }

    public void Close() => overlay.SetActive(false);

    public void Refresh()
    {
        if (!IsOpen) return;
        var inv = PlayerInventory.Current;
        var current = PlayerAvatar.Current();
        bigFace.enabled = current != null;
        if (current != null) bigFace.sprite = current.FaceSprite;
        bigInitial.gameObject.SetActive(current == null);
        bigInitial.text = TownHud.PlayerName.Substring(0, 1).ToUpper();
        nameText.text = TownHud.PlayerName;
        power.text = PlayerPower.Total().ToString("N0");
        renameLabel.text = PlayerNamePrompt.HasName ? $"CHANGE NAME  ·  {PlayerNamePrompt.RenameCost:N0} coins" : "SET NAME  ·  free";

        int owned = 0;
        foreach (var t in tiles)
        {
            bool own = inv.OwnsHero(t.hero.name);
            if (own) owned++;
            bool picked = current == t.hero;
            t.ring.color = picked ? Gold : own ? new Color(1f, 1f, 1f, 0.35f) : new Color(1f, 1f, 1f, 0.1f);
            t.face.color = own ? Color.white : new Color(0.25f, 0.22f, 0.32f, 1f);
            t.lockIcon.gameObject.SetActive(!own);
            t.name.text = own ? t.hero.displayName : "Not owned";
            t.name.color = picked ? Gold : own ? Color.white : Muted;
        }
        count.text = owned == 0 ? "Summon heroes to unlock their faces" : $"{owned} of {tiles.Count} faces unlocked  ·  tap one to use it";
    }

    void Pick(Tile t)
    {
        if (!PlayerInventory.Current.OwnsHero(t.hero.name)) return;   // locked
        PlayerAvatar.Set(t.hero.name);
        Refresh();
    }
}
