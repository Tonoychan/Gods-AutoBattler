using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// First-launch window that asks for the player's name (saved as "player.name", shown in the Town HUD).
/// 2-16 characters; letters, digits, spaces, '-' and '_'. While it is open the Town ignores its key shortcuts.
/// </summary>
public class PlayerNamePrompt
{
    public const string Key = "player.name";
    public const int MinLength = 2, MaxLength = 16;
    /// <summary>Coins a name change costs; the first name is free.</summary>
    public const int RenameCost = 500;

    public static bool HasName => !string.IsNullOrWhiteSpace(PlayerPrefs.GetString(Key, ""));

    readonly GameObject overlay;
    readonly TMP_InputField field;
    readonly TMP_Text error, titleText, subText, okLabel;
    readonly GameObject cancelBtn;
    readonly RectTransform okRect;
    int cost;
    readonly Action<string> done;

    public bool IsOpen => overlay != null && overlay.activeSelf;

    public PlayerNamePrompt(UiKit ui, RectTransform canvasRoot, Action<string> onDone)
    {
        done = onDone;
        var root = UiKit.Make("PlayerNamePrompt", canvasRoot);
        UiKit.Stretch(root, 0, 0, 0, 0);
        overlay = root.gameObject;
        UiKit.Img(root, null, new Color(0.02f, 0.01f, 0.06f, 0.78f)).raycastTarget = true;

        var win = UiKit.Make("Window", root);
        win.anchorMin = win.anchorMax = win.pivot = new Vector2(0.5f, 0.5f);
        win.sizeDelta = new Vector2(760f, 430f);
        UiKit.Img(win, ui.Panel, Color.white);

        var title = titleText = ui.Text(win, "WELCOME, TRAVELLER", 40, new Color(1f, 0.84f, 0.5f), TextAlignmentOptions.Center, true);
        Place(title.rectTransform, new Vector2(0f, -40f), new Vector2(680f, 54f));
        var sub = subText = ui.Text(win, "What should the gods call you?", 24, new Color(0.85f, 0.8f, 0.95f), TextAlignmentOptions.Center);
        Place(sub.rectTransform, new Vector2(0f, -100f), new Vector2(680f, 34f));

        // the text field
        var box = UiKit.Make("NameField", win);
        Place(box, new Vector2(0f, -160f), new Vector2(560f, 76f));
        var bg = UiKit.Img(box, ui.Panel, new Color(0.12f, 0.08f, 0.22f, 1f));
        var area = UiKit.Make("TextArea", box);
        UiKit.Stretch(area, 22, 8, 22, 8);
        area.gameObject.AddComponent<RectMask2D>();
        var placeholder = ui.Text(area, "Enter your name", 30, new Color(1f, 1f, 1f, 0.35f), TextAlignmentOptions.Left);
        UiKit.Stretch(placeholder.rectTransform, 0, 0, 0, 0);
        placeholder.fontStyle = FontStyles.Italic;
        var text = ui.Text(area, "", 30, Color.white, TextAlignmentOptions.Left, true);
        UiKit.Stretch(text.rectTransform, 0, 0, 0, 0);
        field = box.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic = bg;
        field.textViewport = area;
        field.textComponent = text;
        field.placeholder = placeholder;
        field.characterLimit = MaxLength;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.caretColor = new Color(1f, 0.84f, 0.5f);
        field.customCaretColor = true;
        field.caretWidth = 3;
        field.selectionColor = new Color(0.66f, 0.48f, 1f, 0.5f);
        field.onValidateInput = (s, i, c) => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' ? c : '\0';
        field.onSubmit.AddListener(_ => Confirm());
        field.onValueChanged.AddListener(_ => error.text = "");

        error = ui.Text(win, "", 20, new Color(1f, 0.55f, 0.55f), TextAlignmentOptions.Center);
        Place(error.rectTransform, new Vector2(0f, -248f), new Vector2(680f, 28f));

        var ok = ui.Btn(win, "BEGIN", ui.Orange, Confirm, 72, 30);
        var okRt = (RectTransform)ok.transform;
        okRt.anchorMin = okRt.anchorMax = new Vector2(0.5f, 0f);
        okRt.pivot = new Vector2(0.5f, 0f);
        okRt.anchoredPosition = new Vector2(0f, 36f);
        okRt.sizeDelta = new Vector2(300f, 76f);
        var le = ok.GetComponent<LayoutElement>();
        if (le != null) le.ignoreLayout = true;
        okLabel = ok.GetComponentInChildren<TMP_Text>();

        // only when renaming: back out without paying
        var cancel = ui.Btn(win, "CANCEL", ui.Violet, () => overlay.SetActive(false), 72, 26);
        var cRt = (RectTransform)cancel.transform;
        cRt.anchorMin = cRt.anchorMax = new Vector2(0.5f, 0f);
        cRt.pivot = new Vector2(0.5f, 0f);
        cRt.anchoredPosition = new Vector2(-170f, 36f);
        cRt.sizeDelta = new Vector2(300f, 76f);
        var cle = cancel.GetComponent<LayoutElement>();
        if (cle != null) cle.ignoreLayout = true;
        cancelBtn = cancel.gameObject;
        okRect = okRt;

        overlay.SetActive(false);
    }

    static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    /// <summary>First launch: pick a name, free, can't be skipped.</summary>
    public void Open() => Show("WELCOME, TRAVELLER", "What should the gods call you?", "", 0);

    /// <summary>Change the name for <see cref="RenameCost"/> coins (free if no name was ever set).</summary>
    public void OpenRename(string current)
    {
        int c = HasName ? RenameCost : 0;
        Show("CHANGE NAME", c > 0 ? $"A new name costs {c:N0} coins  ·  you have {PlayerInventory.Current.coins:N0}" : "Choose your name", current, c);
    }

    void Show(string title, string sub, string current, int price)
    {
        cost = price;
        titleText.text = title;
        subText.text = sub;
        okLabel.text = price > 0 ? $"CHANGE  ·  {price:N0}" : "BEGIN";
        bool rename = HasName;
        cancelBtn.SetActive(rename);
        okRect.anchoredPosition = new Vector2(rename ? 170f : 0f, 36f);
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        field.text = current ?? "";
        error.text = "";
        field.Select();
        field.ActivateInputField();
    }

    void Confirm()
    {
        var name = (field.text ?? "").Trim();
        while (name.Contains("  ")) name = name.Replace("  ", " ");
        if (name.Length < MinLength) { error.text = $"At least {MinLength} characters"; field.ActivateInputField(); return; }
        if (HasName && name == PlayerPrefs.GetString(Key, "")) { overlay.SetActive(false); return; }   // unchanged: no charge
        if (cost > 0 && !PlayerInventory.Current.SpendCoins(cost)) { error.text = $"Not enough coins: a new name costs {cost:N0}"; field.ActivateInputField(); return; }
        PlayerPrefs.SetString(Key, name);
        PlayerPrefs.Save();
        overlay.SetActive(false);
        done?.Invoke(name);
    }
}
