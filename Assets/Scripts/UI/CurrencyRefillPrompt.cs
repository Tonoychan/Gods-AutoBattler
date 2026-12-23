using System;
using UnityEngine;

/// <summary>
/// "Not enough coins?" parchment popup: spend gems to top up soft currency. More kinds later.
/// </summary>
public static class CurrencyRefillPrompt
{
    public enum Kind { Coins }

    static CurrencyRefillView view;

    public static bool IsOpen => view != null && view.gameObject.activeSelf;

    public static void Open(RectTransform canvas, Kind kind, int amountNeeded, Action onFilled = null)
    {
        if (canvas == null) return;
        var reg = UiScreens.Instance;
        if (reg == null || reg.currencyRefill == null)
        {
            Debug.LogWarning("CurrencyRefill prefab missing from UiScreens — run Tools > UI > Parchment > Rebuild Currency Refill.");
            return;
        }
        if (view == null)
        {
            view = UnityEngine.Object.Instantiate(reg.currencyRefill, canvas, false);
            view.name = "CurrencyRefill";
            UiKit.Stretch((RectTransform)view.transform);
            view.cancel.onClick.AddListener(Close);
            view.close.onClick.AddListener(Close);
            view.confirm.onClick.AddListener(Confirm);
            view.gameObject.SetActive(false);
        }
        view.transform.SetAsLastSibling();
        pendingKind = kind;
        pendingNeed = amountNeeded;
        pendingDone = onFilled;
        Refresh();
        view.gameObject.SetActive(true);
    }

    static Kind pendingKind;
    static int pendingNeed;
    static Action pendingDone;

    static void Close()
    {
        if (view != null) view.gameObject.SetActive(false);
        pendingDone = null;
    }

    static void Confirm()
    {
        bool ok = pendingKind switch
        {
            Kind.Coins => Gems.TryRefillCoins(pendingNeed),
            _ => false,
        };
        if (!ok)
        {
            if (view != null) view.callout.Say("Not enough gems", (RectTransform)view.confirm.transform);
            return;
        }
        var done = pendingDone;
        Close();
        done?.Invoke();
    }

    static void Refresh()
    {
        if (view == null) return;
        var inv = PlayerInventory.Current;
        view.gemBalance.text = RewardItem.Short(inv.gems);
        if (view.gemIcon != null && UiTheme.Instance != null && UiTheme.Instance.gemIcon != null)
            view.gemIcon.sprite = UiTheme.Instance.gemIcon;

        switch (pendingKind)
        {
            case Kind.Coins:
            {
                int shortfall = Mathf.Max(0, pendingNeed - inv.coins);
                int gemCost = Gems.GemsForCoinShortfall(shortfall);
                int gain = Gems.CoinsForShortfall(shortfall);
                view.title.text = "Need more coins?";
                view.body.text = $"You need <b>{RewardItem.Short(pendingNeed)}</b> coins and have <b>{RewardItem.Short(inv.coins)}</b>.\n" +
                                 $"Spend <b>{gemCost}</b> gem{(gemCost == 1 ? "" : "s")} to receive <b>{RewardItem.Short(gain)}</b> coins.";
                view.confirmLabel.text = $"Get {RewardItem.Short(gain)} coins · {gemCost} gems";
                bool afford = inv.gems >= gemCost;
                view.confirm.interactable = afford;
                view.shortfall.text = afford ? "" : $"Need {gemCost - inv.gems} more gems";
                break;
            }
        }
    }
}