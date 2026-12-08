using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// The alliance hub's features: each hub tile opens a feature that one of the phase files registers
/// (donations and shop, boss, quests and research, wars). Shared building blocks for their panels live here.
/// </summary>
public partial class AllianceScreen
{
    readonly List<Panel> panels = new List<Panel>();
    readonly Dictionary<string, TMP_Text> tileSubs = new Dictionary<string, TMP_Text>();
    readonly Dictionary<string, (int level, Action open, Func<AllianceInfo, string> sub)> features =
        new Dictionary<string, (int, Action, Func<AllianceInfo, string>)>();

    partial void BuildPhase2(RectTransform r);
    partial void BuildPhase3(RectTransform r);
    partial void BuildPhase4(RectTransform r);
    partial void BuildPhase5(RectTransform r);
    partial void RefreshPhase2(AllianceInfo a);
    partial void RefreshPhase3(AllianceInfo a);
    partial void RefreshPhase4(AllianceInfo a);
    partial void RefreshPhase5(AllianceInfo a);

    /// <summary>A phase registers a hub tile's feature: the alliance level it needs, how to open it, its tile line.</summary>
    void Register(string id, int level, Action open, Func<AllianceInfo, string> sub) => features[id] = (level, open, sub);

    UnityAction Feature(string id) => () =>
    {
        if (!features.TryGetValue(id, out var f)) { toast?.Invoke("Coming in a later update"); return; }
        var a = S.Mine;
        if (a != null && a.level < f.level) { toast?.Invoke($"Opens at alliance level {f.level}"); return; }
        f.open();
    };

    void RefreshTiles(AllianceInfo a)
    {
        foreach (var kv in tileSubs)
        {
            if (!features.TryGetValue(kv.Key, out var f)) { kv.Value.text = "Coming in a later update"; continue; }
            kv.Value.text = a.level < f.level ? $"Opens at alliance level {f.level}" : f.sub(a);
        }
    }

    /// <summary>Shows an action's error, or the success message, and refreshes.</summary>
    void Act(string err, string ok = null)
    {
        if (err != null) toast?.Invoke(err);
        else if (ok != null) toast?.Invoke(ok);
        dirty = true;
        Refresh();
    }

    // ================================================================ building blocks for panels

