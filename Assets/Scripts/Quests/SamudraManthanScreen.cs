using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Samudra Manthan event's screen (event 19), opened from its card on the Live tab. Sign-up, the call and the result come from
/// the event's state; the battlefield from its own, asked every 1.5 s while open. The server plays the battle; this only draws it, a small World
/// Map, and moves the squads between two answers. The World Map's squads fight.</summary>
public class SamudraManthanScreen
{
    public const string Type = "samudraManthan";
    const float FieldSeconds = 1.5f, StateSeconds = 15f, CallMinutes = 10f;
    const float TileX = 75f, TileY = 37.5f, NearScale = 0.8f, NamesFrom = 0.38f;   // half a tile on the map; how near it opens; from which zoom names show
    static readonly CultureInfo En = CultureInfo.InvariantCulture;

    static bool backToField;   // set while the player changes a squad in the Lineup

    readonly SamudraManthanView v;
    readonly RewardTiles winTiles, loseTiles, bestTiles, tookTiles, endTiles;
    readonly List<ManthanMemberView> members = new List<ManthanMemberView>();
    WorldServer.ManthanState s;
    WorldServer.ManthanFight fight;      // the call's, the battlefield's or the result's
    WorldServer.ManthanField field;
    bool busy, asking, decided;
    int day;                             // the battle whose team is shown
    float asked, answered, nextSecond;

    // the battlefield
    readonly Dictionary<string, ManthanSiteView> things = new Dictionary<string, ManthanSiteView>();   // castles, temples and pots by their target name
    readonly List<Image> dots = new List<Image>();
    readonly List<ManthanSquadView> marchers = new List<ManthanSquadView>();
    readonly List<ManthanMemberView> ranks = new List<ManthanMemberView>();
    readonly List<ManthanLineView> lines = new List<ManthanLineView>();
    string drawnFor;                     // the battle the map was made for
    string target;                       // the open card: a temple, "castle:id", "pot:7" or "t:x,y"
    Vector2Int tile;                     // the tapped field
    int picked = -1, chatSeen = -1;
    bool boardOpen = true;

    public Action OpenShop;
    public bool IsOpen => v.gameObject.activeSelf;

    // ---- the kingdom war's battle (KingdomWarScreen): only the battlefield, then back to the war
    Action warClosed;
    int warMine, warFoe, warWorth;   // the war points before the battle, and what it is worth
    string refused;

    /// <summary>Enters the war's battlefield. Null when it is open, else why not.</summary>
    public async Task<string> OpenWar(WorldServer.WarBattleWire battle, int mine, int foe, int worth, Action closed)
    {
        (warClosed, warMine, warFoe, warWorth) = (closed, mine, foe, worth);
        fight = new WorldServer.ManthanFight { id = battle.id, startsUtc = battle.startsUtc, opensUtc = battle.opensUtc };
        field = null;
        refused = null;
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Show(null);
        v.title.text = "Kingdom War";
        v.chip.text = "The last battle";
        if (await AskField("/enter", new WorldServer.ManthanWire { loadouts = Loadouts() }, At(v.chip))) return null;
        LeaveWar(false);
        return refused ?? "The battlefield can't be entered now";
    }

    void LeaveWar(bool tell)
    {
        var closed = warClosed;
        warClosed = null;
        v.callout.Hide();
        CloseCard();
        v.gameObject.SetActive(false);
        (field, fight) = (null, null);
        if (tell) closed?.Invoke();
    }

