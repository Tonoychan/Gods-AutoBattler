using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Samudra Manthan event's screen (event 19), opened from its card on the Live tab. Sign-up, the call and the result come from
/// the event's state; the battlefield from its own, asked every 1.5 s while open. The server plays the battle; this only draws it and moves
/// the squads between two answers. The World Map's squads fight.</summary>
public class SamudraManthanScreen
{
    public const string Type = "samudraManthan";
    const float FieldSeconds = 1.5f, StateSeconds = 15f, CallMinutes = 10f, Unit = 1.5f;   // Unit: map units to the 2400 x 1080 map
    static readonly (string, string)[] Roads = { ("base0", "b1"), ("base0", "b2"), ("b1", "b3"), ("b2", "b4"), ("b3", "temple"), ("b4", "temple"), ("b3", "b5"), ("b4", "b6"), ("base1", "b5"), ("base1", "b6") };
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
    readonly Dictionary<string, ManthanSiteView> sites = new Dictionary<string, ManthanSiteView>();
    readonly Dictionary<string, Image> dots = new Dictionary<string, Image>();
    readonly List<ManthanSquadView> marchers = new List<ManthanSquadView>();
    readonly List<GameObject> made = new List<GameObject>();
    string drawnFor;                     // the battle the places were made for
    string target;                       // the open card: a place, "pot" or "squad:id"
    int picked = -1;

