using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Town's HUD (parchment look), laid out in Assets/UI/Prefabs/Screens/TownHud.prefab.
///   Top left: avatar, power, "Town Hall VII · name". Top right: coins (+ opens the Store). Settings will live in the profile screen.
///   Left: what is upgrading (buildings, research) with timers; tap a line to go there.
///   Right: Quests, Events, Deals, Summon, Mail (Events, Deals and Mail are placeholders for now). Above the bar: the last alliance chat lines.
///   Bottom bar: Heroes, Skills, Backpack, Lineup, Alliance, and the big Campaign button.
/// This script only wires the buttons and fills in the values; move and restyle things in the prefab.
/// </summary>
public class TownHudView : MonoBehaviour
{
    public struct Actions
    {
        public Action profile, store, coinStore, fight, heroes, skills, backpack, lineup, alliance, summon, chat, research, events, deals, mail, quests, worldMap;
        /// <summary>A building line in the tracker was tapped.</summary>
        public Action<string> building;
        /// <summary>A tracker line's help button asked the alliance (for a toast).</summary>
        public Action helpAsked;
        /// <summary>The town's picture of a building (for the tracker), or null.</summary>
        public Func<string, Sprite> buildingSprite;
    }

    [Header("Buttons")]
    [SerializeField] Button profile;
    [SerializeField] Button store, coinStore, gemStore, fight, heroes, skills, backpack, lineup, alliance, summon, chat, events, deals, mail, quests, worldMap;

    [Header("Values")]
    [SerializeField] Image avatar;
    [SerializeField] TMP_Text avatarInitial;
    [SerializeField] AvatarIconView avatarIcon;
    [SerializeField] TMP_Text playerName, power, coins, gems, fightLevel;
    [Tooltip("Account player level, a plain number next to the blue star (the XP bar is on the Profile).")]
    [SerializeField] TMP_Text playerLevel;
    int shownLevel = -1;
    [SerializeField] GameObject backpackDot, heroesDot, skillsDot;
    [Tooltip("Red badge on Quests: quests to claim and chests to open.")]
    [SerializeField] GameObject questsDot, eventsDot;
    [SerializeField] TMP_Text questsCount;
    [SerializeField] GameObject mailDot, dealsDot;
    [Tooltip("Lock covers on the bottom bar (the right-hand column hides locked buttons instead).")]
    [SerializeField] GameObject allianceLock, heroesLock, skillsLock, backpackLock, lineupLock;

    /// <summary>A bottom-bar tab, for the tutorial to point at.</summary>
    public RectTransform Tab(string name) => (RectTransform)(name switch
    {
        "heroes" => heroes, "skills" => skills, "backpack" => backpack, "lineup" => lineup, "fight" => fight, _ => alliance,
    }).transform;
    [SerializeField] TMP_Text mailCount;

    [Header("Upgrading tracker")]
    [SerializeField] GameObject jobs;
    [SerializeField] TMP_Text jobsCount;
    [SerializeField] RectTransform jobsList;
    [SerializeField] TownJobRowView jobTemplate;
    [SerializeField] Sprite researchIcon;

    [Header("Chat ticker")]
    [SerializeField] TMP_Text chatLines;
    [SerializeField] Button chatWorldTab, chatAllianceTab;

    const string ChatTabKey = "hud.chatTab";
    /// <summary>The ticker's tab: the alliance's chat (true) or the world's. Remembered; the alliance's by default.</summary>
    public bool ChatOnAlliance => PlayerPrefs.GetInt(ChatTabKey, 1) == 1;

    Actions act;
    bool bound, refreshing, gemsBuilt;
    readonly List<(TownJobRowView row, string building)> rows = new List<(TownJobRowView, string)>();
    float nextTick;

