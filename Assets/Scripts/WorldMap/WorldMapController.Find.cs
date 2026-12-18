using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Find (approved design): pick Beasts / High Beasts / Resource Points, a type and a level, and the map flies to the
/// nearest one to the player's castle with a pulsing ring; Prev / Next step through the others, nearest first, and
/// the action opens its card (march, rally, gather). Every level is on the map in every zone (WorldService.Generate).
/// </summary>
public partial class WorldMapController
{
    struct FindKind
    {
        public string name, levelWord, typeWord, action;
        public SiteKind kind;
        /// <summary>Resource tab: "" = coin points, "food" / "wood" / "stone" = that resource's points.</summary>
        public string resource;   // null or "" = coin points
        /// <summary>Beasts / High Beasts: the type (its name), e.g. "Naga".</summary>
        public string type;
        public bool Matches(MapSite s) => s.kind == kind
            && (kind != SiteKind.CoinPoint || (WorldRules.IsResource(s.look) ? s.look : "") == (resource ?? ""))
            && (string.IsNullOrEmpty(type) || s.name == type);
        public int tab, min, max;
        public string Range => (kind == SiteKind.Boss ? "Tier " : "Level ") + min + "–" + max;
        public string Tag(int level) => (kind == SiteKind.Boss ? "Tier " : "Lv ") + level + " " + name;
    }

    static readonly FindKind[] FindKinds =
    {
        new FindKind { name = "Rakshasa", type = "Rakshasa", levelWord = "Rakshasa level", typeWord = "BEAST TYPE", action = "March", kind = SiteKind.Beast, tab = 0, min = 1, max = LocalWorldService.BeastLevels },
        new FindKind { name = "Asura", type = "Asura", levelWord = "Asura level", typeWord = "BEAST TYPE", action = "March", kind = SiteKind.Beast, tab = 0, min = 1, max = LocalWorldService.BeastLevels },
        new FindKind { name = "Naga", type = "Naga", levelWord = "Naga level", typeWord = "BEAST TYPE", action = "March", kind = SiteKind.Beast, tab = 0, min = 1, max = LocalWorldService.BeastLevels },
        new FindKind { name = "Vetala", type = "Vetala", levelWord = "Vetala level", typeWord = "BEAST TYPE", action = "March", kind = SiteKind.Beast, tab = 0, min = 1, max = LocalWorldService.BeastLevels },
        new FindKind { name = "Cerberus", type = "Cerberus", levelWord = "Cerberus tier", typeWord = "HIGH BEAST TYPE", action = "Start a rally", kind = SiteKind.Boss, tab = 1, min = 1, max = RallyRules.Tiers },
        new FindKind { name = "Hydra", type = "Hydra", levelWord = "Hydra tier", typeWord = "HIGH BEAST TYPE", action = "Start a rally", kind = SiteKind.Boss, tab = 1, min = 1, max = RallyRules.Tiers },
        new FindKind { name = "Fenrir", type = "Fenrir", levelWord = "Fenrir tier", typeWord = "HIGH BEAST TYPE", action = "Start a rally", kind = SiteKind.Boss, tab = 1, min = 1, max = RallyRules.Tiers },
        new FindKind { name = "Jormungandr", type = "Jormungandr", levelWord = "Jormungandr tier", typeWord = "HIGH BEAST TYPE", action = "Start a rally", kind = SiteKind.Boss, tab = 1, min = 1, max = RallyRules.Tiers },
        new FindKind { name = "Orochi", type = "Orochi", levelWord = "Orochi tier", typeWord = "HIGH BEAST TYPE", action = "Start a rally", kind = SiteKind.Boss, tab = 1, min = 1, max = RallyRules.Tiers },
        new FindKind { name = "Vritra", type = "Vritra", levelWord = "Vritra tier", typeWord = "HIGH BEAST TYPE", action = "Start a rally", kind = SiteKind.Boss, tab = 1, min = 1, max = RallyRules.Tiers },
        new FindKind { name = "Coin Depot", levelWord = "Coin Depot level", typeWord = "RESOURCE TYPE", action = "Gather", kind = SiteKind.CoinPoint, tab = 2, min = 1, max = LocalWorldService.CoinLevels },
        new FindKind { name = "Food Point", levelWord = "Food Point level", typeWord = "RESOURCE TYPE", action = "Gather", kind = SiteKind.CoinPoint, resource = "food", tab = 2, min = 1, max = LocalWorldService.CoinLevels },
        new FindKind { name = "Wood Point", levelWord = "Wood Point level", typeWord = "RESOURCE TYPE", action = "Gather", kind = SiteKind.CoinPoint, resource = "wood", tab = 2, min = 1, max = LocalWorldService.CoinLevels },
        new FindKind { name = "Stone Point", levelWord = "Stone Point level", typeWord = "RESOURCE TYPE", action = "Gather", kind = SiteKind.CoinPoint, resource = "stone", tab = 2, min = 1, max = LocalWorldService.CoinLevels },
    };

