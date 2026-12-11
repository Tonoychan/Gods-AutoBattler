using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The Unranked or Ranked tab on the Events screen (PvpPageView in the Events prefab, Design boards "Unranked" /
/// "Ranked"). Unranked: season roster | lineup, recent fights | quick match, tournament. Ranked: ELO card, lineup |
/// season ladder | ranked match, tournament, recent fights.
/// </summary>
public class PvpBoard
{
    readonly PvpPageView v;
    readonly bool ranked;
    readonly CalloutView callout;
    readonly System.Action openBracket;
    readonly List<PvpRowView> rows = new List<PvpRowView>();
    readonly List<LogRowView> logs = new List<LogRowView>();
    bool scrolled;
    bool showSkills;      // Unranked roster card: season skills instead of heroes

    public PvpBoard(PvpPageView view, bool ranked, CalloutView callout, System.Action openBracket)
    {
        v = view;
        this.ranked = ranked;
        this.callout = callout;
        this.openBracket = openBracket;
        v.setLineup.onClick.AddListener(Edit);
        v.findMatch.onClick.AddListener(() => Queue(false));
        v.tournament.onClick.AddListener(() => Queue(true));
        if (v.seasonSkills != null) v.seasonSkills.onClick.AddListener(ShowSkills);
    }

    public void Opened() { scrolled = false; showSkills = false; }

    public void Refresh()
    {
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;

        // season roster (Unranked)
        var roster = Pvp.Roster();
        int owned = 0;
        for (int i = 0; i < roster.Count; i++)
            if (inv != null && inv.OwnsHero(roster[i].name)) owned++;
        if (v.roster != null)
            for (int i = 0; i < v.roster.Length; i++)
            {
                var hero = i < roster.Count ? roster[i] : null;
                v.roster[i].gameObject.SetActive(hero != null);
                if (v.rosterNames != null && v.rosterNames[i] != null) v.rosterNames[i].text = hero != null ? hero.displayName : "";
                if (hero != null) v.roster[i].Show(hero, inv != null && inv.OwnsHero(hero.name), "?");
            }
        if (v.rosterNote != null)
            v.rosterNote.text = $"Only these {roster.Count} heroes and {Pvp.RosterSkills} skills can fight until the roster changes. You own {owned} of {roster.Count}.";
        if (v.rosterTimer != null) v.rosterTimer.text = "New in " + Pvp.RosterLeft();
        if (v.skillsGroup != null)
        {
            v.heroesGroup.SetActive(!showSkills);
            v.skillsGroup.SetActive(showSkills);
            v.seasonSkillsLabel.text = showSkills ? "See the season heroes" : "See the season skills";
            v.rosterTitle.text = showSkills ? "Season skills" : "Season heroes";
            if (showSkills)
            {
                var skills = Pvp.SeasonSkills();
                int have = 0;
                for (int i = 0; i < v.skillIcons.Length; i++)
                {
                    var s = i < skills.Count ? skills[i] : null;
                    bool own = s != null && inv != null && inv.OwnsSkill(s.name);
                    if (own) have++;
                    v.skillIcons[i].transform.parent.gameObject.SetActive(s != null);
                    v.skillNames[i].text = s != null ? s.DisplayName : "";
                    if (s != null) SkillsScreen.SetIcon(v.skillIcons[i], s, own);
                }
                v.rosterNote.text = $"Only these {skills.Count} skills can be used until the roster changes. You own {have} of {skills.Count}.";
            }
        }

        // lineup
        var team = Pvp.TeamHeroes(ranked);
        PvpUi.FillTeam(v.lineup, team);
        v.lineupPower.text = "Power " + Pvp.TeamPower(ranked).ToString("N0");
        if (v.lineupNote != null)
        {
            v.lineupNote.color = team.Count == 0 ? PvpUi.Red : PvpUi.InkSoft;
            v.lineupNote.text = owned == 0 ? "None of the season heroes are yours yet."
                : team.Count == 0 ? "Set a lineup from the season heroes you own."
                : ranked ? "Season heroes and skills only. Fighters also earn Hero XP: +25 a win, +10 a loss."
                : "Kept apart from your campaign lineup and its skills.";
        }

        // tournament
        bool open = Pvp.TournamentOpen(ranked);
        v.tournamentLabel.text = open ? "Open bracket" : ranked ? "Ranked tournament" : "Enter";
        if (v.tournamentStatus != null)
        {
            v.tournamentStatus.SetActive(open);
            v.tournamentStatusText.text = open ? Pvp.TournamentLabel() : "";
        }

        // ELO + ladder (Ranked)
        if (ranked)
        {
            var board = Pvp.Board();
            int me = -1;
            for (int i = 0; i < board.Count; i++)
                if (board[i] != null && board[i].player) { me = i; break; }
            v.elo.text = Pvp.PlayerElo() + " ELO";
            v.eloRank.text = me >= 0 ? $"Rank #{me + 1} of {board.Count} · {board[me].wins} wins" : "";
            int skip = PvpUi.FillPodium(v.podium, board.Count, i => (board[i].name, board[i].hero, board[i].player, board[i].elo + " ELO · " + PvpUi.Short(board[i].power)));
            PvpUi.Pool(rows, v.rowTemplate, board.Count - skip);
            for (int i = skip; i < board.Count; i++)
            {
                var f = board[i];
                var row = rows[i - skip];
                PvpUi.FillRow(row, i + 1, f.name, f.hero, f.player, f.elo.ToString());
                row.power.text = PvpUi.Short(f.power);
                row.wins.text = f.wins.ToString();
            }
            if (!scrolled)
            {
                scrolled = true;
                PvpUi.ScrollTo(v.ladderScroll, me - skip, 76f);   // on the podium: no scroll needed
            }
        }

        PvpUi.FillLog(logs, v.logTemplate, Pvp.RecentLines(ranked, 6), ranked ? "No ranked fights yet this month." : "No unranked fights yet.");
    }

    void ShowSkills()
    {
        showSkills = !showSkills;
        Refresh();
    }

    void Edit()
    {
        Pvp.Editing = ranked ? Pvp.Mode.Ranked : Pvp.Mode.Unranked;
        Arena.Editing = Arena.Team.None;
        SceneManager.LoadScene(GameScenes.Lineup);
    }

    void Queue(bool tournament)
    {
        var at = (RectTransform)(tournament ? v.tournament : v.findMatch).transform;
        if (!tournament)
        {
            bool go = Pvp.Fight1v1(ranked, out string error);
            if (error != null) { Say(error, at); return; }
            if (go) SceneManager.LoadScene(GameScenes.Battle);
            return;
        }
        bool ready = Pvp.OpenTournament(ranked, out string blocked);
        if (blocked != null) { Say(blocked, at); return; }
        if (ready && openBracket != null) openBracket();
    }

    void Say(string msg, RectTransform at)
    {
        if (callout != null) callout.Say(msg, at);
    }
}
