using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full-screen skill chooser built in code: type tabs, a compact skill list on the left and a large
/// detail panel on the right (name, type, description, how it works, who uses it) with an Equip button.
/// Tapping a list entry only previews it; the Equip button commits.
/// </summary>
public class SkillPicker
{
    /// <summary>What the picker needs to know about a skill's current owner (null = free).</summary>
    public delegate string OwnerOf(SkillDefinition skill);

    static readonly Color RowIdle = new Color(0.36f, 0.27f, 0.62f, 1f);
    static readonly Color RowHover = new Color(0.72f, 0.56f, 1f, 1f);
    static readonly Color TabIdle = new Color(0.55f, 0.52f, 0.7f, 1f);

    readonly UiKit ui;
    readonly List<SkillDefinition> skills;
    readonly GameObject overlay;
    readonly TMP_Text title, subtitle;
    readonly RectTransform listContent;
    readonly ScrollRect listScroll;
    readonly List<(SkillType type, Image img, TMP_Text label)> tabs = new List<(SkillType, Image, TMP_Text)>();
    readonly List<(SkillDefinition skill, Image bg, TMP_Text label)> rows = new List<(SkillDefinition, Image, TMP_Text)>();

    // detail panel
    readonly GameObject detailRoot, emptyHint;
    readonly Image detailIcon, detailStripe;
    readonly TMP_Text detailName, detailType, detailDesc, detailHow, detailOwner;
    readonly Button equipButton, removeButton;
    readonly TMP_Text equipLabel;

    SkillType filter = SkillType.None;
    SkillDefinition highlighted, current;
    OwnerOf ownerOf;
    Action<SkillDefinition> onChoose;

    public bool IsOpen => overlay.activeSelf;

