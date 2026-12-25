using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// The Profile's Battles tab: the last fights (BattleHistory), and for the open one both teams, its battle log and its
/// replay. The log isn't stored: the recorded fight is fought again, unseen, which also gives each hero's damage and
/// tells whether it still ends the same way.
/// </summary>
public class BattlesPage
{
    /// <summary>Set while a replay started here is watched: the next scene opens this fight again. 0 = none.</summary>
    public static long Reopen;
    static int reopenSquad;

    static readonly Color Won = new Color32(0x2F, 0x7D, 0x43, 0xFF), Lost = new Color32(0xB2, 0x3A, 0x2C, 0xFF), Draw = new Color32(0x6B, 0x72, 0x7C, 0xFF);
    static readonly Color Ink = new Color32(0x4A, 0x37, 0x28, 0xFF);
    const string Mine = "23723A", Theirs = "A3372B";   // name colours in the log, on the light card

    /// <summary>A recorded fight, fought again.</summary>
    class Fight { public MatchRecord record; public QuickBattle.Result again; public bool same; }

    readonly BattlesView v;
    readonly List<BattleRowView> rows = new List<BattleRowView>();
    readonly List<BattleRoundView> rounds = new List<BattleRoundView>();
    readonly Dictionary<string, Fight> fights = new Dictionary<string, Fight>();
    List<BattleEntry> shown = new List<BattleEntry>();
    int filter;   // 0 = all, else BattleEntry.Mode + 1
    BattleEntry open;
    int squad;
    Fight fight;
    int ticket;   // the newest selection: an older one's answer is dropped

    public BattlesPage(BattlesView view)
    {
        v = view;
        for (int i = 0; i < v.filters.Length; i++)
        {
            int k = i;
            v.filters[i].onClick.AddListener(() => { filter = k; open = null; Refresh(); v.scroll.verticalNormalizedPosition = 1f; });
        }
        for (int i = 0; i < v.squads.Length; i++)
        {
            int k = i;
            v.squads[i].onClick.AddListener(() => Pick(open, k));
        }
        v.log.onClick.AddListener(OpenLog);
        v.watch.onClick.AddListener(Watch);
        v.logClose.onClick.AddListener(() => v.logPopup.SetActive(false));
    }

    /// <summary>The tab was opened: the newest fight, or the one whose replay was just watched.</summary>
    public void Show()
    {
        filter = 0;
        squad = 0;
        open = Reopen != 0 ? BattleHistory.All.FirstOrDefault(e => e.at == Reopen) : null;
        if (open != null) squad = reopenSquad;
        Reopen = 0;
        v.logPopup.SetActive(false);
        Refresh();
        int at = Mathf.Max(0, shown.IndexOf(open));
        v.scroll.verticalNormalizedPosition = shown.Count > 1 ? 1f - at / (shown.Count - 1f) : 1f;
    }

    // ---------------------------------------------------------------- list

    void Refresh()
    {
        for (int i = 0; i < v.filters.Length; i++)
        {
            v.filterImages[i].color = i == filter ? new Color32(0x1F, 0x7F, 0x88, 0xFF) : new Color32(0xDC, 0xC9, 0xA9, 0xFF);
            v.filterLabels[i].color = i == filter ? Color.white : Ink;
        }
        shown = BattleHistory.All.Reverse().Where(e => filter == 0 || (int)e.Kind == filter - 1).ToList();
        if (open == null) (open, squad) = (shown.FirstOrDefault(), 0);
        v.empty.SetActive(shown.Count == 0);
        v.rowTemplate.gameObject.SetActive(false);
        PvpUi.Pool(rows, v.rowTemplate, shown.Count);
        for (int i = 0; i < shown.Count; i++)
        {
            var e = shown[i];
            var row = rows[i];
            var r = e.report;
            var (word, _, color) = Words(r);
            row.face.Show(GameCatalog.Instance.Hero(r.opponentHero), true, PvpUi.Initial(r.opponent));
            row.modeIcon.sprite = v.modeIcons[(int)e.Kind];
            row.title.text = r.opponent;
            row.sub.text = r.rally.Count > 0 ? r.mode + " rally" : r.mode;
            row.chip.color = color;
            row.chipText.text = word;
            row.age.text = PlayerMail.Ago(e.Time);
            row.button.onClick.RemoveAllListeners();
            row.button.onClick.AddListener(() => Pick(e, 0));
        }
        Pick(open, squad);
    }

