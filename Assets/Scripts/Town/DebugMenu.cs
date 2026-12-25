using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// A hidden debug / cheats window. Press Space three times quickly to open or close it (Esc also closes it);
/// on a phone, swipe down from the top of the screen with two fingers.
/// Screens open a tab with <see cref="Tab"/> and add their own buttons to it with <see cref="Add"/>; it draws on top of everything else.
/// </summary>
public class DebugMenu
{
    const int TapsToOpen = 3;
    const float TapWindow = 0.6f;   // all three taps within this many seconds

    readonly UiKit ui;
    readonly GameObject overlay;
    readonly RectTransform tabRow, pages;
    readonly TMP_Text status, date;
    readonly List<(Button button, GameObject page)> tabs = new List<(Button, GameObject)>();
    static int shown;   // the tab that was open last, also after a fight
    RectTransform list;   // the buttons of the tab made last
    float firstTap;
    float swipeFromY = -1f;   // where a two-finger touch started (screen pixels, 0 = bottom); -1 = no two-finger touch
    int taps;
    float statusUntil;

    public bool IsOpen => overlay.activeSelf;

    public DebugMenu(UiKit ui, RectTransform canvasRoot)
    {
        this.ui = ui;
        var win = ui.Popup(canvasRoot, "DebugMenu", new Vector2(1240, 900), Close, out overlay);
        var col = UiKit.Column(win, 14);
        UiKit.Stretch(col, 40, 30, 40, 30);

        var top = UiKit.Row(col, 60, 12);
        var title = ui.Text(top, "DEBUG & CHEATS", 38, UiKit.Gold, TextAlignmentOptions.Left, true);
        UiKit.Flex(title.gameObject);
        date = ui.Text(top, "", 24, UiKit.Muted, TextAlignmentOptions.Right);
        UiKit.Width(date.gameObject, 520);
        UiKit.Width(ui.Btn(top, "X", ui.Orange, Close, 56, 26).gameObject, 64);

        var hint = ui.Text(col, "Space x3, or a two-finger swipe down from the top, opens or closes this menu  ·  Esc closes it", 18, UiKit.Muted, TextAlignmentOptions.Left);
        UiKit.Height(hint.rectTransform, 26);

        tabRow = UiKit.Row(col, 60, 8);
        pages = UiKit.Make("Pages", col);
        UiKit.Layout(pages.gameObject).flexibleHeight = 1;

        status = ui.Text(col, "", 20, new Color(0.55f, 1f, 0.6f), TextAlignmentOptions.Center);
        UiKit.Height(status.rectTransform, 56);
        status.textWrappingMode = TextWrappingModes.Normal;

        overlay.SetActive(false);
    }

    /// <summary>Starts a new tab: the buttons added from here on are in it.</summary>
    public void Tab(string name)
    {
        int n = tabs.Count;
        var page = UiKit.Make(name, pages);
        UiKit.Stretch(page);
        list = UiKit.ScrollArea(page, false, out _);   // scrolls, so screens can keep adding cheats
        list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var g = list.gameObject.AddComponent<GridLayoutGroup>();    // two columns of buttons
        g.cellSize = new Vector2(574, 64);
        g.spacing = new Vector2(12, 12);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 2;
        var b = ui.Btn(tabRow, name, ui.Violet, () => Show(n), 60, 20);
        UiKit.Flex(b.gameObject);
        tabs.Add((b, page.gameObject));
    }

    /// <summary>A tab of plain text, rewritten each time it is shown, with a COPY button (the clipboard).</summary>
    public void TextTab(string name, System.Func<string> text)
    {
        Tab(name);
        Object.DestroyImmediate(list.GetComponent<GridLayoutGroup>());
        var v = list.gameObject.AddComponent<VerticalLayoutGroup>();
        v.childControlHeight = v.childControlWidth = true;
        v.childForceExpandHeight = false;
        v.spacing = 12;
        UiKit.Height(ui.Btn(list, "COPY", ui.Green, () => { GUIUtility.systemCopyBuffer = text(); Say("Copied: paste it in a message"); }, 64, 24).transform as RectTransform, 64);
        var t = ui.Text(list, "", 20, Color.white, TextAlignmentOptions.TopLeft);
        t.textWrappingMode = TextWrappingModes.Normal;
        textTabs.Add((tabs.Count - 1, t, text));
    }

