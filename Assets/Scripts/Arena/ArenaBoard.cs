using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The Arena tab on the Events screen (ArenaPageView in the Events prefab, Design board "Arena"). Left: you, attacks
/// left, the defence lineup, hero of the week. Middle: up to three challengers near your rank, the battle log.
/// Right: the weekly ranking (pooled rows, your row in cream).
/// </summary>
public class ArenaBoard
{
    readonly ArenaPageView v;
    readonly Transform popupRoot;
    readonly CalloutView callout;
    readonly List<PvpRowView> rows = new List<PvpRowView>();
    readonly List<LogRowView> logs = new List<LogRowView>();
    readonly List<string> rivals = new List<string>();
    readonly string[] shown;
    bool scrolled;

    public ArenaBoard(ArenaPageView view, Transform popupRoot, CalloutView callout)
    {
        v = view;
        this.popupRoot = popupRoot;
        this.callout = callout;
        // the server's Arena answers later: draw it again then (only while this board is on screen)
        Arena.Changed += () => { if (v != null && v.gameObject.activeInHierarchy) Refresh(); };
        shown = new string[v.rivals.Length];
        v.setLineup.onClick.AddListener(Edit);
        v.rewards.onClick.AddListener(ShowRewards);
        if (v.reroll != null) v.reroll.onClick.AddListener(() =>
        {
            if (Arena.Reroll()) Refresh();
            else Say("Nobody else is near your rank right now.", (RectTransform)v.reroll.transform);
        });
        for (int i = 0; i < v.rivals.Length; i++)
        {
            int k = i;
            v.rivals[i].button.onClick.AddListener(() => OnFight(k));
        }
    }

    /// <summary>Opening the tab again scrolls the ranking back to your row.</summary>
    public void Opened() => scrolled = false;

    public void Refresh()
    {
        bool locked = !BlueprintEvents.ArenaLive || !TownFeatures.IsUnlocked(TownFeatures.Arena);
        if (v.lockedCover != null)
        {
            v.lockedCover.SetActive(locked);
            v.lockedText.text = !BlueprintEvents.ArenaLive
                ? "Arena is offline."
                : $"Arena unlocks at Town Hall {TownFeatures.RequiredTownHall(TownFeatures.Arena)}";
        }
        if (!locked && Arena.ServerMode) ClaimServerChest();
        var chest = locked ? null : Arena.ClaimChest();   // no weekly rewards before the Arena opens
        if (chest != null && chest.Count > 0 && popupRoot != null)
            RewardsPopup.Show(popupRoot, RewardItem.Merge(chest), "Arena rewards");

        var cat = GameCatalog.Instance;
        var board = Arena.Ranked();
        int me = -1;
        for (int i = 0; i < board.Count; i++)
            if (board[i] != null && board[i].player) { me = i; break; }
        var mine = me >= 0 ? board[me] : null;

        // you
        v.you.Show(mine != null && cat != null ? cat.Hero(mine.hero) : null, true, PvpUi.Initial(PlayerProfile.Name));
        v.youName.text = PlayerProfile.Name;
        v.youRank.text = me >= 0 ? $"Rank #{me + 1} · {Arena.PlayerPoints()} pts" : $"{Arena.PlayerPoints()} pts";
        int left = Arena.AttacksLeft();
        for (int i = 0; i < v.attackPips.Length; i++)
            v.attackPips[i].color = i < left ? PvpUi.Gold : PvpUi.Line;

        // defence
        var team = Arena.TeamHeroes();
        PvpUi.FillTeam(v.defence, team);
        int myPower = Arena.DefenceEmpty() ? 0 : Arena.DefencePower();
        v.defencePower.text = "Power " + myPower.ToString("N0");
        // one lineup does both jobs: it attacks your challengers and defends when others attack you
        bool empty = Arena.DefenceEmpty();
        v.defenceWarning.text = empty ? "No lineup set. Attacks on you are losses." : "This team attacks and defends.";
        v.defenceWarning.color = empty ? PvpUi.Red : PvpUi.InkSoft;

        // hero of the week
        var hero = Arena.FeaturedHero();
        v.heroArt.sprite = hero != null ? HeroMenuArt.Portrait(hero) : null;
        v.heroArt.enabled = v.heroArt.sprite != null;
        v.heroName.text = hero != null ? hero.displayName : "Hero of the week";
        bool owned = hero != null && PlayerInventory.Current != null && PlayerInventory.Current.OwnsHero(hero.name);
        v.heroNote.text = owned ? "Finish in the top 10 for 10 of their shards." : "Finish in the top 10 to win this hero.";

        // challengers
        Arena.Rivals(rivals);
        for (int i = 0; i < v.rivals.Length; i++)
        {
            var card = v.rivals[i];
            Arena.Fighter f = null;
            if (i < rivals.Count)
                for (int j = 0; j < board.Count; j++)
                    if (board[j] != null && board[j].id == rivals[i]) { f = board[j]; shown[i] = f.id; break; }
            card.gameObject.SetActive(f != null);
            if (f == null) { shown[i] = null; continue; }
            int rank = board.IndexOf(f) + 1;
            card.face.Show(cat != null ? cat.Hero(f.hero) : null, true, PvpUi.Initial(f.name));
            PlayerCardPopup.TapPerson(card.face, f.player, f.id, f.name, f.hero, "", f.power, Arena.Uses(f));
            card.title.text = f.name;
            card.sub.text = $"Rank #{rank} · {f.points} pts";
            card.power.text = "Power " + PvpUi.Short(f.power);
            card.power.color = f.power > myPower * 1.1f ? PvpUi.Red : f.power < myPower * 0.9f ? PvpUi.Green : PvpUi.InkSoft;
            card.button.interactable = left > 0;
            card.buttonLabel.text = left > 0 ? "Fight" : "No attacks";
        }
        v.rivalsEmpty.gameObject.SetActive(rivals.Count == 0);

        // log
        PvpUi.FillLog(logs, v.logTemplate, Arena.RecentLines(5), "No fights yet this week.");

        // ranking
        int skip = PvpUi.FillPodium(v.podium, board.Count, i => (board[i].name, board[i].hero, board[i].player, board[i].points + " pts"));
        for (int i = 0; i < skip; i++) PlayerCardPopup.TapPerson(v.podium[i].face, board[i].player, board[i].id, board[i].name, board[i].hero, "", board[i].power, Arena.Uses(board[i]));
        PvpUi.Pool(rows, v.rowTemplate, board.Count - skip);
        for (int i = skip; i < board.Count; i++)
        {
            var f = board[i];
            PvpUi.FillRow(rows[i - skip], i + 1, f.name, f.hero, f.player, f.points + " pts");
            PlayerCardPopup.TapPerson(rows[i - skip].face, f.player, f.id, f.name, f.hero, "", f.power, Arena.Uses(f));
        }
        if (!scrolled)
        {
            scrolled = true;
            PvpUi.ScrollTo(v.boardScroll, me - skip, 76f);   // on the podium: no scroll needed
        }
    }