    static (string row, string full, Color color) Words(MailReport r) => r.outcome switch
    {
        MailReport.Outcome.Win => ("WON", "VICTORY", Won),
        MailReport.Outcome.Loss => ("LOST", "DEFEAT", Lost),
        MailReport.Outcome.DefenceHeld => ("DEFENDED", "DEFENCE HELD", Won),
        MailReport.Outcome.DefenceLost => ("RAIDED", "DEFENCE LOST", Lost),
        _ => ("DRAW", "DRAW", Draw),
    };

    // ---------------------------------------------------------------- the open fight

    async void Pick(BattleEntry e, int squadIndex)
    {
        int mine = ++ticket;
        open = e;
        fight = null;
        for (int i = 0; i < shown.Count; i++)
        {
            bool on = shown[i] == e;
            rows[i].background.color = on ? new Color32(0xFF, 0xF4, 0xD6, 0xFF) : new Color32(0xFB, 0xF6, 0xEC, 0xFF);
            rows[i].rim.color = on ? new Color32(0xE0, 0xA9, 0x3A, 0xFF) : new Color32(0xDD, 0xCB, 0xAE, 0xFF);
        }
        v.detail.SetActive(e != null);
        if (e == null) return;

        var r = e.report;
        var fought = r.rally.Where(q => !string.IsNullOrEmpty(q.replay)).ToList();
        squad = Mathf.Clamp(squadIndex, 0, Mathf.Max(0, fought.Count - 1));
        var q = fought.Count > 0 ? fought[squad] : null;
        var (_, word, color) = Words(r);
        v.chip.color = color;
        v.chipText.text = word;
        v.meta.text = Meta(r.round, r.maxRounds);
        v.title.text = r.rally.Count > 0 ? "Rally vs " + r.opponent : e.title;
        v.delta.text = r.delta;
        v.delta.color = color;
        v.squadRow.SetActive(fought.Count > 0);
        for (int i = 0; i < v.squads.Length; i++)
        {
            v.squads[i].gameObject.SetActive(i < fought.Count);
            if (i >= fought.Count) continue;
            v.squadImages[i].color = i == squad ? new Color32(0x5B, 0x46, 0x36, 0xFF) : new Color32(0xE3, 0xD1, 0xB2, 0xFF);
            v.squadLabels[i].color = i == squad ? Color.white : Ink;
            v.squadLabels[i].text = fought[i].me ? "Your squad" : fought[i].name;
        }
        // from the report first; an ally's heroes are only in the recorded fight
        Side(0, q != null && !q.me ? q.name : r.mine.name, q != null ? q.power : r.mine.power, q != null && !q.me ? new List<ReportHero>() : r.mine.heroes);
        Side(1, r.opponent, r.theirs.power, r.theirs.heroes);

        string id = q != null ? q.replay : r.replay;
        if (string.IsNullOrEmpty(id))
        {
            Note(r.simulated && !(r.outcome is MailReport.Outcome.Win or MailReport.Outcome.Loss)
                ? "No replay: this was decided while you were away." : "No replay was kept for this fight.");
            return;
        }
        if (!fights.TryGetValue(id, out var f))
        {
            Note("Loading the replay...");
            var record = await Replays.Load(id);
            await Task.Yield();   // the selection shows before the fight is worked out
            if (mine != ticket || v == null) return;
            if (record == null)
            {
                Note((DateTime.UtcNow - e.Time).TotalDays >= PlayerMail.KeepDays ? $"Replay and log expired: they are kept for {PlayerMail.KeepDays} days."
                    : "The replay can't be reached right now. Try again later.");
                return;
            }
            // shortcut: fought on the main thread (up to ~0.2 s in the editor); keep the damage in the entry if phones stutter here
            var again = QuickBattle.Run(record, true);
            fights[id] = f = new Fight { record = record, again = again, same = record.SameEnding(again.record) };
        }
        if (!f.same) { Note("The battle rules changed since this fight: it can't be shown again."); return; }

        fight = f;
        Side(0, null, 0, Heroes(f, !r.mineRight));
        Side(1, null, 0, Heroes(f, r.mineRight));
        v.meta.text = Meta(f.record.rounds, f.record.maxRounds);
        Note(null);
    }