    readonly List<(int tab, TMP_Text label, System.Func<string> text)> textTabs = new List<(int, TMP_Text, System.Func<string>)>();

    void Show(int tab)
    {
        foreach (var (i, label, text) in textTabs) if (i == Mathf.Clamp(tab, 0, tabs.Count - 1)) label.text = text();
        shown = Mathf.Clamp(tab, 0, tabs.Count - 1);
        for (int i = 0; i < tabs.Count; i++)
        {
            tabs[i].page.SetActive(i == shown);
            tabs[i].button.image.sprite = i == shown ? ui.Orange : ui.Violet;
        }
        status.text = "";
    }

    /// <summary>A line under the buttons for a few seconds.</summary>
    public void Say(string msg)
    {
        status.text = msg;
        statusUntil = Time.unscaledTime + 4f;
    }

    /// <summary>Adds a button to the tab. Its action returns the line to show under the buttons (or null).</summary>
    public void Add(string label, Sprite sprite, System.Func<string> action)
    {
        var b = ui.Btn(list, label, sprite, () =>
        {
            var msg = action();
            if (!string.IsNullOrEmpty(msg)) Say(msg);
        }, 64, 24);
    }

    public void Open()
    {
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        Show(shown);
    }

    public void Close() => overlay.SetActive(false);

    /// <summary>True on the frame two fingers that started in the top third of the screen have moved a quarter of it down.</summary>
    bool TwoFingerSwipeDown()
    {
        var ts = Touchscreen.current;
        if (ts == null) return false;
        int n = 0;
        float y = 0f;
        foreach (var t in ts.touches)
            if (t.press.isPressed) { n++; y += t.position.ReadValue().y; }
        if (n != 2) { swipeFromY = -1f; return false; }
        y /= 2f;
        if (swipeFromY < 0f) { swipeFromY = y; return false; }
        if (swipeFromY < Screen.height * 0.67f || swipeFromY - y < Screen.height * 0.25f) return false;
        swipeFromY = 0f;   // once per swipe: lift the fingers to swipe again
        return true;
    }

    /// <summary>Call every frame: watches for the triple Space, Esc and the two-finger swipe.</summary>
    public void Tick()
    {
        if (status.text.Length > 0 && Time.unscaledTime > statusUntil) status.text = "";
        if (IsOpen) date.text = $"Game date: {GameClock.Now:ddd d MMM yyyy}" + (GameClock.DaysAhead > 0 ? $" (+{GameClock.DaysAhead})" : "");

        // Space is also the UI "submit" key: a button left selected after a click would be pressed again by the
        // taps that open this menu (e.g. RESET). Nothing in the game uses keyboard UI navigation, so drop the selection.
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (UiKit.Typing) return;   // typing in a text field: leave it focused, Space is just a space
        if (es != null && es.currentSelectedGameObject != null) es.SetSelectedGameObject(null);

        if (TwoFingerSwipeDown()) { if (IsOpen) Close(); else Open(); return; }

        var kb = Keyboard.current;
        if (kb == null) return;

        if (IsOpen && kb.escapeKey.wasPressedThisFrame) { Close(); return; }
        if (!kb.spaceKey.wasPressedThisFrame) return;

        float now = Time.unscaledTime;
        if (taps == 0 || now - firstTap > TapWindow) { taps = 0; firstTap = now; }
        if (++taps < TapsToOpen) return;
        taps = 0;
        if (IsOpen) Close(); else Open();
    }
}
