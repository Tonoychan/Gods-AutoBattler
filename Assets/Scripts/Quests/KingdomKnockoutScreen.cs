using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Wire = WorldServer;

/// <summary>The Kingdom Knockout's screen (event 40), opened from its card on the Live tab, and the laurel shop, which is open all the time. The server draws, fights and
/// pays; the screen shows the sign-up, the own next opponent, or from the last 16 on the bracket.</summary>
public class KingdomKnockoutScreen
{
    public const string Type = "kingdomKnockout";
    const float RefreshSeconds = 15f;
    const int BetStep = 10, FirstBet = 50, TreeRounds = 4;

    enum Page { Main, Match, Bets, Shop }

    static bool changed;   // back from the Lineup: the team goes to the server

    readonly KingdomKnockoutView v;
    readonly RewardTiles[] prizes;
    readonly RewardTileView[] itemTiles;
    readonly List<KnockoutRowView> listRows = new List<KnockoutRowView>(), betRows = new List<KnockoutRowView>();
    readonly List<BoardRowView> prophets = new List<BoardRowView>();
    Wire.KnockoutState s;
    Wire.LaurelShopState shop;
    Page page;
    Page before;          // where the shop was opened from
    bool shopOnly;        // opened from the token shop: back closes it
    int round, slot;      // the match on its page
    int side, amount = FirstBet;   // the seed to bet on, 0 = none yet
    bool busy;
    float asked;

    public bool IsOpen => v.gameObject.activeSelf;