    int findKind;
    readonly int[] findLevel = Enumerable.Repeat(1, FindKinds.Length).ToArray();
    readonly List<MapSite> findResults = new List<MapSite>();
    int findIndex;
    Transform findMarker;
    bool findWired;

    FindPanelView FindView => hud != null ? hud.findPanel : null;

    void ToggleFind()
    {
        var v = FindView;
        if (v == null) return;
        if (v.gameObject.activeSelf) { CloseFind(); return; }
        if (!findWired) WireFind(v);
        hud.HideCard(); hud.HideSquads(); hud.HideShop(); hud.HideBuilding();
        v.gameObject.SetActive(true);
        ClearFind();
    }

    void CloseFind()
    {
        if (FindView != null) FindView.gameObject.SetActive(false);
        ClearFind();
    }

    void WireFind(FindPanelView v)
    {
        findWired = true;
        for (int i = 0; i < v.tabs.Length; i++)
        {
            int tab = i;
            v.tabs[i].onClick.AddListener(() => { findKind = System.Array.FindIndex(FindKinds, k => k.tab == tab); ClearFind(); });
        }
        v.close.onClick.AddListener(CloseFind);
        v.minus.onClick.AddListener(() => StepLevel(-1));
        v.plus.onClick.AddListener(() => StepLevel(+1));
        v.find.onClick.AddListener(RunFind);
        v.prev.onClick.AddListener(() => ShowFound(findIndex - 1));
        v.next.onClick.AddListener(() => ShowFound(findIndex + 1));
        v.action.onClick.AddListener(() =>
        {
            if (findResults.Count == 0) return;
            var s = findResults[findIndex];
            CloseFind();
            if (s.kind == SiteKind.Boss) OpenBoss(s);
            else if (s.kind == SiteKind.CoinPoint) OpenCoinPoint(s);
            else OpenBeast(s);
        });
    }

    void StepLevel(int d)
    {
        var k = FindKinds[findKind];
        findLevel[findKind] = Mathf.Clamp(findLevel[findKind] + d, k.min, k.max);
        ClearFind();
    }

    /// <summary>Back to picking: no result shown, no ring on the map.</summary>
    void ClearFind()
    {
        findResults.Clear();
        findIndex = 0;
        if (findMarker != null) findMarker.gameObject.SetActive(false);
        FillFind();
    }

