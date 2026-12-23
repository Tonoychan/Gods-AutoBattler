using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The alliance hub's features: each hub tile opens a feature that one of the phase files registers
/// (donations and shop, boss, quests and research, wars). Shared helpers for their panels live here.
/// </summary>
public partial class AllianceScreen
{
    readonly List<Panel> panels = new List<Panel>();
    readonly Dictionary<string, TMP_Text> tileSubs = new Dictionary<string, TMP_Text>();
    readonly Dictionary<string, (GameObject dot, TMP_Text count)> tileBadges = new Dictionary<string, (GameObject, TMP_Text)>();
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
        int quests = 0;
        for (int i = 0; i < a.quests.Count; i++)
            if (a.quests[i].progress >= a.quests[i].goal && !S.QuestClaimed(i)) quests++;
        Badge("quests", quests);
        Badge("gifts", S.Gifts.Count);
        Badge("expedition", a.level >= Alliance.ExpeditionLevel && a.expeditionStage <= Alliance.ExpeditionStages && !S.ExpeditionFoughtToday ? 1 : 0);
    }

    /// <summary>A hub tile's red count badge (hidden at zero).</summary>
    void Badge(string id, int n)
    {
        if (!tileBadges.TryGetValue(id, out var b)) return;
        b.dot.SetActive(n > 0);
        b.count.text = n > 9 ? "9+" : n.ToString();
    }

    /// <summary>Shows an action's error, or the success message, and refreshes.</summary>
    void Act(string err, string ok = null)
    {
        if (err != null) toast?.Invoke(err);
        else if (ok != null) toast?.Invoke(ok);
        dirty = true;
        Refresh();
    }

    /// <summary>Panel tabs (prefix0, prefix1, ...) wired to pick.</summary>
    static List<Chip> Tabs(UiRefs r, string prefix, int count, Action<int> pick)
    {
        var list = new List<Chip>();
        for (int i = 0; i < count; i++)
        {
            int k = i;
            list.Add(MakeChip(r, prefix + i, () => pick(k)));
        }
        return list;
    }

    static void StyleTabs(List<Chip> tabs, int on)
    {
        for (int i = 0; i < tabs.Count; i++) StyleChip(tabs[i], i == on);
    }

    /// <summary>A row's picture: a hero face, or a skill's icon in a slot.</summary>
    static void ItemIcon(AllianceRowView row, string item, bool skill, float size = 64f)
    {
        if (!skill) { Face(row.avatar, item, size); return; }
        row.Use(row.iconSlot);
        AllianceRowView.Size(row.iconSlot.transform, size, size);
        SkillsScreen.SetIcon(row.icon, GameCatalog.Instance.Skill(item));
        row.icon.rectTransform.sizeDelta = new Vector2(size * 0.78f, size * 0.78f);
    }

    /// <summary>A row's picture from a sprite (gift chest, temple shield).</summary>
    static void SpriteIcon(AllianceRowView row, Sprite sprite, Color tint, float size = 64f)
    {
        row.Use(row.iconSlot);
        AllianceRowView.Size(row.iconSlot.transform, size, size);
        row.icon.sprite = sprite;
        row.icon.color = tint;
        row.icon.rectTransform.sizeDelta = new Vector2(size * 0.62f, size * 0.62f);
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

    public struct PickItem { public string id, label, sub; public bool skill, enabled; public int stars; }   // stars: a hero's rarity (0 = none)

    void BuildPicker(RectTransform r)
    {
        pickerPanel = MakePanel(r, "PickerPanel");
        pickerTitle = pickerPanel.r.Text("title");
        pickerHint = pickerPanel.r.Text("hint");
        pickerList = pickerPanel.r.Rect("list");
    }

    void OpenPicker(string title, string hint, List<PickItem> items, Action<string> onPick)
    {
        pickerTitle.text = title;
        pickerHint.text = hint;
        Clear(pickerList);
        foreach (var it in items)
        {
            var row = NewRow(pickerList, 92f, it.enabled ? RowTint : OffTint);
            ItemIcon(row, it.id, it.skill, 58f);
            Show(row.title, it.label, it.enabled ? Ink : LockedInk);
            Show(row.sub, it.sub);
            if (it.stars > 0) row.ShowStars(it.stars, it.stars, Faint, 24f);
            if (!it.enabled) continue;
            string id = it.id;
            RowButton(row, "Choose", St.orange, true, () => { pickerPanel.overlay.SetActive(false); onPick(id); }, 170f, 58f);
        }
        OpenPanel(pickerPanel);
    }
}
