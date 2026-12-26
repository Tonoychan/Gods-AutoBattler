using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>Shared bits of the Arena / Unranked / Ranked pages: pooled rows, fight-log lines, colours.</summary>
public static class PvpUi
{
    /// <summary>A PvP fight the server fought: its new state taken, then its record played (back to the PvP tab, or the
    /// bracket after a tournament match).</summary>
    public static void Watch(WorldServer.PvpFightReply reply, bool ranked, bool tournament)
    {
        var f = reply.fight;
        Quests.Report(Quests.Battle);
        if (f.won) Quests.Report(Quests.Win);
        if (f.record == null) { Pvp.TakeServer(reply.state); return; }   // an empty lineup: won without a fight
        Pvp.Reopen = ranked ? Pvp.Mode.Ranked : Pvp.Mode.Unranked;
        Pvp.ShowBracket = tournament;
        string head = f.draw ? "DRAW" : f.won ? "VICTORY" : "DEFEAT";
        var line = new List<string>();
        if (ranked && f.delta != 0) line.Add((f.delta > 0 ? "+" : "") + f.delta + " ELO");
        if (f.coins > 0) line.Add("+" + f.coins + " coins");
        if (reply.gems > 0) line.Add("Tournament won: +" + reply.gems + " gems");
        // the ladder learns the result after the fight is shown, not while it loads (user)
        if (Replays.Watch(f.record, false, head, line.Count > 0 ? string.Join(" · ", line) : null) == null) Pvp.TakeServerAfterBattle(reply.state);
        else Pvp.TakeServer(reply.state);
    }

    public static readonly Color Ink = new Color32(0x3B, 0x2A, 0x1E, 0xFF);
    public static readonly Color InkSoft = new Color32(0x6B, 0x52, 0x40, 0xFF);
    public static readonly Color Green = new Color32(0x3E, 0x9B, 0x4F, 0xFF);
    public static readonly Color Red = new Color32(0xD2, 0x45, 0x39, 0xFF);
    public static readonly Color Teal = new Color32(0x2F, 0x8F, 0xA0, 0xFF);
    public static readonly Color Grey = new Color32(0x8A, 0x7C, 0x6A, 0xFF);
    public static readonly Color Gold = new Color32(0xF5, 0xA6, 0x23, 0xFF);
    public static readonly Color Brown = new Color32(0x9C, 0x7A, 0x55, 0xFF);
    public static readonly Color Line = new Color32(0xD8, 0xC4, 0xA4, 0xFF);
    public static readonly Color YouRow = new Color32(0xFF, 0xF1, 0xCF, 0xFF);
    public static readonly Color Purple = new Color32(0x6A, 0x46, 0xB8, 0xFF);

    static readonly Regex Delta = new Regex(@"\s*([+-]\d+)(\s*ELO)?\.?\s*$");

    /// <summary>Makes <paramref name="list"/> hold <paramref name="count"/> live copies of the hidden template (extras hidden).</summary>
    public static void Pool<T>(List<T> list, T template, int count) where T : Component
    {
        while (list.Count < count)
        {
            var row = Object.Instantiate(template, template.transform.parent, false);
            row.name = template.name + list.Count;
            list.Add(row);
        }
        for (int i = 0; i < list.Count; i++)
            if (list[i].gameObject.activeSelf != (i < count)) list[i].gameObject.SetActive(i < count);
    }

