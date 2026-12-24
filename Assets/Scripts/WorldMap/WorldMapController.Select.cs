using UnityEngine;

/// <summary>The selected spot: the marker on the ground under whatever is tapped, and the menu for empty ground.</summary>
public partial class WorldMapController
{
    SpriteRenderer selectMarker;
    float selectWidth;

    /// <summary>Puts the marker on a tile. width: world units across; lift: how far the thing's base sits above its tile.</summary>
    void Select(int x, int y, float width, float lift = 0f)
    {
        if (selectMarker == null)
        {
            selectMarker = new GameObject("SelectMarker").AddComponent<SpriteRenderer>();
            selectMarker.transform.SetParent(transform, false);
            selectMarker.sprite = SelectSprite();
            selectMarker.sortingOrder = -31000;   // on the ground: over the grass, under everything standing on it
        }
        selectMarker.gameObject.SetActive(true);
        selectMarker.transform.position = World.TileToWorld(x, y) + Vector3.up * lift;
        selectWidth = width;
    }

    /// <summary>Something whose art stands on a drawn base (castles, points): the marker rings that base.</summary>
    void SelectBase(int x, int y, float artWidth) => Select(x, y, artWidth * 1.15f, artWidth * 0.25f - 0.05f);

    /// <summary>Breathes while something is selected; gone when every card and panel is closed.</summary>
    void TickSelect()
    {
        if (selectMarker == null || !selectMarker.gameObject.activeSelf) return;
        if (!hud.CardOpen && !hud.BuildingOpen && !(hud.SquadsOpen && marchTarget != null)) { selectMarker.gameObject.SetActive(false); return; }
        selectMarker.transform.localScale = Vector3.one * selectWidth * (1f + 0.04f * Mathf.Sin(Time.unscaledTime * 5f));
    }

    /// <summary>A tap on empty ground.</summary>
    void OpenTile(Vector2Int tile)
    {
        int x = tile.x, y = tile.y, size = World.Service.State.size;
        if (x < 0 || y < 0 || x >= size || y >= size) { hud.HideCard(); return; }
        string place = $"X {x} · Y {y}";
        Select(x, y, 2f * World.HalfW);
        hud.ShowTileCard(place,
            () => { GameChat.SendWorld(hud.TileShareText(place)); hud.Toast("Shared in Global chat"); },
            Alliance.Service.Mine != null ? () => { Alliance.Service.SendChat(hud.TileShareText(place)); hud.Toast("Shared in Alliance chat"); } : (System.Action)null,
            () => OpenSquads(World.TileId(x, y), place),
            () => TeleportHere(x, y));
    }

    /// <summary>Asks to move the castle to this tile: paid with Honor when there is enough, else with gems.</summary>
    void TeleportHere(int x, int y)
    {
        var w = World.Service;
        var why = w.CanTeleport() ?? w.CanPlace(x, y);
        if (why != null) { hud.Toast(why); return; }
        int byHonor = System.Array.FindIndex(HonorShop.Items, i => i.kind == HonorShop.Kind.Teleport && i.honor > 0);
        int byGems = System.Array.FindIndex(HonorShop.Items, i => i.kind == HonorShop.Kind.Teleport && i.gems > 0);
        placing = w.Honor >= HonorShop.Items[byHonor].honor ? byHonor : byGems;
        PickSpot(new Vector2(x, y));
    }

    static Sprite selectSprite;
    /// <summary>A gold diamond (a tile seen from the map's angle): soft fill, thin edge, bold corners. 1 unit wide.</summary>
    static Sprite SelectSprite()
    {
        if (selectSprite != null) return selectSprite;
        const int W = 512, H = 256;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "SelectMarker", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[W * H];
        for (int j = 0; j < H; j++)
            for (int i = 0; i < W; i++)
            {
                float u = Mathf.Abs((i + 0.5f) / W * 2f - 1f), v = Mathf.Abs((j + 0.5f) / H * 2f - 1f), d = u + v;
                float bold = Mathf.Clamp01((Mathf.Max(u, v) - 0.66f) * 30f);              // near the four corners
                float edge = Mathf.Clamp01((Mathf.Lerp(0.02f, 0.055f, bold) - Mathf.Abs(d - 0.92f)) * 60f);
                float fill = d < 0.92f ? 0.1f + 0.16f * Mathf.Pow(d, 4f) : 0f;
                px[j * W + i] = new Color(1f, 0.86f, 0.35f, Mathf.Max(fill, edge * Mathf.Lerp(0.6f, 1f, bold)));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return selectSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), W);
    }
}