    TMP_Text T(RectTransform parent, string text, float size, Color color, Vector2 anchor, Vector2 pos, Vector2 box,
               TextAlignmentOptions align = TextAlignmentOptions.Left, bool bold = false)
    {
        var t = ui.Text(parent, text, size, color, align, bold);
        At(t.rectTransform, anchor, pos, box);
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    Button Btn(RectTransform parent, string text, bool main, UnityAction onClick, Vector2 anchor, Vector2 pos, Vector2 size, float font = 22f)
    {
        var b = ActionButton(ui, parent, text, main, onClick, font);
        var c = b.colors;
        c.disabledColor = new Color(0.42f, 0.4f, 0.5f, 0.55f);    // clearly greyed out when it can't be pressed
        b.colors = c;
        At((RectTransform)b.transform, anchor, pos, size);
        return b;
    }

    void GreenBtnLook(Button b, bool on)
    {
        b.interactable = on;
        if (on && ui.Green != null) b.GetComponent<Image>().sprite = ui.Green;
    }

    /// <summary>A vertical scrolling list inside a panel, inset from its edges.</summary>
    RectTransform ListArea(RectTransform win, float left, float top, float right, float bottom, float spacing = 10f)
    {
        var area = UiKit.Make("List", win);
        UiKit.Stretch(area, left, top, right, bottom);
        var content = UiKit.ScrollArea(area, false, out _);
        Vertical(content, spacing);
        return content;
    }

    RectTransform ListRow(RectTransform list, float height, Color? fill = null)
    {
        var row = UiKit.Make("Row", list);
        UiKit.Height(row, height);
        Rounded(row, fill ?? Row, 20f);
        return row;
    }

    /// <summary>A slim progress bar.</summary>
    void Bar(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, float t, Color fill)
    {
        var bar = At(UiKit.Make("Bar", parent), anchor, pos, size);
        Rounded(bar, new Color(0f, 0f, 0f, 0.5f), size.y * 0.5f);
        var f = UiKit.Make("Fill", bar);
        f.anchorMin = Vector2.zero;
        f.anchorMax = new Vector2(Mathf.Clamp01(t), 1f);
        f.offsetMin = f.offsetMax = Vector2.zero;
        Rounded(f, fill, size.y * 0.5f);
    }

    /// <summary>Tabs along the top of a panel; returns the chips, styled by <see cref="StyleTabs"/>.</summary>
    List<Chip> Tabs(RectTransform win, string[] names, Action<int> pick, float y = -50f)
    {
        var list = new List<Chip>();
        float w = 220f, total = names.Length * w + (names.Length - 1) * 10f;
        for (int i = 0; i < names.Length; i++)
        {
            int k = i;
            list.Add(MakeChip(win, names[i], Vector2.zero, new Vector2(w, 54f), () => pick(k), 20f, Top, new Vector2(-total / 2f + w / 2f + i * (w + 10f), y)));
        }
        return list;
    }

    static void StyleTabs(List<Chip> tabs, int on)
    {
        for (int i = 0; i < tabs.Count; i++) StyleChip(tabs[i], i == on);
    }

    /// <summary>A small round hero face, or a coloured gem with a letter for a skill.</summary>
    void ItemIcon(RectTransform parent, Vector2 anchor, Vector2 pos, float size, string item, bool skill)
    {
        if (!skill)
        {
            var f = AllianceArt.Face(parent, anchor, pos, size, new Color(1f, 0.82f, 0.48f, 0.7f), out _);
            f.sprite = AllianceArt.FaceOf(item);
            return;
        }
        var g = At(UiKit.Make("Gem", parent), anchor, pos, new Vector2(size, size));
        var gi = g.gameObject.AddComponent<Image>();
        gi.sprite = SummonArt.Circle;
        var def = GameCatalog.Instance.Skill(item);
        gi.color = def != null ? FightTestController.TypeColor(def.type) : Violet;
        gi.raycastTarget = false;
        var l = ui.Text(g, def != null ? def.DisplayName.Substring(0, 1) : "?", size * 0.5f, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(l.rectTransform, 0, 0, 0, 2);
    }

    static string ItemName(string item, bool skill)
    {
        var cat = GameCatalog.Instance;
        if (skill) { var s = cat.Skill(item); return s != null ? s.DisplayName : item; }
        var h = cat.Hero(item);
        return h != null ? h.displayName : item;
    }

    // ================================================================ a reusable picker (heroes / skills)

    Panel pickerPanel;
    RectTransform pickerList;
    TMP_Text pickerHint, pickerTitle;

    public struct PickItem { public string id, label, sub; public bool skill, enabled; }

    void BuildPicker(RectTransform r)
    {
        pickerPanel = MakePanel(r, "CHOOSE", out var w, new Vector2(1000f, 820f));
        foreach (var t in w.GetComponentsInChildren<TMP_Text>()) if (t.text == "CHOOSE") pickerTitle = t;
        pickerHint = T(w, "", 20, Muted, TopLeft, new Vector2(40f, -96f), new Vector2(900f, 30f));
        pickerList = ListArea(w, 40, 140, 40, 30, 8);
    }

    void OpenPicker(string title, string hint, List<PickItem> items, Action<string> onPick)
    {
        if (pickerTitle != null) pickerTitle.text = title;
        pickerHint.text = hint;
        Clear(pickerList);
        foreach (var it in items)
        {
            var row = ListRow(pickerList, 76f, it.enabled ? Row : new Color(1f, 1f, 1f, 0.02f));
            ItemIcon(row, new Vector2(0f, 0.5f), new Vector2(14f, 0f), 56f, it.id, it.skill);
            T(row, it.label, 22, it.enabled ? Color.white : LockedInk, TopLeft, new Vector2(86f, -8f), new Vector2(560f, 32f), TextAlignmentOptions.Left, true);
            T(row, it.sub, 17, Muted, TopLeft, new Vector2(86f, -42f), new Vector2(560f, 26f));
            if (!it.enabled) continue;
            string id = it.id;
            Btn(row, "CHOOSE", true, () => { pickerPanel.overlay.SetActive(false); onPick(id); }, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(170f, 56f), 20f);
        }
        OpenPanel(pickerPanel);
    }
}
