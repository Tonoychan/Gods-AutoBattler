using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>The Mirror Brawl event's screen (event 10), opened from its card on the Live tab. The server has the week's heroes and skills,
/// the ladder and every team; a fight comes back as a match, which the Battle scene plays, and then this screen opens again.</summary>
public class MirrorBrawlScreen
{
    public const string Type = "mirrorBrawl";
    const float RefreshSeconds = 30f;
    const int SeenRows = 8, SkillsEach = 2;

    static string lastResult;   // of the fight just watched

    readonly MirrorBrawlView v;
    readonly FormationBoard board;
    readonly List<BoardRowView> rows = new List<BoardRowView>();
    WorldServer.BrawlState s;
    bool busy;
    float asked;

    // the team page
    WorldServer.BrawlHero[] team;
    int hero, slot;
    bool dirty;

    public Action OpenShop;
    public bool IsOpen => v.gameObject.activeSelf;

    public MirrorBrawlScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.mirrorBrawl, canvasRoot, false);
        v.name = "MirrorBrawl";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Back);
        v.tokens.onClick.AddListener(() => OpenShop?.Invoke());
        v.changeTeam.onClick.AddListener(OpenTeam);
        v.reroll.onClick.AddListener(Reroll);
        v.rankRewards.onClick.AddListener(() => { if (s != null) EventRanks.Show(v.transform.parent, "Rank prizes", s.ranks, s.rank); });
        v.rowTemplate.gameObject.SetActive(false);
        for (int i = 0; i < v.heroTaps.Length; i++) { int n = i; v.heroTaps[i].onClick.AddListener(() => { if (s != null) v.callout.Say(HeroName(s.heroes[n]), (RectTransform)v.heroTaps[n].transform); }); }
        for (int i = 0; i < v.skills.Length; i++) { int n = i; v.skills[i].hold.tapped = v.skills[i].hold.held = () => TellSkill(n, v.skills[n]); }
        for (int i = 0; i < v.foes.Length; i++) { int n = i; v.foes[i].fight.onClick.AddListener(() => Fight(n)); }
        for (int i = 0; i < v.chests.Length; i++)
        {
            int n = i;
            v.chests[i].tap.onClick.AddListener(() =>
            {
                if (s != null && n < s.tiers.Length) v.callout.Say($"In the {s.tiers[n].points} win chest", (RectTransform)v.chests[n].art.transform, WorldServer.EventRewardWire.Items(s.tiers[n].rewards));
            });
            v.chests[i].claim.onClick.AddListener(() => Claim(n));
        }
        for (int i = 0; i < v.team.Length; i++)
        {
            int n = i;
            v.team[i].button.onClick.AddListener(() => Pick(n));
            for (int k = 0; k < SkillsEach; k++) { int m = k; v.team[i].slots[k].onClick.AddListener(() => { hero = n; slot = m; FillTeam(); }); }
        }
        board = new FormationBoard(v.cells, (RectTransform)v.transform, v.ghost, v.ghostFace) { tapped = Pick, moved = () => { hero = board.picked; dirty = true; FillTeam(); } };
        for (int i = 0; i < v.pool.Length; i++) { int n = i; v.pool[i].hold.tapped = () => Equip(n); v.pool[i].hold.held = () => TellSkill(n, v.pool[n]); }
        SetupSkillDrag();
        v.save.onClick.AddListener(() => _ = Save());
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        ShowPage(false);
        v.last.text = lastResult ?? "";
        lastResult = null;
        if (s != null) Fill(); else v.transform.Wait(v.timer);
        Load();
    }

    /// <summary>From the team to the ladder (the team is saved), from there out.</summary>
    public async void Back()
    {
        if (!v.teamPage.activeSelf) { Close(); return; }
        if (!dirty || await Save()) ShowPage(false);
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);
    }

    void ShowPage(bool ofTeam)
    {
        v.callout.Hide();
        v.teamPage.SetActive(ofTeam);
        v.ladderPage.SetActive(!ofTeam);
        v.tokens.gameObject.SetActive(!ofTeam);
        v.title.text = ofTeam ? "My brawl team" : s != null ? s.name : "Mirror Brawl";
    }

    /// <summary>One call at a time; the reply's state is shown. Null when it was refused (and said why) or another call runs.</summary>
    async Task<WorldServer.BrawlReply> Ask(Func<Task<(WorldServer.BrawlReply reply, string error)>> call, RectTransform at)
    {
        if (busy) return null;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            var (reply, error) = await call();
            if (v == null || !IsOpen) return null;
            if (reply?.state == null) { v.callout.Say(error, at); return null; }
            s = reply.state;
            // a fight: the page stays as it was until the battle has been shown, else its result shows while the battle loads (user)
            if (reply.fight?.record == null) Fill();
            return reply;
        }
        finally { busy = false; }
    }

    void Load() => _ = Ask(WorldServer.MirrorBrawlAsync, (RectTransform)v.timer.transform);
    void Reroll() => _ = Ask(WorldServer.RerollBrawlAsync, (RectTransform)v.reroll.transform);

    async void Fight(int i)
    {
        if (s == null || i >= s.foes.Length) return;
        var at = (RectTransform)v.foes[i].fight.transform;
        if (s.fights <= 0) { v.callout.Say("No fights left today. New ones come tomorrow.", at); return; }
        string foe = s.foes[i].id;
        var reply = await Ask(() => WorldServer.FightBrawlAsync(foe), at);
        if (reply?.fight?.record == null) { if (reply == null && IsOpen) Load(); return; }   // refused: maybe the opponents are others now
        lastResult = reply.fight.text;
        Quests.Report(Quests.Battle);
        if (Replays.Watch(reply.fight.record, false, reply.fight.head, reply.fight.text) == null) { EventFightScreen.Reopen = Type; return; }
        Fill();
        v.last.text = lastResult;   // it counted, only the show is missing
        lastResult = null;
        v.callout.Say("This fight can't be shown, but it counted.", (RectTransform)v.reroll.transform);
    }

    async void Claim(int i)
    {
        if (s == null || i >= s.tiers.Length) return;
        int wins = s.tiers[i].points;
        var reply = await Ask(() => WorldServer.ClaimBrawlAsync(wins), (RectTransform)v.chests[i].claim.transform);
        if (reply == null) return;
        RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), $"{wins} win chest");
        LiveEvents.TakeRewards();
        LiveEvents.Refresh(true);   // the tokens on the pill
    }

    // ---------------------------------------------------------------- the ladder

    static DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);
    static HeroDefinition Hero(string id) => GameCatalog.Instance != null ? GameCatalog.Instance.Hero(id) : null;
    static string HeroName(string id) => Hero(id) is HeroDefinition h ? h.displayName : id;
    static SkillDefinition Skill(string id) => GameCatalog.Instance != null && !string.IsNullOrEmpty(id) ? GameCatalog.Instance.Skill(id) : null;

    void TellSkill(int i, MirrorBrawlView.SkillTile at)
    {
        if (s == null || !(Skill(s.skills[i]) is SkillDefinition k)) return;
        v.callout.Say($"{k.DisplayName}\n{k.description}", (RectTransform)at.hold.transform);
    }

    void Tick()
    {
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (s == null) return;
        var end = Utc(s.endsUtc);
        v.timer.text = v.teamPage.activeSelf ? "Attack and defence" : "New heroes in " + LiveEvents.Left(end);
        if (!v.teamPage.activeSelf && Time.unscaledTime - asked > (end <= LiveEvents.Now ? 2f : RefreshSeconds)) Load();
    }

    void Fill()
    {
        v.transform.Ready();
        if (!v.teamPage.activeSelf) v.title.text = s.name;
        v.weekSub.text = $"The same for everyone: level {s.level}, {s.star} star{(s.star == 1 ? "" : "s")}";
        for (int i = 0; i < v.heroes.Length; i++)
        {
            var h = Hero(s.heroes[i]);
            v.heroes[i].Show(h);
            v.roles[i].text = h != null ? h.role.ToString() : "";
        }
        for (int i = 0; i < v.skills.Length; i++) v.skills[i].icon.sprite = Skill(s.skills[i])?.icon;
        int attacks = s.held + s.lost, moved = (s.held - s.lost) * s.points;
        v.defence.text = attacks == 0 ? "Nobody attacked your team yet" : $"Your defence held {s.held} of {attacks} attack{(attacks == 1 ? "" : "s")}";
        v.defenceSub.text = attacks == 0 ? $"Held +{s.points}, lost -{s.points} rating" : $"Rating from it: {(moved > 0 ? "+" : "")}{moved}. Held +{s.points}, lost -{s.points}.";

        v.rating.text = s.rating.ToString("N0");
        v.place.text = $"Your place: #{s.rank}";
        v.fightsLeft.text = $"{s.fights} left";
        for (int i = 0; i < v.fightDots.Length; i++)
        {
            v.fightDots[i].gameObject.SetActive(i < s.fightsPerDay);
            v.fightDots[i].color = i < s.fights ? v.dotFull : v.dotUsed;
        }
        for (int i = 0; i < v.foes.Length; i++)
        {
            var c = v.foes[i];
            c.root.SetActive(i < s.foes.Length);
            if (i >= s.foes.Length) continue;
            var f = s.foes[i];
            c.face.Show(Hero(f.avatar), true, string.IsNullOrEmpty(f.name) ? "?" : f.name.Substring(0, 1));
            c.title.text = f.name;
            c.rating.text = $"Rating {f.rating:N0}";
            c.win.text = $"Win +{s.points}";
            c.lose.text = $"Lose -{s.points}";
        }

        v.wins.text = $"Wins: {s.wins:N0}";
        var next = s.tiers.FirstOrDefault(t => t.points > s.wins);
        v.toNext.text = next != null ? $"{next.points - s.wins} more to the next chest" : "Every chest is reached!";
        v.bar.Value = PowerSurgeScreen.BarAt(s.tiers, s.wins);
        for (int i = 0; i < v.chests.Length; i++)
        {
            var c = v.chests[i];
            c.root.SetActive(i < s.tiers.Length);
            if (i >= s.tiers.Length) continue;
            var t = s.tiers[i];
            bool reached = s.wins >= t.points;
            c.art.sprite = t.claimed ? v.openChest : v.chestArt[Mathf.Min(i, v.chestArt.Length - 1)];
            c.art.color = reached ? Color.white : new Color(1f, 1f, 1f, 0.6f);
            c.points.text = $"{t.points} wins";
            c.claim.gameObject.SetActive(reached && !t.claimed);
            c.state.text = t.claimed ? "Claimed" : reached ? "" : "Not yet";
        }

        var list = s.board.rows ?? new WorldServer.BoardRowWire[0];
        while (rows.Count < list.Length) rows.Add(UnityEngine.Object.Instantiate(v.rowTemplate, v.rows, false));
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].gameObject.SetActive(i < list.Length);
            if (i < list.Length) rows[i].Show(list[i].rank, list[i].name, list[i].score, list[i].me);
        }
        v.mine.gameObject.SetActive(s.board.rank > SeenRows);   // else the list already shows it
        v.mine.Show(s.board.rank, "You", s.board.score, true);
        Tick();
    }

    // ---------------------------------------------------------------- the team

    void OpenTeam()
    {
        if (s == null) return;
        team = s.team.Select(t => new WorldServer.BrawlHero { hero = t.hero, x = t.x, y = t.y, skills = (string[])t.skills.Clone() }).ToArray();
        board.team = team;
        dirty = false;
        ShowPage(true);
        Pick(0);
        Tick();
    }

    void Pick(int n)
    {
        hero = n;
        slot = Mathf.Max(0, Array.FindIndex(team[n].skills, string.IsNullOrEmpty));   // an empty one first
        FillTeam();
    }

    // ---- skills by drag and drop (user: as the heroes on the board): a pool skill dropped on a hero's slot goes there, on a
    // hero's row into its first empty slot (else its picked one); a hero who had it swaps, as with a tap
    UnityEngine.UI.Image skillGhost;
    int draggedSkill = -1;

    void SetupSkillDrag()
    {
        var g = UiKit.Make("SkillGhost", (RectTransform)v.transform);
        g.sizeDelta = new Vector2(96f, 96f);
        skillGhost = g.gameObject.AddComponent<UnityEngine.UI.Image>();
        skillGhost.preserveAspect = true;
        skillGhost.raycastTarget = false;
        g.gameObject.SetActive(false);
        for (int i = 0; i < v.pool.Length; i++)
        {
            int n = i;
            var d = v.pool[i].hold.gameObject.AddComponent<DragHandle>();
            d.began = e => { v.pool[n].hold.Cancel(); draggedSkill = s != null && n < s.skills.Length ? n : -1; SkillGhost(e); };
            d.moved = SkillGhost;
            d.ended = SkillDrop;
        }
    }

    void SkillGhost(UnityEngine.EventSystems.PointerEventData e)
    {
        bool on = draggedSkill >= 0;
        skillGhost.gameObject.SetActive(on);
        if (!on) return;
        skillGhost.sprite = Skill(s.skills[draggedSkill])?.icon;
        skillGhost.transform.SetAsLastSibling();
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)v.transform, e.position, e.pressEventCamera, out var at)) skillGhost.transform.position = at;
    }

    void SkillDrop(UnityEngine.EventSystems.PointerEventData e)
    {
        int n = draggedSkill;
        draggedSkill = -1;
        skillGhost.gameObject.SetActive(false);
        if (n < 0 || team == null) return;
        bool Over(Transform t) => RectTransformUtility.RectangleContainsScreenPoint((RectTransform)t, e.position, e.pressEventCamera);
        for (int i = 0; i < v.team.Length && i < team.Length; i++)
        {
            int k = Array.FindIndex(v.team[i].slotBacks, sb => Over(sb.transform));
            if (k < 0 && !Over(v.team[i].button.transform)) continue;
            hero = i;
            slot = k >= 0 ? k : Mathf.Max(0, Array.FindIndex(team[i].skills, string.IsNullOrEmpty));
            Equip(n);
            return;
        }
    }

    /// <summary>The pool's skill goes to the picked slot; when another hero has it, they swap.</summary>
    void Equip(int i)
    {
        string id = s.skills[i], had = team[hero].skills[slot];
        if (had == id) return;
        foreach (var t in team)
            for (int k = 0; k < SkillsEach; k++)
                if (t.skills[k] == id) t.skills[k] = had;
        team[hero].skills[slot] = id;
        dirty = true;
        int empty = Array.FindIndex(team[hero].skills, string.IsNullOrEmpty);
        if (empty >= 0) slot = empty;
        FillTeam();
    }

    void FillTeam()
    {
        board.picked = hero;
        board.Fill(v.cellEmpty, v.cellTaken, v.cellPicked);
        for (int i = 0; i < v.team.Length; i++)
        {
            var c = v.team[i];
            var h = Hero(team[i].hero);
            c.back.color = i == hero ? v.rowPicked : v.rowNormal;
            c.face.Show(h);
            c.title.text = HeroName(team[i].hero);
            c.role.text = h != null ? h.role.ToString() : "";
            for (int k = 0; k < SkillsEach; k++)
            {
                var skill = Skill(team[i].skills[k]);
                c.icons[k].sprite = skill?.icon;
                c.icons[k].enabled = skill != null;
                c.plus[k].SetActive(skill == null);
                bool target = i == hero && k == slot;
                c.slotBacks[k].color = target ? v.slotPicked : v.slotNormal;
                var pulse = c.slotBacks[k].GetComponent<SlotPulse>() ?? c.slotBacks[k].gameObject.AddComponent<SlotPulse>();
                pulse.enabled = target;   // the slot a tap fills, pulsing
            }
        }
        v.poolTitle.text = $"Tap or drag a skill: {HeroName(team[hero].hero)}'s slot {slot + 1}";   // short: the title shrinks only so far
        for (int i = 0; i < v.pool.Length; i++)
        {
            var owner = team.FirstOrDefault(t => t.skills.Contains(s.skills[i]));
            var skill = Skill(s.skills[i]);
            v.pool[i].icon.sprite = skill?.icon;
            v.pool[i].title.text = skill != null ? skill.DisplayName : s.skills[i];
            v.pool[i].sub.text = owner != null ? "On " + HeroName(owner.hero) : "Free";
            v.pool[i].back.color = owner != null ? v.poolUsed : v.poolFree;
        }
        v.save.interactable = dirty;
        v.saveLabel.text = dirty ? "Save team" : "Saved";
    }

    async Task<bool> Save()
    {
        string json = SquadLoadoutWrap.Json(team.Select(t => new LineupEntry { hero = t.hero, cell = new Vector2Int(t.x, t.y), equipped = t.skills }));
        if (await Ask(() => WorldServer.SaveBrawlTeamAsync(json), (RectTransform)v.save.transform) == null) return false;
        dirty = false;
        FillTeam();
        return true;
    }
}