    string Meta(int round, int maxRounds) =>
        $"{open.report.mode} · {PlayerMail.Ago(open.Time)}" + (round > 0 ? $" · Round {round} / {maxRounds}" : "");

    static List<ReportHero> Heroes(Fight f, bool left)
    {
        var team = left ? f.record.left : f.record.right;
        var hp = left ? f.record.leftHp : f.record.rightHp;
        var damage = left ? f.again.leftDamage : f.again.rightDamage;
        return team.Select((u, i) => new ReportHero { hero = string.IsNullOrEmpty(u.look) ? u.hero : u.look, damage = damage[i], fell = hp[i] <= 0 }).ToList();
    }

    /// <summary>Fills your team (0) or theirs (1); a null name keeps the name and power.</summary>
    void Side(int side, string name, int power, List<ReportHero> team)
    {
        if (name != null)
        {
            v.sideNames[side].text = name;
            v.sidePowers[side].text = power > 0 ? $"Power {power:N0}" : "";
        }
        for (int i = 0; i < 5; i++)
        {
            var h = v.heroes[side * 5 + i];
            var u = i < team.Count ? team[i] : null;
            h.gameObject.SetActive(u != null);
            if (u == null) continue;
            var def = GameCatalog.Instance.Hero(u.hero);
            h.face.Show(def, true, PvpUi.Initial(u.hero));
            if (u.fell) h.face.Dim();
            h.fell.SetActive(u.fell);
            h.label.text = (def != null ? def.displayName : u.hero) + (u.damage > 0 ? $" <color=#A3372B>{u.damage:N0}</color>" : "");
        }
    }

    /// <summary>A message where the buttons are; null shows the buttons.</summary>
    void Note(string text)
    {
        v.note.SetActive(text != null);
        v.buttons.SetActive(text == null);
        v.noteText.text = text;
    }

    void Watch()
    {
        if (fight == null) return;
        var error = Replays.Watch(fight.record, open.report.mineRight);
        if (error != null) { Note(error); return; }
        (Reopen, reopenSquad) = (open.at, squad);
    }

    // ---------------------------------------------------------------- battle log

    void OpenLog()
    {
        if (fight == null) return;
        v.logChip.color = v.chip.color;
        v.logChipText.text = v.chipText.text;
        v.logTitle.text = v.title.text;
        var parts = Rounds(fight.again, open.report.mineRight);
        v.roundTemplate.gameObject.SetActive(false);
        PvpUi.Pool(rounds, v.roundTemplate, parts.Count);
        for (int i = 0; i < parts.Count; i++) (rounds[i].head.text, rounds[i].lines.text) = parts[i];
        v.logPopup.SetActive(true);
        Canvas.ForceUpdateCanvases();
        v.logScroll.verticalNormalizedPosition = 1f;
    }

    /// <summary>The log from round 1 on, cut into rounds, in colours that read on a light card.</summary>
    public static List<(string head, string lines)> Rounds(QuickBattle.Result fight, bool mineRight)
    {
        // before Round 1: the teams, each hero with its level and skills (the fight's banner line is left out)
        var parts = new List<(string head, List<string> lines)> { ("<b>Teams</b>", new List<string>()) };
        foreach (var raw in fight.lines)
        {
            string line = Regex.Replace(raw, "<color=#([0-9a-fA-F]{6})>", m => $"<color=#{OnLight(m.Groups[1].Value, fight, mineRight)}>").Trim();
            if (line.StartsWith("<b>Round ")) parts.Add((line.Substring(0, line.IndexOf("</b>") + 4), new List<string>()));   // without the cycle count
            else if (line.Length > 0 && !line.Contains("══════ Fight")) parts[parts.Count - 1].lines.Add(line);
        }
        if (parts[0].lines.Count == 0) parts.RemoveAt(0);
        return parts.ConvertAll(p => (p.head, string.Join("\n", p.lines)));
    }

    static string OnLight(string hex, QuickBattle.Result fight, bool mineRight)
    {
        if (string.Equals(hex, fight.leftHex, StringComparison.OrdinalIgnoreCase)) return mineRight ? Theirs : Mine;
        if (string.Equals(hex, fight.rightHex, StringComparison.OrdinalIgnoreCase)) return mineRight ? Mine : Theirs;
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        Color.RGBToHSV(c, out float h, out float s, out float b);
        return ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(h, s < 0.2f ? s : Mathf.Max(s, 0.75f), Mathf.Min(b, 0.5f)));
    }
}
