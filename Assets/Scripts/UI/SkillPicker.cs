using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full-screen skill chooser: type tabs, a skill list on the left and a detail panel on the right (name, type,
/// description, how it works, who uses it) with an Equip button. Tapping a list entry only previews it; Equip commits.
/// Layout: the SkillPicker and PickerRow prefabs (Assets/UI/Prefabs); this class fills them in.
/// </summary>
public class SkillPicker
{
    /// <summary>What the picker needs to know about a skill's current owner (null = free).</summary>
    public delegate string OwnerOf(SkillDefinition skill);

    static readonly SkillType[] TabTypes = { SkillType.None, SkillType.Assault, SkillType.Active, SkillType.Passive, SkillType.Command };

    readonly SkillPickerView v;
    readonly List<SkillDefinition> skills;
    readonly List<(SkillDefinition skill, PickerRowView row)> rows = new List<(SkillDefinition, PickerRowView)>();

    SkillType filter = SkillType.None;
    SkillDefinition highlighted, current;
    OwnerOf ownerOf;
    Action<SkillDefinition> onChoose;

    public bool IsOpen => v.gameObject.activeSelf;

    public SkillPicker(UiKit ui, RectTransform canvasRoot, IEnumerable<SkillDefinition> skills)
    {
        this.skills = skills.Where(s => s != null).ToList();
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.skillPicker, canvasRoot, false);
        v.name = "SkillPicker";
        UiKit.Stretch((RectTransform)v.transform);
        v.dim.onClick.AddListener(Close);
        v.close.onClick.AddListener(Close);
        for (int i = 0; i < v.tabs.Length && i < TabTypes.Length; i++)
        {
            var type = TabTypes[i];
            v.tabs[i].onClick.AddListener(() => { filter = type; Populate(); });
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
        for (int i = 0; i < v.tabs.Length && i < TabTypes.Length; i++)
        {
            var t = TabTypes[i];
            int n = t == SkillType.None ? skills.Count : skills.Count(s => s.type == t);
            string name = t == SkillType.None ? "ALL" : t.ToString().ToUpper();
            v.tabs[i].GetComponentInChildren<TMPro.TMP_Text>().text = $"{name} <size=75%>({n})</size>";
        }
    }

    /// <param name="currentSkill">What is in the slot now (highlighted first; Unequip clears it).</param>
    /// <param name="owner">For each skill: "" if free, otherwise a short note on who has it.</param>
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
        v.listScroll.verticalNormalizedPosition = 1f;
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
        var theme = UiTheme.Instance;
        for (int i = 0; i < v.tabs.Length && i < TabTypes.Length; i++)
            v.tabs[i].GetComponent<Image>().sprite = TabTypes[i] == filter ? theme.yellowSprite : theme.blueSprite;
        for (int i = v.listContent.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(v.listContent.GetChild(i).gameObject);
        rows.Clear();

        foreach (var s in skills.Where(s => filter == SkillType.None || s.type == filter))
        {
            var skill = s;
            var row = UnityEngine.Object.Instantiate(UiScreens.Instance.pickerRow, v.listContent, false);
            row.name = s.name;
            row.button.onClick.AddListener(() => Highlight(skill));
            row.typeBar.color = FightTestController.TypeColor(s.type);
            SkillsScreen.SetIcon(row.icon, s);
            rows.Add((skill, row));
        }
        if (highlighted == null || !rows.Any(r => r.skill == highlighted)) highlighted = rows.Count > 0 ? rows[0].skill : null;
        RefreshRows();
        ShowDetail();
    }

    void Highlight(SkillDefinition s)
    {
        highlighted = s;
        RefreshRows();
        ShowDetail();
    }

    void RefreshRows()
    {
        foreach (var (skill, row) in rows)
        {
            bool sel = skill == highlighted;
            string note = skill == current ? "<color=#8dff9a>IN THIS SLOT</color>" : ownerOf?.Invoke(skill) ?? "";
            row.label.text = skill.DisplayName + (note.Length > 0 ? $"\n<size=70%>{note}</size>" : "");
            row.background.color = sel ? new Color(1f, 0.86f, 0.4f) : Color.white;
        }
    }

    void ShowDetail()
    {
        var s = highlighted;
        v.detailRoot.SetActive(s != null);
        v.emptyHint.SetActive(s == null);
        v.remove.gameObject.SetActive(current != null);
        if (s == null) return;

        var typeColor = FightTestController.TypeColor(s.type);
        SkillsScreen.SetIcon(v.detailIcon, s);
        v.detailName.text = s.DisplayName;
        v.detailType.text = $"<color=#{UiKit.Hex(typeColor)}>{s.type.ToString().ToUpper()}</color>  <color=#{UiKit.Hex(HyperColors.Muted)}>EQUIP SKILL</color>";
        v.detailDesc.text = string.IsNullOrEmpty(s.description) ? "No description." : s.description;
        v.detailHow.text = s.Summary();

        string owner = ownerOf?.Invoke(s) ?? "";
        bool inSlot = s == current;
        v.detailOwner.text = inSlot ? "<color=#8dff9a>Equipped in this slot.</color>"
                           : owner.Length > 0 ? $"{owner}<color=#{UiKit.Hex(HyperColors.Muted)}> · equipping it here takes it from there.</color>"
                           : $"<color=#{UiKit.Hex(HyperColors.Muted)}>Free to equip.</color>";
        v.equip.interactable = !inSlot;
        v.equipLabel.text = inSlot ? "EQUIPPED" : $"EQUIP {s.DisplayName.ToUpper()}";
    }
}
