using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A Hamsa's scout report in Mail (built by HyperCasualKit.Mail.cs): what it saw, when, the lineup's formation and heroes,
/// tabs for a building's 5 lineups, and Go to / Attack back on the World Map.
/// </summary>
public class ScoutReportView : MonoBehaviour
{
    public AvatarIconView face;
    public TMP_Text title, sub, power, info, hpText, goToLabel, attackLabel;
    public GameObject tabsRoot, hpRoot;
    public Button[] tabs;
    public Image[] tabImages;
    public TMP_Text[] tabTexts;
    public UiProgressBar hpBar;
    public Image[] cells;
    public AvatarIconView[] cellFaces;
    public TMP_Text[] cellLevels;
    public GameObject[] rows;
    public AvatarIconView[] rowFaces;
    public TMP_Text[] rowNames, rowSkills, rowPowers;
    public Button goTo, attack, delete;
    public RectTransform body;
    [Tooltip("A castle: what winning would take.")] public LootView loot;

    ScoutReport shown;
    int tab;

    /// <summary>Go to the target on the World Map; attack = also open the Squads panel for it.</summary>
    public Action<ScoutReport, bool> open;

    public void Show(ScoutReport r, DateTime sent)
    {
        if (shown != r) tab = 0;
        shown = r;
        var cat = GameCatalog.Instance;
        face.Show(cat != null ? cat.Hero("Hamsa") : null, true, "H");
        title.text = $"Scout report · {r.name}" + (string.IsNullOrEmpty(r.tag) ? "" : $" <size=70%><color=#8A5A2B>[{r.tag}]</color></size>");
        string at = r.kind == "Gone" ? "" : $" · X {r.x} · Y {r.y}";
        sub.text = $"{r.info} · scouted {PlayerMail.Ago(new DateTime(r.taken, DateTimeKind.Utc))}{at}";

        bool many = r.lineups.Count > 1;
        tabsRoot.SetActive(many);
        for (int i = 0; i < tabs.Length; i++)
        {
            bool on = i < r.lineups.Count;
            tabs[i].gameObject.SetActive(on && many);
            if (!on) continue;
            var l = r.lineups[i];
            tabTexts[i].text = $"{l.title}\n<size=75%>{(l.beaten ? "BEATEN" : l.placedBy)}</size>";
            tabImages[i].color = i == tab ? new Color(0.18f, 0.71f, 0.75f) : new Color(0.23f, 0.16f, 0.12f, l.beaten ? 0.08f : 0.14f);
            tabTexts[i].color = i == tab ? Color.white : new Color(0.23f, 0.16f, 0.12f, l.beaten ? 0.55f : 1f);
            int k = i;
            tabs[i].onClick.RemoveAllListeners();
            tabs[i].onClick.AddListener(() => { tab = k; Show(shown, sent); });
        }
        // the body sits under the tabs when there are any
        body.offsetMax = new Vector2(body.offsetMax.x, many ? -216f : -140f);

        var line = tab < r.lineups.Count ? r.lineups[tab] : null;
        power.text = line != null ? $"Power {line.power:N0}" : "";
        info.text = line == null ? r.info
            : r.kind == "Building" ? (line.beaten ? "Beaten this lock" : $"Placed by {line.placedBy}")
            : $"{line.units.Count} hero{(line.units.Count == 1 ? "" : "es")} defending";
        loot.Show(r.loot, new Color(0.18f, 0.49f, 0.2f));
        bool boss = !string.IsNullOrEmpty(r.hpLine);
        hpRoot.SetActive(boss);
        if (boss) { hpBar.SetInstant(r.hp); hpText.text = r.hpLine; }

        // the formation: front column on the right, as on the Lineup screen
        for (int i = 0; i < cells.Length; i++) { cellFaces[i].gameObject.SetActive(false); cellLevels[i].text = ""; }
        for (int i = 0; i < rows.Length; i++)
        {
            var u = line != null && i < line.units.Count ? line.units[i] : null;
            rows[i].SetActive(u != null);
            if (u == null) continue;
            var def = cat != null ? cat.Hero(u.hero) : null;
            int col = FormationGrid.Columns - 1 - Mathf.Clamp(u.x, 0, FormationGrid.Columns - 1), row = Mathf.Clamp(u.y, 0, FormationGrid.Rows - 1);
            int c = row * FormationGrid.Columns + col;
            if (c < cells.Length)
            {
                cellFaces[c].gameObject.SetActive(true);
                cellFaces[c].Show(def, true, Initial(u.hero));
                cellLevels[c].text = $"Lv {u.level}";
            }
            rowFaces[i].Show(def, true, Initial(u.hero));
            var rarity = (Rarity)Mathf.Clamp(u.rarity, 0, (int)Rarity.Mythic);
            rowNames[i].text = $"{(def != null ? def.displayName : u.hero)} <color=#6B5240>Lv {u.level}</color> <color=#{UiKit.Hex(Progression.RarityColor(rarity))}><size=80%>{Progression.RarityName(rarity)}</size></color>";
            rowSkills[i].text = SkillNames(u.skills);
            rowPowers[i].text = u.power.ToString("N0");
        }

        bool gone = r.kind == "Gone";
        goTo.gameObject.SetActive(!gone);
        goToLabel.text = $"Go to X {r.x} · Y {r.y}";
        attack.gameObject.SetActive(!gone);
        attackLabel.text = r.kind == "Rally boss" ? "Rally" : r.kind == TreasureHunt.SiteName ? "Dig" : "Attack";
        goTo.onClick.RemoveAllListeners();
        goTo.onClick.AddListener(() => open?.Invoke(shown, false));
        attack.onClick.RemoveAllListeners();
        attack.onClick.AddListener(() => open?.Invoke(shown, true));
    }

    static string Initial(string s) => string.IsNullOrEmpty(s) ? "?" : s.Substring(0, 1);

    static string SkillNames(string[] ids)
    {
        if (ids == null || ids.Length == 0) return "Signature skill only";
        var cat = GameCatalog.Instance;
        var names = new System.Collections.Generic.List<string>();
        foreach (var id in ids)
        {
            if (string.IsNullOrEmpty(id)) continue;
            var sk = cat != null ? cat.Skill(id) : null;
            names.Add(sk != null ? sk.DisplayName : id);
        }
        return names.Count == 0 ? "Signature skill only" : string.Join(" · ", names);
    }
}
