using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The World Map scene: draws the server's land (a 2:1 isometric diamond), every Player-Castle, Neutral-Building,
/// beast and coin point from <see cref="World.Service"/>, and the HUD. Tapping something opens its card; the
/// player's castle leads back into the Town.
/// </summary>
public class WorldMapController : MonoBehaviour
{
    [SerializeField] RectTransform canvasRoot;
    [SerializeField] WorldMapHudView hudPrefab;
    [SerializeField] WorldMapCamera mapCamera;

    [Header("Art (placeholders until map art exists)")]
    [SerializeField] Sprite castleSprite;
    [SerializeField] Sprite coinPointSprite;
    [Tooltip("Small, Medium, Big, Throne.")]
    [SerializeField] Sprite[] buildingSprites = new Sprite[4];

    static readonly Color Mine = new Color(0.45f, 0.75f, 1f), Ally = new Color(0.5f, 0.95f, 0.55f), Other = new Color(1f, 0.55f, 0.5f),
                          Neutral = Color.white, Gold = new Color(1f, 0.85f, 0.4f);

    WorldMapHudView hud;
    readonly List<(Vector2 tile, float reach, System.Action open)> tappables = new List<(Vector2, float, System.Action)>();

    void Start()
    {
        var w = World.Service.State;
        var me = World.Service.Player;
        BuildGround(w.size);
        foreach (var s in w.sites) Spawn(s);
        foreach (var c in w.castles) Spawn(c);

        hud = Instantiate(hudPrefab, canvasRoot, false);
        UiKit.Stretch((RectTransform)hud.transform);
        hud.Bind(new WorldMapHudView.Actions
        {
            town = EnterTown,
            myCastle = () => mapCamera.LookAt(World.TileToWorld(me.x, me.y)),
        });
        SafeAreaLayout.Apply(canvasRoot);

        float span = w.size * World.HalfW;
        var bounds = new Bounds(World.TileToWorld((w.size - 1) * 0.5f, (w.size - 1) * 0.5f), new Vector3(2f * span, span, 1f));
        mapCamera.Moved += () => hud.SetCoords(w.server, World.WorldToTile(mapCamera.transform.position));
        mapCamera.Tapped += OnTap;
        mapCamera.Init(bounds, World.TileToWorld(me.x, me.y));
    }

    static void EnterTown() => SceneTransition.Load(GameScenes.Town);

    // ------------------------------------------------------------------ drawing

