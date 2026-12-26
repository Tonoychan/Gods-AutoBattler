using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>The 4x4 grid of an event's own team (Mirror Brawl, Kurukshetra Draft): heroes are dragged, or picked and put on a cell by a tap.</summary>
public class FormationBoard
{
    readonly MirrorBrawlView.Cell[] cells;
    readonly RectTransform root, ghost;
    readonly AvatarIconView ghostFace;
    int dragged = -1;

    public WorldServer.BrawlHero[] team;
    public int picked;
    /// <summary>A hero on the grid was tapped. picked: -1 = nobody.</summary>
    public Action<int> tapped;
    /// <summary>The team stands differently now.</summary>
    public Action moved;
    /// <summary>False: nobody can be moved now.</summary>
    public Func<bool> canMove = () => true;

    public FormationBoard(MirrorBrawlView.Cell[] cells, RectTransform root, RectTransform ghost, AvatarIconView ghostFace)
    {
        (this.cells, this.root, this.ghost, this.ghostFace) = (cells, root, ghost, ghostFace);
        for (int i = 0; i < cells.Length; i++)
        {
            int n = i;
            cells[i].button.onClick.AddListener(() => { int there = At(n); if (there >= 0) tapped?.Invoke(there); else Move(picked, n); });
            cells[i].drag.began = e => { dragged = At(n); Ghost(e); };
            cells[i].drag.moved = Ghost;
            cells[i].drag.ended = Drop;
        }
        ghost.gameObject.SetActive(false);
    }

    static HeroDefinition Hero(string id) => GameCatalog.Instance != null ? GameCatalog.Instance.Hero(id) : null;

    // the grid shows the front column on the right, as the Lineup screen does; x = 0 is the front
    static (int x, int y) Place(int cell) => (FormationGrid.Columns - 1 - cell % FormationGrid.Columns, cell / FormationGrid.Columns);
    /// <summary>Who stands on a cell, or -1.</summary>
    public int HeroAt(int cell) => At(cell);
    int At(int cell) { var (x, y) = Place(cell); return Array.FindIndex(team, t => t.x == x && t.y == y); }

    /// <summary>Puts a hero on a cell; one who stands there takes the place they left.</summary>
    void Move(int who, int cell)
    {
        int there = At(cell);
        if (there == who || who < 0 || who >= team.Length || !canMove()) return;
        var (x, y) = Place(cell);
        if (there >= 0) (team[there].x, team[there].y) = (team[who].x, team[who].y);
        (team[who].x, team[who].y) = (x, y);
        picked = who;
        moved?.Invoke();
    }

    void Ghost(PointerEventData e)
    {
        bool on = dragged >= 0;
        ghost.gameObject.SetActive(on);
        if (!on) return;
        ghostFace.Show(Hero(team[dragged].hero));
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(root, e.position, e.pressEventCamera, out var at)) ghost.position = at;
    }

    void Drop(PointerEventData e)
    {
        int who = dragged;
        dragged = -1;
        ghost.gameObject.SetActive(false);
        if (who < 0) return;
        int cell = Array.FindIndex(cells, c => RectTransformUtility.RectangleContainsScreenPoint((RectTransform)c.button.transform, e.position, e.pressEventCamera));
        if (cell >= 0) Move(who, cell);
    }

    RoleBadgeView[] badges;

    /// <summary>Each hero's job in the cell's corner, as on the Lineup grid (a copy of the roster card's badge).</summary>
    RoleBadgeView Badge(int i)
    {
        badges ??= new RoleBadgeView[cells.Length];
        if (badges[i] != null) return badges[i];
        var src = UiScreens.Instance != null && UiScreens.Instance.rosterCard != null ? UiScreens.Instance.rosterCard.role : null;
        if (src == null) return null;
        var b = UnityEngine.Object.Instantiate(src, cells[i].button.transform, false);
        var rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(4f, -4f);
        rt.sizeDelta = new Vector2(36f, 36f);
        foreach (var g in b.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) g.raycastTarget = false;   // the cell takes the taps and drags
        return badges[i] = b;
    }

    public void Fill(Color empty, Color taken, Color pickedColor)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            int who = At(i);
            cells[i].back.color = who < 0 ? empty : who == picked ? pickedColor : taken;
            cells[i].face.gameObject.SetActive(who >= 0);
            var hero = who >= 0 ? Hero(team[who].hero) : null;
            if (who >= 0) cells[i].face.Show(hero);
            var badge = Badge(i);
            if (badge != null) { badge.Show(hero); badge.transform.SetAsLastSibling(); }
        }
    }
}
