using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shows the "Rewards Obtained" popup over a screen: RewardsPopup.Show(canvasRoot, items). Use it wherever the
/// player is handed something (chests, gifts, quest claims). The rewards must already be given.
/// </summary>
public static class RewardsPopup
{
    public static RewardsPopupView Show(Transform canvasRoot, IList<RewardItem> items, string title = null, Action closed = null)
    {
        if (items != null && items.Count > 0)   // every reward the player is shown (Docs/Analytics.md)
            Tracking.Event("reward_received", ("source", title ?? ""), ("items", string.Join(",", System.Linq.Enumerable.Take(System.Linq.Enumerable.Select(items, i => i.ToString()), 5))));
        var prefab = UiScreens.Instance != null ? UiScreens.Instance.rewardsPopup : null;
        if (prefab == null || canvasRoot == null || items == null || items.Count == 0) { closed?.Invoke(); return null; }
        var v = UnityEngine.Object.Instantiate(prefab, canvasRoot, false);
        v.name = "RewardsPopup";
        UiKit.Stretch((RectTransform)v.transform);
        v.Show(items, title, closed);
        return v;
    }

    public static RewardsPopupView Show(Transform canvasRoot, RewardItem item, string title = null, Action closed = null) =>
        Show(canvasRoot, new[] { item }, title, closed);
}