    public SkillPicker(UiKit ui, RectTransform canvasRoot, IEnumerable<SkillDefinition> skills)
    {
        this.ui = ui;
        this.skills = skills.Where(s => s != null).ToList();

        var win = ui.Popup(canvasRoot, "SkillPicker", new Vector2(1600, 940), Close, out overlay);
        var col = UiKit.Column(win, 14);
        UiKit.Stretch(col, 36, 28, 36, 32);

        // header: title + subtitle, close
        var top = UiKit.Row(col, 70, 16);
        var titles = UiKit.Column(top, 0);
        UiKit.Flex(titles.gameObject);
        title = ui.Text(titles, "", 40, UiKit.Gold, TextAlignmentOptions.Left, true);
        UiKit.Height(title.rectTransform, 44);
        subtitle = ui.Text(titles, "", 20, UiKit.Muted, TextAlignmentOptions.Left);
        UiKit.Height(subtitle.rectTransform, 24);
        UiKit.Width(ui.Btn(top, "X", ui.Orange, Close, 60, 28).gameObject, 70);

        // type tabs
        var tabRow = UiKit.Row(col, 52, 10);
        foreach (var t in new[] { SkillType.None, SkillType.Assault, SkillType.Active, SkillType.Passive, SkillType.Command })
        {
            var type = t;
            int n = t == SkillType.None ? this.skills.Count : this.skills.Count(s => s.type == t);
            var b = ui.Btn(tabRow, "", ui.Violet, () => { filter = type; Populate(); }, 52, 20);
            UiKit.Flex(b.gameObject);
            var label = b.GetComponentInChildren<TMP_Text>();
            string name = t == SkillType.None ? "ALL" : t.ToString().ToUpper();
            label.text = t == SkillType.None ? $"{name} <size=75%>({n})</size>"
                                             : $"<color=#{UiKit.Hex(FightTestController.TypeColor(t))}>●</color> {name} <size=75%>({n})</size>";
            tabs.Add((type, b.GetComponent<Image>(), label));
        }

        // body: list | details
        var body = UiKit.Make("Body", col);
        UiKit.Layout(body.gameObject).flexibleHeight = 1;
        var h = body.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 20;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;

        var listArea = UiKit.Make("List", body);
        UiKit.Width(listArea.gameObject, 520);
        UiKit.Img(listArea, null, new Color(0.05f, 0.02f, 0.14f, 0.45f));
        var listInner = UiKit.Make("Inner", listArea);
        UiKit.Stretch(listInner, 8, 8, 8, 8);
        listContent = UiKit.ScrollArea(listInner, false, out listScroll);
        var v = listContent.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 6;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandHeight = false;
        listContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var detail = UiKit.Make("Detail", body);
        UiKit.Flex(detail.gameObject);
        UiKit.Img(detail, ui.Violet, new Color(0.3f, 0.22f, 0.55f, 1f));

        emptyHint = ui.Text(detail, "Pick a skill on the left to see what it does.", 26, UiKit.Muted, TextAlignmentOptions.Center).gameObject;
        UiKit.Stretch((RectTransform)emptyHint.transform, 40, 40, 40, 40);

        var dcol = UiKit.Column(detail, 14);
        UiKit.Stretch(dcol, 40, 32, 40, 30);
        detailRoot = dcol.gameObject;

        // name block: colored stripe, icon, name + type
        var nameRow = UiKit.Row(dcol, 110, 20);
        var stripe = UiKit.Make("Stripe", nameRow);
        UiKit.Width(stripe.gameObject, 10);
        detailStripe = UiKit.Img(stripe, null, Color.white);
        var iconRt = UiKit.Make("Icon", nameRow);
        UiKit.Width(iconRt.gameObject, 100);
        detailIcon = iconRt.gameObject.AddComponent<Image>();
        detailIcon.preserveAspect = true;
        detailIcon.raycastTarget = false;
        var names = UiKit.Column(nameRow, 4);
        UiKit.Flex(names.gameObject);
        names.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        detailName = ui.Text(names, "", 54, Color.white, TextAlignmentOptions.Left, true);
        UiKit.Height(detailName.rectTransform, 62);
        detailType = ui.Text(names, "", 22, Color.white, TextAlignmentOptions.Left);
        detailType.characterSpacing = 6;
        UiKit.Height(detailType.rectTransform, 28);

        detailDesc = ui.Text(dcol, "", 30, Color.white, TextAlignmentOptions.TopLeft);
        detailDesc.textWrappingMode = TextWrappingModes.Normal;
        detailDesc.lineSpacing = 6;
        UiKit.Layout(detailDesc.gameObject).minHeight = 120;

        var divider = UiKit.Make("Divider", dcol);
        UiKit.Height(divider, 2);
        UiKit.Img(divider, null, new Color(1f, 1f, 1f, 0.15f));

        ui.Header(dcol, "HOW IT WORKS", 18);
        detailHow = ui.Text(dcol, "", 24, new Color(0.86f, 0.83f, 0.96f), TextAlignmentOptions.TopLeft);
        detailHow.textWrappingMode = TextWrappingModes.Normal;
        detailHow.lineSpacing = 8;
        var howLe = UiKit.Layout(detailHow.gameObject);
        howLe.flexibleHeight = 1;
        howLe.minHeight = 80;

        detailOwner = ui.Text(dcol, "", 21, Color.white, TextAlignmentOptions.Left);
        UiKit.Height(detailOwner.rectTransform, 30);

        var actions = UiKit.Row(dcol, 78, 14);
        removeButton = ui.Btn(actions, "UNEQUIP", ui.Violet, () => Commit(null), 78, 26);
        UiKit.Width(removeButton.gameObject, 240);
        equipButton = ui.Btn(actions, "", ui.Orange, () => Commit(highlighted), 78, 30);
        UiKit.Flex(equipButton.gameObject);
        equipLabel = equipButton.GetComponentInChildren<TMP_Text>();

        overlay.SetActive(false);
    }

    /// <summary>Replaces the skills on offer (e.g. after the player unlocked more) and refreshes the tab counts.</summary>
    public void SetSkills(IEnumerable<SkillDefinition> list)
    {
        skills.Clear();
        skills.AddRange(list.Where(s => s != null));
        foreach (var (t, _, label) in tabs)
        {
            int n = t == SkillType.None ? skills.Count : skills.Count(s => s.type == t);
            string name = t == SkillType.None ? "ALL" : t.ToString().ToUpper();
            label.text = t == SkillType.None ? $"{name} <size=75%>({n})</size>"
                                             : $"<color=#{UiKit.Hex(FightTestController.TypeColor(t))}>●</color> {name} <size=75%>({n})</size>";
        }
    }