    public void Bind(Actions a)
    {
        act = a;
        foreach (var img in GetComponentsInChildren<Image>(true))
            if (img.name == "LockIcon") img.sprite = HudIcons.Lock;
        Wire(profile, a.profile);
        Wire(store, a.store);
        Wire(coinStore, a.coinStore ?? a.store);
        Wire(gemStore, a.store);
        Wire(fight, a.fight);
        Wire(heroes, a.heroes);
        Wire(skills, a.skills);
        Wire(backpack, a.backpack);
        Wire(lineup, a.lineup);
        Wire(alliance, a.alliance);
        Wire(summon, a.summon);
        Wire(chat, a.chat);
        Wire(chatWorldTab, () => { PlayerPrefs.SetInt(ChatTabKey, 0); RefreshChat(); });
        Wire(chatAllianceTab, () => { PlayerPrefs.SetInt(ChatTabKey, 1); RefreshChat(); });
        Wire(events, a.events);
        Wire(deals, a.deals);
        Wire(mail, a.mail);
        Wire(quests, a.quests);
        Wire(worldMap, a.worldMap);

        if (!bound)
        {
            PlayerInventory.Changed += Refresh;
            PlayerHeroes.Changed += Refresh;
            PlayerLoadouts.Changed += Refresh;
            PlayerBuildings.Changed += Refresh;
            PlayerResearch.Changed += Refresh;
            PlayerAvatar.Changed += Refresh;
            PlayerQuests.Changed += Refresh;
            PlayerSignIn.Changed += Refresh;
            PlayerMail.Changed += Refresh;
            PlayerDeals.Changed += Refresh;
            Alliance.Service.Changed += Refresh;
            GameChat.Changed += Refresh;
            ShardChatSync.Changed += Refresh;
            PlayerXp.Changed += OnXp;
            bound = true;
        }
        if (jobTemplate != null) jobTemplate.gameObject.SetActive(false);
        Refresh();
    }

    void OnXp(int amount, bool levelUp) { if (this != null && isActiveAndEnabled) Refresh(); }

    static void Wire(Button b, Action a)
    {
        if (b == null) return;
        b.onClick.RemoveAllListeners();
        if (a != null) b.onClick.AddListener(() => a());
    }

    void OnDestroy()
    {
        if (!bound) return;
        PlayerInventory.Changed -= Refresh;
        PlayerHeroes.Changed -= Refresh;
        PlayerLoadouts.Changed -= Refresh;
        PlayerBuildings.Changed -= Refresh;
        PlayerResearch.Changed -= Refresh;
        PlayerXp.Changed -= OnXp;
        PlayerAvatar.Changed -= Refresh;
        PlayerQuests.Changed -= Refresh;
        PlayerSignIn.Changed -= Refresh;
        PlayerMail.Changed -= Refresh;
        PlayerDeals.Changed -= Refresh;
        Alliance.Service.Changed -= Refresh;
        GameChat.Changed -= Refresh;
        ShardChatSync.Changed -= Refresh;
    }