    public SamudraManthanScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.samudraManthan, canvasRoot, false);
        v.name = "SamudraManthan";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Back);
        v.fieldBack.onClick.AddListener(Back);
        v.tokens.onClick.AddListener(() => OpenShop?.Invoke());
        winTiles = new RewardTiles(v.winTiles, v.tilePrefab, 84f);
        loseTiles = new RewardTiles(v.loseTiles, v.tilePrefab, 84f);
        bestTiles = new RewardTiles(v.bestTiles, v.tilePrefab, 84f);
        tookTiles = new RewardTiles(v.tookTiles, v.tilePrefab, 84f);
        endTiles = new RewardTiles(v.endTiles, v.tilePrefab, 120f);
        for (int i = 0; i < v.battles.Length; i++)
        {
            int b = i;
            v.battles[i].select.onClick.AddListener(() => { day = b; FillSign(); });
            v.battles[i].action.onClick.AddListener(() => BattleAction(b));
            for (int k = 0; k < v.battles[i].slots.Length; k++)
            {
                int slot = k;
                v.battles[i].slots[k].button.onClick.AddListener(() => Vote(b, slot));
                v.battles[i].slots[k].set.onClick.AddListener(() => _ = Ask("/time", b, slot, At(v.battles[b].slots[slot].set)));
            }
        }
        v.how.onClick.AddListener(() =>
        {
            float usual = v.callout.seconds;
            v.callout.seconds = 14f;   // there is more to read
            v.callout.Say("Take Amrit pots: who arrives first has them.\nHold temples: each of the five slots pays every minute.\nBeat a castle: you take 25% of its points from pots.\n\nSmall temples and pots are open from the start,\nmedium ones after 5 minutes, the largest after 10.\nThe last 5 minutes count double.\n\nNo shields, no safe place, free teleports.\nYour World Map squads fight, those at home defend.\nYou can enter 5 minutes early to plan.", At(v.how));
            v.callout.seconds = usual;
        });
        v.enter.onClick.AddListener(EnterField);
        v.take.onClick.AddListener(Take);
        v.cardClose.onClick.AddListener(CloseCard);
        v.march.onClick.AddListener(March);
        v.call.onClick.AddListener(CallAllies);
        v.map.tapped = TapGround;
        v.map.moved = MapMoved;
        v.tileClose.onClick.AddListener(CloseCard);
        v.tileTroops.onClick.AddListener(() => OpenCard($"t:{tile.x},{tile.y}"));
        v.tileTeleport.onClick.AddListener(Teleport);
        v.tileShare.onClick.AddListener(() => { v.tileCard.SetActive(false); v.shareCard.SetActive(true); v.shareInput.text = ""; Panels(); });
        v.shareClose.onClick.AddListener(CloseCard);
        v.shareSend.onClick.AddListener(Share);
        v.chatStrip.onClick.AddListener(() => { v.chatBig.SetActive(true); chatSeen = -1; Panels(); FillChat(); });
        v.chatClose.onClick.AddListener(() => { v.chatBig.SetActive(false); Panels(); });
        v.chatSend.onClick.AddListener(SendChat);
        v.chatInput.onSubmit.AddListener(_ => SendChat());
        v.boardTab.onClick.AddListener(() => { boardOpen = !boardOpen; Panels(); });
        for (int i = 0; i < v.marchRows.Length; i++)
        {
            int n = i;
            v.marchRows[i].tap.onClick.AddListener(() => { if (Mine(n) is { } q) { var at = Spot(q); v.map.LookAt(Map(at.x, at.y), 0f, default, true); } });
            v.marchRows[i].cancel.onClick.AddListener(() => _ = AskField("/recall", new WorldServer.ManthanWire { squad = n }, At(v.marchRows[n].cancel)));
            v.picks[i].button.onClick.AddListener(() => Pick(n));
        }
        v.memberRow.gameObject.SetActive(false);
        foreach (var t in new[] { v.castle, v.temple, v.pot }) t.gameObject.SetActive(false);
        v.squad.gameObject.SetActive(false);
        v.squad.way.gameObject.SetActive(false);
        v.boardRow.gameObject.SetActive(false);
        v.chatRow.gameObject.SetActive(false);
        v.spot.gameObject.SetActive(false);
        v.ground.texture = ManthanGround.Grass();
        v.temple.shield.GetComponent<Image>().raycastTarget = false;
        v.smallDot.gameObject.SetActive(false);
        v.frameTick = Frame;
        v.gameObject.SetActive(false);
    }

    static RectTransform At(Component c) => (RectTransform)c.transform;
    static DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);
    static HeroDefinition Hero(string id) => string.IsNullOrEmpty(id) || GameCatalog.Instance == null ? null : GameCatalog.Instance.Hero(id);
    static string Clock(double seconds) { int t = Mathf.Max(0, (int)Math.Ceiling(seconds)); return t >= 3600 ? $"{t / 3600}:{t / 60 % 60:00}:{t % 60:00}" : $"{t / 60}:{t % 60:00}"; }
    static string When(string iso) => Utc(iso).ToLocalTime().ToString("dddd, HH:mm", En);
    static void Face(AvatarIconView face, string avatar, string name) => face.Show(Hero(avatar), true, string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1));

    // ---------------------------------------------------------------- open, close, ask

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        decided = false;
        Show(v.signPage);
        if (s != null) FillSign();
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        CloseCard();
        v.gameObject.SetActive(false);
        field = null;
        warClosed = null;
        LiveEvents.Refresh(true);   // the card and the red dots follow
    }

    /// <summary>A step back: the open card, then from the call, the result or the battlefield to the sign-up, then out.</summary>
    public void Back()
    {
        v.callout.Hide();
        if (CardOpen) { CloseCard(); return; }
        if (v.fieldPage.activeSelf && v.chatBig.activeSelf) { v.chatBig.SetActive(false); Panels(); return; }
        if (warClosed != null) { LeaveWar(true); return; }
        if (v.signPage.activeSelf && !v.fieldPage.activeSelf) { Close(); return; }
        Show(v.signPage);
        if (s != null) FillSign();
        Load();
    }

    void Show(GameObject page)
    {
        foreach (var p in new[] { v.signPage, v.callPage, v.endPage, v.fieldPage }) p.SetActive(p == page);
        v.frame.SetActive(page != v.fieldPage);
        nextSecond = 0f;
    }

    async void Load()
    {
        if (busy) return;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            var (reply, error) = await WorldServer.ManthanAsync("");
            if (v == null || !IsOpen) return;
            if (reply?.state == null) { v.callout.Say(error, At(v.chip)); return; }
            Take(reply.state);
        }
        finally { busy = false; }
    }

    void Take(WorldServer.ManthanState state)
    {
        s = state;
        if (fight != null) fight = s.battles.Select(b => b.fight).FirstOrDefault(f => f != null && f.Made && f.id == fight.id) ?? fight;
        if (!decided)
        {
            // straight to what matters: a battle that is on or about to start, or a reward that waits
            decided = true;
            var fights = s.battles.Select(b => b.fight).Where(f => f != null && f.Made).ToList();
            var on = fights.FirstOrDefault(f => !f.over && (Utc(f.startsUtc) - LiveEvents.Now).TotalMinutes < CallMinutes);
            var due = fights.FirstOrDefault(f => f.over && !f.paid && f.rewards != null && f.rewards.Length > 0);
            bool straight = backToField;
            backToField = false;
            if (on != null) { fight = on; if (straight && on.came) { EnterField(); return; } Show(v.callPage); }
            else if (due != null) { ShowEnd(due); return; }
        }
        if (v.signPage.activeSelf) FillSign();
        else if (v.callPage.activeSelf) FillCall();
    }

    async Task<bool> Ask(string step, int battle, int slot, RectTransform at)
    {
        if (busy) return false;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.ManthanAsync(step, battle, slot);
            if (v == null || !IsOpen) return false;
            if (reply?.state == null) { v.callout.Say(error, at); return false; }
            Take(reply.state);
            return true;
        }
        finally { busy = false; }
    }

    /// <summary>Every frame: the marches glide; once a second the clocks; now and then the server.</summary>
    void Frame()
    {
        bool onField = v.fieldPage.activeSelf;
        if (onField && field != null) MoveSquads();
        if (Time.unscaledTime < nextSecond) return;
        nextSecond = Time.unscaledTime + (onField ? 0.25f : 1f);
        if (onField)
        {
            if (field != null) FieldClocks();
            if (!asking && Time.unscaledTime - asked > FieldSeconds && field != null) _ = AskField("");
            return;
        }
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (s == null || warClosed != null) return;
        SignClock();
        if (v.callPage.activeSelf) CallClock();
        if (Time.unscaledTime - asked > (v.callPage.activeSelf ? 5f : StateSeconds) && !v.endPage.activeSelf) Load();
    }

    // ---------------------------------------------------------------- sign-up

    void Vote(int battle, int slot)
    {
        day = battle;
        var at = At(v.battles[battle].slots[slot].button);
        if (s == null) return;
        if (!s.open) { v.callout.Say("Sign-up is closed", at); return; }
        _ = Ask("/vote", battle, slot, at);
    }

    void BattleAction(int i)
    {
        if (s == null || i >= s.battles.Length) return;
        day = i;
        var b = s.battles[i];
        if (s.open && (b.fight == null || !b.fight.Made)) { _ = Ask(b.joined ? "/leave" : "/join", i, 0, At(v.battles[i].action)); return; }
        if (b.fight == null || !b.fight.Made) { v.callout.Say(b.joined ? $"There was no battle: fewer than {s.min} of your alliance joined, or no other alliance chose your time." : "You didn't join this battle.", At(v.battles[i].action)); return; }
        if (b.fight.over) { ShowEnd(b.fight); return; }
        fight = b.fight;
        Show(v.callPage);
        FillCall();
    }

    void SignClock()
    {
        string left = LiveEvents.Left(Utc(s.closesUtc));
        if (v.signPage.activeSelf) v.chip.text = s.open ? "Sign-up closes in " + left : "Sign-up is closed";
        v.closes.text = s.open ? "Sign-up closes in " + left : "Sign-up is closed";
    }

    void FillSign()
    {
        v.title.text = s.name;
        v.signTitle.text = s.battles.Length == 2 ? "Two battles this weekend" : "This week's battle";
        v.signSub.text = !string.IsNullOrEmpty(s.note) ? s.note : !s.open ? $"Come {s.early / 60} minutes early: the first {s.max} to enter play." : s.leader ? "You are the leader: look at the votes and set the time." : $"{s.minutes} minutes each. Vote for the time you prefer; your leader sets it.";
        v.closesHint.text = s.open ? "No time set by then: most votes win" : "";
        for (int i = 0; i < v.battles.Length; i++)
        {
            var c = v.battles[i];
            c.root.SetActive(i < s.battles.Length);
            if (i >= s.battles.Length) continue;
            var b = s.battles[i];
            bool made = b.fight != null && b.fight.Made, set = b.slots.Any(x => x.set), open = s.open && !made;
            int votes = b.slots.Sum(x => x.votes);
            var date = Utc(made ? b.fight.startsUtc : b.slots[b.slots.Length / 2].startsUtc).ToLocalTime();
            c.day.text = date.ToString("dddd, d MMM", En);
            c.note.text = made ? $"Against {b.fight.foe.name}" : !s.open ? "No battle" : set ? "The time is set" : s.leader ? $"{votes} vote{(votes == 1 ? "" : "s")} so far" : "Tap to vote";
            for (int k = 0; k < c.slots.Length; k++)
            {
                var card = c.slots[k];
                card.button.gameObject.SetActive(k < b.slots.Length);
                if (k >= b.slots.Length) continue;
                var x = b.slots[k];
                bool chosen = made ? x.startsUtc == b.fight.startsUtc : x.set;
                card.back.color = chosen ? v.goldColor : v.cardColor;
                card.ring.color = x.mine ? v.mineRing : Color.clear;
                card.time.text = Utc(x.startsUtc).ToLocalTime().ToString("HH:mm", En);
                card.votes.text = $"{x.votes} vote{(x.votes == 1 ? "" : "s")}";
                card.bar.Value = votes > 0 ? x.votes / (float)votes : 0f;
                card.set.gameObject.SetActive(open && s.leader && !x.set && s.inAlliance);
                card.tagBack.gameObject.SetActive(!card.set.gameObject.activeSelf && (chosen || x.mine));
                card.tagBack.color = chosen ? new Color(0.12f, 0.38f, 0.21f) : v.us;
                card.tag.text = !chosen ? "Your vote" : x.set ? s.leader ? "Set by you" : $"Set by {b.setBy}" : "Most votes";
            }
            int team = b.team.Length;
            c.joined.text = !made ? $"{team} of {s.max} have joined, {s.min} are needed" : b.fight.over ? $"{(b.fight.won ? "Won" : "Lost")}, {b.fight.score:N0} to {b.fight.foeScore:N0}"
                : b.fight.came ? "You have a seat" : $"The first {b.fight.seats} to enter play";
            c.actionLabel.text = open ? b.joined ? "Joined" : "Join" : !made ? "No battle" : b.fight.over ? b.fight.paid || b.fight.rewards.Length == 0 ? "Result" : "Reward" : "Enter";
            c.actionBack.sprite = open ? b.joined ? v.teal : v.gold : !made ? v.grey : b.fight.over && b.fight.paid ? v.teal : v.gold;
        }

        day = Mathf.Clamp(day, 0, s.battles.Length - 1);
        var shown = s.battles[day];
        v.teamTitle.text = Utc(shown.slots[0].startsUtc).ToLocalTime().ToString("dddd", En) + " team";
        v.teamPower.text = shown.power > 0 ? $"Power {shown.power:N0}" : "";
        while (members.Count < shown.team.Length)
        {
            var row = UnityEngine.Object.Instantiate(v.memberRow, v.memberRow.transform.parent, false);
            members.Add(row);
        }
        for (int i = 0; i < members.Count; i++)
        {
            members[i].gameObject.SetActive(i < shown.team.Length);
            if (i >= shown.team.Length) continue;
            var m = shown.team[i];
            Face(members[i].face, m.avatar, m.name);
            members[i].who.text = (m.me ? "You" : m.name) + (m.leader ? ", leader" : "");
            members[i].power.text = $"Power {m.power:N0}";
        }
        v.teamNote.text = shown.team.Length == 0 ? "Nobody has joined yet." : $"The first {s.max} to enter the battlefield play.";
        winTiles.Show(WorldServer.EventRewardWire.Items(s.pays.win));
        loseTiles.Show(WorldServer.EventRewardWire.Items(s.pays.lose));
        bestTiles.Show(s.pays.best.Select(g => RewardItem.Gems(g)).ToList());
        tookTiles.Show(WorldServer.EventRewardWire.Items(s.pays.took));
        SignClock();
    }

    // ---------------------------------------------------------------- the call

    void FillCall()
    {
        void Side(SamudraManthanView.Side c, WorldServer.ManthanSide side, bool mine, int power, int players, WorldServer.ManthanMember[] best)
        {
            c.emblem.Set(side.emblem, side.color);
            c.name.text = side.name;
            c.tag.text = mine ? $"Your alliance [{side.tag}]" : $"[{side.tag}]";
            c.power.text = $"Power {power:N0}";
            c.players.text = $"{players} joined";
            for (int i = 0; i < c.faces.Length; i++)
            {
                c.faces[i].gameObject.SetActive(i < best.Length);
                if (i < best.Length) Face(c.faces[i], best[i].avatar, best[i].name);
            }
            c.best.text = "Best squads: " + string.Join(", ", best.Take(3).Select(b => b.me ? "you" : b.name));
        }
        Side(v.mine, fight.mine, true, fight.power, fight.players, fight.best);
        Side(v.foe, fight.foe, false, fight.foePower, fight.foes, fight.foeBest);
        v.here.text = LiveEvents.Now >= Utc(fight.opensUtc) ? $"{fight.here} of {fight.seats} seats are taken" : $"Opens at {Utc(fight.opensUtc).ToLocalTime().ToString("HH:mm", En)}";
        CallClock();
    }

    void CallClock()
    {
        var starts = Utc(fight.startsUtc);
        var left = starts - LiveEvents.Now;
        v.chip.text = $"{When(fight.startsUtc)} to {Utc(fight.endsUtc).ToLocalTime().ToString("HH:mm", En)}";
        v.callLabel.text = left > TimeSpan.Zero ? "The battle starts in" : "The battle is on, it ends in";
        v.callClock.text = left.TotalHours >= 1 ? LiveEvents.Left(starts) : Clock((left > TimeSpan.Zero ? left : Utc(fight.endsUtc) - LiveEvents.Now).TotalSeconds);
    }

    // ---------------------------------------------------------------- the result

    async void ShowEnd(WorldServer.ManthanFight f)
    {
        fight = f;
        Show(v.endPage);
        var (reply, error) = await WorldServer.ManthanFieldAsync("", new WorldServer.ManthanWire { id = f.id });
        if (v == null || !IsOpen || !v.endPage.activeSelf) return;
        if (reply?.field == null) { v.callout.Say(error, At(v.chip)); return; }
        FillEnd(reply.field);
    }

    void FillEnd(WorldServer.ManthanField f)
    {
        v.title.text = fight.won ? "Victory" : "Defeat";
        v.chip.text = When(fight.startsUtc);
        v.endHead.text = fight.won ? "Your alliance won!" : $"{fight.foe.name} won";
        v.endScore.text = $"{fight.score:N0} to {fight.foeScore:N0} points";
        (v.mineName.text, v.mineScore.text) = (fight.mine.name, fight.score.ToString("N0"));
        (v.foeName.text, v.foeScore.text) = (fight.foe.name, fight.foeScore.ToString("N0"));
        Team(v.mineRows, f.side);
        Team(v.foeRows, 1 - f.side);
        void Team(SamudraManthanView.Row[] rows, int side)
        {
            var all = f.players.Where(p => p.side == side).Select((p, i) => (p, rank: i + 1)).ToList();
            var shown = all.Take(rows.Length).ToList();
            int me = all.FindIndex(x => x.p.me);
            if (me >= rows.Length) shown[rows.Length - 1] = all[me];   // the player's own line is always there
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].root.SetActive(i < shown.Count);
                if (i >= shown.Count) continue;
                var (p, rank) = shown[i];
                rows[i].rank.text = rank.ToString();
                Face(rows[i].face, p.avatar, p.name);
                rows[i].name.text = p.me ? "You" : p.name;
                rows[i].value.text = p.points.ToString("N0");
                rows[i].back.color = p.me ? v.goldColor : v.cardColor;
            }
        }
        int[] did = { f.took, f.beaten, f.castles, f.held };
        for (int i = 0; i < 4; i++) v.did[i].text = did[i].ToString("N0");
        endTiles.Show(WorldServer.EventRewardWire.Items(fight.rewards));
        v.bestBox.SetActive(fight.place > 0);
        if (fight.place > 0) v.bestText.text = $"{(fight.place == 1 ? "First" : fight.place == 2 ? "Second" : "Third")} of your side, bots not counted: gems on top";
        v.xp.text = fight.rewards.Length == 0 ? "You didn't come to this battle." : $"Your alliance got {fight.xp:N0} alliance XP.";
        v.take.gameObject.SetActive(!fight.paid && fight.rewards.Length > 0);
        var next = s?.battles.Select(b => b.fight).FirstOrDefault(x => x != null && x.Made && !x.over && x.id != fight.id);
        v.next.text = next != null ? $"Next battle: {When(next.startsUtc)}" : "";
    }

    async void Take()
    {
        if (busy) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.ManthanRewardAsync(fight.id);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, At(v.take)); return; }
            s = reply.state;
            fight.paid = true;
            v.take.gameObject.SetActive(false);
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), s.name);
            LiveEvents.TakeRewards();
            LiveEvents.Refresh(true);
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- the battlefield

    async void EnterField()
    {
        if (fight == null) return;
        if (LiveEvents.Now < Utc(fight.opensUtc)) { v.callout.Say($"The battlefield opens {Utc(fight.opensUtc).ToLocalTime().ToString("HH:mm", En)}", At(v.enter)); return; }
        field = null;
        // a seat, and the lineups that defend the castle while they are at home
        var body = new WorldServer.ManthanWire { loadouts = Loadouts() };
        if (!await AskField("/enter", body, At(v.enter))) return;
        fight.came = true;
    }

    string[] Loadouts() => Enumerable.Range(0, v.picks.Length).Select(i => Team(i) is { Count: > 0 } team ? SquadLoadoutWrap.Json(team) : "").ToArray();

    async Task<bool> AskField(string step, WorldServer.ManthanWire body = null, RectTransform at = null)
    {
        if (asking && step == "" || fight == null) return false;
        while (asking) await Task.Yield();   // an order waits for the look that is on its way
        asking = true;
        asked = Time.unscaledTime;
        body ??= new WorldServer.ManthanWire();
        body.id = fight.id;
        try
        {
            var (reply, error) = await WorldServer.ManthanFieldAsync(step, body);
            if (v == null || !IsOpen || fight?.id != body.id || step != "/enter" && !v.fieldPage.activeSelf) return false;
            if (reply?.field == null) { refused = error; v.callout.Say(error, at ?? At(v.clock)); return false; }
            float was = answered > 0f && field != null ? T : -999f;
            field = reply.field;
            clockBase = Mathf.Abs(was - field.t) < 3f ? Mathf.Max(was, field.t) : field.t;   // on from where it was, forward to catch up; a big gap snaps
            answered = Time.unscaledTime;
            if (field.over) { End(); return true; }
            if (step == "/enter") { Show(v.fieldPage); CloseCard(); v.chatBig.SetActive(false); }
            DrawField();
            return true;
        }
        finally { asking = false; }
    }

    async void End()
    {
        if (warClosed != null) { LeaveWar(true); return; }
        var (reply, _) = await WorldServer.ManthanAsync("");
        if (v == null || !IsOpen || reply?.state == null) return;
        s = reply.state;
        var f = s.battles.Select(b => b.fight).FirstOrDefault(x => x != null && x.Made && x.id == fight.id);
        if (f != null) ShowEnd(f);
    }

    /// <summary>The battle's second now, between two answers.</summary>
    /// <summary>The field's clock in seconds, running on between answers. It never goes back: the server's t is whole seconds and a little old
    /// when it arrives, so taking it as it is pulled every squad back on its way at each answer (user: they moved like a rubber band).</summary>
    float T => clockBase + Mathf.Min(Time.unscaledTime - answered, 10f);
    float clockBase;
    bool Ours(int side) => side == field.side;
    WorldServer.ManthanTemple Temple(string id) => field.temples.FirstOrDefault(x => x.id == id);
    WorldServer.ManthanPlayer Owner(string at) => at != null && at.StartsWith("castle:") ? field.players.FirstOrDefault(p => p.id == at.Substring(7)) : null;
    WorldServer.ManthanPot Pot(string at) => at != null && at.StartsWith("pot:") ? field.pots.FirstOrDefault(p => at == "pot:" + p.id) : null;
    WorldServer.ManthanPlayer Me => field.players.FirstOrDefault(p => p.me);
    WorldServer.ManthanSquad Mine(int n) => field?.squads.FirstOrDefault(q => q.me && q.n == n);
    List<WorldServer.ManthanSquad> Inside(string temple) => field.squads.Where(q => q.stage == "in" && q.at == temple).ToList();
    static string Who(WorldServer.ManthanSquad q) => q.me ? "You" : q.name;
    static string Place(int x, int y) => $"X {x} · Y {y}";

    /// <summary>A tile on the map. Everybody's own zone is on the left: the other side sees x and y swapped.</summary>
    Vector2 Map(float x, float y)
    {
        if (field.side == 1) (x, y) = (y, x);
        return new Vector2((x - y) * TileX, (x + y - (field.map - 1)) * TileY);
    }

    Vector2Int TileAt(Vector2 p)
    {
        float a = p.x / TileX, b = p.y / TileY + field.map - 1;
        int x = Mathf.RoundToInt((a + b) / 2f), y = Mathf.RoundToInt((b - a) / 2f);
        return field.side == 1 ? new Vector2Int(y, x) : new Vector2Int(x, y);
    }

    /// <summary>Where a target stands, in tiles; null when it is gone.</summary>
    Vector2? Aim(string at)
    {
        if (at == null) return null;
        if (Temple(at) is { } t) return new Vector2(t.x, t.y);
        if (Owner(at) is { } p) return new Vector2(p.x, p.y);
        if (Pot(at) is { } pot) return new Vector2(pot.x, pot.y);
        if (at.StartsWith("t:") && at.Substring(2).Split(',') is { Length: 2 } xy && int.TryParse(xy[0], out int x) && int.TryParse(xy[1], out int y)) return new Vector2(x, y);
        return null;
    }

    Vector2 Spot(WorldServer.ManthanSquad q)
    {
        if (q.stage == "march") return Vector2.Lerp(new Vector2(q.x, q.y), new Vector2(q.toX, q.toY), q.arrive <= q.depart ? 1f : (T - q.depart) / (q.arrive - q.depart));
        if (q.stage == "camp") return new Vector2(q.toX, q.toY);
        return Aim(q.stage == "in" ? q.at : null) ?? (q.me && Me is { } me ? new Vector2(me.x, me.y) : Vector2.zero);
    }

    // ---- drawing

    void MakeMap()
    {
        if (drawnFor == field.id) return;
        drawnFor = field.id;
        foreach (var c in things.Values) UnityEngine.Object.Destroy(c.gameObject);
        things.Clear();
        chatSeen = -1;
        float w = field.map * TileX, h = field.map * TileY;
        v.map.content.sizeDelta = new Vector2(2f * w, 2f * h);
        v.ground.points = new[] { new Vector2(-w, 0f), new Vector2(0f, h), new Vector2(w, 0f), new Vector2(0f, -h) };
        v.ourZone.points = new[] { new Vector2(-w, 0f), new Vector2(-0.7f * w, 0.3f * h), new Vector2(-0.7f * w, -0.3f * h) };
        v.theirZone.points = new[] { new Vector2(w, 0f), new Vector2(0.7f * w, 0.3f * h), new Vector2(0.7f * w, -0.3f * h) };
        foreach (var g in new[] { v.ground, v.ourZone, v.theirZone }) g.SetVerticesDirty();
        if (Me is { } me) v.map.LookAt(Map(me.x, me.y), NearScale, new Vector2(120f, 0f));
    }

    /// <summary>The view of something on the map, made when it is new.</summary>
    ManthanSiteView Thing(string key, ManthanSiteView template, float size, HashSet<string> seen, ref bool sort)
    {
        seen.Add(key);
        if (things.TryGetValue(key, out var c)) return c;
        c = UnityEngine.Object.Instantiate(template, v.places, false);
        c.name = key;
        c.transform.localScale = Vector3.one * size;
        c.gameObject.SetActive(true);
        c.button.onClick.AddListener(() => Tap(key));
        things[key] = c;
        sort = true;
        return c;
    }

    static float Size(Vector3 sizes, string size) => size == "small" ? sizes.x : size == "medium" ? sizes.y : sizes.z;
    static readonly Color Scorched = new Color(0.6f, 0.5f, 0.47f), PotSmall = new Color(0.42f, 0.32f, 0.25f), PotLarge = new Color(0.48f, 0.25f, 0.69f), MeBack = new Color(0.69f, 0.48f, 0.12f), Shut = new Color(0.72f, 0.75f, 0.78f);

    void DrawField()
    {
        MakeMap();
        var seen = new HashSet<string>();
        bool sort = false;
        foreach (var t in field.temples)
        {
            var c = Thing(t.id, v.temple, Size(v.templeSizes, t.size), seen, ref sort);
            At(c).anchoredPosition = Map(t.x, t.y);
            bool shut = T < t.opens;
            var inside = Inside(t.id);
            int ours = inside.Count(q => Ours(q.side)), theirs = inside.Count - ours;
            c.shield.SetActive(shut);
            c.opens.transform.parent.gameObject.SetActive(shut);
            c.art.color = shut ? Shut : Color.white;
            c.label.text = t.name;
            c.labelBack.color = ours > theirs ? v.us : theirs > ours ? v.them : v.nobody;
            var first = inside.FirstOrDefault(q => q.me) ?? inside.FirstOrDefault();
            c.sub.text = shut ? "" : first == null ? "Empty" : $"{Who(first)}{(inside.Count > 1 ? $" +{inside.Count - 1}" : "")}, {inside.Count} of {field.slots}";
        }
        foreach (var p in field.players)
        {
            var c = Thing("castle:" + p.id, v.castle, p.me ? 1.15f : 1f, seen, ref sort);
            var at = Map(p.x, p.y);
            if (At(c).anchoredPosition != at) { At(c).anchoredPosition = at; sort = true; }
            c.art.color = p.burns ? Scorched : Color.white;
            c.label.text = p.me ? "You" : p.name;
            c.labelBack.color = p.me ? MeBack : Ours(p.side) ? v.us : v.them;
            c.sub.text = p.burns ? "Burning" : p.fromPots > 0 ? $"{p.fromPots:N0} from pots" : "";
        }
        foreach (var p in field.pots)
        {
            var c = Thing("pot:" + p.id, v.pot, Size(v.potSizes, p.size), seen, ref sort);
            At(c).anchoredPosition = Map(p.x, p.y);
            c.label.text = p.value.ToString("N0");
            c.labelBack.color = p.size == "small" ? PotSmall : p.size == "medium" ? v.us : PotLarge;
        }
        foreach (var gone in things.Keys.Where(k => !seen.Contains(k)).ToList()) { UnityEngine.Object.Destroy(things[gone].gameObject); things.Remove(gone); }
        if (sort)   // what is nearer stands in front
        {
            int i = 0;
            foreach (var c in things.Values.OrderByDescending(c => At(c).anchoredPosition.y)) c.transform.SetSiblingIndex(i++);
        }

        var (us, them) = (field.sides[field.side], field.sides[1 - field.side]);
        v.fieldMine.Set(us.emblem, us.color);
        v.fieldFoe.Set(them.emblem, them.color);
        (v.fieldMineName.text, v.fieldFoeName.text) = (us.name, them.name);
        v.fieldMineScore.text = field.score[field.side].ToString("N0");
        v.fieldFoeScore.text = field.score[1 - field.side].ToString("N0");
        v.points.text = field.points.ToString("N0");
        v.pointsFrom.text = $"{field.fromPots:N0} from pots";
        var news = field.news.Reverse().Take(v.news.Length).ToList();
        for (int i = 0; i < v.news.Length; i++)
        {
            v.news[i].root.SetActive(i < news.Count);
            if (i >= news.Count) continue;
            v.news[i].text.text = news[i].text;
            v.news[i].dot.color = news[i].side < 0 ? v.goldColor : Ours(news[i].side) ? new Color(0.36f, 0.64f, 0.94f) : new Color(0.94f, 0.48f, 0.43f);
        }
        DrawMarchers();
        DrawBoard();
        DrawSmall();
        FillChat();
        MapMoved();
        FieldClocks();
        Panels();
        if (v.card.activeSelf) FillCard();
    }

    void DrawMarchers()
    {
        var going = field.squads.Where(q => q.stage == "march" || q.stage == "camp").ToList();
        // the squads and their troops move, animate and change on their own canvas: the field's isn't rebuilt every frame for them (user: lags)
        if (v.squadsLayer.GetComponent<Canvas>() == null)
        {
            v.squadsLayer.gameObject.AddComponent<Canvas>();
            v.squadsLayer.gameObject.AddComponent<GraphicRaycaster>();   // a canvas of its own takes its own taps
        }
        // each squad keeps its view between answers (it was handed out again in list order every answer: every figure reloaded its art,
        // hundreds at a time, the field stuck for a second)
        var ids = new HashSet<string>(going.Select(q => q.id));
        var free = new Queue<ManthanSquadView>(marchers.Where(m => !ids.Contains(m.name)));
        var views = marchers.Where(m => ids.Contains(m.name)).GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
        foreach (var extra in marchers.Where(m => ids.Contains(m.name) && views[m.name] != m)) free.Enqueue(extra);
        foreach (var m in free) { m.gameObject.SetActive(false); m.way.gameObject.SetActive(false); m.name = ""; }
        placed.Clear();
        foreach (var q in going)
        {
            if (!views.TryGetValue(q.id, out var m))
            {
                if (free.Count > 0) m = free.Dequeue();
                else
                {
                    var made = UnityEngine.Object.Instantiate(v.squad, v.squadsLayer, false);
                    made.way = UnityEngine.Object.Instantiate(v.squad.way, v.ways, false);
                    made.button.onClick.AddListener(() => TapSquad(made.name));
                    marchers.Add(m = made);
                }
                views[q.id] = m;
            }
            m.gameObject.SetActive(true);
            m.way.gameObject.SetActive(q.stage == "march");
            m.name = q.id;
            placed.Add((m, q));
            m.ring.color = q.me ? new Color(0.96f, 0.65f, 0.14f) : Ours(q.side) ? v.us : v.them;
            m.who.text = Who(q);
            m.way.color = Ours(q.side) ? new Color(0.81f, 0.89f, 1f) : new Color(1f, 0.7f, 0.66f);
            Troop(m, q);
            if (m.face.gameObject.activeSelf) Face(m.face, string.IsNullOrEmpty(q.hero) ? q.avatar : q.hero, q.name);
        }
        MoveSquads();
    }

    // ---- a squad as its heroes walking, as on the World Map (user), not a face in a ring

    const float TroopHeight = 86f, TroopStep = 30f, TroopSide = 13f;   // a hero's height, the step between rows and to the side
    readonly Dictionary<ManthanSquadView, List<MapMarkerView>> troops = new Dictionary<ManthanSquadView, List<MapMarkerView>>();
    readonly Dictionary<MapMarkerView, HeroDefinition> showing = new Dictionary<MapMarkerView, HeroDefinition>();   // its art is loaded once a hero

    /// <summary>Up to five heroes of the squad on its ring, the leader in front, the rest in pairs behind it (MarchSquadView's rows): walking on
    /// a march, idle in camp, facing where it goes. The ring stays under their feet in the side's colour; the face shows only if no hero is known.</summary>
    void Troop(ManthanSquadView m, WorldServer.ManthanSquad q)
    {
        var heroes = (q.heroes ?? new string[0]).Select(Hero).Where(h => h != null).Take(5).ToList();
        if (heroes.Count == 0 && Hero(q.hero) is { } lead) heroes.Add(lead);
        if (heroes.Count == 0 && Hero(q.avatar) is { } face) heroes.Add(face);   // nothing known of it yet: its player's avatar hero walks
        if (UiScreens.Instance.mapMarker == null || heroes.Count == 0)
        {
            m.face.gameObject.SetActive(true);
            if (troops.TryGetValue(m, out var none)) foreach (var x in none) x.gameObject.SetActive(false);
            return;
        }
        m.face.gameObject.SetActive(false);
        var ring = m.ring.rectTransform;
        ring.sizeDelta = new Vector2(120f, 44f);   // a flat ring on the ground under their feet
        if (!troops.TryGetValue(m, out var men)) troops[m] = men = new List<MapMarkerView>();
        while (men.Count < heroes.Count)
        {
            var man = UnityEngine.Object.Instantiate(UiScreens.Instance.mapMarker, ring, false);
            man.height = TroopHeight;
            foreach (var g in man.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;   // taps reach the ring (the squad's button)
            men.Add(man);
        }
        bool walking = q.stage == "march", left = q.toX < q.x;
        float back = left ? 1f : -1f;
        for (int i = 0; i < men.Count; i++)
        {
            var man = men[i];
            man.gameObject.SetActive(i < heroes.Count);
            if (i >= heroes.Count) continue;
            if (!showing.TryGetValue(man, out var had) || had != heroes[i]) { man.Show(heroes[i]); showing[man] = heroes[i]; }
            if (man.me != null) man.me.gameObject.SetActive(false);
            int row = (i + 1) / 2;
            float side = i == 0 ? 0f : i % 2 == 1 ? 1f : -1f;
            var rt = (RectTransform)man.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            float middle = back * (heroes.Count / 2) * TroopStep / 2f;   // the troop centred on its ring, not trailing off one side
            rt.anchoredPosition = new Vector2(back * row * TroopStep - middle, side * TroopSide - man.hero.rectTransform.anchoredPosition.y);   // MapMarkerView's feet stand that far over its middle
            man.Pace(walking, left);
        }
        // lower on the screen in front: the rows behind first
        foreach (var man in men.Where(x => x.gameObject.activeSelf).OrderByDescending(x => ((RectTransform)x.transform).anchoredPosition.y)) man.transform.SetAsLastSibling();
        m.who.transform.SetAsLastSibling();
    }

    /// <summary>Each shown squad view and its squad, set at each answer: the frame looks nothing up (m.name made a string a call, inside a
    /// search of all squads: thousands a frame, 65 KB of garbage, hitches; profiler 2026-12-27).</summary>
    readonly List<(ManthanSquadView m, WorldServer.ManthanSquad q)> placed = new List<(ManthanSquadView, WorldServer.ManthanSquad)>();

    void MoveSquads()
    {
        foreach (var (m, q) in placed)
        {
            var at = Spot(q);
            var here = Map(at.x, at.y);
            At(m).anchoredPosition = here + new Vector2(0f, 20f);
            if (q.stage != "march") continue;
            var line = m.way.rectTransform;
            var to = Map(q.toX, q.toY);
            line.anchoredPosition = here;
            line.sizeDelta = new Vector2(Vector2.Distance(here, to), line.sizeDelta.y);
            line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y - here.y, to.x - here.x) * Mathf.Rad2Deg);
        }
    }

    void DrawBoard()
    {
        v.boardCount.text = $"{field.players.Length} players";
        while (ranks.Count < field.players.Length)
        {
            var r = UnityEngine.Object.Instantiate(v.boardRow, v.boardRow.transform.parent, false);
            r.button.onClick.AddListener(() => GoTo("castle:" + r.name));
            ranks.Add(r);
        }
        for (int i = 0; i < ranks.Count; i++)
        {
            ranks[i].gameObject.SetActive(i < field.players.Length);
            if (i >= field.players.Length) continue;
            var p = field.players[i];
            ranks[i].name = p.id;
            ranks[i].rank.text = (i + 1).ToString();
            ranks[i].who.text = p.me ? "You" : p.name;
            ranks[i].power.text = p.points.ToString("N0");
            ranks[i].edge.color = Ours(p.side) ? new Color(0.36f, 0.64f, 0.94f) : new Color(0.94f, 0.48f, 0.43f);
            ranks[i].back.color = p.me ? new Color(1f, 0.85f, 0.47f, 0.32f) : new Color(1f, 1f, 1f, 0.1f);
            Face(ranks[i].face, p.avatar, p.name);
        }
    }

    void DrawSmall()
    {
        float k = v.smallMap.rect.width / v.map.content.rect.width;
        int n = 0;
        void Dot(Vector2 at, float size, Color color)
        {
            if (n == dots.Count) dots.Add(UnityEngine.Object.Instantiate(v.smallDot, v.smallMap, false));
            var d = dots[n++];
            d.gameObject.SetActive(true);
            d.color = color;
            d.rectTransform.anchoredPosition = at * k;
            d.rectTransform.sizeDelta = Vector2.one * size;
        }
        foreach (var p in field.pots.Where(p => p.size != "small")) Dot(Map(p.x, p.y), p.size == "large" ? 6f : 4f, p.size == "large" ? PotLarge : v.goldColor);
        foreach (var t in field.temples)
        {
            int ours = 0, theirs = 0;
            foreach (var q in Inside(t.id)) if (Ours(q.side)) ours++; else theirs++;
            Dot(Map(t.x, t.y), t.size == "big" ? 18f : t.size == "medium" ? 13f : 10f, ours > theirs ? v.us : theirs > ours ? v.them : v.nobody);
        }
        foreach (var p in field.players) Dot(Map(p.x, p.y), p.me ? 11f : 8f, p.me ? v.goldColor : Ours(p.side) ? new Color(0.36f, 0.64f, 0.94f) : new Color(0.94f, 0.48f, 0.43f));
        for (int i = n; i < dots.Count; i++) dots[i].gameObject.SetActive(false);
        v.smallView.SetAsLastSibling();
    }

    void MapMoved()
    {
        if (field == null) return;
        bool names = v.map.Scale >= NamesFrom;
        foreach (var c in things.Values) c.names.alpha = names ? 1f : 0f;
        var seen = v.map.Seen();
        float k = v.smallMap.rect.width / v.map.content.rect.width;
        v.smallView.anchoredPosition = seen.center * k;
        v.smallView.sizeDelta = seen.size * k;
    }

    void FieldClocks()
    {
        float t = T;
        v.warPill.SetActive(warClosed != null);
        if (warClosed != null)
        {
            long a = field.score[field.side], b = field.score[1 - field.side];
            int now = a + b == 0 ? warWorth / 2 : (int)Math.Round((double)warWorth * a / (a + b), MidpointRounding.AwayFromZero);
            v.warText.text = $"The war: {warMine} : {warFoe}. This battle is worth {warWorth}: <color=#FFD877>{now} : {warWorth - now} now</color>";
        }
        v.clock.text = Clock(t < 0 ? -t : field.length - t);
        string next = field.temples.Where(x => x.opens > t).OrderBy(x => x.opens).Select(x => x.size).FirstOrDefault();
        v.phase.text = t < 0 ? "Until the start" : t >= field.doubleAt ? "Double points" : next == "medium" ? "Small temples only" : next == "big" ? "Small and medium" : "Main fight";
        foreach (var x in field.temples)
            if (x.opens > t && things.TryGetValue(x.id, out var c)) c.opens.text = $"Opens in {Clock(x.opens - t)}";

        int squads = field.squads.Count(q => q.me), row = 0;
        for (int i = 0; i < v.marchRows.Length; i++)
        {
            var m = v.marchRows[i];
            var q = Mine(i);
            m.root.SetActive(q != null && q.stage != "home");
            if (q == null || q.stage == "home") continue;
            row++;
            bool down = q.stage == "down", march = q.stage == "march";
            Face(m.face, q.hero == "" ? World.Service.Squad(i).team.FirstOrDefault()?.hero : q.hero, "+");
            m.title.text = Doing(q);
            m.fill.sprite = down ? v.barBad : v.barGood;
            m.bar.SetInstant(march ? Mathf.InverseLerp(q.depart, q.arrive, t) : down ? 1f - Mathf.Clamp01((q.until - t) / 90f) : 1f);
            m.time.text = march ? Clock(q.arrive - t) : down ? Clock(q.until - t) : q.stage == "in" ? Clock(t - q.since) : "";
            m.cancel.gameObject.SetActive(!down && !(march && q.at == "home"));
        }
        v.marches.SetActive(row > 0);
        v.marchCount.text = $"{row}/{squads}";
    }

    string Doing(WorldServer.ManthanSquad q)
    {
        switch (q.stage)
        {
            case "down": return "Beaten, rests";
            case "in": return "Holds " + Temple(q.at)?.name;
            case "camp": return "Waits at " + Place((int)q.toX, (int)q.toY);
            case "home": return "At home";
        }
        if (q.at == "home") return "Coming home";
        return Temple(q.at) is { } t ? $"To {t.name}" : Owner(q.at) is { } p ? $"Attacks {p.name}" : Pot(q.at) is { } pot ? $"To a pot, {pot.value:N0}" : q.at.StartsWith("t:") ? "To " + Place((int)q.toX, (int)q.toY) : "To a pot that is gone";
    }

    bool CardOpen => v.fieldPage.activeSelf && (v.card.activeSelf || v.tileCard.activeSelf || v.shareCard.activeSelf);

    /// <summary>What shows beside what: a card hides the leaderboard and the news, the opened chat its strip.</summary>
    void Panels()
    {
        bool card = v.card.activeSelf, field = v.tileCard.activeSelf || v.shareCard.activeSelf, chat = v.chatBig.activeSelf;
        v.board.SetActive(boardOpen && !card);
        v.boardTab.gameObject.SetActive(!card);
        At(v.boardTab).anchoredPosition = new Vector2(boardOpen ? -546f : 0f, At(v.boardTab).anchoredPosition.y);
        v.boardArrow.localRotation = Quaternion.Euler(0f, 0f, boardOpen ? 180f : 0f);
        v.newsBox.SetActive(!card && this.field != null && this.field.news.Length > 0);
        v.small.SetActive(!card);
        v.chatStrip.gameObject.SetActive(!chat && !field);
        v.hint.SetActive(this.field != null && T < 0f && !card && !field && !chat);
        v.spot.gameObject.SetActive(field || card && target != null && target.StartsWith("t:"));
    }

    // ---- taps

    /// <summary>The World Map's squad: who goes when it leaves home.</summary>
    static List<LineupEntry> Team(int n)
    {
        var copy = new PlayerLineup { entries = World.Service.Squad(n).team.ToList() };
        copy.Sanitize();
        return copy.entries;
    }

    void TapGround(Vector2 p)
    {
        if (field == null) return;
        v.callout.Hide();
        tile = TileAt(p);
        if (tile.x < 0 || tile.y < 0 || tile.x >= field.map || tile.y >= field.map) { CloseCard(); return; }
        CloseCard();
        v.tileCard.SetActive(true);
        v.tileTitle.text = Place(tile.x, tile.y);
        v.shareTitle.text = "Share " + v.tileTitle.text;
        v.spot.anchoredPosition = Map(tile.x, tile.y);
        Panels();
    }

    void Tap(string key)
    {
        if (field == null) return;
        if (Owner(key) is { me: false } p && Ours(p.side)) { v.callout.Say($"{p.name}: {p.points:N0} points", At(things[key].art)); return; }
        OpenCard(key);
    }

    void TapSquad(string id)
    {
        if (field?.squads.FirstOrDefault(x => x.id == id) is { } q && marchers.FirstOrDefault(m => m.name == id && m.gameObject.activeSelf) is { } m)
            v.callout.Say($"{Who(q)}: power {q.power * q.hp:N0}\n{Doing(q)}", m.ring.rectTransform);
    }

    void GoTo(string key)
    {
        if (field == null || Aim(key) is not { } at) return;
        v.map.LookAt(Map(at.x, at.y), 0f, default, true);
        if (Owner(key) is { } p && (p.me || !Ours(p.side))) OpenCard(key);
    }

    async void Teleport()
    {
        if (field == null) return;
        if (T < field.moveAt) { v.callout.Say($"You can move again in {Clock(field.moveAt - T)}", At(v.tileTeleport)); return; }
        if (await AskField("/teleport", new WorldServer.ManthanWire { x = tile.x, y = tile.y }, At(v.tileTeleport))) CloseCard();
    }

    async void Share()
    {
        if (await AskField("/chat", new WorldServer.ManthanWire { x = tile.x, y = tile.y, text = v.shareInput.text }, At(v.shareSend))) CloseCard();
    }

    // ---- the chat

    async void SendChat()
    {
        string text = v.chatInput.text.Trim();
        if (text.Length == 0) return;
        v.chatInput.text = "";
        if (!await AskField("/chat", new WorldServer.ManthanWire { text = text }, At(v.chatSend)) && v != null) v.chatInput.text = text;
    }

    void FillChat()
    {
        var chat = field.chat;
        int last = chat.Length > 0 ? chat[chat.Length - 1].n : 0;
        if (last == chatSeen) return;
        chatSeen = last;
        static string Plain(string text) => $"<noparse>{text.Replace("</noparse>", "")}</noparse>";
        v.chatLines.text = chat.Length == 0 ? "Talk to your side here" : string.Join("\n", chat.Skip(chat.Length - 2).Select(c => $"<color=#FFD877>{Plain(c.me ? "You" : c.name)}:</color> {(c.x >= 0 ? $"<color=#8FC3FF>{Place(c.x, c.y)}</color> " : "")}{Plain(c.text)}"));
        if (!v.chatBig.activeSelf) return;
        while (lines.Count < chat.Length)
        {
            var row = UnityEngine.Object.Instantiate(v.chatRow, v.chatRow.transform.parent, false);
            int n = lines.Count;
            row.place.onClick.AddListener(() =>
            {
                if (field == null || n >= field.chat.Length) return;
                var c = field.chat[n];
                v.chatBig.SetActive(false);
                Panels();
                v.map.LookAt(Map(c.x, c.y), 0f, default, true);
            });
            lines.Add(row);
        }
        for (int i = 0; i < lines.Count; i++)
        {
            lines[i].gameObject.SetActive(i < chat.Length);
            if (i >= chat.Length) continue;
            var c = chat[i];
            bool place = c.x >= 0;
            Face(lines[i].face, c.avatar, c.name);
            lines[i].who.text = c.me ? "You" : c.name;
            lines[i].time.text = (c.t < 0 ? "-" : "") + Clock(Mathf.Abs(c.t));
            lines[i].text.text = c.text;
            lines[i].place.gameObject.SetActive(place);
            if (place) lines[i].placeText.text = Place(c.x, c.y);
            lines[i].text.rectTransform.offsetMin = new Vector2(place ? 264f : 82f, lines[i].text.rectTransform.offsetMin.y);
            lines[i].back.color = c.me ? new Color(1f, 0.85f, 0.47f, 0.3f) : new Color(1f, 1f, 1f, 0.1f);
        }
        Canvas.ForceUpdateCanvases();
        v.chatScroll.verticalNormalizedPosition = 0f;
    }

    // ---- a card

    void OpenCard(string to)
    {
        if (field == null || Aim(to) is not { } at) return;
        v.callout.Hide();
        CloseCard();
        target = to;
        if (picked < 0 || !CanGo(picked) || Mine(picked)?.stage != "home") picked = Enumerable.Range(0, v.picks.Length).Where(CanGo).OrderBy(i => Mine(i).stage == "home" ? 0 : 1).DefaultIfEmpty(-1).First();
        v.card.SetActive(true);
        if (things.TryGetValue(to, out var c)) c.ring.SetActive(true);
        else v.spot.anchoredPosition = Map(at.x, at.y);
        v.map.LookAt(Map(at.x, at.y), 0f, new Vector2(-480f, 0f), true);   // into the part the card leaves free
        FillCard();
        Panels();
    }

    void CloseCard()
    {
        if (target != null && things.TryGetValue(target, out var c)) c.ring.SetActive(false);
        target = null;
        v.card.SetActive(false);
        v.tileCard.SetActive(false);
        v.shareCard.SetActive(false);
        Panels();
    }

    bool MyCastle => Owner(target) is { me: true };
    bool CanGo(int n) => Mine(n) is { } q && q.stage != "down" && (q.at != target || q.stage == "home") && (q.stage != "home" || Team(n).Count > 0);

    void Pick(int n)
    {
        if (MyCastle || Mine(n)?.stage == "home" && Team(n).Count == 0) { Edit(n); return; }
        picked = n;
        FillCard();
    }

    void Edit(int n)
    {
        if (Mine(n) is not { } q) return;
        if (q.stage != "home") { v.callout.Say("Change its heroes when it is at home", At(v.picks[n].button)); return; }
        if (warClosed != null) { KingdomWarScreen.BackToField = true; EventFightScreen.Reopen = KingdomWarScreen.Type; }
        else { backToField = true; EventFightScreen.Reopen = Type; }
        World.EditingSquad = n;
        SceneTransition.Load(GameScenes.Lineup);
    }

    void FillCard()
    {
        if (Aim(target) is not { } aim) { CloseCard(); return; }   // it is gone
        int twice = T >= field.doubleAt ? 2 : 1;
        var temple = Temple(target);
        var owner = Owner(target);
        var pot = Pot(target);
        void Boxes(string a, string av, string b, string bv) => (v.boxA.text, v.boxAValue.text, v.boxB.text, v.boxBValue.text) = (a, av, b, bv);
        void Head(Sprite art, string title, string who, Color color) => (v.cardArt.sprite, v.cardTitle.text, v.cardOwner.text, v.cardOwnerBack.color) = (art, title, who, color);
        var inside = new List<WorldServer.ManthanSquad>();
        string note = "";
        if (temple != null)
        {
            inside = Inside(temple.id);
            int ours = inside.Count(q => Ours(q.side)), theirs = inside.Count - ours;
            Head(things[target].art.sprite, temple.name, T < temple.opens ? $"Opens in {Clock(temple.opens - T)}" : inside.Count == 0 ? "Empty" : $"We hold {ours}, they hold {theirs}", ours > theirs ? v.us : theirs > ours ? v.them : v.nobody);
            Boxes("Each slot pays", $"+{temple.minute * twice / field.slots} a minute", "All five slots", $"+{temple.minute * twice} a minute");
            v.inside.text = $"Slots: {inside.Count} of {field.slots} taken";
            bool holds = field.squads.Any(q => q.me && q.stage == "in" && q.n != picked);
            note = temple.wins >= field.winsPerTemple ? $"You have beaten {field.winsPerTemple} squads here: that is the most in one temple." : holds ? "You already hold a temple: this squad can only throw an enemy out." : theirs > 0 ? $"Your squad fights one of them and takes the slot. {field.winsPerTemple - temple.wins} wins left here." : "";
        }
        else if (owner != null)
        {
            Head(things[target].art.sprite, owner.me ? "My castle" : $"{owner.name}'s castle", field.sides[owner.side].name, Ours(owner.side) ? v.us : v.them);
            int share = owner.fromPots * field.share / 100;
            Boxes(owner.me ? "They could take" : "Beat it and take", $"{(owner.me ? "" : "+")}{share:N0} points", $"That is {field.share}% of", $"{owner.fromPots:N0} from pots");
            v.inside.text = owner.home == 0 ? "Nobody defends it" : $"Defends: {owner.home} of {owner.squads} squads at home";
            note = owner.me ? "Squads at home defend. Tap one to change its heroes." : $"Hit {owner.hits} of {field.hits}: then it goes back to its own zone. Nobody loses coins or resources.";
        }
        else if (pot != null)
        {
            Head(things[target].art.sprite, $"{char.ToUpper(pot.size[0])}{pot.size.Substring(1)} Amrit pot", "Free", v.nobody);
            Boxes("You and your alliance get", $"+{pot.value * twice:N0} points", "How to take it", "Arrive first");
            v.inside.text = "Nobody guards it";
        }
        else
        {
            Head(v.pot.art.sprite, "An empty field", Place((int)aim.x, (int)aim.y), v.nobody);
            Boxes("Your squad waits here", "Until you call it", "It can go on", "From here");
            v.inside.text = "";
        }
        v.cardArt.enabled = temple != null || owner != null || pot != null;
        v.cardNoteBox.SetActive(note != "" && inside.Count < 5);
        v.cardNote.text = note;
        for (int i = 0; i < v.insideRows.Length; i++)
        {
            var r = v.insideRows[i];
            r.root.SetActive(i < inside.Count);
            if (i >= inside.Count) continue;
            var q = inside[i];
            Face(r.face, string.IsNullOrEmpty(q.hero) ? q.avatar : q.hero, q.name);
            r.name.text = Who(q);
            r.bar.Value = q.hp;
            r.value.text = $"Power {q.power * q.hp:N0}";
            r.value.color = Ours(q.side) ? v.us : v.them;
        }
        v.sendTitle.text = MyCastle ? "My squads" : "Send a squad";
        for (int i = 0; i < v.picks.Length; i++)
        {
            var p = v.picks[i];
            var q = Mine(i);
            p.root.SetActive(q != null);
            if (q == null) continue;
            bool home = q.stage == "home", can = MyCastle ? home : CanGo(i), empty = home && Team(i).Count == 0;
            Face(p.face, home || q.hero == "" ? World.Service.Squad(i).team.FirstOrDefault()?.hero : q.hero, "+");
            p.status.text = empty ? "Tap to set heroes" : home ? $"Power {World.Service.SquadPower(i):N0}" : Doing(q);
            p.fade.alpha = can || empty ? 1f : 0.5f;
            p.back.color = i == picked && can && !MyCastle ? v.goldColor : v.cardColor;
        }
        v.march.gameObject.SetActive(!MyCastle);
        v.call.gameObject.SetActive(!MyCastle);
        bool ok = picked >= 0 && CanGo(picked);
        v.marchBack.sprite = ok ? v.gold : v.grey;
        string verb = owner != null || temple != null && inside.Any(q => !Ours(q.side)) ? "Attack" : "March";
        v.marchLabel.text = ok ? $"{verb}: {Clock(Mathf.Clamp(Vector2.Distance(Spot(Mine(picked)), aim) * field.secondsPerTile, 3f, field.maxTrip))}" : "Pick a squad";
    }

    async void March()
    {
        if (field == null || target == null) return;
        var at = At(v.march);
        if (picked < 0 || !CanGo(picked)) { v.callout.Say("Choose a squad that can go", at); return; }
        int n = picked;
        var body = new WorldServer.ManthanWire { squad = n, target = target, heroesLoadout = Mine(n).stage == "home" ? SquadLoadoutWrap.Json(Team(n)) : null };
        if (await AskField("/send", body, at)) { picked = -1; CloseCard(); }
    }

    async void CallAllies()
    {
        if (field == null || Aim(target) is not { } at) return;
        string what = Temple(target)?.name ?? (Owner(target) is { } p ? $"{p.name}'s castle" : Pot(target) is { } pot ? $"the pot of {pot.value:N0}" : "here");
        if (await AskField("/chat", new WorldServer.ManthanWire { x = (int)at.x, y = (int)at.y, text = $"Come to {what}!" }, At(v.call)) && v != null) v.callout.Say("Your side sees it in the fight chat", At(v.call));
    }
}
