using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// A hidden debug / cheats window. Press Space three times quickly to open or close it (Esc also closes it);
/// on a phone, swipe down from the top of the screen with two fingers.
/// Screens add their own buttons with <see cref="Add"/>; it draws on top of everything else.
/// </summary>
public class DebugMenu
{
    const int TapsToOpen = 3;
    const float TapWindow = 0.6f;   // all three taps within this many seconds

    readonly UiKit ui;
    readonly GameObject overlay;
    readonly RectTransform list;
    readonly TMP_Text status;
    float firstTap;
    float swipeFromY = -1f;   // where a two-finger touch started (screen pixels, 0 = bottom); -1 = no two-finger touch
    int taps;
    float statusUntil;

    DebugMenu page;   // the page opened over this one
    readonly RectTransform canvasRoot;

    public bool IsOpen => overlay.activeSelf || page != null && page.IsOpen;

    public DebugMenu(UiKit ui, RectTransform canvasRoot, string name = "DEBUG & CHEATS")
    {
        this.ui = ui;
        this.canvasRoot = canvasRoot;
        var win = ui.Popup(canvasRoot, "DebugMenu", new Vector2(1100, 900), Close, out overlay);
        var col = UiKit.Column(win, 14);
        UiKit.Stretch(col, 40, 30, 40, 30);

        var top = UiKit.Row(col, 60, 12);
        var title = ui.Text(top, name, 38, UiKit.Gold, TextAlignmentOptions.Left, true);
        UiKit.Flex(title.gameObject);
        UiKit.Width(ui.Btn(top, "X", ui.Orange, Close, 56, 26).gameObject, 64);

        var hint = ui.Text(col, "Space x3, or a two-finger swipe down from the top, opens or closes this menu  ·  Esc closes it", 18, UiKit.Muted, TextAlignmentOptions.Left);
        UiKit.Height(hint.rectTransform, 26);

        // the buttons scroll, so screens can keep adding cheats
        var area = UiKit.Make("Buttons", col);
        UiKit.Layout(area.gameObject).flexibleHeight = 1;
        list = UiKit.ScrollArea(area, false, out _);
        list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var g = list.gameObject.AddComponent<GridLayoutGroup>();    // two columns of buttons
        g.cellSize = new Vector2(504, 64);
        g.spacing = new Vector2(12, 12);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 2;

        status = ui.Text(col, "", 20, new Color(0.55f, 1f, 0.6f), TextAlignmentOptions.Center);
        UiKit.Height(status.rectTransform, 56);
        status.textWrappingMode = TextWrappingModes.Normal;

        overlay.SetActive(false);
    }

    /// <summary>Adds a button. Its action returns the line to show under the buttons (or null).</summary>
    public void Add(string label, Sprite sprite, System.Func<string> action)
    {
        var b = ui.Btn(list, label, sprite, () =>
        {
            var msg = action();
            if (!string.IsNullOrEmpty(msg)) { status.text = msg; statusUntil = Time.unscaledTime + 4f; }
        }, 64, 24);
    }

    /// <summary>A button that opens a page of more buttons, over this one.</summary>
    public DebugMenu Page(string label, Sprite sprite, string title)
    {
        var p = new DebugMenu(ui, canvasRoot, title);
        Add(label, sprite, () => { page = p; p.Open(); return null; });
        return p;
    }

    public void Open()
    {
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        status.text = "";
    }

    public void Close()
    {
        page?.Close();
        overlay.SetActive(false);
    }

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
        if (page != null && page.status.text.Length > 0 && Time.unscaledTime > page.statusUntil) page.status.text = "";

        // Space is also the UI "submit" key: a button left selected after a click would be pressed again by the
        // taps that open this menu (e.g. RESET). Nothing in the game uses keyboard UI navigation, so drop the selection.
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (UiKit.Typing) return;   // typing in a text field: leave it focused, Space is just a space
        if (es != null && es.currentSelectedGameObject != null) es.SetSelectedGameObject(null);

        if (TwoFingerSwipeDown()) { if (IsOpen) Close(); else Open(); return; }

        var kb = Keyboard.current;
        if (kb == null) return;

        if (IsOpen && kb.escapeKey.wasPressedThisFrame) { if (page != null && page.IsOpen) page.Close(); else Close(); return; }
        if (!kb.spaceKey.wasPressedThisFrame) return;

        float now = Time.unscaledTime;
        if (taps == 0 || now - firstTap > TapWindow) { taps = 0; firstTap = now; }
        if (++taps < TapsToOpen) return;
        taps = 0;
        if (IsOpen) Close(); else Open();
    }
}
