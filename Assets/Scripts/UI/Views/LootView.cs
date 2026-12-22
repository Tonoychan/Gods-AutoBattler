using System;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>What a raid took, as icon + short number chips: a report's "-12,369 coins, -50,000 Food, ...".</summary>
public class LootView : MonoBehaviour
{
    public GameObject[] chips;
    public Image[] icons;
    public TMP_Text[] amounts;

    static readonly Regex Part = new Regex(@"^([+-])(\D*\d[\d\D]*) (coins|Food|Wood|Stone)$");

    /// <summary>Shows the chips when the text lists at least that many resources; hides itself for anything else ("+5", "Won").</summary>
    public bool Show(string delta, Color color, int atLeast = 2)
    {
        var parts = (delta ?? "").Split(new[] { ", " }, StringSplitOptions.None).Select(p => Part.Match(p)).ToArray();
        bool on = parts.Length >= atLeast && parts.Length <= chips.Length && parts.All(m => m.Success);
        gameObject.SetActive(on);
        if (!on) return false;
        var theme = UiTheme.Instance;
        for (int i = 0; i < chips.Length; i++)
        {
            chips[i].SetActive(i < parts.Length);
            if (i >= parts.Length) continue;
            var g = parts[i].Groups;
            int.TryParse(new string(g[2].Value.Where(char.IsDigit).ToArray()), out int n);
            icons[i].sprite = g[3].Value == "coins" ? theme.coinIcon : theme.ResourceIcon((SaveSync.Currency)Enum.Parse(typeof(SaveSync.Currency), g[3].Value));
            amounts[i].text = g[1].Value + RewardItem.Short(n);
            amounts[i].color = color;
        }
        return true;
    }
}
