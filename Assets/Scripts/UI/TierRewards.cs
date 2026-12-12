using System.Collections.Generic;
using UnityEngine;

/// <summary>Opens the rewards-by-rank panel (TierRewardsView) on a canvas.</summary>
public static class TierRewards
{
    public const int Common = 0, Rare = 1, Epic = 2, Divine = 3;

    public class Tier
    {
        public string rank;            // "#1", "#2 – 3"
        public int chest;              // Common..Divine
        public bool dim;               // the lowest tier: a paler, smaller chest
        public List<RewardItem> items;
    }

    static TierRewardsView view;

    /// <param name="mine">Index of the player's tier (highlighted), or -1.</param>
    public static void Show(Transform canvasRoot, string title, string note, string footer, IList<Tier> tiers, int mine, string youLabel)
    {
        if (view == null) view = Object.Instantiate(UiScreens.Instance.tierRewards, canvasRoot, false);
        view.Show(title, note, footer, tiers, mine, youLabel);
    }
}