    public Action OpenShop;
    public bool IsOpen => v.gameObject.activeSelf;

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
            v.callout.Say("Points: take buildings and hold them,\nempty depots, beat squads,\nand carry the Amrit pot to your base.\n\nFirst 5 minutes: no fights between players.\nAfter 30 minutes: the Amrit pot appears.\nLast 15 minutes: the temple opens, points double.\n\nYour World Map squads fight.\nA beaten squad is back after 90 seconds.\nBots fill empty seats. A made-up alliance\nas the rival means smaller rewards.", At(v.how));
            v.callout.seconds = usual;
        });
        v.enter.onClick.AddListener(EnterField);
        v.take.onClick.AddListener(Take);
        v.cardClose.onClick.AddListener(CloseCard);
        v.march.onClick.AddListener(March);
        v.call.onClick.AddListener(CallAllies);
        v.pot.onClick.AddListener(() => OpenCard("pot"));
        for (int i = 0; i < v.squads.Length; i++)
        {
            int n = i;
            v.squads[i].action.onClick.AddListener(() => SquadAction(n));
            v.squads[i].edit.onClick.AddListener(() => Edit(n, At(v.squads[n].edit)));
            v.picks[i].button.onClick.AddListener(() => { picked = n; FillCard(); });
        }
        v.memberRow.gameObject.SetActive(false);
        foreach (var t in new[] { v.baseSite, v.building, v.temple, v.depot }) t.gameObject.SetActive(false);
        v.squad.gameObject.SetActive(false);
        v.squad.way.gameObject.SetActive(false);
        v.road.gameObject.SetActive(false);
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
        LiveEvents.Refresh(true);   // the card and the red dots follow
    }

    /// <summary>A step back: the open card, then from the call, the result or the battlefield to the sign-up, then out.</summary>
    public void Back()
    {
        v.callout.Hide();
        if (v.card.activeSelf) { CloseCard(); return; }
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
            if (on != null) { fight = on; if (straight && on.started) { EnterField(); return; } Show(v.callPage); }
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
            if (!asking && Time.unscaledTime - asked > FieldSeconds) _ = AskField("");
            return;
        }
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (s == null) return;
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
        if (b.fight == null || !b.fight.Made) { v.callout.Say(b.joined ? $"Fewer than {s.min} of your alliance joined, so there is no battle." : "You didn't join this battle.", At(v.battles[i].action)); return; }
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
        v.signSub.text = !string.IsNullOrEmpty(s.note) ? s.note : !s.open ? "The bots of both sides fight too: come and lead your squads." : s.leader ? "You are the leader: look at the votes and set the time." : "One hour each. Vote for the time you prefer; your leader sets it.";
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
            c.joined.text = !made ? $"{Mathf.Min(team, s.max)} of {s.max} have joined, {s.min} are needed" : b.fight.over ? $"{(b.fight.won ? "Won" : "Lost")}, {b.fight.score:N0} to {b.fight.foeScore:N0}"
                : b.fight.playing ? "You play in this battle" : "You wait as a substitute";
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
            members[i].who.text = (m.me ? "You" : m.name) + (m.leader ? ", leader" : i >= s.max ? ", substitute" : "");
            members[i].power.text = $"Power {m.power:N0}";
        }
        v.teamNote.text = shown.team.Length == 0 ? "Nobody has joined yet." : $"The {s.max} strongest play. Up to {s.subs} more wait as substitutes.";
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
            c.players.text = $"{players} players";
            for (int i = 0; i < c.faces.Length; i++)
            {
                c.faces[i].gameObject.SetActive(i < best.Length);
                if (i < best.Length) Face(c.faces[i], best[i].avatar, best[i].name);
            }
            c.best.text = "Best squads: " + string.Join(", ", best.Take(3).Select(b => b.me ? "you" : b.name));
        }
        Side(v.mine, fight.mine, true, fight.power, fight.players, fight.best);
        Side(v.foe, fight.foe, false, fight.foePower, fight.foes, fight.foeBest);
        v.here.text = fight.started || Utc(fight.startsUtc) - LiveEvents.Now < TimeSpan.FromMinutes(CallMinutes) ? $"{fight.here} of your {fight.players} are here" : "Come back a few minutes before it starts";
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
        var (reply, error) = await WorldServer.ManthanFieldAsync("", f.id);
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
        int[] did = { f.buildings, f.beaten, f.depots, f.pots };
        for (int i = 0; i < 4; i++) v.did[i].text = did[i].ToString();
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
        field = null;
        Show(v.fieldPage);
        CloseCard();
        await AskField("");
    }

    async Task<bool> AskField(string step, int squad = 0, string to = null, string loadout = null, RectTransform at = null)
    {
        if (asking && step == "" || fight == null) return false;
        while (asking) await Task.Yield();   // an order waits for the look that is on its way
        asking = true;
        asked = Time.unscaledTime;
        string id = fight.id;
        try
        {
            var (reply, error) = await WorldServer.ManthanFieldAsync(step, id, squad, to, loadout);
            if (v == null || !IsOpen || !v.fieldPage.activeSelf || fight.id != id) return false;
            if (reply?.field == null) { v.callout.Say(error, at ?? At(v.clock)); return false; }
            field = reply.field;
            answered = Time.unscaledTime;
            if (field.over) { End(); return true; }
            DrawField();
            return true;
        }
        finally { asking = false; }
    }

    async void End()
    {
        var (reply, _) = await WorldServer.ManthanAsync("");
        if (v == null || !IsOpen || reply?.state == null) return;
        s = reply.state;
        var f = s.battles.Select(b => b.fight).FirstOrDefault(x => x != null && x.Made && x.id == fight.id);
        if (f != null) ShowEnd(f);
    }

    /// <summary>The battle's second now, between two answers.</summary>
    float T => field.t + Mathf.Min(Time.unscaledTime - answered, 5f);
    float X(float x) => field.side == 0 ? x : 1600f - x;   // everybody's own base is on the left
    Vector2 Map(float x, float y) => new Vector2(X(x) * Unit, -y * Unit);
    bool Ours(int owner) => owner == field.side;
    Color SideColor(int owner) => owner < 0 ? v.nobody : Ours(owner) ? v.us : v.them;
    WorldServer.ManthanSite Site(string id) => field.sites.FirstOrDefault(x => x.id == id);
    WorldServer.ManthanSquad Mine(int n) => field.squads.FirstOrDefault(q => q.me && q.n == n);
    static string Who(WorldServer.ManthanSquad q) => q.me ? "You" : q.name;

    Vector2 Spot(WorldServer.ManthanSquad q)
    {
        if (q.stage == "march") return Vector2.Lerp(new Vector2(q.x, q.y), new Vector2(q.toX, q.toY), q.arrive <= q.depart ? 1f : (T - q.depart) / (q.arrive - q.depart));
        var at = Site(q.stage == "in" || q.stage == "gather" ? q.at : "base" + q.side);
        return at != null ? new Vector2(at.x, at.y) : Vector2.zero;
    }

    void MakePlaces()
    {
        if (drawnFor == field.id) return;
        drawnFor = field.id;
        foreach (var go in made) UnityEngine.Object.Destroy(go);
        made.Clear();
        sites.Clear();
        dots.Clear();
        T New<T>(T template, Transform parent) where T : Component { var c = UnityEngine.Object.Instantiate(template, parent, false); c.gameObject.SetActive(true); made.Add(c.gameObject); return c; }
        foreach (var (a, b) in Roads)
            if (Site(a) is { } from && Site(b) is { } to)
            {
                var road = New(v.road, v.ways);
                road.transform.SetAsFirstSibling();
                Lay(road.rectTransform, Map(from.x, from.y), Map(to.x, to.y));
            }
        foreach (var x in field.sites.OrderBy(x => x.y))   // the lower ones stand in front
        {
            var c = New(x.kind == "base" ? v.baseSite : x.kind == "temple" ? v.temple : x.kind == "depot" ? v.depot : v.building, v.places);
            c.name = x.id;
            At(c).anchoredPosition = Map(x.x, x.y);
            sites[x.id] = c;
            string id = x.id;
            c.button.onClick.AddListener(() => TapSite(id));
            if (x.kind == "depot") continue;
            var dot = New(v.smallDot, v.smallMap);
            dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(X(x.x) / 1600f, 1f - x.y / 720f);
            dot.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            dot.rectTransform.anchoredPosition = Vector2.zero;
            dot.rectTransform.sizeDelta = Vector2.one * (x.kind == "building" ? 15f : 24f);
            dots[id] = dot;
        }
        v.smallView.SetAsLastSibling();
        v.map.anchoredPosition = Vector2.zero;
    }

    static void Lay(RectTransform line, Vector2 a, Vector2 b)
    {
        line.anchoredPosition = a;
        line.sizeDelta = new Vector2(Vector2.Distance(a, b), line.sizeDelta.y);
        line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
    }

    void DrawField()
    {
        MakePlaces();
        var (us, them) = (field.sides[field.side], field.sides[1 - field.side]);
        v.fieldMine.Set(us.emblem, us.color);
        v.fieldFoe.Set(them.emblem, them.color);
        (v.fieldMineName.text, v.fieldFoeName.text) = (us.name, them.name);
        v.fieldMineScore.text = field.score[field.side].ToString("N0");
        v.fieldFoeScore.text = field.score[1 - field.side].ToString("N0");
        v.points.text = field.points.ToString("N0");
        var news = field.news.Reverse().Take(v.news.Length).ToList();
        for (int i = 0; i < v.news.Length; i++)
        {
            v.news[i].root.SetActive(i < news.Count);
            if (i >= news.Count) continue;
            v.news[i].text.text = news[i].text;
            v.news[i].dot.color = news[i].side < 0 ? v.goldColor : Ours(news[i].side) ? new Color(0.36f, 0.64f, 0.94f) : new Color(0.94f, 0.48f, 0.43f);
        }
        foreach (var x in field.sites)
        {
            var c = sites[x.id];
            var inside = field.squads.Where(q => q.at == x.id && (q.stage == "in" || q.stage == "gather")).ToList();
            string names = inside.Count == 0 ? "" : (inside.FirstOrDefault(q => q.me) is { } me ? Who(me) : Who(inside[0])) + (inside.Count > 1 ? $" +{inside.Count - 1}" : "");
            if (dots.TryGetValue(x.id, out var dot)) dot.color = x.owner < 0 ? x.kind == "temple" ? v.goldColor : new Color(0.81f, 0.76f, 0.7f) : Ours(x.owner) ? new Color(0.36f, 0.64f, 0.94f) : new Color(0.94f, 0.48f, 0.43f);
            if (x.kind == "base") { c.label.text = Ours(x.owner) ? "Our base" : "Their base"; c.land.color = Ours(x.owner) ? new Color(0.66f, 0.78f, 0.9f) : new Color(0.91f, 0.7f, 0.67f); continue; }
            if (x.kind == "depot") { c.art.color = new Color(1f, 1f, 1f, T < x.ready ? 0.45f : 1f); c.sub.text = names; continue; }
            c.label.text = x.name;
            c.labelBack.color = SideColor(x.owner);
            c.sub.text = names != "" ? names : x.kind == "temple" && T < field.templeAt ? $"Opens in {Clock(field.templeAt - T)}" : x.guarded ? "Guardians" : "Empty";
        }
        v.pot.gameObject.SetActive(field.pot.stage == "free");
        At(v.pot).anchoredPosition = Map(field.pot.x, field.pot.y);

        var going = field.squads.Where(q => q.stage == "march").ToList();
        while (marchers.Count < going.Count)
        {
            int i = marchers.Count;
            var m = UnityEngine.Object.Instantiate(v.squad, v.squadsLayer, false);
            m.way = UnityEngine.Object.Instantiate(v.squad.way, v.ways, false);
            m.button.onClick.AddListener(() => TapSquad(m.name));
            marchers.Add(m);
        }
        for (int i = 0; i < marchers.Count; i++)
        {
            var m = marchers[i];
            bool on = i < going.Count;
            m.gameObject.SetActive(on);
            m.way.gameObject.SetActive(on);
            if (!on) continue;
            var q = going[i];
            m.name = q.id;
            m.ring.color = q.me ? v.goldColor : SideColor(q.side);
            m.who.text = Who(q);
            m.pot.SetActive(q.pot);
            m.way.color = Ours(q.side) ? new Color(0.56f, 0.76f, 1f) : new Color(1f, 0.61f, 0.56f);
            Face(m.face, string.IsNullOrEmpty(q.hero) ? q.avatar : q.hero, q.name);
        }
        MoveSquads();
        FillSquads();
        FieldClocks();
        if (v.card.activeSelf) FillCard();
    }

    void MoveSquads()
    {
        // the map covers the screen whatever its shape; what is wider can be dragged
        var view = ((RectTransform)v.scroll.transform).rect;
        float scale = Mathf.Max(view.width / 2400f, view.height / 1080f);
        if (Mathf.Abs(v.map.localScale.x - scale) > 0.001f) v.map.localScale = new Vector3(scale, scale, 1f);
        float wide = 2400f * scale, high = 1080f * scale;
        float left = Mathf.Clamp01(-v.map.anchoredPosition.x / wide), top = Mathf.Clamp01(v.map.anchoredPosition.y / high);
        v.smallView.anchorMin = new Vector2(left, Mathf.Clamp01(1f - top - view.height / high));
        v.smallView.anchorMax = new Vector2(Mathf.Clamp01(left + view.width / wide), 1f - top);
        v.smallView.offsetMin = v.smallView.offsetMax = Vector2.zero;

        for (int i = 0; i < marchers.Count; i++)
        {
            if (!marchers[i].gameObject.activeSelf || field.squads.FirstOrDefault(x => x.id == marchers[i].name) is not { } q) continue;
            var at = Spot(q);
            var here = Map(at.x, at.y);
            At(marchers[i]).anchoredPosition = here;
            Lay(marchers[i].way.rectTransform, here, Map(q.toX, q.toY));
        }
    }

    void FieldClocks()
    {
        float t = T;
        v.clock.text = Clock(t < 0 ? -t : field.length - t);
        v.phase.text = t < 0 ? "Starts in" : t < field.truce ? "No fights yet" : t < field.templeAt ? "Main fight" : "Double points";
        FillSquads();
    }

    // ---- the squads

    /// <summary>The World Map's squad: who goes when it leaves the base.</summary>
    static List<LineupEntry> Team(int n)
    {
        var copy = new PlayerLineup { entries = World.Service.Squad(n).team.ToList() };
        copy.Sanitize();
        return copy.entries;
    }

    string Status(WorldServer.ManthanSquad q, bool any)
    {
        switch (q.stage)
        {
            case "march": return q.pot ? $"Carries the pot, {Clock(q.arrive - T)}" : q.at.StartsWith("base") ? $"Going home, {Clock(q.arrive - T)}" : $"On the way, {Clock(q.arrive - T)}";
            case "in": return "Holds " + Site(q.at)?.name;
            case "gather": return $"Empties a depot, {Clock(q.until - T)}";
            case "down": return $"Back in {Clock(q.until - T)}";
            default: return any ? "Ready at the base" : "No heroes yet";
        }
    }

    void FillSquads()
    {
        for (int i = 0; i < v.squads.Length; i++)
        {
            var c = v.squads[i];
            var q = Mine(i);
            c.root.SetActive(q != null);
            if (q == null) continue;
            var team = q.stage == "base" ? Team(i) : null;
            bool any = team == null || team.Count > 0;
            Face(c.face, q.stage == "base" || q.hero == "" ? World.Service.Squad(i).team.FirstOrDefault()?.hero : q.hero, "+");
            c.status.text = Status(q, any);
            c.status.color = q.stage == "march" ? v.us : q.stage == "in" || q.stage == "gather" ? new Color(0.12f, 0.38f, 0.21f) : q.stage == "down" ? v.them : new Color(0.42f, 0.32f, 0.25f);
            bool home = q.stage == "march" && q.at.StartsWith("base");
            c.label.text = q.stage == "base" ? any ? "Send" : "Set" : q.stage == "down" ? "Resting" : home ? "Going" : "Recall";
            c.actionBack.sprite = q.stage == "base" ? v.gold : q.stage == "down" || home ? v.grey : v.teal;
        }
    }

    void SquadAction(int n)
    {
        if (field == null || Mine(n) is not { } q) return;
        var at = At(v.squads[n].action);
        if (q.stage == "base")
        {
            if (Team(n).Count == 0) { Edit(n, at); return; }
            picked = n;
            v.callout.Say($"Tap a place on the map to send squad {n + 1} there", at);
        }
        else if (q.stage == "down") v.callout.Say("A beaten squad rests before it can march again", at);
        else if (q.pot) v.callout.Say("This squad brings the Amrit pot home", at);
        else if (!(q.stage == "march" && q.at.StartsWith("base"))) _ = AskField("/recall", n, at: at);
    }

    void Edit(int n, RectTransform at)
    {
        if (field == null || Mine(n) is not { } q) return;
        if (q.stage != "base") { v.callout.Say("Change its heroes when it is at the base", at); return; }
        backToField = true;
        EventFightScreen.Reopen = Type;
        World.EditingSquad = n;
        SceneTransition.Load(GameScenes.Lineup);
    }

    // ---- a place's card

    void TapSite(string id)
    {
        if (field == null || Site(id) is not { } x) return;
        if (x.kind == "base") { v.callout.Say(Ours(x.owner) ? "Your squads start here. Bring the Amrit pot here." : "Their base can't be attacked", At(sites[id])); return; }
        OpenCard(id);
    }

    void TapSquad(string id)
    {
        if (field?.squads.FirstOrDefault(x => x.id == id) is not { } q) return;
        if (q.pot && !Ours(q.side)) { OpenCard("squad:" + id); return; }
        v.callout.Say($"{Who(q)}: power {q.power * q.hp:N0}" + (q.pot ? "\nCarries the Amrit pot home" : ""), marchers.First(m => m.name == id && m.gameObject.activeSelf).ring.rectTransform);
    }

    void OpenCard(string to)
    {
        if (field == null) return;
        v.callout.Hide();
        target = to;
        if (picked < 0 || !CanGo(picked)) picked = Enumerable.Range(0, v.picks.Length).Where(CanGo).OrderBy(i => Mine(i).stage == "base" ? 0 : 1).DefaultIfEmpty(-1).First();
        v.card.SetActive(true);
        v.bar.SetActive(false);
        v.small.SetActive(false);
        foreach (var x in sites) if (x.Value.ring != null) x.Value.ring.SetActive(x.Key == to);
        // the place moves into the free part of the screen
        v.scroll.enabled = false;
        var spot = Aim();
        float scale = v.map.localScale.x, view = ((RectTransform)v.scroll.transform).rect.width, free = view - 960f;
        float px = Map(spot.x, spot.y).x * scale + v.map.anchoredPosition.x;
        if (px > free - 150f) v.map.anchoredPosition += new Vector2(free * 0.6f - px, 0f);
        FillCard();
    }

    void CloseCard()
    {
        if (!v.card.activeSelf) return;
        v.card.SetActive(false);
        v.bar.SetActive(true);
        v.small.SetActive(true);
        foreach (var x in sites.Values) if (x != null && x.ring != null) x.ring.SetActive(false);
        v.scroll.enabled = true;   // clamps the map again
        target = null;
    }

    Vector2 Aim()
    {
        if (target == "pot") return new Vector2(field.pot.x, field.pot.y);
        if (target.StartsWith("squad:")) return field.squads.FirstOrDefault(q => q.id == target.Substring(6)) is { } prey ? Spot(prey) : Vector2.zero;
        var x = Site(target);
        return new Vector2(x.x, x.y);
    }

    bool CanGo(int n) => Mine(n) is { } q && q.stage != "down" && !q.pot && q.at != target && (q.stage != "base" || Team(n).Count > 0);

    void FillCard()
    {
        var x = Site(target);
        var prey = target.StartsWith("squad:") ? field.squads.FirstOrDefault(q => q.id == target.Substring(6)) : null;
        if (x == null && (target == "pot" ? field.pot.stage != "free" : prey is not { pot: true })) { CloseCard(); return; }   // it is gone
        int twice = T >= field.templeAt ? 2 : 1;
        var w = field.worth;
        void Boxes(string a, string av, string b, string bv) => (v.boxA.text, v.boxAValue.text, v.boxB.text, v.boxBValue.text) = (a, av, b, bv);
        var inside = new List<WorldServer.ManthanSquad>();
        if (x == null)
        {
            v.cardArt.sprite = ((Image)v.pot.targetGraphic).sprite;
            v.cardTitle.text = prey == null ? "The Amrit pot" : $"{prey.name} has the pot";
            v.cardOwner.text = prey == null ? "Free to take" : "On the way to their base";
            v.cardOwnerBack.color = prey == null ? v.nobody : v.them;
            Boxes("Bring it home", $"+{w.pot * twice} points", prey == null ? "Carried at half speed" : "Beat them and take it", prey == null ? "Can be attacked" : $"+{w.squad * twice} points");
            if (prey != null) inside.Add(prey);
            v.inside.text = prey == null ? "Whoever comes first takes it" : "Carried by";
        }
        else
        {
            inside = field.squads.Where(q => q.at == x.id && (q.stage == "in" || q.stage == "gather")).ToList();
            v.cardArt.sprite = sites[x.id].art.sprite;
            v.cardTitle.text = x.kind == "depot" ? "Point Depot" : x.name;
            bool depot = x.kind == "depot", temple = x.kind == "temple";
            v.cardOwner.text = depot ? T < x.ready ? $"Full again in {Clock(x.ready - T)}" : "Full" : temple && T < field.templeAt ? $"Opens in {Clock(field.templeAt - T)}" : x.owner < 0 ? x.guarded ? "Asura guardians" : "Nobody's" : $"Held by {field.sides[x.owner].name}";
            v.cardOwnerBack.color = SideColor(depot ? -1 : x.owner);
            if (depot) Boxes("Empty it", $"+{w.depot * twice} points", "It takes", $"{Clock(field.gather)} minutes");
            else Boxes("Take it", $"+{(temple ? w.temple : w.building) * twice} points", "Hold it", $"+{(temple ? w.templeMinute : w.buildingMinute) * twice} a minute");
            v.inside.text = inside.Count == 0 ? x.guarded ? $"Beat the guardians: +{w.guardian * twice}" : "Nobody is inside" : $"Inside: {inside.Count} squad{(inside.Count == 1 ? "" : "s")}";
        }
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
            r.value.color = SideColor(q.side);
        }
        for (int i = 0; i < v.picks.Length; i++)
        {
            var p = v.picks[i];
            var q = Mine(i);
            p.root.SetActive(q != null);
            if (q == null) continue;
            bool can = CanGo(i), home = q.stage == "base";
            Face(p.face, home || q.hero == "" ? World.Service.Squad(i).team.FirstOrDefault()?.hero : q.hero, "+");
            p.status.text = home && can ? $"Power {World.Service.SquadPower(i):N0}" : q.at == target && q.stage != "base" ? q.stage == "march" ? "Goes there" : "Is there" : Status(q, Team(i).Count > 0);
            p.fade.alpha = can ? 1f : 0.5f;
            p.back.color = i == picked && can ? v.goldColor : v.cardColor;
        }
        bool ok = picked >= 0 && CanGo(picked);
        v.marchBack.sprite = ok ? v.gold : v.grey;
        v.marchLabel.text = ok ? "March: " + Clock(Vector2.Distance(Spot(Mine(picked)), Aim()) / field.speed) : "Pick a squad";
    }

    async void March()
    {
        if (field == null || target == null) return;
        var at = At(v.march);
        if (picked < 0 || !CanGo(picked))
        {
            int empty = Enumerable.Range(0, v.picks.Length).Where(i => Mine(i)?.stage == "base" && Team(i).Count == 0).DefaultIfEmpty(-1).First();
            v.callout.Say(empty >= 0 ? $"No squad can go. Set squad {empty + 1}'s heroes: close this and tap Set." : "No squad can go there now", at);
            return;
        }
        int n = picked;
        if (await AskField("/send", n, target, Mine(n).stage == "base" ? SquadLoadoutWrap.Json(Team(n)) : null, at)) { picked = -1; CloseCard(); }
    }

    void CallAllies()
    {
        if (field == null || target == null) return;
        string where = target == "pot" ? "the Amrit pot" : target.StartsWith("squad:") ? "the squad with the Amrit pot" : Site(target).kind == "depot" ? "a depot" : Site(target).name;
        bool sent = ShardChatSync.TrySendAlliance(field.sides[field.side].tag, $"Samudra Manthan: come to {where}!");
        v.callout.Say(sent ? "Your alliance chat has the call" : "The chat isn't connected", At(v.call));
    }
}
