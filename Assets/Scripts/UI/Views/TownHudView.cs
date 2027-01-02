using System.Collections;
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
///   Right: Quests, Shop (Deals), Mail, Lineup, Calendar. Above the bar: the last alliance chat lines and the running event's callout.
///   Bottom bar: Heroes, Skills, Backpack, Events, Alliance (Help all over it), PvP, and the big Campaign and World buttons.
/// This script only wires the buttons and fills in the values; move and restyle things in the prefab.
/// </summary>
public class TownHudView : MonoBehaviour
{
    public struct Actions
    {
        public Action profile, store, coinStore, builders, resources, fight, heroes, skills, backpack, lineup, alliance, summon, chat, research, events, deals, mail, quests, worldMap, pvp, calendar;
        /// <summary>The idle chest was tapped (RetentionPlan step 2).</summary>
        public Action idle;
        /// <summary>The Next goal pill was tapped (RetentionPlan 5b): claim it, or go where it's done.</summary>
        public Action goal;
        /// <summary>The second right-hand column: the first 7 days' tasks, Divine Path.</summary>
        public Action firstDays, divinePath;
        /// <summary>The gem button on the Next goal: finish it now.</summary>
        public Action goalSkip;
        /// <summary>A building line in the tracker was tapped.</summary>
        public Action<string> building;
        /// <summary>A march line in the tracker was tapped (squad index).</summary>
        public Action<int> march;
        /// <summary>A tracker line's help button asked the alliance (for a toast).</summary>
        public Action helpAsked;
        /// <summary>Shows a short message.</summary>
        public Action<string> toast;
        /// <summary>The town's picture of a building (for the tracker), or null.</summary>
        public Func<string, Sprite> buildingSprite;
    }

    [Header("Buttons")]
    [SerializeField] Button profile;
    [SerializeField] Button store, coinStore, gemStore, fight, heroes, skills, backpack, lineup, alliance, summon, chat, events, deals, mail, quests, worldMap, pvp, calendar;
    [Tooltip("Over the Alliance tab: helps every ally request at once; shown while there is one to help.")] [SerializeField] Button helpAll;

    [Header("Values")]
    [SerializeField] Image avatar;
    [SerializeField] TMP_Text avatarInitial;
    [SerializeField] AvatarIconView avatarIcon;
    [SerializeField] TMP_Text playerName, power, coins, gems, fightLevel;
    [SerializeField] TMP_Text food, wood, stone;
    [Tooltip("Hidden until the Quarry opens (Town Hall IV).")] [SerializeField] GameObject stonePill;
    [Tooltip("The resource pills' \"+\": Deals > Resources.")] [SerializeField] Button foodStore, woodStore, stoneStore;
    [Tooltip("Account player level, a plain number next to the blue star (the XP bar is on the Profile).")]
    [SerializeField] TMP_Text playerLevel;
    int shownLevel = -1;
    [SerializeField] GameObject backpackDot, heroesDot, skillsDot;
    [Tooltip("Red badge on Quests: quests to claim and chests to open.")]
    [SerializeField] GameObject questsDot, eventsDot;
    [SerializeField] TMP_Text questsCount;
    [SerializeField] GameObject mailDot, dealsDot, calendarDot, pvpDot;
    [Tooltip("Lock covers on the bottom bar (the right-hand column hides locked buttons instead).")]
    [SerializeField] GameObject allianceLock, heroesLock, skillsLock, backpackLock, lineupLock, worldMapLock, eventsLock, pvpLock;

    /// <summary>A bottom-bar tab, for the tutorial to point at.</summary>
    public RectTransform Tab(string name) => (RectTransform)(name switch
    {
        "heroes" => heroes, "skills" => skills, "backpack" => backpack, "lineup" => lineup, "fight" => fight, "quests" => quests, "events" => events,
        "pvp" => pvp, "calendar" => calendar, "worldMap" => worldMap, _ => alliance,
    }).transform;
    [SerializeField] TMP_Text mailCount;

    [Header("Idle chest (under the tracker): fills while away; hidden without a server game")]
    [SerializeField] GameObject idleRoot;
    [SerializeField] Button idle;
    [SerializeField] Image idleFill;
    [SerializeField] TMP_Text idleLabel;
    [Tooltip("Glows and bobs while the chest is full.")] [SerializeField] GameObject idleGlow;

