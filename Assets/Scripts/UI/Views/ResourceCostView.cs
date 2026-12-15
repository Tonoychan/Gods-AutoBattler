using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A cost of Food, Wood and Stone inside an Upgrade / Research button: up to three chips (icon + short amount), the
/// ones the player is short of in red. Built by HyperCasualKit.ResourceCostChips.
/// </summary>
public class ResourceCostView : MonoBehaviour
{
    [Tooltip("Food, Wood, Stone.")] public GameObject[] chips;
    public TMP_Text[] amounts;

    static readonly Color Short = new Color(1f, 0.62f, 0.55f);

    public void Show(ResourceCost cost)
    {
        var inv = PlayerInventory.Current;
        int[] need = { cost.food, cost.wood, cost.stone };
        int[] have = { inv.food, inv.wood, inv.stone };
        for (int i = 0; i < chips.Length; i++)
        {
            chips[i].SetActive(need[i] > 0);
            amounts[i].text = Compact(need[i]);
            amounts[i].color = have[i] >= need[i] ? Color.white : Short;
        }
    }

    /// <summary>1,200 -> 1.2K, 352,820 -> 353K, 1,250,000 -> 1.25M (three chips fit in a button).</summary>
    public static string Compact(int v) =>
        v >= 1_000_000 ? (v / 1_000_000f).ToString(v >= 10_000_000 ? "0.#" : "0.##") + "M"
        : v >= 10_000 ? Mathf.RoundToInt(v / 1000f) + "K"
        : v >= 1000 ? (v / 1000f).ToString("0.#") + "K"
        : v.ToString();
}
