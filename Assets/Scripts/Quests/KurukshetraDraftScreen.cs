using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Kurukshetra Draft event's screen (event 9), opened from its card on the Live tab. The server has the run: what is offered, the
/// team, the opponent. Every step answers with the run as it is then, and its stage says which page shows. A fight comes back as a match,
/// which the Battle scene plays, and then this screen opens again.</summary>
public class KurukshetraDraftScreen
{
    public const string Type = "kurukshetraDraft";
    const int TeamSize = 5, SkillsEach = 2, MaxStar = 5;
    const float SureSeconds = 4f;

    static readonly string[] Posers = { "Kali", "Vishnu", "Lakshmi" };
    static string lastResult;   // of the fight just watched

    readonly KurukshetraDraftView v;
    readonly FormationBoard board;
    WorldServer.DraftState s;
    bool busy;
    int choice = -1, taker = -1;   // after a win: which upgrade, for whom
    int prize = -1;                // after seven wins: which hero
    float sureUntil;               // a second tap on End the run counts until then

    public Action OpenShop;
    public bool IsOpen => v.gameObject.activeSelf;

    public KurukshetraDraftScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.kurukshetraDraft, canvasRoot, false);
        v.name = "KurukshetraDraft";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        v.tokens.onClick.AddListener(() => OpenShop?.Invoke());
        v.start.onClick.AddListener(Start);
        v.fight.onClick.AddListener(Fight);
        v.stop.onClick.AddListener(Stop);
        v.confirm.onClick.AddListener(Confirm);
        v.take.onClick.AddListener(Take);
        for (int i = 0; i < v.picks.Length; i++) { int n = i; v.picks[i].pick.onClick.AddListener(() => _ = Ask(() => WorldServer.PickDraftAsync(n), At(v.picks[n].pick))); }
        for (int i = 0; i < v.shop.Length; i++) { int n = i; v.shop[i].take.onClick.AddListener(() => { choice = n; if (taker >= 0 && Cant(s.team[taker]) != null) taker = -1; FillShop(); }); }
        for (int i = 0; i < TeamSize; i++)
        {
            int n = i;
            v.team[i].button.onClick.AddListener(() => PickMate(n));
            for (int k = 0; k < SkillsEach; k++) { int m = k; v.team[i].slots[k].onClick.AddListener(() => TellSkill(n, m)); }
            v.takers[i].button.onClick.AddListener(() => PickTaker(n));
            v.overTeam[i].button.onClick.AddListener(() => { if (s == null || !s.heroPrize) return; prize = n; FillOver(); });
        }
        for (int i = 0; i < v.posers.Length; i++) v.posers[i].sprite = HeroMenuArt.Portrait(Hero(Posers[i]));
        board = new FormationBoard(v.cells, (RectTransform)v.transform, v.ghost, v.ghostFace) { tapped = PickMate, moved = Place, canMove = () => !busy };
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        if (s != null) Fill(); else ShowPage(null);
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);
    }

    static RectTransform At(Component c) => (RectTransform)c.transform;

    // ---------------------------------------------------------------- the server

    /// <summary>One call at a time; the reply's run is shown. Null when it was refused (and said why) or another call is going.</summary>
    async Task<WorldServer.DraftReply> Ask(Func<Task<(WorldServer.DraftReply reply, string error)>> call, RectTransform at)
    {
        if (busy) return null;
        busy = true;
        try
        {
            var (reply, error) = await call();
            if (reply?.state == null)
            {
                if (v == null || !IsOpen) return null;
                v.callout.Say(error, at);
                (reply, _) = await WorldServer.KurukshetraDraftAsync();   // what it is really like now
                if (reply?.state != null) s = reply.state;
                if (v != null && IsOpen && s != null) Fill();
                return null;
            }
            s = reply.state;
            (choice, taker, prize, sureUntil) = (-1, -1, -1, 0f);
            if (v == null || !IsOpen) return null;
            // a fight: the page stays as it was until the battle has been shown, else its result shows while the battle loads (user)
            if (reply.fight?.record == null) Fill();
            return reply;
        }
        finally { busy = false; }
    }

    async void Load()
    {
        if (await Ask(WorldServer.KurukshetraDraftAsync, v.chipBox) == null) return;
        if (lastResult != null) v.callout.Say(lastResult, v.chipBox);
        lastResult = null;
    }

    async void Start()
    {
        if (s == null) return;
        if (!s.free && LiveEvents.Tokens < s.tokenPrice) { v.callout.Say($"A run costs {s.tokenPrice} tokens. Other events give them.", At(v.start)); return; }
        if (await Ask(WorldServer.StartDraftAsync, At(v.start)) != null) LiveEvents.Refresh(true);   // the tokens on the pill
    }

    void Place()
    {
        FillTeam();
        string json = SquadLoadoutWrap.Json(s.team.Select(t => new LineupEntry { hero = t.hero, cell = new Vector2Int(t.x, t.y), equipped = t.skills }));
        _ = Ask(() => WorldServer.PlaceDraftAsync(json), v.chipBox);
    }

    async void Fight()
    {
        var reply = await Ask(WorldServer.FightDraftAsync, At(v.fight));
        if (reply?.fight?.record == null) return;
        lastResult = reply.fight.text;
        Quests.Report(Quests.Battle);
        if (Replays.Watch(reply.fight.record, false, reply.fight.head, reply.fight.text) == null) { EventFightScreen.Reopen = Type; return; }
        lastResult = null;   // it counted, only the show is missing
        Fill();
        v.callout.Say($"{reply.fight.text}\nThis fight can't be shown, but it counted.", v.chipBox);
    }

    void Stop()
    {
        if (Time.unscaledTime < sureUntil) { _ = Ask(WorldServer.StopDraftAsync, At(v.stop)); return; }
        sureUntil = Time.unscaledTime + SureSeconds;
        v.stopLabel.text = "Tap again to end it";
        v.callout.Say("You get the reward you have now. This team can't fight on.", At(v.stop));
    }

    void Confirm()
    {
        if (choice < 0) { v.callout.Say("Choose one of the three first", At(v.confirm)); return; }
        if (taker < 0) { v.callout.Say("Tap one of your heroes first", At(v.confirm)); return; }
        int index = choice;
        string hero = s.team[taker].hero;
        _ = Ask(() => WorldServer.UpgradeDraftAsync(index, hero), At(v.confirm));
    }

    async void Take()
    {
        if (s == null) return;
        if (s.heroPrize && prize < 0) { v.callout.Say("Tap the hero you want to keep", At(v.overTeam[2].face)); return; }
        string hero = s.heroPrize ? s.team[prize].hero : "", wins = Wins(s.wins);
        var reply = await Ask(() => WorldServer.RewardDraftAsync(hero), At(v.take));
        if (reply == null) return;
        RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), $"Kurukshetra Draft: {wins}");
        LiveEvents.TakeRewards();
        LiveEvents.Refresh(true);
    }

    // ---------------------------------------------------------------- words and pictures

    static DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);
    static HeroDefinition Hero(string id) => GameCatalog.Instance != null ? GameCatalog.Instance.Hero(id) : null;
    static string HeroName(string id) => Hero(id) is HeroDefinition h ? h.displayName : id;
    static SkillDefinition Skill(string id) => GameCatalog.Instance != null && !string.IsNullOrEmpty(id) ? GameCatalog.Instance.Skill(id) : null;
    static string Wins(int n) => $"{n} win{(n == 1 ? "" : "s")}";
    static string Losses(int n) => $"{n} loss{(n == 1 ? "" : "es")}";

    void Tick()
    {
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (s == null || busy) return;
        if (Utc(s.endsUtc) <= LiveEvents.Now) { Close(); return; }   // a run that isn't over is paid by Mail
        Times();
        if (s.stage == "none" && Utc(s.resetUtc) <= LiveEvents.Now) Load();
    }

    void Times()
    {
        if (s.stage is "none" or "run") Chip("Ends in " + LiveEvents.Left(Utc(s.endsUtc)));
        if (sureUntil > 0f && Time.unscaledTime >= sureUntil) { sureUntil = 0f; v.stopLabel.text = "End the run"; }
        string left = LiveEvents.Left(Utc(s.resetUtc));
        v.free.text = s.free ? "Another free run every day" : $"Free again in {left}";
        v.again.text = s.runsLeft > 0 ? $"Another run: {s.tokenPrice} tokens, or free in {left}" : $"No more runs today. A free one in {left}";
    }

    /// <summary>The dark pill beside the title, as wide as its words.</summary>
    internal static void Chip(TMP_Text title, TMP_Text chip, RectTransform box, string text)
    {
        chip.text = text;
        box.anchoredPosition = new Vector2(156f + title.GetPreferredValues().x + 26f, box.anchoredPosition.y);
        box.sizeDelta = new Vector2(chip.GetPreferredValues().x + 52f, box.sizeDelta.y);
    }

    void Chip(string text) => Chip(v.title, v.chip, v.chipBox, text);

    void Tiles(RectTransform row, WorldServer.EventRewardWire[] rewards, float size, HeroDefinition chosen = null)
    {
        foreach (Transform c in row) UnityEngine.Object.Destroy(c.gameObject);
        foreach (var r in WorldServer.EventRewardWire.Items(rewards))
        {
            var slot = new GameObject("Slot", typeof(RectTransform), typeof(LayoutElement));
            slot.transform.SetParent(row, false);
            var le = slot.GetComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = size;
            var tile = UnityEngine.Object.Instantiate(UiScreens.Instance.rewardTile, slot.transform, false);
            var rt = (RectTransform)tile.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);   // the square is at the top, the label under it is off
            rt.anchoredPosition = Vector2.zero;
            rt.localScale = Vector3.one * (size / Mathf.Max(1f, rt.rect.width));
            tile.Show(r.kind == RewardKind.HeroChoice && chosen != null ? RewardItem.NewHero(chosen) : r);
            tile.label.gameObject.SetActive(false);
        }
    }

    /// <summary>The prize a picture doesn't explain: which chest, that a hero is chosen.</summary>
    static string Note(WorldServer.DraftPrize p) =>
        WorldServer.EventRewardWire.Items(p.rewards).LastOrDefault(r => r.kind is RewardKind.Chest or RewardKind.HeroChoice)?.Label ?? "";

    int PrizeAt(int wins) => Array.FindLastIndex(s.prizes, p => p.wins <= wins);

    void Prizes(KurukshetraDraftView.PrizeRow[] rows, int now)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            row.root.SetActive(i < s.prizes.Length);
            if (i >= s.prizes.Length) continue;
            var p = s.prizes[i];
            int upTo = i + 1 < s.prizes.Length ? s.prizes[i + 1].wins - 1 : s.maxWins;
            row.label.text = upTo > p.wins ? $"{p.wins}-{upTo} wins" : Wins(p.wins);
            row.note.text = Note(p);
            row.back.color = i == now ? v.rowNow : v.rowNormal;
            row.rim.color = i == now ? v.rimNow : v.rowNormal;
            Tiles(row.items, p.rewards, 78f);
        }
    }

    void Record(KurukshetraDraftView.Record r)
    {
        for (int i = 0; i < r.wins.Length; i++) { r.wins[i].gameObject.SetActive(i < s.maxWins); r.winMarks[i].SetActive(i < s.wins); }
        for (int i = 0; i < r.losses.Length; i++) { r.losses[i].gameObject.SetActive(i < s.maxLosses); r.lossMarks[i].SetActive(i < s.losses); }
        r.winText.text = $"{s.wins} of {s.maxWins} wins";
        r.lossText.text = $"{s.losses} of {s.maxLosses} losses";
    }

    /// <summary>A hero of the team on whatever the page has for them.</summary>
    void Show(KurukshetraDraftView.Mate m, WorldServer.BrawlHero t)
    {
        var h = Hero(t.hero);
        m.face.Show(h);
        m.title.text = HeroName(t.hero);
        if (m.role != null) m.role.text = h != null ? h.role.ToString() : "";
        if (m.roleBack != null && h != null) m.roleBack.color = RoleBadgeView.ColorOf(h.role);
        for (int i = 0; i < m.stars.Length; i++) m.stars[i].sprite = i < t.star ? v.starOn : v.starOff;
        for (int k = 0; k < m.icons.Length; k++)
        {
            var skill = k < t.skills.Length ? Skill(t.skills[k]) : null;
            m.icons[k].sprite = skill?.icon;
            m.slots[k].gameObject.SetActive(skill != null);
        }
    }

    // ---------------------------------------------------------------- the pages

    void ShowPage(GameObject page)
    {
        foreach (var p in new[] { v.startPage, v.pickPage, v.runPage, v.shopPage, v.overPage }) p.SetActive(p == page);
        v.tokens.gameObject.SetActive(page == null || page == v.startPage || page == v.runPage);
        if (page == null) { v.title.text = "Kurukshetra Draft"; Chip("One moment"); }
    }

    void Fill()
    {
        string record = $"{Wins(s.wins)}, {Losses(s.losses)}";
        v.title.text = s.stage switch { "shop" => "You won! Choose one", "over" => "The run is over", _ => s.name };
        Chip(s.stage switch { "pick" => $"Pick {s.team.Length + 1} of {TeamSize}. Every hero is level {s.level} with {s.star} star{(s.star == 1 ? "" : "s")}", "shop" or "over" => record, _ => "" });
        switch (s.stage)
        {
            case "pick": ShowPage(v.pickPage); FillPick(); break;
            case "run": ShowPage(v.runPage); FillRun(); break;
            case "shop": ShowPage(v.shopPage); FillShop(); break;
            case "over": ShowPage(v.overPage); FillOver(); break;
            default: ShowPage(v.startPage); FillStart(); break;
        }
        Times();
    }

    void FillStart()
    {
        v.start.interactable = s.runsLeft > 0;
        v.startLabel.text = s.runsLeft <= 0 ? "No more runs today" : s.free ? "Start: free run" : $"Start: {s.tokenPrice} tokens";
        v.price.text = s.free ? $"Then {s.tokenPrice} tokens a run" : $"{s.runsLeft} more run{(s.runsLeft == 1 ? "" : "s")} today";
        v.best.text = s.best > 0 ? $"Your best run so far: {Wins((int)s.best)}" : "Your best run will show here";
        Prizes(v.startPrizes, -1);
    }

    void FillPick()
    {
        for (int i = 0; i < v.picks.Length; i++)
        {
            var c = v.picks[i];
            var h = Hero(s.offer[i]);
            var skill = h != null ? h.skills.unique : null;
            c.picture.sprite = HeroMenuArt.Portrait(h);
            c.picture.enabled = c.picture.sprite != null;
            c.role.text = h != null ? h.role.ToString() : "";
            if (h != null) c.roleBack.color = RoleBadgeView.ColorOf(h.role);
            c.title.text = HeroName(s.offer[i]);
            c.attack.text = h == null ? "" : $"{(h.attackStyle == HeroAttackStyle.RangedOnly ? "Ranged" : "Melee")}, {(h.Magical ? "magical" : "physical")}";
            c.skill.text = skill != null ? skill.DisplayName : "";
            c.text.text = skill != null ? skill.description : "";
            c.label.text = "Pick " + HeroName(s.offer[i]);
        }
        for (int i = 0; i < v.picked.Length; i++)
        {
            var m = v.picked[i];
            bool has = i < s.team.Length;
            m.face.gameObject.SetActive(has);
            m.title.gameObject.SetActive(has);
            m.role.gameObject.SetActive(has);
            m.empty.gameObject.SetActive(!has);
            m.empty.text = $"Pick {i + 1}";
            m.empty.color = i == s.team.Length ? v.matePicked : v.mateText;
            m.fade.alpha = i <= s.team.Length ? 1f : 0.55f;
            if (has) Show(m, s.team[i]);
        }
        var roles = s.team.Select(t => Hero(t.hero)).Where(h => h != null).Select(h => h.role).ToList();
        bool tank = roles.Contains(HeroRole.Tank), heal = roles.Contains(HeroRole.Healer) || roles.Contains(HeroRole.Support);
        v.hint.text = roles.Count == 0 ? "" : !tank && !heal ? "You have no tank and no healer or support yet" : !tank ? "You have no tank yet" : !heal ? "You have no healer or support yet" : "";
    }

    void FillRun()
    {
        Record(v.record);
        v.foeFace.Show(Hero(s.foeAvatar), true, string.IsNullOrEmpty(s.foeName) ? "?" : s.foeName.Substring(0, 1));
        v.foeName.text = s.foeName;
        v.foeSub.text = $"Also {Wins(s.wins)} and {Losses(s.losses)}";
        v.stopLabel.text = "End the run";
        Prizes(v.runPrizes, PrizeAt(s.wins));
        board.team = s.team;
        FillTeam();
    }

    void FillTeam()
    {
        board.Fill(v.cellEmpty, v.cellTaken, v.cellPicked);
        for (int i = 0; i < v.team.Length; i++)
        {
            Show(v.team[i], s.team[i]);
            v.team[i].back.color = i == board.picked ? v.rowNow : v.rowNormal;
        }
    }

    void PickMate(int n)
    {
        board.picked = n;
        FillTeam();
    }

    void TellSkill(int who, int slot)
    {
        if (Skill(s.team[who].skills[slot]) is SkillDefinition k) v.callout.Say($"{k.DisplayName}\n{k.description}", At(v.team[who].slots[slot]));
    }

    /// <summary>Why the chosen upgrade can't go to this hero, or null.</summary>
    string Cant(WorldServer.BrawlHero t) => choice < 0 ? null : s.shop[choice].kind switch
    {
        "star" when t.star >= MaxStar => $"{HeroName(t.hero)} already has every star",
        "skill" when t.skills.Length >= SkillsEach => $"{HeroName(t.hero)} already has two skills",
        _ => null,
    };

    void PickTaker(int n)
    {
        if (choice < 0) { v.callout.Say("Choose one of the three first", At(v.takers[n].button)); return; }
        if (Cant(s.team[n]) is string why) { v.callout.Say(why, At(v.takers[n].button)); return; }
        taker = n;
        FillShop();
    }

    void FillShop()
    {
        for (int i = 0; i < v.shop.Length; i++)
        {
            var c = v.shop[i];
            c.root.SetActive(i < s.shop.Length);
            if (i >= s.shop.Length) continue;
            var u = s.shop[i];
            var h = u.kind == "hero" ? Hero(u.id) : null;
            var skill = u.kind == "skill" ? Skill(u.id) : h != null ? h.skills.unique : null;
            c.kind.text = u.kind switch { "hero" => "New hero", "skill" => "Skill", _ => "Star" };
            c.picture.sprite = u.kind switch { "hero" => HeroMenuArt.Portrait(h), "skill" => skill?.icon, _ => v.starOn };
            c.picture.enabled = c.picture.sprite != null;
            c.picture.rectTransform.localScale = Vector3.one * (u.kind == "hero" ? 1f : u.kind == "skill" ? 0.85f : 0.65f);
            c.title.text = u.kind switch { "hero" => HeroName(u.id), "skill" => skill != null ? skill.DisplayName : u.id, _ => "One more star" };
            c.text.text = u.kind switch
            {
                "hero" => h == null ? "" : skill != null ? $"{h.role}. {skill.DisplayName}: {skill.description}" : h.role.ToString(),
                "skill" => skill != null ? skill.description : "",
                _ => "One hero is a star stronger for the rest of this run.",
            };
            bool on = i == choice;
            c.back.color = on ? v.rowNow : v.rowNormal;
            c.rim.color = on ? v.rimNow : v.rimNormal;
            c.label.text = on ? "Chosen" : "Take";
            c.take.image.sprite = on ? v.teal : v.gold;
        }
        v.who.text = choice < 0 ? "Choose one of the three" : s.shop[choice].kind switch
        {
            "hero" => $"Whose place does {v.shop[choice].title.text} take?", "skill" => $"Who learns {v.shop[choice].title.text}?", _ => "Who gets the star?",
        };
        for (int i = 0; i < v.takers.Length; i++)
        {
            var m = v.takers[i];
            Show(m, s.team[i]);
            m.back.color = i == taker ? v.matePicked : v.mateNormal;
            m.title.color = i == taker ? v.matePickedText : v.mateText;
            m.fade.alpha = Cant(s.team[i]) != null ? 0.5f : 1f;
        }
    }

    void FillOver()
    {
        v.overWins.text = Wins(s.wins);
        v.overSub.text = s.heroPrize ? "The best a run can be! Tap the hero you want to keep." : s.wins > 0 && s.wins >= s.best ? "Your best run so far!" : $"Your best run: {Wins((int)s.best)}";
        Record(v.overRecord);
        for (int i = 0; i < v.overTeam.Length; i++)
        {
            Show(v.overTeam[i], s.team[i]);
            v.overTeam[i].face.SetPicked(i == prize);
            v.overTeam[i].title.color = i == prize ? v.matePicked : v.mateText;
            v.overTeam[i].fade.alpha = prize >= 0 && i != prize ? 0.55f : 1f;
        }
        int at = PrizeAt(s.wins);
        Tiles(v.reward, s.prizes[at].rewards, 160f, prize >= 0 ? Hero(s.team[prize].hero) : null);
        bool more = at + 1 < s.prizes.Length;
        v.nextNote.gameObject.SetActive(more);
        v.nextReward.gameObject.SetActive(more);
        v.overNote.gameObject.SetActive(s.wins + s.losses > 0);   // a team that never fought isn't kept
        if (!more) { v.nextTitle.text = "A hero you own already comes as shards."; return; }
        v.nextTitle.text = "Next time: " + Wins(s.prizes[at + 1].wins);
        v.nextNote.text = Note(s.prizes[at + 1]);
        Tiles(v.nextReward, s.prizes[at + 1].rewards, 84f);
    }
}
