using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cards for the gacha and the backpack: a hero / skill / shard / token tile with a picture, a name and a corner tag.
/// Skills have no icons yet, so a skill shows a gem in its type's color with the skill's initial.
/// </summary>
public static class GachaCards
{
    public static readonly Color CardBg = new Color(0.16f, 0.42f, 0.46f, 1f);
    public static readonly Color HeroCardBg = new Color(0.86f, 0.56f, 0.16f, 1f);
    public static readonly Color SkillCardBg = new Color(0.16f, 0.5f, 0.78f, 1f);
    public static readonly Color HeroGlow = new Color(1f, 0.8f, 0.3f);
    public static readonly Color ShardTint = new Color(0.72f, 0.9f, 1f);
    public static readonly Color NewColor = new Color(0.55f, 1f, 0.6f);

    static Sprite gem, shard, token;

    public class Card
    {
        public RectTransform root;
        public Image bg, picture;
        public TMP_Text name, tag, badge;
    }

    /// <summary>A plain card (the RewardCard prefab): background, picture, name at the bottom, a tag top-right, a badge top-left.</summary>
    public static Card Make(UiKit ui, RectTransform parent, Color bg)
    {
        var v = Object.Instantiate(UiScreens.Instance.rewardCard, parent, false);
        v.name = "Card";
        v.background.color = bg;
        v.shardMark.SetActive(false);
        return new Card { root = (RectTransform)v.transform, bg = v.background, picture = v.picture, name = v.cardName, tag = v.cornerTag, badge = v.badge };
    }

    public static void ShowHero(Card c, HeroDefinition h, bool asShard, string fallbackId = null)
    {
        if (c == null) return;
        if (h == null)
        {
            ShowMissingUnit(c, asShard, string.IsNullOrEmpty(fallbackId) ? "Hero" : fallbackId);
            return;
        }
        if (c.picture != null)
        {
            c.picture.sprite = HeroMenuArt.Portrait(h);
            c.picture.color = asShard ? ShardTint : Color.white;
            c.picture.preserveAspect = true;
        }
        AddShardMark(c, asShard);
        if (c.name != null) c.name.text = h.displayName;
    }

    public static void ShowSkill(Card c, SkillDefinition s, bool asShard, string fallbackId = null)
    {
        if (c == null) return;
        if (s == null)
        {
            ShowMissingUnit(c, asShard, string.IsNullOrEmpty(fallbackId) ? "Skill" : fallbackId);
            return;
        }
        if (c.picture == null) { if (c.name != null) c.name.text = s.DisplayName; return; }
        // skill art is square and fills the picture area edge to edge (the area is near-square, so it barely stretches)
        if (s.icon != null) { c.picture.sprite = s.icon; c.picture.color = asShard ? ShardTint : Color.white; c.picture.preserveAspect = false; }
        else
        {
            c.picture.sprite = Gem();
            c.picture.preserveAspect = true;
            var col = FightTestController.TypeColor(s.type);
            c.picture.color = asShard ? Color.Lerp(col, ShardTint, 0.45f) : col;
            // the skill's initial on the gem
            var initial = c.picture.transform.Find("Initial")?.GetComponent<TMP_Text>();
            if (initial == null)
            {
                var ui = new UiKit(UiTheme.Instance);
                initial = ui.Text((RectTransform)c.picture.transform, "", 44, Color.white, TextAlignmentOptions.Center, true);
                initial.name = "Initial";
                UiKit.Stretch(initial.rectTransform);
                initial.outlineWidth = 0.2f;
                initial.outlineColor = new Color(0.1f, 0.05f, 0.2f);
            }
            initial.text = string.IsNullOrEmpty(s.DisplayName) ? "?" : s.DisplayName.Substring(0, 1);
        }
        AddShardMark(c, asShard);
        if (c.name != null) c.name.text = s.DisplayName;
    }

    public static void ShowCoins(Card c)
    {
        c.picture.sprite = UiTheme.Instance.coinIcon != null ? UiTheme.Instance.coinIcon : HudIcons.Coin;
        c.picture.color = Color.white;
        c.name.text = "Coins";
    }

