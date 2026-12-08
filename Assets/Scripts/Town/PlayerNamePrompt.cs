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

    public static bool HasName => !string.IsNullOrWhiteSpace(PlayerPrefs.GetString(Key, ""));

    readonly GameObject overlay;
    readonly TMP_InputField field;
    readonly TMP_Text error;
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

        var title = ui.Text(win, "WELCOME, TRAVELLER", 40, new Color(1f, 0.84f, 0.5f), TextAlignmentOptions.Center, true);
        Place(title.rectTransform, new Vector2(0f, -40f), new Vector2(680f, 54f));
        var sub = ui.Text(win, "What should the gods call you?", 24, new Color(0.85f, 0.8f, 0.95f), TextAlignmentOptions.Center);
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

        overlay.SetActive(false);
    }

    static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    public void Open(string current = "")
    {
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
        PlayerPrefs.SetString(Key, name);
        PlayerPrefs.Save();
        overlay.SetActive(false);
        done?.Invoke(name);
    }
}