    /// <summary>Grass with a faint diamond grid, plus a dark edge where the server's land ends.</summary>
    void BuildGround(int size)
    {
        const int W = 128, H = 64;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        var px = new Color32[W * H];
        var rnd = new System.Random(7);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                // distance to the diamond's edge (|dx|/W + |dy|/H = 0.5 on the edge)
                float e = Mathf.Abs(x + 0.5f - W * 0.5f) / W + Mathf.Abs(y + 0.5f - H * 0.5f) / H;
                float n = (float)rnd.NextDouble() * 0.05f;
                var g = new Color(0.47f + n, 0.70f + n, 0.31f + n * 0.5f);
                if (Mathf.Abs(e - 0.5f) < 0.012f) g *= 0.88f;
                g.a = 1f;
                px[y * W + x] = g;
            }
        tex.SetPixels32(px);
        tex.Apply();
        var sprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), W / (2f * World.HalfW), 0, SpriteMeshType.FullRect);

        var ground = new GameObject("Ground").AddComponent<SpriteRenderer>();
        ground.sprite = sprite;
        ground.drawMode = SpriteDrawMode.Tiled;
        ground.size = new Vector2(size * 2f * World.HalfW + 8f, size * 2f * World.HalfH + 4f);
        ground.transform.position = World.TileToWorld((size - 1) * 0.5f, (size - 1) * 0.5f);
        ground.sortingOrder = -32000;

        var edge = new GameObject("MapEdge").AddComponent<LineRenderer>();
        edge.useWorldSpace = true;
        edge.loop = true;
        edge.positionCount = 4;
        edge.SetPositions(new[] { World.TileToWorld(-0.5f, -0.5f), World.TileToWorld(size - 0.5f, -0.5f), World.TileToWorld(size - 0.5f, size - 0.5f), World.TileToWorld(-0.5f, size - 0.5f) });
        edge.widthMultiplier = 0.25f;
        edge.material = new Material(Shader.Find("Sprites/Default"));
        edge.startColor = edge.endColor = new Color(0.25f, 0.18f, 0.1f, 0.8f);
        edge.sortingOrder = -31999;
    }

    /// <summary>A sprite standing on a tile, its width in world units, with a name tag under it. Lower tiles draw in front.</summary>
    Transform Place(string name, Sprite sprite, float x, float y, float width, string label, Color labelColor, bool flip = false)
    {
        var go = new GameObject(name);
        var feet = World.TileToWorld(x, y);
        go.transform.position = feet;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.flipX = flip;
        if (sprite != null)
        {
            float k = width / Mathf.Max(0.01f, sprite.bounds.size.x);
            go.transform.localScale = new Vector3(k, k, 1f);
            // stand the sprite's bottom on the tile, whatever its pivot
            go.transform.position = feet + Vector3.up * (k * (sprite.bounds.extents.y - sprite.bounds.center.y) - World.HalfH * 0.6f);
        }
        sr.sortingOrder = Mathf.RoundToInt(-feet.y * 20f);

        var t = new GameObject("Label").AddComponent<TextMeshPro>();
        t.transform.position = feet + Vector3.down * 0.55f;
        var theme = UiTheme.Instance;
        if (theme != null) { t.font = theme.titleFont; if (theme.titleMaterial != null) t.fontSharedMaterial = theme.titleMaterial; }
        t.text = label;
        t.fontSize = 3.2f;
        t.color = labelColor;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(8f, 1f);
        t.sortingOrder = 30000;
        t.transform.SetParent(go.transform, true);
        return go.transform;
    }

    void Spawn(MapCastle c)
    {
        var me = World.Service.Player;
        bool ally = !c.isPlayer && !string.IsNullOrEmpty(c.tag) && c.tag == me.tag;
        string tag = string.IsNullOrEmpty(c.tag) ? "" : $"[{c.tag}] ";
        Place("Castle_" + c.name, castleSprite, c.x, c.y, c.isPlayer ? 3.4f : 2.8f, tag + c.name, c.isPlayer ? Mine : ally ? Ally : Other);
        tappables.Add((new Vector2(c.x, c.y), 1.8f, () => OpenCastle(c)));
    }

    void Spawn(MapSite s)
    {
        switch (s.kind)
        {
            case SiteKind.Building:
                float width = s.size switch { BuildingSize.Small => 2.2f, BuildingSize.Medium => 3f, BuildingSize.Big => 4f, _ => 5.6f };
                Place(s.name, buildingSprites[(int)s.size], s.x, s.y, width, s.name, s.size == BuildingSize.Throne ? Gold : Neutral);
                tappables.Add((new Vector2(s.x, s.y), s.size == BuildingSize.Throne ? 3.5f : 2.2f, () => OpenBuilding(s)));
                break;
            case SiteKind.CoinPoint:
                Place("CoinPoint", coinPointSprite, s.x, s.y, 1.9f, $"Lv {s.level} Coin Point", Gold);
                tappables.Add((new Vector2(s.x, s.y), 1.2f, () => OpenCoinPoint(s)));
                break;
            default:
                var def = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(s.look) : null;
                Place("Beast_" + s.name, def != null ? def.PreviewSprite : null, s.x, s.y, 1.5f, $"Lv {s.level} {s.name}", Other, flip: true);
                tappables.Add((new Vector2(s.x, s.y), 1.2f, () => OpenBeast(s)));
                break;
        }
    }

    // ------------------------------------------------------------------ taps and cards

    void OnTap(Vector3 worldPos)
    {
        var p = World.WorldToTile(worldPos);
        // the art stands above its tile: a tap on a castle's roof is a tap on the castle, so also look a little lower
        var below = World.WorldToTile(worldPos + Vector3.down * 0.8f);
        (Vector2 tile, float reach, System.Action open) best = default;
        float bestD = float.MaxValue;
        foreach (var t in tappables)
        {
            float d = Mathf.Min(Vector2.Distance(t.tile, p), Vector2.Distance(t.tile, below));
            if (d <= t.reach && d < bestD) { best = t; bestD = d; }
        }
        if (best.open != null) best.open();
        else hud.HideCard();
    }

    void OpenCastle(MapCastle c)
    {
        string tag = string.IsNullOrEmpty(c.tag) ? "No alliance" : $"[{c.tag}]";
        if (c.isPlayer)
            hud.ShowCard(castleSprite, c.name, $"Your Player-Castle · {tag}", $"Power {c.power:N0} · X {c.x} · Y {c.y}\nYour Town is inside.", "Enter Town", EnterTown);
        else
            hud.ShowCard(castleSprite, c.name, $"Player-Castle · {tag}", $"Power {c.power:N0} · X {c.x} · Y {c.y}\nAttacking castles comes in a later slice.");
    }

    void OpenBuilding(MapSite s)
    {
        string size = s.size == BuildingSize.Throne ? "The Throne" : $"{s.size} Neutral-Building";
        string held = string.IsNullOrEmpty(s.owner) ? "Held by a bot garrison (5 squads)" : $"Held by [{s.owner}]";
        hud.ShowCard(buildingSprites[(int)s.size], s.name, $"{size} · Lv {s.level}", $"{held} · X {s.x} · Y {s.y}\nCapturing gives your alliance buffs and coin income (later slice).");
    }

    void OpenCoinPoint(MapSite s) =>
        hud.ShowCard(coinPointSprite, $"Coin Point · Lv {s.level}", "One fight, coins paid at once", $"X {s.x} · Y {s.y}\nRaiding comes in the next slice.");

    void OpenBeast(MapSite s)
    {
        var def = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(s.look) : null;
        hud.ShowCard(def != null ? def.PreviewSprite : null, $"{s.name} · Lv {s.level}", "Beast (respawns)", $"X {s.x} · Y {s.y}\nCoins, gems, XP and shards. Marching on it comes in the next slice.");
    }
}