    /// <param name="currentSkill">What is in the slot now (highlighted first; Unequip clears it).</param>
    /// <param name="owner">For each skill: "" if free, otherwise a short note on who has it.</param>
    public void Open(string heading, string sub, SkillDefinition currentSkill, OwnerOf owner, Action<SkillDefinition> choose)
    {
        title.text = heading;
        subtitle.text = sub;
        current = currentSkill;
        ownerOf = owner;
        onChoose = choose;
        highlighted = currentSkill;
        if (currentSkill != null && filter != SkillType.None && currentSkill.type != filter) filter = SkillType.None;
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        Populate();
        listScroll.verticalNormalizedPosition = 1f;
    }

    public void Close()
    {
        overlay.SetActive(false);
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
        foreach (var (type, img, _) in tabs) img.color = type == filter ? Color.white : TabIdle;
        for (int i = listContent.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(listContent.GetChild(i).gameObject);
        rows.Clear();

        foreach (var s in skills.Where(s => filter == SkillType.None || s.type == filter))
        {
            var skill = s;
            var rt = UiKit.Make("Skill " + s.name, listContent);
            UiKit.Height(rt, 62);
            var bg = UiKit.Img(rt, ui.Violet, RowIdle);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => Highlight(skill));

            var bar = UiKit.Make("Type", rt);
            bar.anchorMin = new Vector2(0, 0);
            bar.anchorMax = new Vector2(0, 1);
            bar.pivot = new Vector2(0, 0.5f);
            bar.offsetMin = new Vector2(8, 10);
            bar.offsetMax = new Vector2(16, -12);
            UiKit.Img(bar, null, FightTestController.TypeColor(s.type)).raycastTarget = false;

            var label = ui.Text(rt, "", 24, Color.white, TextAlignmentOptions.MidlineLeft);
            UiKit.Stretch(label.rectTransform, 30, 2, 14, 6);
            label.overflowMode = TextOverflowModes.Ellipsis;
            rows.Add((skill, bg, label));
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
        foreach (var (skill, bg, label) in rows)
        {
            bool sel = skill == highlighted;
            string note = skill == current ? "<color=#8dff9a>IN THIS SLOT</color>" : ownerOf?.Invoke(skill) ?? "";
            label.text = (sel ? "<b>" + skill.DisplayName + "</b>" : skill.DisplayName) +
                         (note.Length > 0 ? $"  <size=62%>{note}</size>" : "");
            bg.color = sel ? RowHover : RowIdle;
            bg.sprite = ui.Violet;
        }
    }

    void ShowDetail()
    {
        var s = highlighted;
        detailRoot.SetActive(s != null);
        emptyHint.SetActive(s == null);
        removeButton.gameObject.SetActive(current != null);
        if (s == null) return;

        var typeColor = FightTestController.TypeColor(s.type);
        detailStripe.color = typeColor;
        detailIcon.sprite = s.icon;
        detailIcon.gameObject.SetActive(s.icon != null);
        detailName.text = $"<color=#{UiKit.Hex(s.color)}>{s.DisplayName}</color>";
        detailType.text = $"<color=#{UiKit.Hex(typeColor)}>{s.type.ToString().ToUpper()}</color>  <color=#9aa4b5>EQUIP SKILL</color>";
        detailDesc.text = string.IsNullOrEmpty(s.description) ? "<color=#9aa4b5>No description.</color>" : s.description;
        detailHow.text = s.Summary();

        string owner = ownerOf?.Invoke(s) ?? "";
        bool inSlot = s == current;
        detailOwner.text = inSlot ? "<color=#8dff9a>Equipped in this slot.</color>"
                         : owner.Length > 0 ? $"{owner}<color=#d8d2f0> · equipping it here takes it from there.</color>"
                         : "<color=#9aa4b5>Free to equip.</color>";
        equipButton.interactable = !inSlot;
        equipLabel.text = inSlot ? "EQUIPPED" : $"EQUIP {s.DisplayName.ToUpper()}";
    }
}