    static void ShowMissingUnit(Card c, bool asShard, string label)
    {
        if (c == null) return;
        if (c.picture != null)
        {
            c.picture.sprite = Gem();
            c.picture.preserveAspect = true;
            c.picture.color = asShard ? Color.Lerp(new Color(0.45f, 0.5f, 0.65f), ShardTint, 0.45f) : new Color(0.45f, 0.5f, 0.65f);
        }
        AddShardMark(c, asShard);
        if (c.name != null) c.name.text = label;
    }

    /// <summary>Shard rewards get a small crystal in the corner so they don't read as a whole hero / skill.</summary>
    static void AddShardMark(Card c, bool on)
    {
        var view = c.root.GetComponent<RewardCardView>();
        if (view != null) { view.shardMark.SetActive(on); return; }
        var mark = c.root.Find("ShardMark");
        if (!on) { if (mark != null) mark.gameObject.SetActive(false); return; }
        if (mark == null)
        {
            var rt = UiKit.Make("ShardMark", c.root);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(8f, 40f);
            rt.sizeDelta = new Vector2(34f, 34f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Shard();
            img.raycastTarget = false;
            mark = rt;
        }
        mark.gameObject.SetActive(true);
    }

    public static Sprite TokenSprite => Token();
    public static Sprite GemSprite => Gem();
    public static Sprite ShardSprite => Shard();

    // ================================================================ generated icons

    static Sprite Gem() => gem != null ? gem : gem = Draw("Gem", 128, (x, y) =>
    {
        // a faceted diamond: bright top-left facets, darker lower ones
        float d = Mathf.Abs(x) + Mathf.Abs(y) * 0.85f;
        if (d > 0.92f) return Color.clear;
        float edge = Mathf.Clamp01((0.92f - d) / 0.06f);
        float light = y > 0 ? (x < 0 ? 1f : 0.85f) : (x < 0 ? 0.7f : 0.55f);
        if (Mathf.Abs(y) < 0.03f || Mathf.Abs(x) < 0.02f) light *= 0.8f;
        return new Color(light, light, light, edge);
    });

    static Sprite Shard() => shard != null ? shard : shard = Draw("ShardMark", 64, (x, y) =>
    {
        // a slanted crystal splinter
        float u = x * 0.8f + y * 0.6f, v = -x * 0.6f + y * 0.8f;
        float half = 0.32f * (1f - Mathf.Abs(v) / 0.9f);
        if (Mathf.Abs(v) > 0.9f || Mathf.Abs(u) > half) return Color.clear;
        float light = u < 0 ? 1f : 0.7f;
        return new Color(0.75f * light, 0.65f * light, 1f * light, 1f);
    });

    static Sprite Token() => token != null ? token : token = Draw("GachaToken", 128, (x, y) =>
    {
        // a gold coin with a raised rim and a star in the middle
        float r = Mathf.Sqrt(x * x + y * y);
        if (r > 0.95f) return Color.clear;
        var gold = new Color(1f, 0.8f, 0.25f);
        var dark = new Color(0.75f, 0.48f, 0.08f);
        var c = r > 0.8f ? Color.Lerp(gold, dark, (r - 0.8f) / 0.15f) : Color.Lerp(gold, new Color(1f, 0.92f, 0.55f), Mathf.Clamp01(y * 0.6f + 0.3f));
        if (r > 0.74f && r < 0.8f) c = dark;
        float a = Mathf.Atan2(y, x);
        float star = 0.42f + 0.2f * Mathf.Cos(5f * (a - Mathf.PI / 2f));
        if (r < star * 0.95f) c = Color.Lerp(new Color(1f, 0.98f, 0.8f), gold, r / 0.5f);
        c.a = Mathf.Clamp01((0.95f - r) / 0.03f);
        return c;
    });

    static Sprite Draw(string name, int size, System.Func<float, float, Color> f)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = f((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