    /// <summary>Timers: once a second, only while something is upgrading.</summary>
    void Update()
    {
        if (rows.Count == 0 || Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 1f;
        if (rows.Any(r => r.building != null ? !PlayerBuildings.Current.IsBuilding(r.building) : !PlayerResearch.Current.IsBusy)) Refresh();
        else UpdateTimers();
    }

    public void Refresh()
    {
        if (refreshing) return;      // loading the lineup can save data, which raises Changed again
        refreshing = true;
        try { RefreshValues(); }
        finally { refreshing = false; }
    }

    void RefreshValues()
    {
        EnsureGemsCounter();
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;

        // avatar: the face picked in the profile (falls back to the first hero in the team, then any you own)
        var hero = PlayerAvatar.Current();
        var n = PlayerProfile.Name;
        string initial = n.Length > 0 ? n.Substring(0, 1).ToUpper() : "?";
        if (avatarIcon != null)
        {
            avatarIcon.Show(hero, true, initial);
            avatarIcon.SetPicked(true);
        }
        if (avatar != null)
        {
            avatar.enabled = hero != null;
            if (hero != null) avatar.sprite = HeroMenuArt.Portrait(hero);
        }
        if (avatarInitial != null)
        {
            avatarInitial.gameObject.SetActive(hero == null);
            avatarInitial.text = initial;
        }

        if (playerName != null)
            playerName.text = $"{n} · Town Hall {Buildings.Roman(PlayerBuildings.Current.Level(Buildings.TownHall))}";
        if (playerLevel != null)
        {
            int lv = PlayerXp.Level;
            playerLevel.text = lv.ToString();
            if (shownLevel >= 0 && lv > shownLevel) StartCoroutine(PopLevel());   // a level gained while the HUD is up
            shownLevel = lv;
        }
        if (power != null) power.text = PlayerPower.Total().ToString("N0");
        if (coins != null) coins.text = inv.coins.ToString("N0");
        if (gems != null) gems.text = inv.gems.ToString("N0");

        if (fightLevel != null)
        {
            var db = LevelDatabase.Instance;
            var level = db != null ? db.Get(Mathf.Min(PlayerProgress.HighestUnlocked, db.Count - 1)) : null;
            fightLevel.text = !Onboarding.Reached(Onboarding.GoodLuck) ? "Level 0" : level != null ? $"Level {level.Id}" : "";
        }

        if (backpackDot != null)
            backpackDot.SetActive(cat.heroes.Any(h => h != null && inv.CanCombineHero(h.name)) ||
                                  cat.equipSkills.Any(s => s != null && inv.CanCombineSkill(s.name)));
        if (questsDot != null)
        {
            int ready = TownFeatures.IsUnlocked(TownFeatures.DailyQuests) ? PlayerQuests.Current.ReadyCount() : 0;
            questsDot.SetActive(ready > 0);
            if (questsCount != null) questsCount.text = ready.ToString();
        }
        if (eventsDot != null) eventsDot.SetActive(PlayerSignIn.Current.CanClaimToday);
        if (dealsDot != null) dealsDot.SetActive(PlayerDeals.Current.AnythingReady);
        if (mailDot != null)
        {
            int waiting = PlayerMail.Current.WaitingAll();
            mailDot.SetActive(waiting > 0);
            if (mailCount != null) mailCount.text = waiting > 99 ? "99" : waiting.ToString();
        }
        if (heroesDot != null)
            heroesDot.SetActive(cat.heroes.Any(h => h != null && inv.OwnsHero(h.name) && PlayerHeroes.Current.CanStarUp(h.name)));
        if (skillsDot != null)
            skillsDot.SetActive(cat.equipSkills.Any(s => s != null && PlayerHeroes.Current.CanUpgradeSkill(s.name)));

        LayoutSide(TownFeatures.IsUnlocked(TownFeatures.DailyQuests), Onboarding.IsDone);
        // Alliance opens with its Town Hall level and a rebuilt Alliance Tower
        Lock(allianceLock, null, !TownFeatures.IsUnlocked(TownFeatures.Alliances) || PlayerBuildings.Current.IsRuined(Buildings.AllianceTower));
        Lock(heroesLock, heroesDot, !Onboarding.Reached(Onboarding.OpenHeroes));
        Lock(skillsLock, skillsDot, !Onboarding.Reached(Onboarding.OpenSkills));
        Lock(backpackLock, backpackDot, !Onboarding.Reached(Onboarding.OpenSkills));
        Lock(lineupLock, null, !Onboarding.Reached(Onboarding.OpenLineup));

        RefreshJobs();
        RefreshChat();
    }

    /// <summary>The right-hand column: a locked button is hidden (not covered) and the ones left close up from the top.</summary>
    void LayoutSide(bool questsOpen, bool tutorialDone)
    {
        float y = -128f;   // HyperCasualKit.MakeTownHud: first button at -128, 146 apart
        foreach (var (b, open) in new[] { (quests, questsOpen), (events, tutorialDone), (deals, tutorialDone), (mail, tutorialDone) })
        {
            if (b == null) continue;
            b.gameObject.SetActive(open);
            if (!open) continue;
            var rt = (RectTransform)b.transform;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
            y -= 146f;
        }
    }

    static void Lock(GameObject cover, GameObject dot, bool locked)
    {
        if (cover != null) cover.SetActive(locked);
        if (locked && dot != null) dot.SetActive(false);
    }

    // ---------------------------------------------------------------- upgrading tracker

    void RefreshJobs()
    {
        if (jobsList == null || jobTemplate == null) return;
        foreach (var (row, _) in rows) if (row != null) Destroy(row.gameObject);
        rows.Clear();

        var b = PlayerBuildings.Current;
        foreach (var id in Buildings.All.Where(b.IsBuilding))
        {
            var row = NewRow(act.buildingSprite?.Invoke(id), b.IsRuined(id) ? $"Rebuilding {Buildings.Name(id)}" : $"{Buildings.Name(id)} → {Buildings.Roman(b.Level(id) + 1)}");
            string building = id;
            row.button.onClick.AddListener(() => act.building?.Invoke(building));
            WireHelp(row, "build", id);
            rows.Add((row, id));
        }
        var research = PlayerResearch.Current;
        if (research.IsBusy)
        {
            var node = Research.Get(research.busy);
            var row = NewRow(researchIcon, $"Research: {(node != null ? node.name : research.busy)} {Buildings.Roman(research.Level(research.busy) + 1)}");
            row.button.onClick.AddListener(() => act.research?.Invoke());
            WireHelp(row, "research", research.busy);
            rows.Add((row, null));
        }

        if (jobs != null) jobs.SetActive(rows.Count > 0);
        if (jobsCount != null) jobsCount.text = rows.Count.ToString();
        UpdateTimers();
    }

    /// <summary>The row's alliance help button: shown while this job can be asked about; asking hides it.</summary>
    void WireHelp(TownJobRowView row, string kind, string target)
    {
        if (row.help == null) return;
        row.help.gameObject.SetActive(Alliance.Service.CanAskForHelp(kind, target));
        row.help.onClick.RemoveAllListeners();
        row.help.onClick.AddListener(() =>
        {
            if (Alliance.Service.AskForHelp(kind, target)) act.helpAsked?.Invoke();
            row.help.gameObject.SetActive(Alliance.Service.CanAskForHelp(kind, target));
        });
    }

    TownJobRowView NewRow(Sprite icon, string title)
    {
        var row = Instantiate(jobTemplate, jobsList, false);
        row.gameObject.SetActive(true);
        row.icon.sprite = icon;
        row.icon.enabled = icon != null;
        row.title.text = title;
        return row;
    }

    void UpdateTimers()
    {
        foreach (var (row, id) in rows)
        {
            if (row == null) continue;
            bool building = id != null;
            double left = building ? PlayerBuildings.Current.BuildSecondsLeft(id) : PlayerResearch.Current.SecondsLeft;
            row.bar.Value = building ? PlayerBuildings.Current.BuildProgress(id) : PlayerResearch.Current.Progress;
            row.time.text = Clock(left);
        }
    }

    static string Clock(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling(seconds)));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
    }

    // ---------------------------------------------------------------- chat ticker

    void RefreshChat()
    {
        if (chatLines == null) return;
        bool onAlliance = ChatOnAlliance;
        TabLook(chatWorldTab, !onAlliance);
        TabLook(chatAllianceTab, onAlliance);
        List<string> shown;
        if (onAlliance)
        {
            var mine = Alliance.Service.Mine;
            if (mine == null) shown = new List<string> { "<color=#F2D27A>[Alliance]</color> Join an alliance to chat with it." };
            else
            {
                // online: the server's alliance chat (the Chat screen's alliance tab); offline: the device's
                var lines = ShardChatSync.Active
                    ? ShardChatSync.Alliance.Select(l => (who: l.playerId == Account.PlayerId ? PlayerProfile.Name : l.senderName, l.text)).ToList()
                    : mine.chat.Select(m => (who: string.IsNullOrEmpty(m.memberId) ? "" : mine.Member(m.memberId)?.name ?? "", m.text)).ToList();
                shown = lines.Skip(Math.Max(0, lines.Count - 2)).Select(l => l.who.Length > 0
                    ? $"<color=#F2D27A>[Alliance] {l.who}:</color> {l.text}" : $"<color=#F2D27A>[Alliance]</color> {l.text}").ToList();
            }
        }
        else
        {
            IEnumerable<(string who, string text)> worldLines;
            if (ShardChatSync.Active)
            {
                worldLines = ShardChatSync.Global.Select(l =>
                    (l.playerId == Account.PlayerId ? PlayerProfile.Name : l.senderName, l.text));
            }
            else
            {
                worldLines = GameChat.World.Select(l =>
                {
                    var who = l.from == GameChat.Me ? PlayerProfile.Name : GameChat.WorldPerson(l.from)?.name ?? "";
                    return (who, l.text);
                });
            }
            var list = worldLines.ToList();
            shown = list.Skip(Math.Max(0, list.Count - 2)).Select(l =>
                $"<color=#9FE3DE>[World] {l.who}:</color> {l.text}").ToList();
        }
        if (shown.Count == 0) shown.Add("No messages yet. Say hello!");
        // the chat comes with the Alliance Tower: nothing until it is rebuilt
        bool show = !PlayerBuildings.Current.IsRuined(Buildings.AllianceTower);
        (chat != null ? chat.gameObject : chatLines.gameObject).SetActive(show);
        if (!show) return;
        chatLines.text = string.Join("\n", shown);
    }

    /// <summary>The chosen chat tab is bright, the other dimmed.</summary>
    static void TabLook(Button tab, bool on)
    {
        if (tab == null) return;
        if (tab.targetGraphic != null) tab.targetGraphic.color = on ? Color.white : new Color(0.5f, 0.45f, 0.4f);
        var label = tab.GetComponentInChildren<TMP_Text>();
        if (label != null) label.color = on ? Color.white : new Color(0.85f, 0.85f, 0.85f);
    }

    /// <summary>Older TownHud prefabs only had coins; clone the pill so gems sit on the right.</summary>
    void EnsureGemsCounter()
    {
        if (gems != null || gemsBuilt || coins == null) return;
        var coinPill = coins.transform.parent as RectTransform;
        if (coinPill == null || coinPill.parent == null) return;
        gemsBuilt = true;
        coinPill.anchoredPosition = new Vector2(-334f, coinPill.anchoredPosition.y);
        coinPill.sizeDelta = new Vector2(300f, coinPill.sizeDelta.y);
        var gemPill = Instantiate(coinPill.gameObject, coinPill.parent).GetComponent<RectTransform>();
        gemPill.name = "Gems";
        gemPill.anchoredPosition = new Vector2(-24f, gemPill.anchoredPosition.y);
        gemPill.sizeDelta = new Vector2(300f, gemPill.sizeDelta.y);
        foreach (var t in gemPill.GetComponentsInChildren<TMP_Text>(true))
            if (t.name == "Value") { gems = t; t.text = "0"; }
        var theme = UiTheme.Instance;
        if (theme != null && theme.gemIcon != null)
            foreach (var img in gemPill.GetComponentsInChildren<Image>(true))
                if (img.gameObject.name is "Coin" or "Gem") { img.sprite = theme.gemIcon; img.gameObject.name = "Gem"; }
        var more = gemPill.Find("More")?.GetComponent<Button>();
        if (more != null)
        {
            gemStore = more;
            Wire(gemStore, act.store);
        }
        var hit = gemPill.GetComponent<Image>();
        if (hit != null && gemStore == null)
        {
            hit.raycastTarget = true;
            var b = gemPill.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            gemStore = b;
            Wire(gemStore, act.store);
        }
    }

    System.Collections.IEnumerator PopLevel()
    {
        var t = playerLevel.transform.parent;
        for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime / 0.35f)
        {
            t.localScale = Vector3.one * (1f + 0.35f * Mathf.Sin(k * Mathf.PI));
            yield return null;
        }
        t.localScale = Vector3.one;
    }
}