    [Header("Next goal (main quest line, beside the idle chest): hidden without a server game")]
    [SerializeField] GameObject goalRoot;
    [SerializeField] Button goal;
    [SerializeField] Button goalSkip;
    [Header("Second right-hand column (events with their own button)")]
    [SerializeField] Button firstDays;
    [SerializeField] Button divinePath;
    [SerializeField] GameObject firstDaysDot, divinePathDot;
    [SerializeField] TMP_Text goalSkipLabel;
    [SerializeField] TMP_Text goalText, goalProgress;
    [SerializeField] Image goalFill;
    [Tooltip("Shown while the goal is reached (tap to claim).")] [SerializeField] GameObject goalReady;

    [Header("Upgrading tracker")]
    [Tooltip("Builders, Research and Marches (shared with the World Map HUD).")]
    [SerializeField] JobTrackersView trackers;

    [Header("Chat ticker")]
    [SerializeField] ChatTickerView ticker;

    [Header("Event banner")]
    [SerializeField] EventBannerView eventBanner;
    /// <summary>The event banner shows: short messages go under it.</summary>
    public bool BannerShown => eventBanner != null && eventBanner.gameObject.activeSelf;
    void RefreshBanner() { if (eventBanner != null) eventBanner.Refresh(!burning.activeSelf && Onboarding.Reached(BlueprintOnboarding.UnlockEvents) && TownFeatures.IsUnlocked(TownFeatures.Events)); }

    [Header("Burning banner")]
    [SerializeField] GameObject burning;
    [SerializeField] TMP_Text burningText, douseLabel;
    [SerializeField] Button douse;

    /// <summary>The castle burns: time left and the gems to put it out; 0 seconds hides the banner.</summary>
    public void SetBurning(double secondsLeft, int gems, Action putOut)
    {
        bool on = secondsLeft > 0;
        if (burning.activeSelf != on) { burning.SetActive(on); RefreshBanner(); }   // a fire takes the event banner's place
        if (secondsLeft <= 0) return;
        burningText.text = $"Your town is burning · {Clock(secondsLeft)}";
        douseLabel.text = $"Put out · {gems}";
        Wire(douse, putOut);
    }