    /// <summary>Fills log rows from text lines, newest at the top, with a WIN / LOSS / DRAW / DEF chip.</summary>
    public static void FillLog(List<LogRowView> rows, LogRowView template, List<string> lines, string empty)
    {
        if (template == null) return;
        if (lines.Count == 0) lines.Add(empty);
        Pool(rows, template, lines.Count);
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[lines.Count - 1 - i];
            var row = rows[i];
            string tag; Color c;
            if (line.StartsWith("Your defence") || line.Contains("defence held")) { tag = "DEF"; c = Teal; }
            else if (line.StartsWith("You beat") || line.Contains("You won")) { tag = "WIN"; c = Green; }
            else if (line.StartsWith("Draw")) { tag = "DRAW"; c = Grey; }
            else if (line.Contains(" won.") || line.Contains("beat your") || line.Contains("left the fight") || line.Contains("forfeited")) { tag = "LOSS"; c = Red; }
            else { tag = "INFO"; c = Brown; }
            string delta = "";
            var m = Delta.Match(line);
            if (m.Success && tag != "INFO")
            {
                delta = m.Groups[1].Value;
                line = line.Substring(0, m.Index);
            }
            row.chip.color = c;
            row.tag.text = tag;
            row.text.text = line.TrimEnd('.', ' ');
            row.delta.text = delta;
            row.delta.color = delta.StartsWith("-") ? Red : Green;
        }
    }

    public static Color Medal(int rank) => rank == 1 ? new Color32(0xD9, 0xA2, 0x1B, 0xFF)
        : rank == 2 ? new Color32(0x8B, 0x95, 0xA3, 0xFF) : rank == 3 ? new Color32(0xB0, 0x6A, 0x3A, 0xFF) : InkSoft;

    /// <summary>A leaderboard row: rank, face, name; the player's row in cream.</summary>
    public static void FillRow(PvpRowView row, int rank, string name, string hero, bool player, string value)
    {
        var cat = GameCatalog.Instance;
        row.background.color = player ? YouRow : rank % 2 == 0 ? new Color32(0xF4, 0xEA, 0xD9, 0xFF) : new Color(1f, 1f, 1f, 0f);
        row.rank.text = rank.ToString();
        row.rank.color = Medal(rank);
        row.face.Show(cat != null ? cat.Hero(hero) : null, true, Initial(name));
        row.title.text = player ? name + " (you)" : name;
        row.value.text = value;
    }

    /// <summary>Fills the podium seats (index 0 = 1st) from the top of a board and returns how many places it took.</summary>
    public static int FillPodium(PvpRowView[] seats, int count, System.Func<int, (string name, string hero, bool player, string value)> place)
    {
        if (seats == null || seats.Length == 0) return 0;
        var cat = GameCatalog.Instance;
        int shown = Mathf.Min(seats.Length, count);
        for (int i = 0; i < seats.Length; i++)
        {
            seats[i].gameObject.SetActive(i < shown);
            if (i >= shown) continue;
            var p = place(i);
            seats[i].face.Show(cat != null ? cat.Hero(p.hero) : null, true, Initial(p.name));
            seats[i].face.SetPicked(p.player);
            seats[i].title.text = p.player ? p.name + " (you)" : p.name;
            seats[i].value.text = p.value;
        }
        return shown;
    }

    /// <summary>Lineup faces: heroes first, then empty "+" tiles.</summary>
    public static void FillTeam(AvatarIconView[] faces, List<string> heroes)
    {
        if (faces == null) return;
        var cat = GameCatalog.Instance;
        for (int i = 0; i < faces.Length; i++)
        {
            if (faces[i] == null) continue;
            var hero = i < heroes.Count && cat != null ? cat.Hero(heroes[i]) : null;
            faces[i].Show(hero, true, "+");
            faces[i].SetPicked(false);
        }
    }

    /// <summary>Scrolls a list so row <paramref name="index"/> sits near the top third of the view.</summary>
    public static void ScrollTo(UnityEngine.UI.ScrollRect scroll, int index, float rowStep)
    {
        if (scroll == null || index < 0) return;
        Canvas.ForceUpdateCanvases();
        float view = scroll.viewport != null ? scroll.viewport.rect.height : ((RectTransform)scroll.transform).rect.height;
        float hidden = scroll.content.rect.height - view;
        if (hidden <= 1f) { scroll.verticalNormalizedPosition = 1f; return; }
        float y = Mathf.Max(0f, index * rowStep - view * 0.33f);
        scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(y / hidden);
    }

    public static string Initial(string name) => string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1);

    public static string Short(int n)
    {
        if (n >= 1000000) return (n / 1000000f).ToString("0.#") + "M";
        if (n >= 10000) return (n / 1000f).ToString("0.#") + "K";
        return n.ToString("N0");
    }
}