    void FillFind()
    {
        var v = FindView;
        if (v == null || !v.gameObject.activeSelf) return;
        var k = FindKinds[findKind];
        int level = findLevel[findKind] = Mathf.Clamp(findLevel[findKind], k.min, k.max);
        for (int i = 0; i < v.tabs.Length; i++)
        {
            bool on = i == k.tab;
            v.tabImages[i].sprite = on ? v.tabOn : v.tabOff;
            v.tabLabels[i].color = on ? v.tabOnText : v.tabOffText;
        }
        // the open tab's types (one each today; more can join a tab)
        foreach (Transform c in v.typeList) if (c != v.typeTemplate.transform) Destroy(c.gameObject);
        for (int i = 0; i < FindKinds.Length; i++)
        {
            if (FindKinds[i].tab != k.tab) continue;
            int kind = i;
            var row = Instantiate(v.typeTemplate, v.typeList, false);
            row.gameObject.SetActive(true);
            row.title.text = FindKinds[i].name;
            row.range.text = FindKinds[i].Range;
            if (!string.IsNullOrEmpty(FindKinds[i].type))
            {
                // the type's look: its hero stand-in's face
                string look = FindKinds[i].kind == SiteKind.Boss ? BeastTypes.BossOf(FindKinds[i].type).look : BeastTypes.BeastOf(FindKinds[i].type).look;
                var def = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(look) : null;
                if (def != null && HeroMenuArt.Face(def) != null) row.icon.sprite = HeroMenuArt.Face(def);
            }
            else if (v.typeIcons != null && v.typeIcons.Length > 2 && v.typeIcons[2] != null && string.IsNullOrEmpty(FindKinds[i].resource)) row.icon.sprite = v.typeIcons[2];
            else if (!string.IsNullOrEmpty(FindKinds[i].resource)) row.icon.sprite = PointSprite(new MapSite { kind = SiteKind.CoinPoint, look = FindKinds[i].resource });
            row.back.color = i == findKind ? new Color(1f, 0.86f, 0.5f) : Color.white;
            row.button.onClick.AddListener(() => { findKind = kind; ClearFind(); });
        }
        v.typeWord.text = k.typeWord;
        v.levelWord.text = k.levelWord;
        v.level.text = level.ToString();
        v.min.text = k.min.ToString();
        v.max.text = k.max.ToString();
        v.bar.SetInstant(k.max > k.min ? (level - k.min) / (float)(k.max - k.min) : 1f);
        int onMap = World.Service.State.sites.Count(s => k.Matches(s) && s.level == level);
        v.onMap.text = $"{onMap} on the map";
        bool found = findResults.Count > 0;
        v.searchGroup.SetActive(!found);
        v.resultGroup.SetActive(found);
        if (!found) return;
        var site = findResults[findIndex];
        var me = World.Service.Player;
        int tiles = Mathf.RoundToInt(Vector2.Distance(new Vector2(me.x, me.y), new Vector2(site.x, site.y)));
        v.result.text = $"{k.Tag(level)} · X {site.x} Y {site.y}\n{findIndex + 1} of {findResults.Count} · {tiles} tiles away";
        v.actionLabel.text = k.action;
    }

    /// <summary>All of that type and level that are on the map now (not beaten and waiting to come back), nearest first.</summary>
    void RunFind()
    {
        var k = FindKinds[findKind];
        int level = findLevel[findKind];
        long now = System.DateTime.UtcNow.Ticks;
        var me = World.Service.Player;
        findResults.Clear();
        findResults.AddRange(World.Service.State.sites
            .Where(s => k.Matches(s) && s.level == level && !s.Gone(now) && (s.kind != SiteKind.Boss || s.hp > 0))
            .OrderBy(s => (s.x - me.x) * (s.x - me.x) + (s.y - me.y) * (s.y - me.y)));
        if (findResults.Count == 0)
        {
            hud.Toast($"Every {k.Tag(level)} is beaten for now. They come back soon.");
            return;
        }
        ShowFound(0);
    }

    void ShowFound(int index)
    {
        if (findResults.Count == 0) return;
        findIndex = ((index % findResults.Count) + findResults.Count) % findResults.Count;
        var s = findResults[findIndex];
        var at = World.TileToWorld(s.x, s.y);
        // the panel covers the bottom of the screen: put the find in the upper part
        var cam = Camera.main;
        float lift = cam != null && cam.orthographic ? cam.orthographicSize * 0.35f : 0f;
        mapCamera.LookAt(at - new Vector3(0f, lift, 0f));
        MarkFound(at);
        FillFind();
    }

    void MarkFound(Vector3 at)
    {
        if (findMarker == null)
        {
            var go = new GameObject("FindMarker");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = RingSprite();
            sr.color = new Color(1f, 0.83f, 0.3f);
            sr.sortingOrder = 5000;   // over the map's pieces
            go.AddComponent<FindMarkerPulse>();
            findMarker = go.transform;
        }
        findMarker.gameObject.SetActive(true);
        findMarker.position = new Vector3(at.x, at.y, -0.5f);
    }

    static Sprite ringSprite;
    static Sprite RingSprite()
    {
        if (ringSprite != null) return ringSprite;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 54f) / 7f);   // a soft ring
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return ringSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / 3.2f);   // ~3.2 world units across
    }
}

/// <summary>The Find ring: grows and fades, over and over, so the eye lands on it.</summary>
public class FindMarkerPulse : MonoBehaviour
{
    SpriteRenderer sr;
    void Awake() => sr = GetComponent<SpriteRenderer>();
    void Update()
    {
        float t = Time.unscaledTime * 1.4f % 1f;
        transform.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.5f, t);
        var c = sr.color;
        c.a = 1f - t;
        sr.color = c;
    }
}
