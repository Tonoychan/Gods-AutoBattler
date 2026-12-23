using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static CollectionUi;

/// <summary>
/// Skill chooser for an equip slot (Heroes / Lineup): type filter chips, a list of skill cards on the left and the
/// picked skill's details on the right (type chip, trigger, effect, how it works, who has it) with Equip / Unequip.
/// Tapping a card only previews it; Equip commits. Cards are reused, never rebuilt.
/// Layout: the SkillPicker and PickerRow prefabs (built by HyperCasualKit.MakeSkillPicker); this class fills them in.
/// </summary>
public class SkillPicker
{
    /// <summary>Who holds a skill now, as a short plain note ("On Agni", "Other slot"), or "" when it is free.</summary>
    public delegate string OwnerOf(SkillDefinition skill);

    static readonly SkillType[] TabTypes = { SkillType.None, SkillType.Assault, SkillType.Active, SkillType.Passive, SkillType.Command };
    const string Ink = "3B2A1E", Muted = "6B5240", Taken = "9A5A12", InSlot = "2E8540";

    readonly SkillPickerView v;
    readonly List<SkillDefinition> skills;
    readonly List<PickerRowView> rows = new List<PickerRowView>();
    readonly List<SkillDefinition> shown = new List<SkillDefinition>();

    SkillType filter = SkillType.None;
    SkillDefinition highlighted, current;
    OwnerOf ownerOf;
    Action<SkillDefinition> onChoose;

    public bool IsOpen => v.gameObject.activeSelf;
    /// <summary>The tutorial points at the first skill card and the Equip button, and presses them.</summary>
    public RectTransform FirstRow => rows.Count > 0 ? (RectTransform)rows[0].transform : null;
    public void PressFirstRow() { if (rows.Count > 0) rows[0].button.onClick.Invoke(); }
    public RectTransform EquipButton => (RectTransform)v.equip.transform;
    public void PressEquip() => v.equip.onClick.Invoke();

