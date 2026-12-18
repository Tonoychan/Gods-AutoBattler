using UnityEngine;

/// <summary>The Yagna Altar screen (YagnaView prefab). The rules are in <see cref="YagnaBlessings"/>.</summary>
public class YagnaScreen
{
    readonly YagnaView v;
    float nextRefresh;

    public bool IsOpen => v.gameObject.activeSelf;
    /// <summary>A blessing's picture, as on its card.</summary>
    public Sprite Icon(YagnaBlessings.Kind k) => v.cards[(int)k].icon.sprite;

    public YagnaScreen(RectTransform canvasRoot)
    {
        v = Object.Instantiate(UiScreens.Instance.yagna, canvasRoot, false);
        v.name = "YagnaScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        for (int i = 0; i < v.cards.Length; i++) { int k = i; v.cards[i].offer.onClick.AddListener(() => Offer(k)); }
        PlayerInventory.Changed += OnChanged;
        YagnaBlessings.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    public void Dispose()
    {
        PlayerInventory.Changed -= OnChanged;
        YagnaBlessings.Changed -= OnChanged;
    }

    void OnChanged() { if (v != null && IsOpen) Refresh(); }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Refresh();
    }

    public void Close()
    {
        v.callout.Hide();
        v.gameObject.SetActive(false);
    }

    public void Tick()
    {
        if (!IsOpen || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.5f;
        Refresh();
    }

    void Refresh()
    {
        var inv = PlayerInventory.Current;
        v.food.text = inv.food.ToString("N0");
        v.wood.text = inv.wood.ToString("N0");
        v.stone.text = inv.stone.ToString("N0");
        int level = YagnaBlessings.Level;
        v.levelPill.text = $"Level {Buildings.Roman(level)}";
        var art = TownBuildingArt.Instance?.For(Buildings.YagnaAltar, level);
        if (art != null && art.sprite != null) v.picture.sprite = art.sprite;
        v.picture.enabled = v.picture.sprite != null;
        var rows = Buildings.Benefits(Buildings.YagnaAltar, level);
        v.length.text = rows[0].value;
        v.strength.text = rows[1].value;
        if (level >= Buildings.MaxLevel) v.next.text = "Max level";
        else
        {
            var n = Buildings.Benefits(Buildings.YagnaAltar, level + 1);
            v.next.text = $"Level {Buildings.Roman(level + 1)}: {n[0].value}, strength {n[1].value}";
        }

        var cost = YagnaBlessings.Cost(level);
        int[] amounts = { cost.food, cost.wood, cost.stone };
        var y = YagnaBlessings.Current;
        bool burning = y.Burning != null;
        for (int i = 0; i < v.cards.Length; i++)
        {
            var c = v.cards[i];
            var k = YagnaBlessings.All[i];
            var a = y.Of(k);
            bool on = a != null;
            c.edge.color = on ? v.activeEdge : v.edgeColor;
            c.background.color = on ? v.activeColor : v.cardColor;
            c.rim.color = on ? v.activeRim : v.rimColor;
            c.disc.color = on ? v.activeDisc : v.discColor;
            c.big.text = YagnaBlessings.Big(k, on ? a.effect : YagnaBlessings.Effect(k, level));
            c.offerGroup.SetActive(!on);
            c.offer.image.sprite = burning ? v.disabledSprite : v.goldSprite;   // one at a time; a tap still says why
            c.activeGroup.SetActive(on);
            if (on)
            {
                c.left.text = Buildings.Duration(y.SecondsLeft(k));
                c.bar.Value = Mathf.Max(0.04f, y.Left01(k));
            }
            else
                for (int r = 0; r < 3; r++)
                {
                    c.costs[r].text = amounts[r].ToString("N0");
                    c.costs[r].color = inv.Amount(KuberaMarket.Resources[r]) >= amounts[r] ? v.inkColor : v.badInk;
                }
        }
    }

    void Offer(int i)
    {
        var err = YagnaBlessings.Current.Offer(YagnaBlessings.All[i]);
        if (err != null) v.callout.Say(err, (RectTransform)v.cards[i].offer.transform);
        Refresh();
    }
}
