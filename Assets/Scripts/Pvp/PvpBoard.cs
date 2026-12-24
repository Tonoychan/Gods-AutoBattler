using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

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
    readonly Transform popupRoot;
    readonly List<PvpRowView> rows = new List<PvpRowView>();
    readonly List<LogRowView> logs = new List<LogRowView>();
    bool scrolled;
    bool showSkills;      // Unranked roster card: season skills instead of heroes
    List<Pvp.Rival> board;   // Ranked: the whole ladder; only the rows on screen exist (LadderStep apart)
    int skip;                // ladder places on the podium
    RectTransform topGap, bottomGap;
    const float LadderStep = 76f;   // row 70 + spacing 6 (HyperCasualKit.PvBoard)
    const int LadderWindow = 16;

    public PvpBoard(PvpPageView view, bool ranked, CalloutView callout, System.Action openBracket, Transform popupRoot = null)
    {
        v = view;
        this.ranked = ranked;
        this.callout = callout;
        this.openBracket = openBracket;
        this.popupRoot = popupRoot;
        if (v.openSeason != null) v.openSeason.onClick.AddListener(() => { showSkills = false; v.seasonPopup.SetActive(true); Refresh(); });
        if (v.closeSeason != null) v.closeSeason.onClick.AddListener(() => v.seasonPopup.SetActive(false));
        if (v.rewards != null) v.rewards.onClick.AddListener(ShowRewards);
        if (v.ladderScroll != null) v.ladderScroll.onValueChanged.AddListener(_ => { if (board != null) FillLadder(); });
        v.setLineup.onClick.AddListener(Edit);
        v.findMatch.onClick.AddListener(() => Queue(false));
        v.tournament.onClick.AddListener(() => Queue(true));
        if (v.seasonSkills != null) v.seasonSkills.onClick.AddListener(ShowSkills);
        // the server's PvP answers later: draw it again then (only while this board is on screen)
        Pvp.Changed += () => { if (v != null && v.gameObject.activeInHierarchy) Refresh(); };
    }

    public void Opened()
    {
        scrolled = false;
        showSkills = false;
        if (v.seasonPopup != null) v.seasonPopup.SetActive(false);
    }

    public void Refresh()
    {
        if (ranked && Pvp.ServerMode) ClaimServerChest();
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;

        // locked until the Town Hall level
        string feature = ranked ? TownFeatures.RankedPvp : TownFeatures.UnrankedPvp;
        bool modeLive = (ranked ? LiveGameData.AllowRankedPvp : LiveGameData.AllowUnrankedPvp) &&
                        (ranked ? BlueprintEvents.RankedLive : BlueprintEvents.UnrankedLive);
        bool locked = !modeLive || !TownFeatures.IsUnlocked(feature);
        if (v.lockedCover != null)
        {
            v.lockedCover.SetActive(locked);
            v.lockedText.text = !modeLive
                ? $"{TownFeatures.Get(feature).name} is offline."
                : $"{TownFeatures.Get(feature).name} unlocks at Town Hall {TownFeatures.RequiredTownHall(feature)}";
        }

        if (v.findMatch != null)
            v.findMatch.gameObject.SetActive(!locked && (ranked ? BlueprintEvents.RankedQuickMatch : BlueprintEvents.UnrankedQuickMatch));
        if (v.tournament != null)
            v.tournament.gameObject.SetActive(!locked && (ranked ? BlueprintEvents.RankedTournament : BlueprintEvents.UnrankedTournament));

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
                    if (v.skillLocks != null) v.skillLocks[i].SetActive(s != null && !own);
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
                : ranked ? $"Season heroes and skills only. Hero XP: +{BlueprintEvents.UnrankedHeroXpPerWin} a win, +{BlueprintEvents.UnrankedHeroXpPerLoss} a loss."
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
            board = Pvp.Board();
            int me = -1;
            for (int i = 0; i < board.Count; i++)
                if (board[i] != null && board[i].player) { me = i; break; }
            v.elo.text = Pvp.PlayerElo() + " ELO";
            v.eloRank.text = me >= 0 ? $"Rank #{me + 1:N0} of {board.Count:N0} · {board[me].wins} wins" : "";
            var b = board;
            skip = PvpUi.FillPodium(v.podium, b.Count, i => (b[i].name, b[i].hero, b[i].player, b[i].elo + " ELO · " + PvpUi.Short(b[i].power)));
            for (int i = 0; i < skip; i++) PlayerCardPopup.TapPerson(v.podium[i].face, b[i].player, b[i].id, b[i].name, b[i].hero, "", b[i].power);
            FillLadder();
            if (!scrolled)
            {
                scrolled = true;
                PvpUi.ScrollTo(v.ladderScroll, me - skip, 76f);   // on the podium: no scroll needed
            }
        }

        PvpUi.FillLog(logs, v.logTemplate, Pvp.RecentLines(ranked, 6), ranked ? "No ranked fights yet this month." : "No unranked fights yet.");
    }

    /// <summary>
    /// Only the rows on screen exist: spacers above and below stand in for the rest, so a ladder of the whole
    /// server (1000+) scrolls as smoothly as 50.
    /// </summary>
    void FillLadder()
    {
        if (topGap == null)
        {
            topGap = Gap("TopGap");
            bottomGap = Gap("BottomGap");
        }
        int count = board.Count - skip;
        int first = Mathf.Clamp(Mathf.FloorToInt(v.ladderContent.anchoredPosition.y / LadderStep) - 3, 0, Mathf.Max(0, count - LadderWindow));
        int shown = Mathf.Min(LadderWindow, count - first);
        PvpUi.Pool(rows, v.rowTemplate, shown);
        Size(topGap, first);
        Size(bottomGap, count - first - shown);
        topGap.SetSiblingIndex(0);
        bottomGap.SetAsLastSibling();
        for (int k = 0; k < shown; k++)
        {
            int i = skip + first + k;
            var f = board[i];
            var row = rows[k];
            PvpUi.FillRow(row, i + 1, f.name, f.hero, f.player, f.elo.ToString());
            PlayerCardPopup.TapPerson(row.face, f.player, f.id, f.name, f.hero, "", f.power);
            row.power.text = PvpUi.Short(f.power);
            row.wins.text = f.wins.ToString();
        }
    }

    RectTransform Gap(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
        go.transform.SetParent(v.ladderContent, false);
        return (RectTransform)go.transform;
    }

    static void Size(RectTransform gap, int rowsHidden)
    {
        gap.gameObject.SetActive(rowsHidden > 0);
        gap.GetComponent<LayoutElement>().preferredHeight = rowsHidden * LadderStep - 6f;   // the layout adds the spacing back
    }

    void ShowRewards()
    {
        var tiers = Pvp.SeasonTiers(out int mine);
        TierRewards.Show(popupRoot != null ? popupRoot : v.transform, "Season rewards",
            "Your ladder rank when the month ends picks your reward. It goes to your Mail.",
            $"{Pvp.LadderPlayers:N0} players on the ladder · resets on the 1st", tiers, mine, $"YOU: #{Pvp.PlayerRank():N0}");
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
        SceneTransition.Load(GameScenes.Lineup);
    }

    bool busy, claiming;

    /// <summary>A finished month's ladder chest the server keeps: claimed when the ranked board shows, in a popup.</summary>
    async void ClaimServerChest()
    {
        if (claiming || Pvp.ChestsWaiting == 0) return;
        claiming = true;
        try
        {
            await SaveSync.DrainAsync();
            var (reply, error) = await WorldServer.PvpChestAsync();
            if (reply?.claim?.wallet == null) { if (error != null) Debug.LogWarning("Ranked chest: " + error); return; }
            SaveSync.ApplyGachaSummon(reply.claim);
            var items = WorldServer.ToRewardItems(reply.claim.results);
            if (items.Count > 0 && popupRoot != null) RewardsPopup.Show(popupRoot, RewardItem.Merge(items), "Ranked season rewards");
        }
        finally { claiming = false; Pvp.RefreshServer(); }
    }

    /// <summary>A quick match or a tournament on the server; a fight's record plays like the Tower's.</summary>
    async void ServerQueue(bool tournament, RectTransform at)
    {
        if (busy) return;
        busy = true;
        try
        {
            if (tournament)
            {
                var (open, blocked) = await WorldServer.PvpTourneyOpenAsync(ranked);
                if (open == null) { Say(blocked ?? "The tournament didn't open", at); return; }
                Pvp.TakeServer(open);
                openBracket?.Invoke();
                return;
            }
            var (reply, error) = await WorldServer.PvpFightAsync(ranked);
            if (reply?.fight == null) { Say(error ?? "No opponent is ready", at); return; }
            PvpUi.Watch(reply, ranked, false);
        }
        finally { busy = false; }
    }

    void Queue(bool tournament)
    {
        var at = (RectTransform)(tournament ? v.tournament : v.findMatch).transform;
        if (Pvp.ServerMode) { ServerQueue(tournament, at); return; }
        if (!tournament)
        {
            bool go = Pvp.Fight1v1(ranked, out string error);
            if (error != null) { Say(error, at); return; }
            if (go) SceneTransition.Load(GameScenes.Battle);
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