    public SkillPicker(UiKit ui, RectTransform canvasRoot, IEnumerable<SkillDefinition> skills)
    {
        this.skills = skills.Where(s => s != null).ToList();
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.skillPicker, canvasRoot, false);
        v.name = "SkillPicker";
        UiKit.Stretch((RectTransform)v.transform);
        if (v.dim != null) v.dim.onClick.AddListener(Close);
        v.close.onClick.AddListener(Close);
        for (int i = 0; i < v.tabs.Length && i < TabTypes.Length; i++)
        {
            var type = TabTypes[i];
            v.tabs[i].onClick.AddListener(() => { filter = type; Populate(); v.listScroll.verticalNormalizedPosition = 1f; });
        }
        v.equip.onClick.AddListener(() => Commit(highlighted));
        v.remove.onClick.AddListener(() => Commit(null));
        UpdateTabLabels();
        v.gameObject.SetActive(false);
    }

    /// <summary>Replaces the skills on offer (e.g. after the player unlocked more) and refreshes the tab counts.</summary>
    public void SetSkills(IEnumerable<SkillDefinition> list)
    {
        skills.Clear();
        skills.AddRange(list.Where(s => s != null));
        UpdateTabLabels();
    }

    void UpdateTabLabels()
    {
        for (int i = 0; i < v.tabLabels.Length && i < TabTypes.Length; i++)
        {
            var t = TabTypes[i];
            int n = t == SkillType.None ? skills.Count : skills.Count(s => s.type == t);
            string name = t == SkillType.None ? "All" : t.ToString();
            v.tabLabels[i].text = $"{name} <size=75%>{n}</size>";
        }
    }

    /// <param name="currentSkill">What is in the slot now (highlighted first; Unequip clears it).</param>
    /// <param name="owner">For each skill: "" if free, otherwise a short plain note on who has it.</param>
    public void Open(string heading, string sub, SkillDefinition currentSkill, OwnerOf owner, Action<SkillDefinition> choose)
    {
        v.title.text = heading;
        v.subtitle.text = sub;
        current = currentSkill;
        ownerOf = owner;
        onChoose = choose;
        highlighted = currentSkill;
        if (currentSkill != null && filter != SkillType.None && currentSkill.type != filter) filter = SkillType.None;
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Populate();
        ScrollToHighlighted();
    }

    /// <summary>Brings the highlighted card (the skill in the slot now) into view.</summary>
    void ScrollToHighlighted()
    {
        Canvas.ForceUpdateCanvases();
        int i = highlighted != null ? shown.IndexOf(highlighted) : -1;
        float overflow = v.listContent.rect.height - v.listScroll.viewport.rect.height;
        if (i <= 0 || overflow <= 0f) { v.listScroll.verticalNormalizedPosition = 1f; return; }
        var row = (RectTransform)rows[i].transform;
        float rowTop = -row.anchoredPosition.y - row.rect.height * (1f - row.pivot.y);
        v.listScroll.verticalNormalizedPosition = 1f - Mathf.Clamp01((rowTop - 12f) / overflow);
    }

    public void Close()
    {
        v.gameObject.SetActive(false);
        onChoose = null;
    }

    void Commit(SkillDefinition s)
    {
        var cb = onChoose;
        Close();
        cb?.Invoke(s);
    }

    void Populate()
    {
        for (int i = 0; i < v.tabs.Length && i < TabTypes.Length; i++)
        {
            bool on = TabTypes[i] == filter;
            v.tabImages[i].sprite = on ? v.chipOn : v.chipOff;
            v.tabLabels[i].color = on ? new Color(0.23f, 0.16f, 0.12f) : new Color(0.91f, 0.84f, 0.73f);
        }

        shown.Clear();
        shown.AddRange(skills.Where(s => filter == SkillType.None || s.type == filter));
        while (rows.Count < shown.Count)
        {
            int index = rows.Count;
            var row = UnityEngine.Object.Instantiate(UiScreens.Instance.pickerRow, v.listContent, false);
            row.button.onClick.AddListener(() => { if (index < shown.Count) Highlight(shown[index]); });
            rows.Add(row);
        }
        for (int i = 0; i < rows.Count; i++)
        {
            bool used = i < shown.Count;
            if (rows[i].gameObject.activeSelf != used) rows[i].gameObject.SetActive(used);
            if (!used) continue;
            rows[i].name = shown[i].name;
            SkillsScreen.SetIcon(rows[i].icon, shown[i]);
        }
        if (highlighted == null || !shown.Contains(highlighted)) highlighted = shown.Count > 0 ? shown[0] : null;
        RefreshRows();
        ShowDetail();
    }

    void Highlight(SkillDefinition s)
    {
        highlighted = s;
        RefreshRows();
        ShowDetail();
    }

    string Note(SkillDefinition s)
    {
        if (s == current) return $"<color=#{InSlot}>In this slot</color>";
        string owner = ownerOf?.Invoke(s) ?? "";
        return owner.Length > 0 ? $"<color=#{Ink}>{owner}</color>" : "";   // dark, so it stands apart from the coloured type
    }

    void RefreshRows()
    {
        for (int i = 0; i < shown.Count; i++)
        {
            var s = shown[i];
            var row = rows[i];
            row.label.text = s.DisplayName;
            string note = Note(s);
            row.note.text = $"<color=#{UiKit.Hex(SkillsScreen.ChipColor(s))}>{TypeName(s)}</color>" + (note.Length > 0 ? $" · {note}" : "");
            row.background.sprite = s == highlighted ? row.selected : row.normal;
        }
    }

    void ShowDetail()
    {
        var s = highlighted;
        v.detailRoot.SetActive(s != null);
        v.emptyHint.SetActive(s == null);
        v.remove.gameObject.SetActive(current != null);
        if (s == null) return;

        SkillsScreen.SetIcon(v.detailIcon, s);
        v.detailName.text = s.DisplayName;
        v.typeChip.color = SkillsScreen.ChipColor(s);
        v.typeText.text = TypeName(s);
        v.trigger.text = Trigger(s);
        int lvl = PlayerHeroes.Current.SkillLevel(s.name);
        v.detailDesc.text = lvl > 1 ? Effect(s) : (string.IsNullOrEmpty(s.description) ? "No description." : s.description);
        var live = lvl > 1 ? SkillScaler.ForPlayer(s) : s;
        v.detailHow.text = live != null ? live.Summary() : "";

        string owner = ownerOf?.Invoke(s) ?? "";
        bool inSlot = s == current;
        v.detailOwner.text = inSlot ? $"<color=#{InSlot}>Equipped in this slot</color>"
                           : owner.Length > 0 ? $"<color=#{Taken}>{owner}</color><color=#{Muted}>: equipping it here moves it</color>"
                           : "";   // nothing to say for a free skill (canvas: "Free to equip" removed)
        v.equip.interactable = !inSlot;
        v.equipLabel.text = inSlot ? "Equipped" : "Equip";
    }
}