    public KingdomKnockoutScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.kingdomKnockout, canvasRoot, false);
        v.name = "KingdomKnockout";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Back);
        v.laurels.onClick.AddListener(ToShop);
        v.openShop.onClick.AddListener(ToShop);
        foreach (var b in new[] { v.change, v.duelChange, v.treeTeam, v.matchTeam }) b.onClick.AddListener(ChangeTeam);
        v.sign.onClick.AddListener(() => SendTeam(v.sign.transform));
        v.treeBets.onClick.AddListener(() => Go(Page.Bets));
        v.next.onClick.AddListener(() => { if (NextMatch is { } m) OpenMatch(m); });
        for (int i = 0; i < v.tree.Length; i++)
        {
            var (r, at) = TreeAt(i);
            v.tree[i].tap.onClick.AddListener(() => { if (Find(r, at) is { } m) OpenMatch(m); });
        }
        v.sideA.tap.onClick.AddListener(() => Pick(Shown?.a));
        v.sideB.tap.onClick.AddListener(() => Pick(Shown?.b));
        v.less.onClick.AddListener(() => SetAmount(amount - BetStep));
        v.more.onClick.AddListener(() => SetAmount(amount + BetStep));
        v.most.onClick.AddListener(() => SetAmount(int.MaxValue));
        v.bet.onClick.AddListener(Bet);
        v.watch.onClick.AddListener(() => Watch(Shown, v.watch.transform));
        v.prophetRewards.onClick.AddListener(() => { if (s != null) EventRanks.Show(v.transform.parent, "Best prophets", s.prophetRewards, s.prophets?.rank ?? 0, "For the laurels won with bets."); });
        foreach (var t in new[] { v.listTemplate, v.betTemplate }) t.gameObject.SetActive(false);
        v.prophetTemplate.gameObject.SetActive(false);
        prizes = v.prizes.Select(p => new RewardTiles(p.tiles, v.tilePrefab, 72f)).ToArray();
        itemTiles = new RewardTileView[v.items.Length];
        for (int i = 0; i < v.items.Length; i++) { int n = i; v.items[i].buy.onClick.AddListener(() => Buy(n)); }
        for (int i = 0; i < v.past.Length; i++) { int n = i; v.past[i].watch.onClick.AddListener(() => Watch(Past.ElementAtOrDefault(n), v.past[n].watch.transform)); }
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        shopOnly = false;
        page = Page.Main;
        Show();
        if (changed && s?.signed != false) { changed = false; SendTeam(v.timer.transform); }
        else { changed = false; Load(); }
    }

    public void OpenShop()
    {
        shopOnly = true;
        page = Page.Shop;
        Show();
        LoadShop();
    }

    void Show()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Fill();
    }

    public void Back()
    {
        v.callout.Hide();
        if (page == Page.Main || shopOnly) Close();
        else Go(page == Page.Shop ? before : Page.Main);
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        v.gameObject.SetActive(false);
        if (!shopOnly) LiveEvents.Refresh(true);
    }

    void Go(Page to) { page = to; Fill(); }

    void ToShop()
    {
        if (page == Page.Shop) return;
        before = page;
        Go(Page.Shop);
        LoadShop();
    }

    // ---------------------------------------------------------------- the server

    async void Load()
    {
        if (busy) return;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            var (reply, error) = await Wire.KnockoutAsync();
            if (v == null || !IsOpen) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.timer.transform); return; }
            s = reply.state;
            Fill();
        }
        finally { busy = false; }
    }

    async void LoadShop()
    {
        var (reply, error) = await Wire.LaurelShopAsync();
        if (v == null || !IsOpen) return;
        if (reply?.state != null) shop = reply.state;
        else if (shop == null) v.shopMessage.text = error;
        Fill();
    }

    void ChangeTeam()
    {
        if (s != null && s.signed && s.phase == "rounds" && Utc(s.locksUtc) <= LiveEvents.Now) { v.callout.Say("Teams are locked until the round is fought", (RectTransform)v.timer.transform); return; }
        changed = s?.signed == true;
        EventFightScreen.Reopen = Type;   // back to this screen
        SceneTransition.Load(GameScenes.Lineup);
    }

    async void SendTeam(Transform at)
    {
        if (busy) return;
        busy = true;
        try
        {
            var (reply, error) = await Wire.KnockoutTeamAsync(SquadLoadoutWrap.Json(TeamStripView.Lineup().entries));
            if (v == null || !IsOpen) return;
            if (reply?.state != null) s = reply.state;
            Fill();
            v.callout.Say(reply?.state != null ? "Your team is set" : error, (RectTransform)at);
        }
        finally { busy = false; }
        if (s == null) Load();
    }

    async void Bet()
    {
        if (busy || Shown is not { } m) return;
        var at = (RectTransform)v.bet.transform;
        if (side == 0) { v.callout.Say("Tap the player who will win", at); return; }
        if (s.laurels < amount) { v.callout.Say("Not enough laurels", at); return; }
        busy = true;
        try
        {
            var (reply, error) = await Wire.KnockoutBetAsync(m.round, m.slot, side, amount);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, at); return; }
            s = reply.state;
            amount = FirstBet;
            Fill();
        }
        finally { busy = false; }
    }

    async void Buy(int i)
    {
        if (busy || shop == null || i >= shop.items.Length) return;
        var item = shop.items[i];
        var at = (RectTransform)v.items[i].buy.transform;
        if (item.owned) { v.callout.Say("You have this already", at); return; }
        if (item.left <= 0) { v.callout.Say("Sold out until the next knockout", at); return; }
        if (shop.laurels < item.price) { v.callout.Say($"You need {item.price - shop.laurels:N0} more laurels", at); return; }
        busy = true;
        try
        {
            var (reply, error) = await Wire.BuyWithLaurelsAsync(item.id);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, at); return; }
            shop = reply.state;
            if (s != null) s.laurels = shop.laurels;
            Fill();
            RewardsPopup.Show(v.transform, Wire.EventRewardWire.Items(reply.rewards), item.name);
            LiveEvents.TakeRewards();
            if (item.rewards.Any(r => r.kind == "frame")) LiveEvents.Refresh(true);   // the avatar wears it
        }
        finally { busy = false; }
    }

    async void Watch(Wire.KnockoutMatch m, Transform at)
    {
        if (busy || string.IsNullOrEmpty(m?.replay)) return;
        busy = true;
        try
        {
            var record = await Replays.Load(m.replay);
            if (v == null || !IsOpen) return;
            bool own = m.a.me || m.b.me;   // else nobody's victory: the winner's name
            var cant = Replays.Watch(record, m.b.me, own ? null : $"{(m.winner == m.a.seed ? m.a : m.b).name} wins");
            if (cant == null) EventFightScreen.Reopen = Type;
            else v.callout.Say(cant, (RectTransform)at);
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- helpers

    static DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);
    static string Hour(string iso) => Utc(iso).ToLocalTime().ToString("HH:mm");
    static HeroDefinition Hero(string id) => GameCatalog.Instance != null ? GameCatalog.Instance.Hero(id) : null;

    // JsonUtility makes an empty one of a missing one
    static bool Is(Wire.KnockoutSeat p) => p != null && p.seed > 0;
    static string Who(Wire.KnockoutSeat p) => !Is(p) ? "" : p.me ? "You" : p.name;
    IEnumerable<Wire.KnockoutMatch> Bracket => s?.bracket ?? new Wire.KnockoutMatch[0];
    IEnumerable<Wire.KnockoutMatch> Mine => s?.mine ?? new Wire.KnockoutMatch[0];
    IEnumerable<Wire.KnockoutMatch> Past => Mine.Where(m => m.winner > 0).OrderBy(m => m.round);
    Wire.KnockoutMatch NextMatch => Mine.FirstOrDefault(m => m.winner == 0);
    Wire.KnockoutMatch Find(int r, int at) => Bracket.FirstOrDefault(m => m.round == r && m.slot == at);
    Wire.KnockoutMatch Shown => Find(round, slot);
    bool Early => s != null && s.phase == "signup";

    /// <summary>Which match a place of the drawn tree is: 8 + 4 + 2, the final, the third place.</summary>
    static (int round, int slot) TreeAt(int i) => i < 8 ? (4, i) : i < 12 ? (3, i - 8) : i < 14 ? (2, i - 12) : (1, i - 14);

    void OpenMatch(Wire.KnockoutMatch m)
    {
        (round, slot) = (m.round, m.slot);
        side = m.mySide;
        amount = FirstBet;
        Go(Page.Match);
    }

    void Pick(Wire.KnockoutSeat p)
    {
        if (Shown is not { canBet: true } m || !Is(p)) return;
        if (m.mySide > 0 && m.mySide != p.seed) { v.callout.Say("You bet on the other one already", (RectTransform)(m.a.seed == p.seed ? v.sideA : v.sideB).tap.transform); return; }
        side = p.seed;
        Fill();
    }

    void SetAmount(int n) { amount = n; Fill(); }

    void Tick()
    {
        FillClock();
        if (page == Page.Shop && shopOnly || s == null) return;
        bool due = s.phase != "over" && Utc(Early ? s.closesUtc : s.nextUtc) <= LiveEvents.Now;
        if (Time.unscaledTime - asked > (due ? 2f : RefreshSeconds)) Load();
    }

    void FillClock()
    {
        if (page == Page.Shop) { v.timer.text = "Open all the time"; return; }
        if (s == null) { v.timer.text = "Asking the server..."; return; }
        v.timer.text = Early ? "Sign-up closes in " + LiveEvents.Left(Utc(s.closesUtc)) : s.phase == "rounds" ? $"{s.roundName} in {LiveEvents.Left(Utc(s.nextUtc))}" : "Ends in " + LiveEvents.Left(Utc(s.endsUtc));
        if (page == Page.Match) v.betCloses.text = Shown is { canBet: true } ? "Closes in " + LiveEvents.Left(Utc(s.locksUtc)) : "";
    }

    // ---------------------------------------------------------------- drawing

    void Fill()
    {
        if (page == Page.Match && Shown == null) page = Page.Main;
        bool main = page == Page.Main && s != null, duel = main && !s.open && s.signed && !Early;
        v.signPage.SetActive(main && !s.open && !duel);
        v.duelPage.SetActive(duel);
        v.treePage.SetActive(main && s.open);
        v.matchPage.SetActive(page == Page.Match);
        v.betsPage.SetActive(page == Page.Bets);
        v.shopPage.SetActive(page == Page.Shop);
        v.title.text = page == Page.Match ? $"{Shown.title}: {Who(Shown.a)} and {Who(Shown.b)}" : page == Page.Bets ? "My bets" : page == Page.Shop ? "Laurel shop" : s?.name ?? "Kingdom Knockout";
        int have = page == Page.Shop && shop != null ? shop.laurels : s?.laurels ?? shop?.laurels ?? 0;
        v.laurelsText.text = have.ToString("N0");
        if (v.signPage.activeSelf) FillSign();
        if (duel) FillDuel();
        if (v.treePage.activeSelf) FillTree();
        if (page == Page.Match) FillMatch();
        if (page == Page.Bets) FillBets();
        if (page == Page.Shop) FillShop();
        FillClock();
    }

    static void Faces(AvatarIconView[] icons, IList<string> heroes)
    {
        for (int i = 0; i < icons.Length; i++)
        {
            bool on = heroes != null && i < heroes.Count;
            icons[i].gameObject.SetActive(on);
            if (on) icons[i].Show(Hero(heroes[i]));
        }
    }

    void FillSign()
    {
        Faces(v.team, s.signed ? s.me.heroes : TeamStripView.Lineup().entries.Select(e => e.hero).ToArray());
        v.teamPower.text = s.signed ? $"Power {s.me.power:N0}" : "Your lineup";
        string[] rules =
        {
            $"A round every {(s.roundMinutes == 60 ? "hour" : $"{s.roundMinutes} minutes")}. One fight decides a match.", $"You can change your team until {s.lockMinutes} minutes before each round.",
            "The strongest is seed 1 and meets the weakest first. Free places go to the top seeds.",
            "Until 16 players are left you see your own next opponent. Then the bracket opens for everyone" + (s.betting ? ", and the bets." : "."),
        };
        for (int i = 0; i < v.rules.Length; i++) v.rules[i].text = rules[i];
        bool can = Early && !s.signed && s.canSign;
        v.change.gameObject.SetActive(Early);
        v.sign.gameObject.SetActive(can);
        string many = $"{s.players} player{(s.players == 1 ? " is" : "s are")} in.";
        v.signNote.text = !Early ? $"{s.players} players fight. The bracket opens for everyone when 16 are left." : s.signed ? $"You are in! {many} Seeds are drawn when sign-up closes."
            : !s.canSign ? $"Opens at Town Hall {s.townHall}." : s.betting ? $"{many} Signing up brings {s.signGift} laurels to bet with." : many;
        // the sign-up, then the rounds that will be fought
        for (int i = 0; i < v.day.Length; i++)
        {
            var row = v.day[i];
            var r = i == 0 ? null : s.rounds.ElementAtOrDefault(i - 1);
            row.root.SetActive(i == 0 || r != null);
            if (i > 0 && r == null) continue;
            row.time.text = i == 0 ? Early ? "Now" : "Closed" : Hour(r.atUtc);
            row.title.text = i == 0 ? $"Sign-up, until {Utc(s.closesUtc).ToLocalTime():HH:mm} on {Utc(s.closesUtc).ToLocalTime().ToString("dddd", System.Globalization.CultureInfo.InvariantCulture)}" : r.round == 1 ? "Third place, then the final" : r.name;
            row.note.text = r != null && r.round == TreeRounds ? s.betting ? "Bracket and bets open" : "The bracket opens" : "";
            row.back.color = i == 0 && Early || r != null && !Early && r.round == s.round ? v.mine : v.card;
        }
        int from = 0;
        for (int i = 0; i < v.prizes.Length; i++)
        {
            v.prizes[i].root.SetActive(i < s.places.Length);
            if (i >= s.places.Length) continue;
            int to = s.places[i].rankUpTo;
            v.prizes[i].title.text = to == 1 ? "Winner" : to == 2 ? "Final" : to == 3 ? "Third" : to == 16 ? "Round of 16" : to == 32 ? "Round of 32" : to > 256 ? "Everyone" : from + 1 == to ? $"Place {to}" : $"Top {to}";
            prizes[i].Show(Wire.EventRewardWire.Items(s.places[i].rewards));
            from = to;
        }
    }

    void Card(KingdomKnockoutView.TeamCard c, Wire.KnockoutSeat p)
    {
        c.root.SetActive(Is(p));
        if (!Is(p)) return;
        c.face.Show(Hero(p.hero), true, p.name.Length > 0 ? p.name.Substring(0, 1).ToUpper() : "?");
        c.who.text = Who(p);
        c.sub.text = $"Seed {p.seed}" + (string.IsNullOrEmpty(p.tag) ? "" : $", [{p.tag}]");
        c.power.text = p.power.ToString("N0");
        Faces(c.heroes, p.heroes);
    }

    static Wire.KnockoutSeat Foe(Wire.KnockoutMatch m) => m == null ? null : m.a.me ? m.b : m.a;

    void FillDuel()
    {
        var m = NextMatch;
        bool outNow = s.place > 0;
        Card(v.duelMe, s.me);
        Card(v.duelFoe, Foe(m));
        v.duelWait.text = m != null ? "" : outNow ? "You are out this time. The bracket opens for everyone when 16 are left." : "You have a free place in this round. Your opponent is found when it is fought.";
        v.duelTitle.text = outNow ? $"You finished in place {s.place}" : m != null ? $"Your next match: {Hour(m.atUtc)}" : $"You are through the {s.roundName}";
        v.duelSub.text = outNow ? "Your rewards come by Mail after the final." : $"One fight decides. You can change your team until {Hour(s.locksUtc)}.";
        v.duelChange.gameObject.SetActive(!outNow);
        v.duelNote.text = $"When 16 players are left, the bracket opens{(s.betting ? " and you can bet laurels on who wins" : "")}.";
        v.duelStill.text = $"{s.still} of {s.players} still in";
        var past = Past.ToList();
        for (int i = 0; i < v.past.Length; i++)
        {
            v.past[i].root.SetActive(i < past.Count);
            if (i >= past.Count) continue;
            var p = past[i];
            bool free = !Is(p.b), won = p.winner == s.me.seed;
            v.past[i].title.text = p.title;
            v.past[i].text.text = free ? "Free place for a top seed" : $"{(won ? "You beat" : "You lost to")} {Foe(p).name}";
            v.past[i].state.text = free ? "" : won ? "Won" : "Lost";
            v.past[i].watch.gameObject.SetActive(!string.IsNullOrEmpty(p.replay));
        }
    }

    void Seat(KingdomKnockoutView.Seat c, Wire.KnockoutMatch m, Wire.KnockoutSeat p, string empty)
    {
        bool on = Is(p), out_ = on && m.winner > 0 && m.winner != p.seed;
        c.face.gameObject.SetActive(on);
        if (on) c.face.Show(Hero(p.hero), true, p.name.Length > 0 ? p.name.Substring(0, 1).ToUpper() : "?");
        c.seed.text = on ? p.seed.ToString() : "";
        c.who.text = on ? Who(p) : empty;
        c.who.color = on ? ParchmentInk : EmptyInk;
        c.who.rectTransform.offsetMin = new Vector2(on ? 92f : 18f, c.who.rectTransform.offsetMin.y);
        c.state.text = on && m.winner == p.seed && Is(m.b) ? "Won" : "";
        c.back.color = !on ? v.soon : p.me ? v.mine : v.card;
        c.fade.alpha = out_ ? 0.45f : 1f;
    }
    static readonly Color ParchmentInk = new Color(0.23f, 0.16f, 0.12f), EmptyInk = new Color(0.89f, 0.82f, 0.93f), Wire1 = new Color(0.49f, 0.35f, 0.57f), WireMine = new Color(0.96f, 0.65f, 0.14f);

    void FillTree()
    {
        int first = s.bracket.Length > 0 ? s.bracket.Max(m => m.round) : 1;
        for (int i = 0; i < v.tree.Length; i++)
        {
            var (r, at) = TreeAt(i);
            var c = v.tree[i];
            var m = Find(r, at);
            bool third = r == 1 && at == 1;
            c.root.SetActive(r <= first && !(third && (first < 2 || m == null && s.round < 2)));
            if (!c.root.activeSelf) continue;
            string time = s.rounds.FirstOrDefault(x => x.round == r) is { } round_ ? "At " + Hour(round_.atUtc) : "";
            string who = r == 1 ? third ? "Loser of a semifinal" : "Winner of a semifinal" : time;
            Seat(c.a, m, m?.a, who);
            Seat(c.b, m, m?.b, m != null ? "Free place" : who);
            foreach (var w in c.wires) w.color = m != null && m.winner > 0 && m.winner == (Is(s.me) ? s.me.seed : -1) ? WireMine : Wire1;
        }

        bool over = s.phase == "over";
        var open = Bracket.Where(m => m.round == s.round && m.winner == 0 && !m.a.me && !m.b.me).ToList();
        var final = Find(1, 0);
        v.listTitle.text = over ? "The champion" : s.betting ? "Bet on the winners" : "The next matches";
        v.listSub.text = over && final != null ? $"{(final.winner == final.a.seed ? Who(final.a) : Who(final.b))} won the knockout!" : over ? "" : s.betting ? $"Tap a match to bet laurels on who wins. You have {s.laurels:N0}." : "Tap a match to see both teams.";
        while (listRows.Count < open.Count)
        {
            var row = UnityEngine.Object.Instantiate(v.listTemplate, v.list, false);
            listRows.Add(row);
            row.tap.onClick.AddListener(() => { if (matches.TryGetValue(row, out var m)) OpenMatch(m); });
        }
        matches.Clear();
        for (int i = 0; i < listRows.Count; i++)
        {
            listRows[i].gameObject.SetActive(i < open.Count);
            if (i >= open.Count) continue;
            var m = open[i];
            matches[listRows[i]] = m;
            listRows[i].title.text = $"{m.a.name}, {m.b.name}";
            listRows[i].text.text = m.myBet > 0 ? $"{m.myBet} on {(m.mySide == m.a.seed ? m.a : m.b).name}" : m.canBet ? "Bet now" : s.betting ? "Closed" : "";
            listRows[i].back.color = m.myBet > 0 ? v.won : v.card;
        }

        var mine = NextMatch;
        v.nextBox.SetActive(s.signed);
        v.nextTitle.text = mine != null ? "Your next match" : s.place > 0 ? $"You finished in place {s.place}" : "You are through";
        var foe = Foe(mine);
        v.nextFace.gameObject.SetActive(Is(foe));
        if (Is(foe)) v.nextFace.Show(Hero(foe.hero));
        v.nextSub.rectTransform.offsetMin = new Vector2(Is(foe) ? 112f : 22f, v.nextSub.rectTransform.offsetMin.y);
        v.nextWho.text = Is(foe) ? $"{foe.name}, seed {foe.seed}" : "";
        v.nextSub.text = mine != null ? "At " + Hour(mine.atUtc) : s.place > 0 ? over ? "Your rewards came by Mail." : "Your rewards come by Mail after the final." : "Your opponent is found when this round is fought.";
        v.next.gameObject.SetActive(mine != null);
        v.treeTeam.gameObject.SetActive(s.signed && s.place == 0 && !over);
        v.treeBets.gameObject.SetActive(s.betting);
    }
    readonly Dictionary<KnockoutRowView, Wire.KnockoutMatch> matches = new Dictionary<KnockoutRowView, Wire.KnockoutMatch>();

    void FillMatch()
    {
        var m = Shown;
        Card(v.matchA, m.a);
        Card(v.matchB, m.b);
        bool own = m.a.me || m.b.me, fought = m.winner > 0, bets = !fought && !own && s.betting;
        v.betBox.SetActive(bets);
        v.resultBox.SetActive(!bets);
        v.matchTeam.gameObject.SetActive(own && !fought);
        v.watch.gameObject.SetActive(fought && !string.IsNullOrEmpty(m.replay));
        if (!bets)
        {
            var winner = m.winner == m.a.seed ? m.a : m.b;
            v.resultTitle.text = !fought ? $"The fight is at {Hour(m.atUtc)}" : !Is(m.b) ? $"{Who(m.a)} had a free place" : $"{Who(winner)} won!";
            v.resultSub.text = !fought ? own ? $"You can change your team until {Hour(s.locksUtc)}. Nobody can bet on their own match." : "Everybody can watch it afterwards."
                : m.myBet <= 0 ? "" : m.paid == 0 ? $"Your {m.myBet} laurels are lost." : $"You bet {m.myBet} laurels and got {m.paid} back.";
            return;
        }

        int most = Mathf.Max(0, Mathf.Min(s.maxBet - m.myBet, s.laurels)), least = m.myBet > 0 ? 1 : s.minBet;
        amount = Mathf.Clamp(amount, Mathf.Min(least, most), most);
        long pool = m.betA + m.betB;
        void Side(KingdomKnockoutView.Side c, Wire.KnockoutSeat p, int on)
        {
            c.back.color = side == p.seed ? v.sideOn : v.sideOff;
            c.who.text = $"{p.name} wins";
            c.sub.text = $"{on:N0} laurels bet on {p.name}";
            c.odds.text = (Math.Floor(pool * 100.0 / on) / 100).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " x";
        }
        Side(v.sideA, m.a, m.betA);
        Side(v.sideB, m.b, m.betB);
        v.splitA.anchorMax = new Vector2(pool > 0 ? m.betA / (float)pool : 0.5f, 1f);
        v.betTitle.text = m.canBet ? "Bet on the winner" : "Bets are closed";
        var picked = side == m.a.seed ? m.a : side == m.b.seed ? m.b : null;
        bool can = m.canBet && most >= Mathf.Min(least, s.maxBet - m.myBet) && most > 0;
        foreach (var b in new[] { v.less, v.more, v.most }) b.interactable = can;
        v.betAmount.text = can ? amount.ToString() : "0";
        v.bet.interactable = can;
        v.betLabel.text = picked == null ? "Bet" : m.myBet > 0 ? $"Add {amount}" : $"Bet {amount} on {picked.name}";
        int add = can ? amount : 0;
        if (picked == null) v.betGain.text = m.canBet ? "Tap the player who will win" : "";
        else
        {
            long on = (side == m.a.seed ? m.betA : m.betB) + add, gets = (long)(m.myBet + add) * (pool + add) / Math.Max(1, on);
            v.betGain.text = (m.myBet > 0 ? $"You bet {m.myBet}. " + (add > 0 ? $"With {add} more you" : "You") : "You") + $" get {gets} if {picked.name} wins";
        }
        v.betRules.text = $"Everything bet on this match goes to those who bet on the winner, shared by how much they bet. The kingdom adds its own laurels on each side. What it pays changes until {Hour(s.locksUtc)}. You can add to a bet but not take it back.";
    }

    void FillBets()
    {
        var mine = Bracket.Where(m => m.myBet > 0).OrderBy(m => m.round).ThenBy(m => m.slot).ToList();
        var paid = mine.Where(m => m.paid >= 0).ToList();
        int won = paid.Sum(m => m.paid - m.myBet);
        v.betsSub.text = paid.Count == 0 ? "" : $"{paid.Count(m => m.paid > 0)} of {paid.Count} right, {Math.Abs(won)} {(won >= 0 ? "won" : "lost")}";
        v.noBets.text = mine.Count > 0 ? "" : "No bets yet. Tap a match in the bracket.";
        while (betRows.Count < mine.Count)
        {
            var row = UnityEngine.Object.Instantiate(v.betTemplate, v.bets, false);
            betRows.Add(row);
            row.watch.onClick.AddListener(() => { if (betMatches.TryGetValue(row, out var m)) Watch(m, row.watch.transform); });
        }
        betMatches.Clear();
        for (int i = 0; i < betRows.Count; i++)
        {
            var row = betRows[i];
            row.gameObject.SetActive(i < mine.Count);
            if (i >= mine.Count) continue;
            var m = mine[i];
            betMatches[row] = m;
            var on = m.mySide == m.a.seed ? m.a : m.b;
            long pool = m.betA + m.betB, side_ = m.mySide == m.a.seed ? m.betA : m.betB;
            row.round.text = m.title.StartsWith("Match for") ? "Third place" : m.title;
            row.face.Show(Hero(on.hero));
            row.title.text = $"{Who(m.a)} against {Who(m.b)}";
            row.text.text = $"{m.myBet} on {on.name}" + (m.paid < 0 ? $", pays {m.myBet * pool / Math.Max(1, side_)} now" : m.paid > 0 ? $", paid {m.paid}" : "");
            row.state.text = m.winner == 0 ? "At " + Hour(m.atUtc) : $"{(m.winner == m.a.seed ? Who(m.a) : Who(m.b))} won";
            row.amount.text = m.paid < 0 ? m.myBet.ToString() : (m.paid - m.myBet).ToString("+0;-0;0");
            row.back.color = m.paid < 0 ? v.card : m.paid > 0 ? v.won : v.lost;
            row.watch.gameObject.SetActive(!string.IsNullOrEmpty(m.replay));
        }
        var list = s.prophets?.rows ?? new Wire.BoardRowWire[0];
        while (prophets.Count < list.Length) prophets.Add(UnityEngine.Object.Instantiate(v.prophetTemplate, v.prophets, false));
        for (int i = 0; i < prophets.Count; i++)
        {
            prophets[i].gameObject.SetActive(i < list.Length);
            if (i < list.Length) prophets[i].Show(list[i].rank, list[i].name, list[i].score, list[i].me, list[i].score.ToString("+#,0;-#,0;0"));
        }
        v.prophetsNote.text = list.Length > 0 ? "" : "Filled when the first bets are paid.";
    }
    readonly Dictionary<KnockoutRowView, Wire.KnockoutMatch> betMatches = new Dictionary<KnockoutRowView, Wire.KnockoutMatch>();

    void FillShop()
    {
        v.shopMessage.gameObject.SetActive(shop == null);
        for (int i = 0; i < v.items.Length; i++)
        {
            var c = v.items[i];
            var it = shop != null && i < shop.items.Length ? shop.items[i] : null;
            c.root.SetActive(it != null);
            if (it == null) continue;
            bool frame = it.rewards[0].kind == "frame", sold = it.left <= 0;
            c.title.text = it.name;
            c.text.text = frame ? "For your avatar" : RewardItem.Short(it.rewards[0].amount) + (it.rewards[0].kind.EndsWith("Shards") ? " shards" : " " + it.rewards[0].Item().Label);
            c.stock.text = frame ? "Only here, once" : $"{it.left} of {it.stock} left";
            c.price.text = it.owned ? "Yours" : sold ? "Sold out" : it.price.ToString("N0");
            c.coin.SetActive(!sold);
            c.price.rectTransform.offsetMin = new Vector2(sold ? 12f : 70f, c.price.rectTransform.offsetMin.y);
            c.buyImage.sprite = sold || shop.laurels < it.price ? v.buyOff : v.buyOn;
            c.fade.alpha = sold && !it.owned ? 0.65f : 1f;
            if (itemTiles[i] == null)
            {
                var t = itemTiles[i] = UnityEngine.Object.Instantiate(v.tilePrefab, c.slot, false);
                var rt = (RectTransform)t.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = Vector2.zero;
                rt.localScale = Vector3.one * (c.slot.rect.height / t.background.rectTransform.rect.height);
                if (t.label != null) t.label.gameObject.SetActive(false);
            }
            itemTiles[i].Show(it.rewards[0].Item());
        }
        int gift = s?.gift ?? 100, sign = s?.signGift ?? 100;
        string[] rules =
        {
            $"{gift} for everyone the knockout is open to, when its bracket opens.", $"{sign} more for players who signed up.", "More from bets on the right winner.",
            "They can't be bought, and they can't be changed into gems or coins.", "You keep them when the knockout is over. The shop fills up again with the next one.",
        };
        for (int i = 0; i < v.shopRules.Length; i++) v.shopRules[i].text = rules[i];
    }
}
