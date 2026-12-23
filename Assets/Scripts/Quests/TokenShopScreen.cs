using System;
using UnityEngine;

/// <summary>The token shop (event 24), opened from the token pill on the Live tab. The server keeps the tokens, the stock and
/// the list; a purchase is asked for and its answer shown.</summary>
public class TokenShopScreen
{
    readonly TokenShopView v;
    WorldServer.TokenShopState s;
    bool busy;
    float asked;

    /// <summary>To the shop for laurels (Kingdom Knockout), which is open all the time.</summary>
    public Action OpenLaurels;
    public bool IsOpen => v.gameObject.activeSelf;

    public TokenShopScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.tokenShop, canvasRoot, false);
        v.name = "TokenShop";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        v.laurels.onClick.AddListener(() => OpenLaurels?.Invoke());
        for (int i = 0; i < v.items.Length; i++)
        {
            int n = i;
            v.items[i].buy.onClick.AddListener(() => Buy(n));
        }
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Fill();
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        v.gameObject.SetActive(false);
    }

    async void Load()
    {
        if (busy) return;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            var (reply, error) = await WorldServer.TokenShopAsync();
            if (v == null || !IsOpen) return;
            if (reply?.state != null) s = reply.state;
            else if (s == null) v.message.text = error;
            else v.callout.Say(error, (RectTransform)v.timer.transform);
            Fill();
        }
        finally { busy = false; }
    }

    async void Buy(int i)
    {
        if (busy || s == null || i >= s.items.Length) return;
        var item = s.items[i];
        var at = (RectTransform)v.items[i].buy.transform;
        if (item.left <= 0) { v.callout.Say("Sold out until Monday", at); return; }
        if (s.tokens < item.price) { v.callout.Say($"You need {item.price - s.tokens:N0} more tokens. Events give them.", at); return; }
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.BuyWithTokensAsync(item.id);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, at); return; }
            s = reply.state;
            Fill();
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), item.name);
            LiveEvents.TakeRewards();
        }
        finally { busy = false; }
    }

    void Tick()
    {
        if (s == null) return;
        var end = new DateTime(WorldMarchMapper.Ticks(s.weekEndsUtc), DateTimeKind.Utc);
        v.timer.text = "New items in " + LiveEvents.Left(end);
        bool last = (end - LiveEvents.Now).TotalDays < 1 && s.tokens > 0;   // Sunday, server time
        if (v.warningRoot.activeSelf != last)
        {
            v.warningRoot.SetActive(last);
            v.grid.offsetMax = new Vector2(v.grid.offsetMax.x, last ? -120f : -24f);   // the items move down under the warning
        }
        if (last) v.warning.text = $"Last day: tokens you don't spend turn into coins. Your {s.tokens:N0} tokens would become {(long)s.tokens * s.coinsPerToken:N0} coins.";
        if (end <= LiveEvents.Now && Time.unscaledTime - asked > 2f) Load();
    }

    void Fill()
    {
        v.message.gameObject.SetActive(s == null);
        v.tokens.text = (s != null ? s.tokens : LiveEvents.Tokens).ToString("N0");
        if (s != null) LiveEvents.SetTokens(s.tokens);
        for (int i = 0; i < v.items.Length; i++)
        {
            var c = v.items[i];
            var it = s != null && i < s.items.Length ? s.items[i] : null;
            c.root.SetActive(it != null);
            if (it == null) continue;
            bool sold = it.left <= 0, chest = it.icon == "chest";
            c.title.text = it.name;
            c.stock.text = $"{it.left} of {it.stock} left";
            c.price.text = sold ? "Sold out" : it.price.ToString("N0");
            c.token.SetActive(!sold);
            c.price.rectTransform.offsetMin = new Vector2(sold ? 12f : 70f, c.price.rectTransform.offsetMin.y);
            c.buyImage.sprite = sold || s.tokens < it.price ? v.buyOff : v.buyOn;
            c.group.alpha = sold ? 0.65f : 1f;
            c.chest.SetActive(chest);
            if (c.tile == null) c.tile = MakeTile(c.slot);
            bool tile = !chest && it.rewards != null && it.rewards.Length > 0;
            c.tile.gameObject.SetActive(tile);
            if (tile) c.tile.Show(it.rewards[0].Item());
        }
        Tick();
    }

    RewardTileView MakeTile(RectTransform slot)
    {
        var t = UnityEngine.Object.Instantiate(v.tilePrefab, slot, false);
        var rt = (RectTransform)t.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = Vector2.zero;
        rt.localScale = Vector3.one * (slot.rect.height / t.background.rectTransform.rect.height);
        if (t.label != null) t.label.gameObject.SetActive(false);
        return t;
    }
}