    void ShowRewards()
    {
        var tiers = Arena.RewardTiers(out int mine);
        var hero = Arena.FeaturedHero();
        TierRewards.Show(popupRoot, "Weekly chest", "Your rank when the week ends picks your chest. It goes to your Mail.",
            $"{(hero != null ? $"Hero of the week: {hero.displayName} (top 10) · " : "")}Week ends in {Arena.Countdown()}",
            tiers, mine, $"YOU: #{Arena.PlayerRank()}");
    }

    bool claiming, fighting;

    /// <summary>A finished week's chest the server keeps: claimed when the board shows, its rewards in a popup.</summary>
    async void ClaimServerChest()
    {
        if (claiming || Arena.ChestsWaiting == 0) return;
        claiming = true;
        try
        {
            await SaveSync.DrainAsync();
            var (reply, error) = await WorldServer.ArenaChestAsync();
            if (reply?.claim?.wallet == null) { if (error != null) Debug.LogWarning("Arena chest: " + error); return; }
            SaveSync.ApplyGachaSummon(reply.claim);
            var items = WorldServer.ToRewardItems(reply.claim.results);
            if (items.Count > 0 && popupRoot != null) RewardsPopup.Show(popupRoot, RewardItem.Merge(items), "Arena rewards");
        }
        finally { claiming = false; Arena.RefreshServer(); }
    }

    /// <summary>An attack on the server: it fights, the Battle scene plays its record (as the Tower's).</summary>
    async void ServerFight(string id, RectTransform at)
    {
        if (fighting) return;
        fighting = true;
        try
        {
            if (Arena.AttacksLeft() <= 0)
            {
                var (bought, buyErr) = await WorldServer.ArenaExtraAttackAsync();
                if (bought == null) { Say(buyErr == "Extra fights are disabled" ? "No attacks left today." : buyErr ?? "No attacks left today.", at); return; }
                Arena.TakeServer(bought);
            }
            var (reply, error) = await WorldServer.ArenaFightAsync(id);
            if (reply == null) { Say(error ?? "The fight didn't start", at); return; }
            Quests.Report(Quests.Battle);
            if (reply.won) Quests.Report(Quests.Win);
            if (reply.emptyDefence) { Arena.TakeServer(reply.state); Say("Their defence was empty. You win.", at); return; }
            string head = reply.draw ? "DRAW" : reply.won ? "VICTORY" : "DEFEAT";
            string line = (reply.draw ? "No points" : $"{(reply.delta > 0 ? "+" : "")}{reply.delta} points") + $" · Rank #{reply.state?.rank}";
            // the board learns the result after the fight is shown (user: it gave the result away before the battle started)
            if (Replays.Watch(reply.record, false, head, line) == null)
            {
                Arena.TakeServerAfterBattle(reply.state);
                CustomBattle.ReturnToArena = true;   // Back after the fight opens the Arena again, not the Town (user)
            }
            else { Arena.TakeServer(reply.state); Say("This fight can't be shown, but it counted.", at); }
        }
        finally { fighting = false; }
    }

    void OnFight(int k)
    {
        string id = shown[k];
        if (string.IsNullOrEmpty(id)) return;
        var at = (RectTransform)v.rivals[k].button.transform;
        if (Arena.ServerMode) { ServerFight(id, at); return; }
        if (Arena.AttacksLeft() <= 0)
        {
            if (Arena.TryBuyExtraAttack(out string buyErr))
                Say("Extra fight unlocked!", at);
            else if (buyErr != null && buyErr.Contains("gems"))
                Say(buyErr, at);
            else
            {
                Say("No attacks left today.", at);
                return;
            }
        }

        bool battle = Arena.BeginFight(id, out string error);
        if (error != null) { Say(error, at); return; }
        if (battle) SceneTransition.Load(GameScenes.Battle);
        else
        {
            Say("Their defence was empty. You win.", at);
            Refresh();
        }
    }

    void Edit()
    {
        Arena.Editing = Arena.Team.Lineup;
        Pvp.Editing = Pvp.Mode.None;
        SceneTransition.Load(GameScenes.Lineup);
    }

    void Say(string msg, RectTransform at)
    {
        if (callout != null) callout.Say(msg, at);
    }
}
