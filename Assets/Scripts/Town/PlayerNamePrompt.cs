using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The name window (saved as "player.name", shown in the Town HUD and Profile).
///   First launch: "Welcome, traveller", free, can't be skipped (no X, no Cancel).
///   Change Name (from the Profile): costs <see cref="RenameCost"/> coins, Cancel / X back out without paying.
/// 2-16 characters; letters, digits, spaces, '-' and '_'. While it is open the Town ignores its key shortcuts.
/// Layout: the NamePrompt prefab (built by HyperCasualKit.MakeNamePrompt); this fills it in. Problems (too short,
/// not enough coins) show in the speech bubble over the name field.
/// </summary>
public class PlayerNamePrompt
{
    public const string Key = "player.name";
    public const int MinLength = 2, MaxLength = 16;
    /// <summary>Coins a name change costs; the first name is free.</summary>
    public const int RenameCost = 500;

    public static bool HasName => !string.IsNullOrWhiteSpace(PlayerPrefs.GetString(Key, ""));

    readonly NamePromptView v;
    readonly Action<string> done;
    int cost;

    public bool IsOpen => v != null && v.gameObject.activeSelf;

    public PlayerNamePrompt(UiKit ui, RectTransform canvasRoot, Action<string> onDone)
    {
        done = onDone;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.namePrompt, canvasRoot, false);
        v.name = "PlayerNamePrompt";
        UiKit.Stretch((RectTransform)v.transform);
        v.close.onClick.AddListener(Close);
        v.cancel.onClick.AddListener(Close);
        v.ok.onClick.AddListener(Confirm);
        v.field.characterLimit = MaxLength;
        v.field.onValidateInput = (s, i, c) => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' ? c : '\0';
        v.field.onSubmit.AddListener(_ => Confirm());
        v.field.onValueChanged.AddListener(_ => v.callout.Hide());
        v.gameObject.SetActive(false);
        backdrop = v.GetComponent<Image>();
        dimColor = backdrop.color;
    }

    readonly Image backdrop;
    readonly Color dimColor;

    void Close() => v.gameObject.SetActive(false);

    /// <summary>First launch: pick a name, free, can't be skipped.</summary>
    public void Open() => Show("Welcome, traveller", "What should the gods call you?", "", 0);

    /// <summary>Change the name for <see cref="RenameCost"/> coins (free if no name was ever set).</summary>
    public void OpenRename(string current)
    {
        int c = HasName ? RenameCost : 0;
        Show(c > 0 ? "Change name" : "Choose your name",
             c > 0 ? $"A new name costs {RewardItem.Short(c)} coins · you have {RewardItem.Short(PlayerInventory.Current.coins)}" : "What should the gods call you?",
             current, c);
    }

    void Show(string title, string sub, string current, int price)
    {
        cost = price;
        v.title.text = title;
        v.sub.text = sub;
        bool rename = HasName;
        v.okLabel.text = price > 0 ? "Change name" : "Begin";
        v.okCostRow.SetActive(price > 0);
        if (price > 0) v.okCost.text = RewardItem.Short(price);
        v.close.gameObject.SetActive(rename);
        v.cancel.gameObject.SetActive(rename);
        var okRt = (RectTransform)v.ok.transform;
        okRt.anchoredPosition = new Vector2(rename ? 180f : 0f, okRt.anchoredPosition.y);
        v.callout.Hide();
        backdrop.color = rename ? dimColor : Color.black;   // first launch: nothing of the Town shows behind the name window
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        v.field.text = current ?? "";
        v.field.Select();
        v.field.ActivateInputField();
    }

    void Say(string msg)
    {
        v.callout.Say(msg, (RectTransform)v.field.transform);
        v.field.ActivateInputField();
    }

    void Confirm()
    {
        var name = (v.field.text ?? "").Trim();
        while (name.Contains("  ")) name = name.Replace("  ", " ");
        if (name.Length < MinLength) { Say($"At least {MinLength} characters"); return; }
        if (HasName && name == PlayerPrefs.GetString(Key, "")) { Close(); return; }   // unchanged: no charge
        if (cost > 0 && !Gems.EnsureCoins(cost, (RectTransform)v.transform, Confirm)) return;
        if (cost > 0 && !PlayerInventory.Current.SpendCoins(cost)) { Say($"Not enough coins: a new name costs {RewardItem.Short(cost)}"); return; }
        PlayerPrefs.SetString(Key, name);
        PlayerPrefs.Save();
        SaveSync.ProfileChanged();   // name, avatar, lineups and tutorial steps live on the server too
        Close();
        done?.Invoke(name);
    }
}