    Actions act;
    bool bound, refreshing, gemsBuilt;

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
        Wire(events, a.events);
        Wire(deals, a.deals);
        Wire(mail, a.mail);
        Wire(quests, a.quests);
        Wire(worldMap, a.worldMap);
        Wire(pvp, a.pvp);
        Wire(calendar, a.calendar);
        Wire(idle, a.idle);
        Wire(goal, a.goal);
        Wire(goalSkip, a.goalSkip);
        Wire(firstDays, a.firstDays);
        Wire(divinePath, a.divinePath);
        Wire(helpAll, () =>
        {
            int helped = Alliance.Service.HelpAll();
            a.toast?.Invoke(helped > 0 ? $"Helped {helped} all{(helped == 1 ? "y" : "ies")}: +{helped * Alliance.CoinsPerHelp} alliance coins" : "No one to help");
            Refresh();
        });
        Wire(foodStore, a.resources);
        Wire(woodStore, a.resources);
        Wire(stoneStore, a.resources);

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
            LiveEvents.Changed += Refresh;
            PlayerMail.Changed += Refresh;
            PlayerDeals.Changed += Refresh;
            Alliance.Service.Changed += Refresh;
            GameChat.Changed += Refresh;
            ShardChatSync.Changed += Refresh;
            PlayerXp.Changed += OnXp;
            bound = true;
        }
        if (trackers != null) trackers.Bind(new JobTrackersView.Actions
        {
            builders = a.builders, research = a.research, helpAsked = a.helpAsked,
            building = a.building, march = a.march, buildingSprite = a.buildingSprite, toast = a.toast,
        });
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
        LiveEvents.Changed -= Refresh;
        PlayerMail.Changed -= Refresh;
        PlayerDeals.Changed -= Refresh;
        Alliance.Service.Changed -= Refresh;
        GameChat.Changed -= Refresh;
        ShardChatSync.Changed -= Refresh;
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
            avatarIcon.SetOrnate(AvatarFrames.Worn);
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
            playerName.text = CivClient.Mine is { } civ   // with a civilization: "Name · Kemet · TH 5" (the pill is narrow)
                ? $"{n} · {civ.name} · TH {PlayerBuildings.Current.Level(Buildings.TownHall)}"
                : $"{n} · Town Hall {PlayerBuildings.Current.Level(Buildings.TownHall)}";
        if (playerLevel != null)
        {
            int lv = PlayerXp.Level;
            playerLevel.text = lv.ToString();
            if (shownLevel >= 0 && lv > shownLevel) StartCoroutine(PopLevel());   // a level gained while the HUD is up
            shownLevel = lv;
        }
        if (power != null) power.text = PlayerPower.Total().ToString("N0");
        if (coins != null) coins.text = RewardItem.Short(heldCoins ?? inv.coins);
        if (gems != null) gems.text = RewardItem.Short(inv.gems);
        if (food != null) food.text = RewardItem.Short(inv.food);
        if (wood != null) wood.text = RewardItem.Short(inv.wood);
        if (stone != null) stone.text = RewardItem.Short(inv.stone);
        if (stonePill != null) stonePill.SetActive(TownFeatures.IsUnlocked(TownFeatures.Quarry));
        // the first tutorial keeps the HUD simple: Food, Wood and the Builders · Research · Marches bar come after it (user)
        bool intro = !Onboarding.IsDone;
        if (food != null) food.transform.parent.gameObject.SetActive(!intro);
        if (wood != null) wood.transform.parent.gameObject.SetActive(!intro);
        if (trackers != null) trackers.gameObject.SetActive(!intro);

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
        if (eventsDot != null) eventsDot.SetActive(LiveEvents.Claimable > 0);
        if (calendarDot != null) calendarDot.SetActive(PlayerSignIn.Current.CanClaimToday);
        LayoutEventColumn();
        bool pvpOpen = TownFeatures.IsUnlocked(TownFeatures.Arena);
        if (pvpDot != null) pvpDot.SetActive(pvpOpen && (Arena.HasBadge() || Pvp.TournamentOpen(false) || Pvp.TournamentOpen(true)));
        if (helpAll != null) helpAll.gameObject.SetActive(CanHelpAll());
        RefreshBanner();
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

        bool shopOpen = LiveGameData.AllowShop && Onboarding.Reached(BlueprintOnboarding.UnlockDeals);
        if (dealsDot != null) dealsDot.SetActive(shopOpen && PlayerDeals.Current.AnythingReady);
        SetDealsEntryPoints(shopOpen);
        LayoutSide(TownFeatures.IsUnlocked(TownFeatures.DailyQuests),
            shopOpen,
            Onboarding.Reached(BlueprintOnboarding.UnlockMail),
            Onboarding.Reached(BlueprintOnboarding.UnlockLineup),
            Onboarding.Reached(BlueprintOnboarding.UnlockEvents));   // the Daily Sign-in came with Events
        // Alliance opens with its Town Hall level and a rebuilt Alliance Tower
        Lock(allianceLock, null, !TownFeatures.IsUnlocked(TownFeatures.Alliances) || PlayerBuildings.Current.IsRuined(Buildings.AllianceTower));
        Lock(worldMapLock, null, !LiveGameData.AllowWorldMap || !Onboarding.IsDone || !TownFeatures.IsUnlocked(TownFeatures.WorldMap));
        Lock(heroesLock, heroesDot, !Onboarding.Reached(BlueprintOnboarding.UnlockHeroes));
        Lock(skillsLock, skillsDot, !Onboarding.Reached(BlueprintOnboarding.UnlockSkills));
        Lock(backpackLock, backpackDot, !Onboarding.Reached(BlueprintOnboarding.UnlockBackpack));
        Lock(lineupLock, null, !Onboarding.Reached(BlueprintOnboarding.UnlockLineup));
        Lock(eventsLock, eventsDot, !Onboarding.Reached(BlueprintOnboarding.UnlockEvents) || !TownFeatures.IsUnlocked(TownFeatures.Events));
        Lock(pvpLock, pvpDot, !pvpOpen);

        if (trackers != null) trackers.Refresh();
        RefreshChat();
    }

    int? heldCoins;   // while coins fly in, the pill shows this instead of the wallet

    /// <summary>The coin pill keeps showing <paramref name="shown"/> until <see cref="FlyCoins"/> brings the rest in.</summary>
    public void HoldCoins(int shown) { heldCoins = shown; if (coins != null) coins.text = RewardItem.Short(shown); }
    public void ReleaseCoins() { heldCoins = null; Refresh(); }

    /// <summary>Coins fly from <paramref name="from"/> (the tutorial's callout) onto the coin pill, which counts up from the
    /// held number to the wallet (user; the Town's claims fly and count up, see Docs ui-motion).</summary>
    /// <paramref name="toPill"/> false: a screen covers the HUD, so they fly up off the top of the screen and nothing counts.
    /// Run by the Town (<paramref name="layer"/> = its canvas): the HUD itself is switched off while a screen covers it.
    public IEnumerator FlyCoins(RectTransform from, RectTransform layer, bool toPill = true)
    {
        var pill = toPill && coins != null && coins.gameObject.activeInHierarchy ? coins.transform.parent as RectTransform : null;
        if (layer == null || from == null) { heldCoins = null; Refresh(); yield break; }
        const int Pieces = 8;
        const float Flight = 0.7f, Gap = 0.06f, Count = 0.8f;
        Vector2 a = layer.InverseTransformPoint(from.TransformPoint(from.rect.center));
        var end = pill != null ? (RectTransform)pill.Find("Icon") ?? pill : null;
        Vector2 b = end != null ? (Vector2)layer.InverseTransformPoint(end.TransformPoint(end.rect.center))
                                : new Vector2(a.x, layer.rect.yMax + 120f);   // straight up, past the top edge
        var flying = new List<(RectTransform rt, Vector2 ctrl)>();
        for (int i = 0; i < Pieces; i++)
        {
            var go = new GameObject("FlyingCoin", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(layer, false);
            rt.SetAsLastSibling();   // over the tutorial's dim and callout
            rt.sizeDelta = new Vector2(72f, 72f);
            rt.anchoredPosition = a;
            rt.localScale = Vector3.zero;
            var img = go.GetComponent<Image>();
            img.sprite = UiTheme.Instance.coinIcon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            flying.Add((rt, (a + b) * 0.5f + new Vector2(UnityEngine.Random.Range(-220f, 220f), UnityEngine.Random.Range(120f, 300f))));
        }
        int start = heldCoins ?? 0, landed = 0;
        float t0 = Time.unscaledTime;
        while (landed < Pieces)
        {
            float now = Time.unscaledTime - t0;
            landed = 0;
            for (int i = 0; i < flying.Count; i++)
            {
                var (rt, ctrl) = flying[i];
                float k = Mathf.Clamp01((now - i * Gap) / Flight);
                if (k >= 1f) { landed++; if (rt.gameObject.activeSelf) { rt.gameObject.SetActive(false); if (pill != null) pill.localScale = Vector3.one * 1.15f; } continue; }
                if (k <= 0f) continue;
                float e = k * k * (3f - 2f * k);
                rt.anchoredPosition = (1 - e) * (1 - e) * a + 2 * (1 - e) * e * ctrl + e * e * b;
                rt.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.2f, Mathf.Sin(k * Mathf.PI)) * Mathf.Min(1f, k / 0.15f);
            }
            if (pill != null) pill.localScale = Vector3.MoveTowards(pill.localScale, Vector3.one, Time.unscaledDeltaTime * 2f);
            yield return null;
        }
        foreach (var (rt, _) in flying) Destroy(rt.gameObject);
        if (pill == null) { heldCoins = null; yield break; }
        int target = PlayerInventory.Current.coins;
        for (float t = 0f; t < Count; t += Time.unscaledDeltaTime)
        {
            heldCoins = Mathf.RoundToInt(Mathf.Lerp(start, target, t / Count));
            coins.text = RewardItem.Short(heldCoins.Value);
            pill.localScale = Vector3.MoveTowards(pill.localScale, Vector3.one, Time.unscaledDeltaTime * 2f);
            yield return null;
        }
        heldCoins = null;
        pill.localScale = Vector3.one;
        Refresh();
    }

    void SetDealsEntryPoints(bool shopOpen)
    {
        foreach (var b in new[] { foodStore, woodStore, stoneStore })
            if (b != null) b.gameObject.SetActive(shopOpen);
    }

    /// <summary>An ally asks for help that this player hasn't given yet, and helps are left today (as the Alliance screen's Help all).</summary>
    /// <summary>The Help-all button while allies' requests wait (the starter alliance invite points at it), else null.</summary>
    public Button HelpAllReady => helpAll != null && CanHelpAll() ? helpAll : null;

    static bool CanHelpAll()
    {
        var s = Alliance.Service;
        var a = s.Mine;
        return a != null && s.HelpsLeftToday > 0 && a.requests.Any(r => r.memberId != s.PlayerId && !r.helpers.Contains(s.PlayerId));
    }

    /// <summary>The right-hand column: a locked button is hidden (not covered) and the ones left close up from the top.</summary>
    void LayoutSide(bool questsOpen, bool dealsOpen, bool mailOpen, bool lineupOpen, bool calendarOpen)
    {
        float y = -128f;   // HyperCasualKit.MakeTownHud: first button at -128, 146 apart
        foreach (var (b, open) in new[] { (quests, questsOpen), (deals, dealsOpen), (mail, mailOpen), (lineup, lineupOpen), (calendar, calendarOpen) })
        {
            if (b == null) continue;
            b.gameObject.SetActive(open);
            if (!open) continue;
            var rt = (RectTransform)b.transform;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
            y -= 146f;
        }
    }

    /// <summary>The second column: each button only while its event runs, closing up from the top, a dot when something waits.</summary>
    void LayoutEventColumn()
    {
        float y = -128f;
        foreach (var (b, dot, type) in new[] { (firstDays, firstDaysDot, "newPlayer"), (divinePath, divinePathDot, "divinePath") })
        {
            if (b == null) continue;
            var e = LiveEvents.ActiveOf(type);
            b.gameObject.SetActive(e != null);
            if (e == null) continue;
            var rt = (RectTransform)b.transform;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
            y -= 146f;
            if (dot != null) dot.SetActive(e.claimable > 0);
        }
    }

    static void Lock(GameObject cover, GameObject dot, bool locked)
    {
        if (cover != null) cover.SetActive(locked);
        if (locked && dot != null) dot.SetActive(false);
    }

    static string Clock(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling(seconds)));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
    }

    // ---------------------------------------------------------------- chat ticker

    void RefreshChat()
    {
        if (ticker == null) return;
        // the chat comes with the Alliance Tower: nothing until it is rebuilt
        bool show = !PlayerBuildings.Current.IsRuined(Buildings.AllianceTower);
        ticker.gameObject.SetActive(show);
        if (show) ticker.Refresh();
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

    // the idle chest: its fill moves every second (the server is asked every couple of minutes)
    float nextIdle;
    bool wasUnder;
    void Update()
    {
        if (idleRoot == null) return;
        bool under = trackers != null && trackers.IsOpen;   // the open tracker list covers the chest and the goal: they hide
        if (under != wasUnder) { wasUnder = under; nextIdle = 0f; }   // at once, not on the next second
        if (Time.unscaledTime < nextIdle) return;
        nextIdle = Time.unscaledTime + 1f;
        IdleChestClient.RefreshIfStale();
        RefreshGoal(under);
        bool on = IdleChestClient.Available && !under;
        if (idleRoot.activeSelf != on) idleRoot.SetActive(on);
        if (!on) return;
        idleFill.fillAmount = IdleChestClient.Fraction;
        idleLabel.text = IdleChestClient.Label;
        if (idleGlow != null && idleGlow.activeSelf != IdleChestClient.Full) idleGlow.SetActive(IdleChestClient.Full);
    }

    void RefreshGoal(bool hidden)
    {
        if (goalRoot == null) return;
        MainQuestClient.RefreshIfStale();
        var g = hidden ? null : MainQuestClient.Current;
        if (goalRoot.activeSelf != (g != null)) goalRoot.SetActive(g != null);
        if (g == null) return;
        goalText.text = g.text;
        goalProgress.text = g.ready ? "CLAIM!" : $"{g.progress:N0} / {g.goal:N0}";
        goalFill.fillAmount = g.goal > 0 ? Mathf.Clamp01((float)g.progress / g.goal) : 0f;
        if (goalReady != null && goalReady.activeSelf != g.ready) goalReady.SetActive(g.ready);
        if (goalSkip != null)
        {
            bool skip = !g.ready && g.skipGems > 0;
            if (goalSkip.gameObject.activeSelf != skip) goalSkip.gameObject.SetActive(skip);
            if (skip && goalSkipLabel != null) goalSkipLabel.text = GoalSkipArmed ? "Sure?" : g.skipGems.ToString();
        }
    }

    /// <summary>The gem button was tapped once: its label asks to tap again (TownController.SkipGoal).</summary>
    public static bool GoalSkipArmed;
}
