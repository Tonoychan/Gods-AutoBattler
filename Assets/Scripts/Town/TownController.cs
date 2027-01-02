using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The Town scene, the game's hub: the HUD (profile, coins, settings, Store, FIGHT, and a dock for Heroes, Skills,
/// Backpack and Lineup). Tap the Summon Shrine to open the gacha. Keys: B opens the Backpack,
/// H / S the Heroes / Skills screens. Space x3 opens the hidden debug menu (cheats, Lineup, reset).
/// </summary>
public partial class TownController : MonoBehaviour, ISceneReady
{
    [SerializeField] RectTransform canvasRoot;
    [SerializeField] TownBuilding summonShrine;
    [Tooltip("The HUD prefab (Assets/UI/Prefabs/Screens/TownHud.prefab).")]
    [SerializeField] TownHudView hudPrefab;
    [Tooltip("Allow the hidden debug menu (Space x3): coins, heroes, builds, resets.")]
    [SerializeField] bool debugTools = true;
    [Tooltip("Start straight away with the built-in data instead of waiting for the blueprint server (up to its timeout when it isn't running).")]
    [SerializeField] bool skipBlueprintFetch;

    UiKit ui;
    GachaScreen gacha;
    BackpackScreen backpack;
    HeroesScreen heroes;
    SkillsScreen skills;
    CampaignScreen campaign;
    QuestsScreen quests;
    MailScreen mailScreen;
    DealsScreen dealsScreen;
    StoreScreen storeScreen;
    MarketScreen market;
    GurukulScreen gurukul;
    YagnaScreen yagna;
    TirthaScreen tirtha;
    /// <summary>A new building's own full screen is open (Kubera's Market...).</summary>
    bool BuildingScreenOpen => (market != null && market.IsOpen) || (gurukul != null && gurukul.IsOpen) || (yagna != null && yagna.IsOpen) || (tirtha != null && tirtha.IsOpen);
    EventsScreen events;
    PowerSurgeScreen powerSurge;
    TokenShopScreen tokenShop;
    NewPlayerScreen newPlayer;
    MythQuizScreen mythQuiz;
    LiftGovardhanScreen liftGovardhan;
    BattleHonorsScreen battleHonors;
    AllianceDuelScreen allianceDuel;
    MokshaPatamScreen mokshaPatam;
    KuberasWheelScreen kuberasWheel;
    MirrorBrawlScreen mirrorBrawl;
    KurukshetraDraftScreen kurukshetraDraft;
    RelicLabyrinthScreen relicLabyrinth;
    SamudraManthanScreen samudraManthan;
    AsuraInvasionScreen asuraInvasion;
    BarbarianSiegeScreen barbarianSiege;
    DragonFeastScreen dragonFeast;
    KingdomKnockoutScreen knockout;
    KingdomWarScreen kingdomWar;
    EventFightScreen eventFight;
    TrimurtiTowerScreen tower;
    DivinePathScreen divinePath;
    DebugMenu debugMenu;
    BuildingPanel buildingPanel;
    BuildingMenu buildingMenu;
    TownHallScreen townHallScreen;
    ProducerScreen producerScreen;
    ResearchScreen researchScreen;
    AllianceScreen allianceScreen;
    ChatScreen chatScreen;
    ProfileScreen profileScreen;
    PlayerNamePrompt namePrompt;
    OnboardingOverlay onboarding;
    TownHudView hud;
    TMP_Text toast;
    Image toastPill;
    float toastUntil;

    bool booted;   // BootTown waits for the blueprint before it builds the screens; Update must wait too
    /// <summary>True once the Town is built (after the blueprint fetch); the scene transition waits for it.</summary>
    public bool Booted => booted;
    public bool SceneReady => booted;

    SimulationMode2D physicsMode;

    void Start()
    {
        // the Town has no physics, only tap outlines: stepping 2D physics rebuilt every breathing building's polygon
        // collider every step (60+ ms a frame with 14 buildings). Shapes are synced by hand after they move.
        physicsMode = Physics2D.simulationMode;
        Physics2D.simulationMode = SimulationMode2D.Script;
        StartCoroutine(BootTown());
        ConsentPopup.ShowIfNeeded();   // once, before the tutorial: may the game send usage data? (RetentionPlan step 1)
        if (Tracking.Consent != Tracking.ConsentState.Unasked) PhoneNotifications.AskOnceAfterTutorial();   // else after the consent answer
        MainQuestClient.Stale();   // back from a fight or another scene: the goal may have moved
        _ = new BeginnerLoginScreen(canvasRoot).ShowIfReady();   // 7-day Welcome Gifts, while today's gift waits (RetentionPlan step 4)
    }

    IEnumerator BootTown()
    {
        if (GameCatalog.Instance == null) { Debug.LogError("TownController: no GameCatalog in Resources."); yield break; }

        var blueprintSettings = ServerBlueprintSettings.Instance;
        if (blueprintSettings == null)
            Debug.LogWarning("Server Driven Data: missing Resources/ServerBlueprintSettings — all heroes treated as live. Create the asset or pull latest from repo.");
        if (canvasRoot == null) canvasRoot = (RectTransform)FindObjectsByType<Canvas>().First(c => c.isRootCanvas && c.gameObject.scene == gameObject.scene).transform;
        LoadingView loading = null;
        if (Bootstrap.Done) { }   // the Boot scene already fetched the game data
        else if (blueprintSettings != null && blueprintSettings.fetchOnPlay && !skipBlueprintFetch)
        {
            if (UiScreens.Instance.loading != null)
            {
                loading = Instantiate(UiScreens.Instance.loading, canvasRoot, false);
                UiKit.Stretch((RectTransform)loading.transform);
                loading.status.text = "Connecting to the gods…";
                loading.bar.SetInstant(0f);
            }
            bool fetched = false;
            StartCoroutine(FetchBlueprint(blueprintSettings, () => fetched = true));
            for (float t = 0f; !fetched || t < 0.5f; t += Time.unscaledDeltaTime)   // at least half a second, so it never just flashes
            {
                if (loading != null) loading.bar.SetInstant(Mathf.Min(0.9f, t / Mathf.Max(1, blueprintSettings.timeoutSeconds)));
                yield return null;
            }
        }
        else
            LiveGameData.UseOfflineDefaults();

        if (LiveGameData.FeatureFlags.maintenanceMode)
            Debug.LogWarning("Server Driven Data: maintenance mode is on (blueprint).");

        ui = new UiKit(UiTheme.Instance);

        // the camera fills any screen shape with the town art (no side bars on wide phones) and drags to pan
        var bg = GameObject.Find("Background");
        ApplyLayout(bg);
        Physics2D.SyncTransforms();   // the tap outlines follow the buildings to their plots
        var cam = Camera.main;
        if (bg != null && cam != null && bg.TryGetComponent<SpriteRenderer>(out var bgArt))
        {
            if (!cam.TryGetComponent<TownCamera>(out var townCam)) townCam = cam.gameObject.AddComponent<TownCamera>();
            // start on the Town Hall (the middle of the garden on the bigger map)
            var hall = FindObjectsByType<TownBuilding>().FirstOrDefault(b => b.id == Buildings.TownHall);
            townCam.Init(bgArt, hall != null ? (Vector2)hall.transform.position : (Vector2?)null);
        }

        BuildHud();
        if (debugTools && GameEnvironment.Cheats) BuildDebugMenu();

        var banner = GachaBanner.Standard;
        if (banner == null) Debug.LogError($"TownController: no gacha banner at Resources/{GachaBanner.DefaultPath}.");
        else gacha = new GachaScreen(ui, canvasRoot, this, banner);   // its debug "+" moved to the debug menu
        backpack = new BackpackScreen(ui, canvasRoot);
        heroes = new HeroesScreen(ui, canvasRoot)
        {
            OnLineup = () => SceneTransition.Load(GameScenes.Lineup),
            OnSummon = OpenGacha,
        };
        skills = new SkillsScreen(ui, canvasRoot);
        backpack.OnHero = h => heroes.OpenHero(h.name);   // over the Backpack: back returns to it
        backpack.OnSkill = sk => skills.OpenSkill(sk.name);
        campaign = new CampaignScreen(ui, canvasRoot, Toast);
        quests = new QuestsScreen(canvasRoot, QuestGoTo);
        mailScreen = new MailScreen(canvasRoot);
        dealsScreen = new DealsScreen(canvasRoot);
        storeScreen = new StoreScreen(canvasRoot);
        market = new MarketScreen(canvasRoot);
        gurukul = new GurukulScreen(canvasRoot);
        yagna = new YagnaScreen(canvasRoot);
        tirtha = new TirthaScreen(canvasRoot);
        PlayerMail.Welcome();
        events = new EventsScreen(canvasRoot);
        powerSurge = new PowerSurgeScreen(canvasRoot, QuestGoTo);
        EventLook.Of("powerSurge").open = _ => powerSurge.Open();   // from its card on the Live tab
        tokenShop = new TokenShopScreen(canvasRoot);
        events.OpenShop = tokenShop.Open;
        newPlayer = new NewPlayerScreen(canvasRoot, QuestGoTo);
        EventLook.Of("newPlayer").open = _ => newPlayer.Open();
        mythQuiz = new MythQuizScreen(canvasRoot);
        EventLook.Of("mythQuiz").open = _ => mythQuiz.Open();
        liftGovardhan = new LiftGovardhanScreen(canvasRoot);
        EventLook.Of("liftGovardhan").open = _ => liftGovardhan.Open();
        eventFight = new EventFightScreen(canvasRoot) { OpenShop = tokenShop.Open };
        tower = new TrimurtiTowerScreen(canvasRoot) { OpenShop = tokenShop.Open };
        divinePath = new DivinePathScreen(canvasRoot);
        battleHonors = new BattleHonorsScreen(canvasRoot, QuestGoTo) { OpenShop = tokenShop.Open };
        EventLook.Of("battleHonors").open = _ => battleHonors.Open();
        allianceDuel = new AllianceDuelScreen(canvasRoot) { OpenShop = tokenShop.Open };
        EventLook.Of("allianceDuel").open = _ => allianceDuel.Open();
        mokshaPatam = new MokshaPatamScreen(canvasRoot) { OpenShop = tokenShop.Open, OpenQuests = () => { mokshaPatam.Close(); events.Close(); quests.Open(); } };
        EventLook.Of("mokshaPatam").open = _ => mokshaPatam.Open();
        kuberasWheel = new KuberasWheelScreen(canvasRoot) { OpenShop = tokenShop.Open };
        EventLook.Of(KuberasWheelScreen.Type).open = _ => kuberasWheel.Open();
        mirrorBrawl = new MirrorBrawlScreen(canvasRoot) { OpenShop = tokenShop.Open };
        EventLook.Of(MirrorBrawlScreen.Type).open = _ => mirrorBrawl.Open();
        kurukshetraDraft = new KurukshetraDraftScreen(canvasRoot) { OpenShop = tokenShop.Open };
        EventLook.Of(KurukshetraDraftScreen.Type).open = _ => kurukshetraDraft.Open();
        relicLabyrinth = new RelicLabyrinthScreen(canvasRoot) { OpenShop = tokenShop.Open };
        EventLook.Of(RelicLabyrinthScreen.Type).open = _ => relicLabyrinth.Open();
        samudraManthan = new SamudraManthanScreen(canvasRoot) { OpenShop = tokenShop.Open };
        EventLook.Of(SamudraManthanScreen.Type).open = _ => samudraManthan.Open();
        EventLook.Of(SummonFestivalPage.Type).open = _ => { CloseScreens(); OpenGacha(); };   // the Shrine's second banner
        asuraInvasion = new AsuraInvasionScreen(canvasRoot, QuestGoTo) { OpenShop = tokenShop.Open };
        EventLook.Of("asuraInvasion").open = _ => asuraInvasion.Open();
        barbarianSiege = new BarbarianSiegeScreen(canvasRoot) { OpenShop = tokenShop.Open };
        EventLook.Of(BarbarianSiegeScreen.Type).open = _ => barbarianSiege.Open();
        dragonFeast = new DragonFeastScreen(canvasRoot) { OpenShop = tokenShop.Open };
        EventLook.Of(DragonFeastScreen.Type).open = _ => dragonFeast.Open();
        knockout = new KingdomKnockoutScreen(canvasRoot);
        EventLook.Of(KingdomKnockoutScreen.Type).open = _ => knockout.Open();
        tokenShop.OpenLaurels = knockout.OpenShop;
        kingdomWar = new KingdomWarScreen(canvasRoot, samudraManthan);
        EventLook.Of(KingdomWarScreen.Type).open = _ => kingdomWar.Open();
        EventLook.Of(TreasureHunt.Type).open = _ => OpenWorldMap();   // it has no screen of its own: it is on the map
        EventLook.Of(TrimurtiTowerScreen.Type).open = _ => tower.Open();
        EventLook.Of("divinePath").open = _ => divinePath.Open();
        foreach (var type in new[] { "bossRush", "tandava" }) EventLook.Of(type).open = _ => eventFight.Open(type);
        LiveEvents.Refresh(true);

        // every building: a name tag (level, upgrade arrow, build timer); tapping opens its panel
        buildingPanel = new BuildingPanel(ui, canvasRoot, Toast);
        townHallScreen = new TownHallScreen(ui, canvasRoot);
        producerScreen = new ProducerScreen(ui, canvasRoot, Toast);
        researchScreen = new ResearchScreen(ui, canvasRoot, Toast);
        allianceScreen = new AllianceScreen(ui, canvasRoot, Toast);
        chatScreen = new ChatScreen(canvasRoot, OpenAllianceFeature);
        allianceScreen.OpenChatScreen = () => chatScreen.Open(ChatTab.Alliance);
        buildingMenu = new BuildingMenu(ui, canvasRoot, OpenBuildingScreen, UpgradeBuilding);
        foreach (var b in FindObjectsByType<TownBuilding>())
        {
            var building = b;
            building.onClick.AddListener(() => OpenBuilding(building.id));
            AddNameTag(building);
        }

        // a defeat tip's GO (RetentionPlan step 6): open where it points
        if (GoOnArrival is { } goTo) { GoOnArrival = null; QuestGoTo(goTo); }
        // back from a battle (or the Lineup) started on an area map: reopen that map
        if (CampaignScreen.ReopenArea >= 0)
        {
            campaign.OpenArea(CampaignScreen.ReopenArea);
            CampaignScreen.ReopenArea = -1;
        }
        // back from an alliance battle (boss, expedition, war, temple): reopen the alliance
        if (CustomBattle.ReturnToAlliance)
        {
            CustomBattle.ReturnToAlliance = false;
            allianceScreen.Open();
        }
        // back from an event's fight, or from setting its team
        if (EventFightScreen.Reopen != null)
        {
            if (EventFightScreen.Reopen == TrimurtiTowerScreen.Type) tower.Open(); else if (EventFightScreen.Reopen == MirrorBrawlScreen.Type) mirrorBrawl.Open(); else if (EventFightScreen.Reopen == KurukshetraDraftScreen.Type) kurukshetraDraft.Open(); else if (EventFightScreen.Reopen == RelicLabyrinthScreen.Type) relicLabyrinth.Open(); else if (EventFightScreen.Reopen == SamudraManthanScreen.Type) samudraManthan.Open(); else if (EventFightScreen.Reopen == BarbarianSiegeScreen.Type) barbarianSiege.Open(); else if (EventFightScreen.Reopen == KingdomKnockoutScreen.Type) knockout.Open(); else if (EventFightScreen.Reopen == KingdomWarScreen.Type) kingdomWar.Open(); else eventFight.Open(EventFightScreen.Reopen);
            EventFightScreen.Reopen = null;
        }
        // back from an Arena fight or from setting an Arena team: reopen Events on the Arena tab
        Arena.Editing = Arena.Team.None;
        if (CustomBattle.ReturnToArena)
        {
            CustomBattle.ReturnToArena = false;
            events.Open(EventsTab.Arena);
        }
        Pvp.Editing = Pvp.Mode.None;
        bool openBracket = Pvp.ShowBracket;
        Pvp.ShowBracket = false;
        if (Pvp.Reopen == Pvp.Mode.Unranked)
        {
            Pvp.Reopen = Pvp.Mode.None;
            events.Open(EventsTab.Unranked);
        }
        else if (Pvp.Reopen == Pvp.Mode.Ranked)
        {
            Pvp.Reopen = Pvp.Mode.None;
            events.Open(EventsTab.Ranked);
        }
        if (openBracket) events.ShowBracket();
        // from the World Map's tracker: open that building (its upgrade panel, or its own screen)
        if (reopen.id != null)
        {
            var r = reopen;
            reopen = default;
            if (r.screen) OpenBuildingScreen(r.id); else OpenBuilding(r.id);
        }
        if (reopenEvent != null)   // from the World Map's Events
        {
            string type = reopenEvent;
            reopenEvent = null;
            if (type == TokenShopEvent) tokenShop.Open(); else EventLook.Of(type).open?.Invoke(null);
        }

        // first launch: ask for the player's name (on top of everything)
        profileScreen = new ProfileScreen(ui, canvasRoot, () => namePrompt.OpenRename(PlayerProfile.Name),
            () => civChoice?.Open(!CivClient.NeedsChoice, () => { profileScreen.Refresh(); hud?.Refresh(); }));
        namePrompt = new PlayerNamePrompt(ui, canvasRoot, _ => { hud?.Refresh(); profileScreen.Refresh(); StartCoroutine(CivThenOnboarding()); });
        civChoice = new CivChoiceScreen(canvasRoot, Toast);
        onboarding = new OnboardingOverlay(canvasRoot);
        onboarding.Skip = () => _ = SkipTutorial();
        onboarding.CanSkip = () => LiveGameData.AllowTutorial && (!Onboarding.IsDone || unlockIntroRunning || questsTutorialRunning || townHall3Running);
        if (gacha != null) gacha.RevealDone += () =>
        {
            int step = Onboarding.Step;
            if (step == Onboarding.SummonOnce) Next(Onboarding.FirstHero);
            else if (step == Onboarding.SummonTenHero) Next(Onboarding.SummonTenSkill);
            else if (step == Onboarding.SummonTenSkill) Next(Onboarding.LeaveSummon2);
        };
        if (!PlayerNamePrompt.HasName) namePrompt.Open();
        else StartCoroutine(CivThenOnboarding());

        GrantStartingResources();
        SafeAreaLayout.Apply(canvasRoot);   // every screen built above stays clear of notches
        if (loading != null) Destroy(loading.gameObject);
        // hits by real players since the last visit. shortcut: checked when the Town loads; poll if a raid must show while you stay in it
        if (TownFeatures.IsUnlocked(TownFeatures.WorldMap)) _ = World.Online?.RefreshShardAsync();
        booted = true;
    }

    /// <summary>Building upgrades and research now cost Food, Wood and Stone: an existing player gets a one-time start
    /// (with a Mail saying why); a new game starts with enough to rebuild its first ruins.</summary>
    static void GrantStartingResources()
    {
        if (PlayerPrefs.GetInt(ResourcesWelcomeKey, 0) == 1) return;
        PlayerPrefs.SetInt(ResourcesWelcomeKey, 1);
        PlayerPrefs.Save();
        var inv = PlayerInventory.Current;
        // signed in, the server gives it once an account (Docs/ServerRewards.md step 5); offline as before
        if (Onboarding.IsDone)
        {
            _ = TutorialGifts.Claim("start_resources", () => inv.Grant(new ResourceCost(5000, 5000, 2000), "welcome_resources"));
            PlayerMail.Send(MailKind.System, "Food, Wood and Stone",
                "Buildings and research are now paid with Food, Wood and Stone instead of coins. Here are 5,000 Food, 5,000 Wood and 2,000 Stone to start. Farms, mills and quarries are on their way.",
                "Vishvakarma");
        }
        else _ = TutorialGifts.Claim("start_resources", () => inv.Grant(new ResourceCost(5000, 5000), "starting_resources"));   // a new player's Food and Wood (user)
    }

    public const string ResourcesWelcomeKey = "town.resourcesWelcome";
    /// <summary>Food and Wood given when the intro tutorial ends.</summary>
    public const int TutorialGift = 2000;

    /// <summary>The bigger Town map (Resources/TownLayout): its background and each building on its plot. The scene
    /// keeps the old art and places, so without a layout nothing changes.</summary>
    static void ApplyLayout(GameObject bg)
    {
        var layout = TownLayout.Instance;
        if (layout == null || layout.background == null || bg == null || !bg.TryGetComponent<SpriteRenderer>(out var art)) return;
        art.sprite = layout.background;
        var placed = FindObjectsByType<TownBuilding>(FindObjectsInactive.Include);
        foreach (var b in placed)
            if (layout.TryGetPlot(b.id, out var at))
            {
                var p = TownLayout.ToWorld(at, art.bounds);
                b.transform.position = new Vector3(p.x, p.y, b.transform.position.z);
                b.GetComponent<SpriteRenderer>().sortingOrder = Mathf.RoundToInt(-p.y * 10f);   // lower on screen draws in front
            }
        // the buildings the scene doesn't have yet (the 9 new ones) are made here, on their plots
        var model = placed.FirstOrDefault();
        var tierArt = TownBuildingArt.Instance;
        foreach (var id in Buildings.All)
        {
            if (placed.Any(b => b.id == id) || !layout.TryGetPlot(id, out var at) || tierArt == null) continue;
            var tier = tierArt.For(id, 1);
            if (tier == null || tier.sprite == null) continue;
            var p = TownLayout.ToWorld(at, art.bounds);
            var go = new GameObject(id);
            if (model != null) go.transform.SetParent(model.transform.parent);
            go.transform.position = new Vector3(p.x, p.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = tier.sprite;
            sr.sortingOrder = Mathf.RoundToInt(-p.y * 10f);
            go.AddComponent<PolygonCollider2D>().isTrigger = true;   // follows the sprite's outline
            var building = go.AddComponent<TownBuilding>();
            building.id = id;
            building.displayName = Buildings.Name(id);
            var fx = go.AddComponent<TownBuildingFx>();
            if (model != null && model.TryGetComponent<TownBuildingFx>(out var mfx)) fx.swayMaterial = mfx.swayMaterial;
            fx.Show(tier);
        }
    }

    static IEnumerator FetchBlueprint(ServerBlueprintSettings s, System.Action done)
    {
        yield return ServerBlueprintLoader.Fetch(s);
        done();
    }

    /// <summary>Wraps a HUD button that stays locked until the tutorial reaches <paramref name="step"/>.</summary>
    System.Action Gate(int step, System.Action open) => () =>
    {
        if (Onboarding.Reached(step)) open();
        else Toast(step >= Onboarding.Done ? "Unlocks after the tutorial" : "Unlocks soon: follow the tutorial");
    };

    System.Action DealsEntry(System.Action open) => () =>
    {
        if (!LiveGameData.AllowShop) { Toast(BlueprintLiveOps.StringOrDefault("toast.shop_disabled", "Deals are unavailable")); return; }
        open();
    };

    /// <summary>Saves the next tutorial step and shows it a moment later (after the screen it opened has drawn).</summary>
    void Next(int step)
    {
        Onboarding.Step = step;
        StartCoroutine(RunOnboardingSoon());
    }

    /// <summary>Tutorial: watch the Shrine rebuild (taps blocked), then carry on.</summary>
    IEnumerator AfterRebuild()
    {
        onboarding.Block();
        while (PlayerBuildings.Current.IsRuined(Buildings.SummonShrine)) yield return null;
        Onboarding.Step = Onboarding.GotCoins;
        RunOnboarding();
    }

    int coinsFlownFor = -1;   // a step can run again (a screen reopened): its coins fly once
    bool skillsIntroShown;   // the Skills screen's card intro (before Combine) has been tapped through

    IEnumerator CoinsFromCallout(int step, bool toPill)
    {
        if (coinsFlownFor == step) yield break;
        coinsFlownFor = step;
        if (toPill) hud?.HoldCoins(Mathf.Max(0, PlayerInventory.Current.coins - Onboarding.StartCoins));   // the pill counts up when they land
        yield return new WaitForSecondsRealtime(onboarding.StepDelay + 0.35f);   // the callout is up and read for a moment
        if (Onboarding.Step == step && hud != null) yield return hud.FlyCoins(onboarding.Bubble, canvasRoot, toPill);
        else if (toPill) hud?.ReleaseCoins();
    }

    IEnumerator RunOnboardingSoon()
    {
        yield return null;   // the screen the tap opened draws first; the overlay adds its own step delay
        RunOnboarding();
    }

    /// <summary>A tutorial summon: tops coins up so it can't fail, sets what it gives, pulls.</summary>
    async void TutorialPull(int pulls, int step)
    {
        onboarding.Hide();
        var inv = PlayerInventory.Current;
        int cost = GachaBanner.Standard.Cost(pulls);
        if (inv.coins < cost) await TutorialGifts.Claim("topup", () => inv.AddCoins(cost - inv.coins), step, pulls);   // the server tops it up
        BlueprintOnboarding.ApplyGachaForStep(step);
        if (pulls == 1) gacha.PullOne(); else gacha.PullTen();
    }

    RectTransform ResolveOnboardingTarget(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        return id switch
        {
            "hud.fight" => hud?.Tab("fight"),
            "hud.heroes" => hud?.Tab("heroes"),
            "hud.skills" => hud?.Tab("skills"),
            "hud.backpack" => hud?.Tab("backpack"),
            "hud.lineup" => hud?.Tab("lineup"),
            "gacha.summon1" => gacha?.PullOneButton,
            "gacha.summon10" => gacha?.PullTenButton,
            "gacha.done" => gacha?.DoneButton,
            "gacha.back" => gacha?.BackButton,
            "heroes.summon" => heroes?.SummonButton,
            "skills.combine" => skills?.UpgradeButton,
            "skills.back" => skills?.BackButton,
            "backpack.heroTab" => backpack?.HeroTab,
            "backpack.back" => backpack?.BackButton,
            _ => null,
        };
    }

    void AtStep(int step, RectTransform target, string defaultMessage, System.Action tap, bool defaultAnywhere = false)
    {
        var resolved = ResolveOnboardingTarget(BlueprintOnboarding.TargetId(step)) ?? target;
        string message = BlueprintOnboarding.Message(step, defaultMessage);
        bool anywhere = BlueprintOnboarding.TapAnywhere(step, defaultAnywhere);
        onboarding.Show(message, () => resolved != null ? onboarding.RectOf(resolved) : (Rect?)null, tap, anywhere);
    }

    void ShowStep(int step, System.Func<Rect?> target, string defaultMessage, System.Action tap, bool defaultAnywhere = false)
    {
        var tid = BlueprintOnboarding.TargetId(step);
        if (!string.IsNullOrEmpty(tid) && ResolveOnboardingTarget(tid) is RectTransform rt)
        {
            AtStep(step, rt, defaultMessage, tap, defaultAnywhere);
            return;
        }

        string message = BlueprintOnboarding.Message(step, defaultMessage);
        bool anywhere = BlueprintOnboarding.TapAnywhere(step, defaultAnywhere);
        onboarding.Show(message, target, tap, anywhere);
    }

    /// <summary>Shows the tutorial step the player is on. Each step points at one real button; only that tap goes through.</summary>
    CivChoiceScreen civChoice;

    /// <summary>A server game without a civilization chooses one first (Docs/Civilizations.md): it picks the tutorial's
    /// heroes. An older account that finished the tutorial chooses once too. Offline: the default heroes, no choice.</summary>
    IEnumerator CivThenOnboarding()
    {
        if (Account.SignedIn)
        {
            var asked = CivClient.Refresh();
            for (float t = 0f; !asked.IsCompleted && t < 10f; t += Time.unscaledDeltaTime) yield return null;
        }
        if (CivClient.NeedsChoice && civChoice != null)
        {
            while (ConsentPopup.IsOpen) yield return null;   // the one-time analytics question first
            civChoice.Open(false, RunOnboarding);
        }
        else RunOnboarding();
    }

    void RunOnboarding()
    {
        if (onboarding == null) return;
        if (!LiveGameData.AllowTutorial || (BlueprintOnboarding.HasConfig && !BlueprintOnboarding.Enabled))
        {
            Onboarding.Step = Onboarding.Done;
            onboarding.Hide();
            hud?.Refresh();
            return;
        }
        hud?.Refresh();
        int step = Onboarding.Step;
        if (step >= Onboarding.Done) { onboarding.Hide(); return; }
        var shrine = FindObjectsByType<TownBuilding>(FindObjectsInactive.Include).FirstOrDefault(b => b.id == Buildings.SummonShrine);   // hidden while a screen is open
        if (shrine == null || gacha == null) { Onboarding.Step = Onboarding.Done; onboarding.Hide(); return; }
        string R(string text) => $"<color=#B0442E>{text}</color>";
        Rect? ShrineRect() => onboarding.RectOf(shrine.GetComponent<Collider2D>().bounds);
        void Ensure(bool open, System.Action opener) { if (!open) { CloseScreens(); if (gacha.IsOpen) gacha.Close(); opener(); } }
        string hero2 = GameCatalog.Instance.Hero(Onboarding.SecondHeroName)?.displayName ?? Onboarding.SecondHeroName;
        string skill1 = GameCatalog.Instance.Skill(Onboarding.FirstSkillName)?.DisplayName ?? "the skill";
        int tenCost = GachaBanner.Standard.Cost(10);

        switch (step)
        {
            case Onboarding.RebuildShrine:
                if (PlayerBuildings.Current.IsBuilding(Buildings.SummonShrine)) { StartCoroutine(AfterRebuild()); break; }   // reopened mid-rebuild: coins already given
                ShowStep(step, ShrineRect, $"Welcome, {R(PlayerProfile.Name)}! Demons left our town in ruins. Let us rebuild the {R("Summon Shrine")} first: it is where heroes answer your call. Tap it!",
                    () =>
                    {
                        PlayerBuildings.Current.Rebuild(Buildings.SummonShrine, free: true);
                        hud?.HoldCoins(PlayerInventory.Current.coins);   // the gift shows only when it flies in at GotCoins
                        _ = TutorialGifts.Claim("start_coins", () => PlayerInventory.Current.AddCoins(Onboarding.StartCoins));
                        StartCoroutine(AfterRebuild());
                    });
                break;
            case Onboarding.GotCoins:
                // the 200 coins fly out of the callout onto the coin pill, which counts 0 -> 200 (user)
                StartCoroutine(CoinsFromCallout(Onboarding.GotCoins, true));
                ShowStep(step, ShrineRect, $"The Shrine stands again! Here are {R(Onboarding.StartCoins + " coins")}. We use coins to call heroes at the Shrine: {R($"one summon costs {GachaBanner.Standard.Cost(1)}")}. Tap the Shrine to go in.",
                    () => { CloseScreens(); OpenGacha(); Next(Onboarding.SummonOnce); });
                break;
            case Onboarding.SummonOnce:
                Ensure(gacha.IsOpen, OpenGacha);
                AtStep(step, gacha.PullOneButton, $"Tap {R("Summon x1")}. Only that button works for now: the rest waits until your first hero arrives.",
                    () => TutorialPull(1, step));
                break;
            case Onboarding.FirstHero:
                AtStep(step, null, $"Your first hero, {R(Onboarding.FirstHeroName)}! Strong, loyal and ready for battle. More of the town opens up as you go.",
                    () => Next(Onboarding.LeaveSummon));
                break;
            case Onboarding.LeaveSummon:
            case Onboarding.LeaveSummon2:
            {
                int next = step == Onboarding.LeaveSummon ? Onboarding.OpenHeroes : Onboarding.OpenSkills;
                if (!gacha.IsOpen) { Next(next); break; }
                if (gacha.ShowingResults)   // look at what came out first; Done closes the results
                {
                    AtStep(step, gacha.DoneButton, step == Onboarding.LeaveSummon ? $"Tap {R("Done")} when you're ready." : $"{R($"10 {skill1} shards")}! Ten shards make a skill. Tap {R("Done")}.",
                        () => { gacha.ToMain(); StartCoroutine(RunOnboardingSoon()); });
                    break;
                }
                AtStep(step, gacha.BackButton, step == Onboarding.LeaveSummon ? $"Tap {R("Back")} to return to the town." : $"Well done! Tap {R("Back")}: the town has more for you now.",
                    () => { gacha.Close(); Next(next); });
                break;
            }
            case Onboarding.OpenHeroes:
                Ensure(!gacha.IsOpen, () => { });
                AtStep(step, hud.Tab("heroes"), $"The {R("Heroes")} button is open now. Tap it to meet your heroes.",
                    () => { CloseScreens(); heroes.Open(); Next(Onboarding.HeroesIntro); });
                break;
            case Onboarding.HeroesIntro:
                Ensure(heroes.IsOpen, heroes.Open);
                heroes.Unfold(Onboarding.FirstHeroName);   // its section may have been folded earlier
                StartCoroutine(CoinsFromCallout(Onboarding.HeroesIntro, false));   // the Heroes screen covers the coin pill: they fly off the top (user)
                ShowStep(step, () => heroes.Tile(Onboarding.FirstHeroName) is RectTransform shiva ? onboarding.RectOf(shiva) : null, $"These are all the heroes in the game. The bright ones are yours; the rest wait to be summoned. Here are {R($"{RewardItem.Short(tenCost * 2)} coins")}: enough for {R("two Summon x10")}!",
                    async () => { await TutorialGifts.Claim("summon_coins", () => PlayerInventory.Current.AddCoins(tenCost * 2)); Next(Onboarding.HeroesToSummon); }, true);   // Shiva lit, any tap continues
                break;
            case Onboarding.HeroesToSummon:
                Ensure(heroes.IsOpen, heroes.Open);
                AtStep(step, heroes.SummonButton, $"Tap {R("Summon Heroes")} to go to the Shrine.",
                    () => { Onboarding.Step = Onboarding.SummonTenHero; heroes.PressSummon(); StartCoroutine(RunOnboardingSoon()); });
                break;
            case Onboarding.SummonTenHero:
                Ensure(gacha.IsOpen, OpenGacha);
                gacha.ToMain();
                AtStep(step, gacha.PullTenButton, $"Tap {R("Summon x10")}: ten calls at once.",
                    () => TutorialPull(10, step));
                break;
            case Onboarding.SummonTenSkill:
                Ensure(gacha.IsOpen, OpenGacha);
                AtStep(step, gacha.ShowingResults ? gacha.AgainButton : gacha.PullTenButton,
                    $"{R($"10 {hero2} shards")}! Ten shards make a whole hero. Now tap {R("Summon x10")} once more.",
                    () => TutorialPull(10, step));
                break;
            case Onboarding.OpenSkills:
                Ensure(!gacha.IsOpen, () => { });
                AtStep(step, hud.Tab("skills"), $"{R("Skills")} and {R("Backpack")} are open now. Tap {R("Skills")}.",
                    () => { CloseScreens(); skills.OpenSkill(Onboarding.FirstSkillName); Next(Onboarding.CombineSkill); });
                break;
            case Onboarding.CombineSkill:
                Ensure(skills.IsOpen, () => skills.OpenSkill(Onboarding.FirstSkillName));
                if (!skillsIntroShown)   // first the new skill's card, then Combine (user); same step id, so saves and blueprint texts still fit
                {
                    onboarding.Show($"Your first skill: {R(skill1)}! Heroes carry skills into battle. The dark ones are still to be found: summon to unlock more.",
                        () => skills.Tile(Onboarding.FirstSkillName) is RectTransform card ? onboarding.RectOf(card) : null,
                        () => { skillsIntroShown = true; RunOnboarding(); }, true);
                    break;
                }
                AtStep(step, skills.UpgradeButton, $"Ten shards make the skill. Tap {R("Combine")} to get {R(skill1)}.",
                    () => { skills.PressUpgrade(); Next(Onboarding.LeaveSkills); });
                break;
            case Onboarding.LeaveSkills:
                if (!skills.IsOpen) { Next(Onboarding.OpenBackpack); break; }
                AtStep(step, skills.BackButton, $"{R(skill1)} is yours: heroes can carry it into battle. Tap {R("Back")}.",
                    () => { skills.Close(); Next(Onboarding.OpenBackpack); });
                break;
            case Onboarding.OpenBackpack:
                AtStep(step, hud.Tab("backpack"), $"Now tap the {R("Backpack")}: every shard you collect is kept there.",
                    () => { CloseScreens(); backpack.Open(); Next(Onboarding.HeroTab); });
                break;
            case Onboarding.HeroTab:
                Ensure(backpack.IsOpen, backpack.Open);
                AtStep(step, backpack.HeroTab, $"Tap {R("Hero shards")}.", () => { backpack.PressHeroTab(); Next(Onboarding.CombineHero); });
                break;
            case Onboarding.CombineHero:
            {
                Ensure(backpack.IsOpen, backpack.Open);
                var combine = backpack.FirstCombine;
                if (combine == null) { Next(Onboarding.CloseBackpack); break; }
                AtStep(step, combine, $"Your {R($"10 {hero2} shards")} are ready. Tap {R("Combine")}!", () => { backpack.PressFirstCombine(); Next(Onboarding.CloseBackpack); });
                break;
            }
            case Onboarding.CloseBackpack:
                if (!backpack.IsOpen) { Next(Onboarding.OpenLineup); break; }
                AtStep(step, backpack.BackButton, $"{R(hero2)} joins you! Tap {R("Back")}.", () => { backpack.Close(); Next(Onboarding.OpenLineup); });
                break;
            case Onboarding.OpenLineup:
                AtStep(step, hud.Tab("lineup"), $"The {R("Lineup")} is open now: it is where you choose who fights. Tap {R("Lineup")}.",
                    () => { Onboarding.Step = Onboarding.InLineup; onboarding.Hide(); SceneTransition.Load(GameScenes.Lineup); });
                break;
            case Onboarding.GoodLuck:
                AtStep(step, null, $"Well fought, {R(PlayerProfile.Name)}! Events, deals and mail are open now. Take {R("2,000 Food and Wood")} and start rebuilding: tap a ruin with the {R("!")} sign. Good luck on your journey!",
                    async () =>
                    {
                        Onboarding.Step = Onboarding.Done;
                        onboarding.Hide();
                        // the tutorial's gift: enough to rebuild and upgrade at once (user request 2026-12-17)
                        var gift = new ResourceCost(TutorialGift, TutorialGift);
                        await TutorialGifts.Claim("finish_gift", () => PlayerInventory.Current.Grant(gift, "tutorial_gift"));
                        RewardsPopup.Show(canvasRoot, new[] { RewardItem.Of(SaveSync.Currency.Food, TutorialGift), RewardItem.Of(SaveSync.Currency.Wood, TutorialGift) }, "Tutorial complete");
                        hud?.Refresh();
                    });
                break;
            default:
                if (step < Onboarding.TapLevel0)   // left the Lineup mid-tutorial (or restarted): build the team again
                    AtStep(step, hud.Tab("lineup"), $"Tap {R("Lineup")} to build your team.", () => { onboarding.Hide(); SceneTransition.Load(GameScenes.Lineup); });
                else
                {
                    if (step != Onboarding.TapLevel0) Onboarding.Step = Onboarding.TapLevel0;   // left the battle early
                    AtStep(Onboarding.TapLevel0, hud.Tab("fight"), $"Your team is ready! Tap {R("Level 0")} for your first battle.", () => { onboarding.Hide(); Onboarding.StartLevel0(); });
                }
                break;
        }
    }

    void OnDestroy()
    {
        Physics2D.simulationMode = physicsMode;
        gacha?.Dispose();
        backpack?.Dispose();
        heroes?.Dispose();
        skills?.Dispose();
        campaign?.Dispose();
        quests?.Dispose();
        mailScreen?.Dispose();
        dealsScreen?.Dispose();
        storeScreen?.Dispose();
        market?.Dispose();
        gurukul?.Dispose();
        yagna?.Dispose();
        tirtha?.Dispose();
        events?.Dispose();
        researchScreen?.Dispose();
        allianceScreen?.Dispose();
        chatScreen?.Dispose();
    }

    /// <summary>A chat rally card's Go: the Alliance screen on that feature (boss, wars, temples, expedition).</summary>
    void OpenAllianceFeature(string id)
    {
        chatScreen.Close();
        CloseScreens();
        if (!allianceScreen.IsOpen) OpenBuildingScreen(Buildings.AllianceTower);
        if (allianceScreen.IsOpen) allianceScreen.OpenFeature(id);
    }

    void Update()
    {
        if (!booted) return;
        if (namePrompt != null && namePrompt.IsOpen) return;   // typing the name: no shortcuts, no debug menu
        HandleKeys();          // before the debug menu, so an Esc that closes the menu doesn't also close the backpack
        debugMenu?.Tick();
        gacha?.Tick();
        backpack?.Tick();
        heroes?.Tick();
        skills?.Tick();
        // finished builds level up (also while away: checked on load and every frame)
        var done = PlayerBuildings.Current.Tick();
        if (done != null)
            foreach (var id in done)   // a finished rebuild stays at level I; upgrades reach II and up
            {
                FindObjectsByType<BuildFx>().FirstOrDefault(f => f.GetComponent<TownBuilding>().id == id)?.Finish();
                Toast(PlayerBuildings.Current.Level(id) <= 1 ? $"{Buildings.Name(id)} rebuilt!" : $"{Buildings.Name(id)} reached level {PlayerBuildings.Current.Level(id)}!");
                if (id == Buildings.TownHall) LiveEvents.Refresh(true);   // events open with it
            }
        buildingPanel?.Tick();
        buildingMenu?.Tick();
        townHallScreen?.Tick();
        producerScreen?.Tick();
        researchScreen?.Tick();
        Alliance.Service.Tick();   // bots help, chat and ask (prototype)
        Arena.Tick();              // daily attacks reset, bots take their Arena fights (prototype)
        Pvp.Tick();                // ranked bots take their fights; the month and roster roll over (prototype)
        GameChat.Tick();           // World players talk, private messages get answers (prototype)
        ShardChatSync.Tick();      // shard global / alliance (step 5.8)
        allianceScreen?.Tick();
        market?.Tick();
        gurukul?.Tick();
        yagna?.Tick();
        tirtha?.Tick();
        NewPlayerScreen.TellServer();
        if (!LiveEvents.Loaded) LiveEvents.Refresh();   // once, for the red dots (retried a minute later if it failed); then the Events screen and the player's own actions ask
        TickQuestsTutorial();
        TickTownHall3Tutorial();
        TickUnlockIntros();
        var researched = PlayerResearch.Current.Tick();   // the research slot finishes (also while away)
        if (researched != null) Toast($"{researched.name} reached level {PlayerResearch.Current.Level(researched.id)}!");
        if (toastPill != null && toastPill.gameObject.activeSelf && Time.unscaledTime > toastUntil) toastPill.gameObject.SetActive(false);

        // a full-screen screen hides the town completely: stop drawing the world under it (GPU and battery on phones)
        bool covered = backpack.IsOpen || kurukshetraDraft.IsOpen || relicLabyrinth.IsOpen || samudraManthan.IsOpen || powerSurge.IsOpen || eventFight.IsOpen || tower.IsOpen || divinePath.IsOpen || battleHonors.IsOpen || allianceDuel.IsOpen || mokshaPatam.IsOpen || kuberasWheel.IsOpen || mirrorBrawl.IsOpen || asuraInvasion.IsOpen || barbarianSiege.IsOpen || dragonFeast.IsOpen || knockout.IsOpen || kingdomWar.IsOpen || heroes.IsOpen || skills.IsOpen || campaign.IsOpen || quests.IsOpen || events.IsOpen || mailScreen.IsOpen || dealsScreen.IsOpen || storeScreen.IsOpen || (gacha != null && gacha.IsOpen)
                       || researchScreen.IsOpen || allianceScreen.IsOpen || BuildingScreenOpen;
        SetWorldVisible(!covered);
        if (!covered) PlaceNameTags();
        TickBurning(covered);
    }

    Camera worldCam;
    int worldMask = -1;
    bool worldHidden;

    GameObject[] worldRoots;
    static readonly string[] WorldRootNames = { "Background", "Buildings", "Ambience", "Walkers" };

    /// <summary>
    /// Under a full-screen screen the town is switched off, not just hidden: the camera keeps clearing the screen
    /// but draws nothing, the town's objects (art, buildings, walkers, petals) are deactivated so their scripts,
    /// animators and particles stop, and the HUD and the building labels stop drawing under the screen.
    /// </summary>
    void SetWorldVisible(bool visible)
    {
        if (visible != worldHidden) return;
        if (worldCam == null) worldCam = Camera.main;
        if (worldCam == null) return;
        if (!visible) { worldMask = worldCam.cullingMask; worldCam.cullingMask = 0; }
        else worldCam.cullingMask = worldMask;
        if (worldCam.TryGetComponent<TownCamera>(out var pan)) pan.enabled = visible;   // no dragging the hidden town

        if (worldRoots == null)
        {
            var found = new System.Collections.Generic.List<GameObject>();
            foreach (var n in WorldRootNames) { var go = GameObject.Find(n); if (go != null) found.Add(go); }
            worldRoots = found.ToArray();
        }
        foreach (var go in worldRoots) if (go != null) go.SetActive(visible);

        if (hud != null)
        {
            hud.gameObject.SetActive(visible);
            if (visible) hud.Refresh();   // coins, timers and badges may have changed while it was off
        }
        foreach (var t in nameTags)
        {
            if (t.tag != null) t.tag.gameObject.SetActive(visible);
            if (t.plaque != null) t.plaque.gameObject.SetActive(visible);
        }
        if (!visible) foreach (var bu in bubbles) bu.rect.gameObject.SetActive(false);   // shown again by the label pass when ready
        worldHidden = !visible;
    }

    // ================================================================ name tags

    class NameTag
    {
        public TownBuilding building;
        public RectTransform tag, plaque, arrow, timer, timerFill, rebuild;
        public TMP_Text label, level, timerText, status;
        public Image statusIcon;                 // left of the status text (the Yagna Altar's blessing)
        public Collider2D col;                   // cached: looked up once, not every frame
        public int shownLevel = -1;
        public Sprite built;                     // the building's own art, swapped for the ruins while it's ruined
        public GameObject fire;                  // while the castle burns
        public float nextStatus, nextTimerText, popAt = -10f;   // popAt: the level plaque pops when the number changes
    }

    Canvas rootCanvas;

    /// <summary>
    /// Where each building's wooden level plaque hangs, as a point in its outline (0-1 from the bottom-left of the
    /// collider bounds): on a wall or beside the base, clear of the name tag.
    /// </summary>
    static Vector2 PlaqueSpot(string id) => id switch
    {
        Buildings.TownHall => new Vector2(0.86f, 0.42f),
        Buildings.SummonShrine => new Vector2(0.86f, 0.36f),
        Buildings.CoinMine => new Vector2(0.86f, 0.42f),
        Buildings.Academy => new Vector2(0.12f, 0.42f),
        Buildings.AllianceTower => new Vector2(0.86f, 0.3f),
        _ => new Vector2(0.85f, 0.35f),
    };

    /// <summary>Size of the level plaques (and their arrows) relative to how they were first drawn.</summary>
    const float PlaqueScale = 0.5f;

    static Sprite woodSprite;
    /// <summary>A small wooden board: grained planks, a dark rim and two brass nails (drawn once).</summary>
    static Sprite Wood
    {
        get
        {
            if (woodSprite != null) return woodSprite;
            const int W = 96, H = 72, R = 12, Rim = 4;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "WoodPlaque", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            var light = new Color(0.72f, 0.47f, 0.24f);
            var dark = new Color(0.48f, 0.29f, 0.12f);
            var rimCol = new Color(0.27f, 0.15f, 0.06f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    // rounded-rect distance (negative inside)
                    float qx = Mathf.Max(Mathf.Abs(x + 0.5f - W / 2f) - (W / 2f - R), 0f);
                    float qy = Mathf.Max(Mathf.Abs(y + 0.5f - H / 2f) - (H / 2f - R), 0f);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) - R;
                    float a = Mathf.Clamp01(0.5f - d);
                    if (a <= 0f) { px[y * W + x] = new Color32(0, 0, 0, 0); continue; }
                    // grain: wavy horizontal streaks, a plank seam in the middle
                    float g = 0.5f + 0.5f * Mathf.Sin(y * 0.9f + Mathf.Sin(x * 0.07f + y * 0.3f) * 2.2f);
                    var c = Color.Lerp(dark, light, 0.35f + 0.5f * g);
                    if (Mathf.Abs(y - H / 2) < 1) c = Color.Lerp(c, rimCol, 0.6f);
                    c = Color.Lerp(c, Color.white, Mathf.Clamp01((y - H * 0.6f) / H) * 0.25f);   // lit from above
                    if (d > -Rim) c = rimCol;                                                      // the rim
                    // two brass nails, top corners
                    foreach (var n in new[] { new Vector2(14f, H - 14f), new Vector2(W - 14f, H - 14f) })
                    {
                        float nd = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), n);
                        if (nd < 4.5f) c = Color.Lerp(new Color(0.98f, 0.85f, 0.5f), new Color(0.55f, 0.38f, 0.1f), nd / 4.5f);
                    }
                    c.a = a;
                    px[y * W + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply();
            return woodSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    readonly System.Collections.Generic.List<NameTag> nameTags = new System.Collections.Generic.List<NameTag>();
    /// <summary>A bubble over a building: a producer's (coins, Food, Wood, Stone; tap to collect) or a "ready" one
    /// (Gurukul training done, Tirtha Hall pilgrims back; tap opens the building).</summary>
    class Bubble
    {
        public TownBuilding building;
        public System.Func<bool> ready;
        public System.Func<string> label;
        public RectTransform rect;
        public TMP_Text text;
        public Collider2D col;
        public float nextText;   // a string a frame adds up: the count refreshes 4 times a second
    }
    readonly System.Collections.Generic.List<Bubble> bubbles = new System.Collections.Generic.List<Bubble>();

    /// <summary>
    /// A name plate at the front of each building's footprint (with a build timer under it while upgrading), and a
    /// wooden plaque hung beside the building showing its level, with a green up arrow when it can be upgraded.
    /// </summary>
    void AddNameTag(TownBuilding b)
    {
        var tag = UiKit.Make("Tag_" + b.id, canvasRoot);
        tag.SetSiblingIndex(0);   // behind the HUD and popups
        tag.pivot = new Vector2(0.5f, 0.5f);
        tag.sizeDelta = new Vector2(Mathf.Max(170f, b.displayName.Length * 15f + 48f), 46f);
        var theme = UiTheme.Instance;
        var plate = UiKit.Img(tag, theme.labelPlate != null ? theme.labelPlate : ui.Panel, theme.labelPlate != null ? Color.white : new Color(0.14f, 0.07f, 0.26f, 0.88f));
        plate.raycastTarget = false;
        var label = ui.Text(tag, b.displayName, 26, new Color(1f, 0.93f, 0.74f), TextAlignmentOptions.Center, true);
        UiKit.Stretch(label.rectTransform, 10, 2, 10, 5);
        LabelFont(label);
        label.raycastTarget = false;

        // the level, on a wooden plaque hung beside the building's sprite
        var plaque = UiKit.Make("Level_" + b.id, canvasRoot);
        plaque.SetSiblingIndex(0);
        plaque.anchorMin = plaque.anchorMax = Vector2.zero;
        plaque.pivot = new Vector2(0.5f, 0.5f);
        plaque.sizeDelta = new Vector2(68f, 56f);
        plaque.localScale = Vector3.one * PlaqueScale;   // drawn at full size, shown small
        var wood = plaque.gameObject.AddComponent<Image>();
        wood.sprite = Wood;
        wood.raycastTarget = false;
        var shadow = plaque.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
        shadow.effectDistance = new Vector2(2f, -3f);
        var level = ui.Text(plaque, "1", 42, new Color(1f, 0.9f, 0.62f), TextAlignmentOptions.Center, true);
        UiKit.Stretch(level.rectTransform, 4, 4, 4, 0);
        LabelFont(level);
        level.outlineWidth = 0.28f;
        level.outlineColor = new Color(0.22f, 0.11f, 0.03f);
        level.raycastTarget = false;

        // green "can upgrade" arrow, on the plaque's top-right corner
        var arrow = UiKit.Make("Upgradable", plaque);
        CollectionUi.At(arrow, new Vector2(1f, 1f), new Vector2(-2f, 2f), new Vector2(34f, 34f));
        arrow.pivot = new Vector2(0.5f, 0.5f);
        CollectionUi.Rounded(arrow, new Color(0.22f, 0.78f, 0.36f), 19f).raycastTarget = false;
        CollectionUi.Frame(arrow, new Color(1f, 1f, 1f, 0.85f), 19f);
        var chev = SummonArt.Deco(arrow, "Up", SummonArt.Chevron, Color.white, new Vector2(24f, 24f), new Vector2(0f, 1f));
        chev.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);

        // build progress bar, under the plate: green fill growing to the right, time left on top
        var timer = UiKit.Make("Timer", tag);
        CollectionUi.At(timer, new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(190f, 28f));
        timer.pivot = new Vector2(0.5f, 1f);
        CollectionUi.Rounded(timer, new Color(0.06f, 0.03f, 0.14f, 0.92f), 14f).raycastTarget = false;
        var fill = UiKit.Make("Fill", timer);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0f, 1f);
        fill.offsetMin = new Vector2(3f, 3f);
        fill.offsetMax = new Vector2(0f, -3f);
        CollectionUi.Rounded(fill, new Color(0.25f, 0.72f, 0.33f), 11f).raycastTarget = false;
        CollectionUi.Frame(timer, new Color(1f, 0.82f, 0.48f, 0.7f), 14f);
        var tt = ui.Text(timer, "", 17, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(tt.rectTransform, 4, 0, 4, 2);
        LabelFont(tt);
        tt.outlineWidth = 0.25f;
        tt.outlineColor = new Color(0.05f, 0.15f, 0.05f);
        tt.raycastTarget = false;

        // "!" on the name plate's left while a ruin can be rebuilt now (unlocked, a builder free)
        var rebuild = UiKit.Make("Rebuild", tag);
        CollectionUi.At(rebuild, new Vector2(0f, 0.5f), new Vector2(-4f, 0f), new Vector2(38f, 38f));
        rebuild.pivot = new Vector2(0.5f, 0.5f);
        CollectionUi.Rounded(rebuild, new Color(0.86f, 0.2f, 0.16f), 19f).raycastTarget = false;
        CollectionUi.Frame(rebuild, new Color(1f, 1f, 1f, 0.9f), 19f);
        var bang = ui.Text(rebuild, "!", 28, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(bang.rectTransform, 0, 0, 0, 2);
        LabelFont(bang);
        bang.raycastTarget = false;
        rebuild.gameObject.SetActive(false);

        // a status line under the plate when idle ("Training 1/2" at the Gurukul)
        var status = ui.Text(tag, "", 20, new Color(1f, 0.93f, 0.74f), TextAlignmentOptions.Center, true);
        CollectionUi.At(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -4f), new Vector2(220f, 26f));
        status.rectTransform.pivot = new Vector2(0.5f, 1f);
        LabelFont(status);
        status.outlineWidth = 0.25f;
        status.outlineColor = new Color(0.08f, 0.03f, 0.18f);
        status.raycastTarget = false;
        var badge = UiKit.Make("Badge", status.rectTransform);   // a gold disc, as on the altar's cards
        CollectionUi.At(badge, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 48f));
        CollectionUi.Rounded(badge, new Color(1f, 0.8f, 0.32f), 24f).raycastTarget = false;
        CollectionUi.Frame(badge, new Color(0.72f, 0.38f, 0.05f), 24f);
        var statusIcon = UiKit.Make("Icon", badge).gameObject.AddComponent<Image>();
        CollectionUi.At(statusIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f));
        statusIcon.preserveAspect = true;
        statusIcon.raycastTarget = false;
        badge.gameObject.SetActive(false);

        if (b.GetComponent<BuildFx>() == null) b.gameObject.AddComponent<BuildFx>();   // rebuild / upgrade effect
        if (b.GetComponent<TownLevelTouches>() == null) b.gameObject.AddComponent<TownLevelTouches>();   // pennants, garlands... by level
        nameTags.Add(new NameTag { building = b, tag = tag, label = label, plaque = plaque, level = level, arrow = arrow, timer = timer, timerFill = fill, timerText = tt, rebuild = rebuild, status = status, statusIcon = statusIcon });
        if (Buildings.IsProducer(b.id)) BuildBubble(b);
        else if (b.id == Buildings.Gurukul)
            BuildBubble(b, UiTheme.Instance.trainingIcon, () => OpenBuildingScreen(Buildings.Gurukul),
                () => !PlayerBuildings.Current.IsRuined(Buildings.Gurukul) && PlayerGurukul.Current.AnyReady, () => "READY");
        else if (b.id == Buildings.TirthaHall)
            BuildBubble(b, UiTheme.Instance.pilgrimageIcon, () => OpenBuildingScreen(Buildings.TirthaHall),
                () => !PlayerBuildings.Current.IsRuined(Buildings.TirthaHall) && TownFeatures.IsUnlocked(TownFeatures.Tirtha) && PlayerTirtha.Current.AnyReturned, () => "READY");
    }

    /// <summary>The town map's label font (Lilita One, outlined) when the theme has one.</summary>
    static void LabelFont(TMP_Text t)
    {
        var theme = UiTheme.Instance;
        if (theme == null || theme.labelFont == null) return;
        t.font = theme.labelFont;
        if (theme.labelMaterial != null) t.fontSharedMaterial = theme.labelMaterial;
    }

    void BuildBubble(TownBuilding b)
    {
        string pid = b.id;
        var kind = Buildings.Produces(pid);
        var art = kind == SaveSync.Currency.Coins ? (UiTheme.Instance.coinIcon != null ? UiTheme.Instance.coinIcon : HudIcons.Coin) : UiTheme.Instance.ResourceIcon(kind);
        // read Current each time: the server's reply replaces it (PlayerBuildings.ApplyServer)
        BuildBubble(b, art, () => Collect(pid), () => PlayerBuildings.Current.Ready(pid),
            () => PlayerBuildings.Current.Full(pid) ? "FULL" : RewardItem.Short(PlayerBuildings.Current.Stored(pid)));
    }

    Bubble BuildBubble(TownBuilding b, Sprite art, System.Action tap, System.Func<bool> ready, System.Func<string> label)
    {
        var rt = UiKit.Make(b.id + "Bubble", canvasRoot);
        rt.SetSiblingIndex(0);
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(96f, 110f);
        CollectionUi.Rounded(rt, new Color(0.1f, 0.05f, 0.22f, 0.92f), 40f);
        CollectionUi.Frame(rt, new Color(1f, 0.82f, 0.48f, 0.9f), 40f);
        CollectionUi.Clickable(rt, () => tap(), 1.12f);
        var icon = SummonArt.Deco(rt, "Icon", art, Color.white, new Vector2(58f, 58f), new Vector2(0f, 14f));
        icon.raycastTarget = false;
        var text = ui.Text(rt, "", 20, Color.white, TextAlignmentOptions.Center, true);
        CollectionUi.At(text.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(92f, 28f));
        LabelFont(text);
        text.outlineWidth = 0.25f;
        text.outlineColor = new Color(0.08f, 0.03f, 0.18f);
        text.raycastTarget = false;
        rt.gameObject.SetActive(false);
        var bubble = new Bubble { building = b, rect = rt, text = text, ready = ready, label = label };
        bubbles.Add(bubble);
        return bubble;
    }

    /// <summary>The line under an idle building's name: the Gurukul's busy slots, the Tirtha Hall's pilgrimages sent
    /// out of those on the list (nothing once the day's are all claimed), the Yagna Altar's time left on its blessing.</summary>
    static string StatusLine(string id)
    {
        if (id == Buildings.TirthaHall)
        {
            var offers = PlayerTirtha.Current.offers;
            return offers.Count == 0 ? "" : $"Pilgrimage {offers.Count(o => o.Sent)}/{offers.Count}";
        }
        if (id == Buildings.YagnaAltar)
            return YagnaBlessings.Current.Burning is { } b ? Buildings.Duration(YagnaBlessings.Current.SecondsLeft(b.kind)) : "";
        if (id != Buildings.Gurukul) return "";
        int open = PlayerGurukul.OpenSlots;
        int busy = PlayerGurukul.Current.slots.Take(open).Count(s => s.Busy);
        return $"Training {busy}/{open}";
    }

    void Collect(string id)
    {
        int n = PlayerBuildings.Current.Collect(id);
        if (n > 0) Toast($"+{RewardItem.Short(n)} {Buildings.Product(id)} from the {Buildings.Name(id)}");
    }

    void PlaceNameTags()
    {
        var cam = Camera.main;
        if (cam == null || nameTags.Count == 0) return;
        if (rootCanvas == null) rootCanvas = canvasRoot.GetComponentInParent<Canvas>();
        float scale = rootCanvas.scaleFactor;
        var pb = PlayerBuildings.Current;
        foreach (var t in nameTags)
        {
            // at the front edge of the building (its collider follows the painted outline, not the image border)
            var b = t.building;
            if (t.col == null) t.col = b.GetComponent<Collider2D>();
            var col = t.col;
            var world = new Vector3(b.transform.position.x, col != null ? col.bounds.min.y : b.transform.position.y, 0f);
            Vector2 screen = cam.WorldToScreenPoint(world);
            t.tag.anchorMin = t.tag.anchorMax = Vector2.zero;
            t.tag.anchoredPosition = screen / scale + new Vector2(0f, 6f);

            bool ruined = pb.IsRuined(b.id);
            var sr = b.GetComponent<SpriteRenderer>();
            if (t.built == null) t.built = sr.sprite;
            int level = pb.Level(b.id);
            var tier = TownBuildingArt.Instance != null ? TownBuildingArt.Instance.For(b.id, level) : null;
            bool tierArt = tier != null && tier.sprite != null;
            var art = ruined && UiScreens.Instance.ruinedBuilding != null ? UiScreens.Instance.ruinedBuilding : tierArt ? tier.sprite : t.built;
            if (sr.sprite != art)
            {
                sr.sprite = art;
                FitCollider(b, art);
                if ((ruined || tierArt) && b.TryGetComponent<TownBuildingFx>(out var fx)) fx.Show(ruined ? null : tier);
            }
            if (b.TryGetComponent<TownLevelTouches>(out var touches)) touches.Show(ruined ? -1 : (level - 1) % 5);
            t.plaque.gameObject.SetActive(!ruined);
            if (level != t.shownLevel) { if (t.shownLevel > 0) t.popAt = Time.unscaledTime; t.level.text = level.ToString(); t.plaque.sizeDelta = new Vector2(level < 10 ? 54f : 68f, 56f); t.shownLevel = level; }
            float pop = Time.unscaledTime - t.popAt;   // I → II: grows past full size and settles
            t.plaque.localScale = Vector3.one * (pop < 0.4f ? 1f + Mathf.Sin(pop / 0.4f * Mathf.PI) * 0.45f : 1f);
            if (col != null)
            {
                var spot = PlaqueSpot(b.id);
                var bnd = col.bounds;
                var p = new Vector3(Mathf.Lerp(bnd.min.x, bnd.max.x, spot.x), Mathf.Lerp(bnd.min.y, bnd.max.y, spot.y), 0f);
                t.plaque.anchoredPosition = (Vector2)cam.WorldToScreenPoint(p) / scale;
            }
            bool building = pb.IsBuilding(b.id);
            t.arrow.gameObject.SetActive(!building && pb.CanUpgrade(b.id));
            t.timer.gameObject.SetActive(building);
            bool canRebuild = ruined && !building && pb.LockedOrBusy(b.id) == null;
            if (t.rebuild.gameObject.activeSelf != canRebuild) t.rebuild.gameObject.SetActive(canRebuild);
            if (canRebuild) t.rebuild.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.unscaledTime * 5f));   // a gentle pulse
            if (Time.unscaledTime >= t.nextStatus)   // 4 times a second, as the timers
            {
                t.nextStatus = Time.unscaledTime + 0.25f;
                string status = building || ruined ? "" : StatusLine(b.id);
                if (t.status.text != status) t.status.text = status;
                var blessing = b.id == Buildings.YagnaAltar && status != "" ? YagnaBlessings.Current.Burning : null;
                var badge = (RectTransform)t.statusIcon.transform.parent;
                badge.gameObject.SetActive(blessing != null);
                if (blessing != null)
                {
                    t.statusIcon.sprite = yagna.Icon(blessing.kind);
                    badge.anchoredPosition = new Vector2(-t.status.preferredWidth / 2f - 32f, -10f);   // clear of the name plate
                }
            }
            if (building)
            {
                t.timerFill.anchorMax = new Vector2(Mathf.Max(0.06f, pb.BuildProgress(b.id)), 1f);
                if (Time.unscaledTime >= t.nextTimerText)   // the countdown shows whole seconds: 4 updates a second is plenty
                {
                    t.nextTimerText = Time.unscaledTime + 0.25f;
                    t.timerText.text = $"{(ruined ? "Rebuilding" : "Lv " + (level + 1))}  ·  {Buildings.Duration(pb.BuildSecondsLeft(b.id))}";
                }
            }
        }

        foreach (var bu in bubbles)
        {
            bool ready = bu.ready();
            bu.rect.gameObject.SetActive(ready);
            if (!ready) continue;
            // over the building itself (the middle of its outline)
            if (bu.col == null) bu.col = bu.building.GetComponent<Collider2D>();
            var c = bu.col != null ? bu.col.bounds.center : bu.building.transform.position;
            Vector2 s = cam.WorldToScreenPoint(new Vector3(c.x, c.y, 0f));
            float bob = Mathf.Sin(Time.unscaledTime * 3f) * 6f;
            bu.rect.anchoredPosition = s / scale + new Vector2(0f, 10f + bob);
            if (Time.unscaledTime >= bu.nextText)
            {
                bu.nextText = Time.unscaledTime + 0.25f;
                string label = bu.label();
                bu.text.text = label;
                bu.text.color = label == "FULL" ? new Color(1f, 0.6f, 0.5f) : Color.white;
            }
        }
    }

    static readonly System.Collections.Generic.List<Vector2> shapePoints = new System.Collections.Generic.List<Vector2>();

    /// <summary>The tap area follows the new sprite's outline (a PolygonCollider2D keeps its old shape otherwise).</summary>
    static void FitCollider(Component building, Sprite s)
    {
        if (s == null || !building.TryGetComponent<PolygonCollider2D>(out var poly) || s.GetPhysicsShapeCount() == 0) return;
        poly.pathCount = s.GetPhysicsShapeCount();
        for (int i = 0; i < poly.pathCount; i++) { s.GetPhysicsShape(i, shapePoints); poly.SetPath(i, shapePoints); }
    }

    // ================================================================ layout

    /// <summary>The HUD prefab (see <see cref="TownHudView"/>) and a toast line for short messages.</summary>
    void BuildHud()
    {
        toastPill = new GameObject("Toast", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        toastPill.transform.SetParent(canvasRoot, false);
        toastPill.sprite = UiTheme.Instance.messagePill;
        toastPill.type = Image.Type.Sliced;
        toastPill.raycastTarget = false;
        toast = ui.Text(toastPill.rectTransform, "", 28, new Color(1f, 0.85f, 0.55f), TextAlignmentOptions.Center, true);
        UiKit.Stretch(toast.rectTransform);
        var trt = toastPill.rectTransform;
        trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
        trt.pivot = new Vector2(0.5f, 1f);
        trt.anchoredPosition = new Vector2(0f, -112f);   // under the HUD's coin counter
        toast.outlineWidth = 0.2f;
        toast.outlineColor = new Color(0.17f, 0.1f, 0.06f);   // parchment dark brown
        toast.raycastTarget = false;
        toastPill.gameObject.SetActive(false);   // last: a text can't be styled while it is hidden


        hud = Instantiate(hudPrefab, canvasRoot, false);
        UiKit.Stretch((RectTransform)hud.transform);
        hud.Bind(new TownHudView.Actions
        {
            profile = () => profileScreen?.Open(),   // avatar and name
            store = () => Toggle(storeScreen.IsOpen, () => storeScreen.Open()),
            coinStore = () => Toggle(storeScreen.IsOpen, () => storeScreen.Open(coins: true)),
            builders = DealsEntry(() => Toggle(dealsScreen.IsOpen, dealsScreen.OpenResources)),
            resources = DealsEntry(() => Toggle(dealsScreen.IsOpen, dealsScreen.OpenResources)),
            fight = Gate(BlueprintOnboarding.UnlockTapLevel0, Fight),
            heroes = Gate(BlueprintOnboarding.UnlockHeroes, () => Toggle(heroes.IsOpen, heroes.Open)),
            skills = Gate(BlueprintOnboarding.UnlockSkills, () => Toggle(skills.IsOpen, skills.Open)),
            backpack = Gate(BlueprintOnboarding.UnlockBackpack, () => Toggle(backpack.IsOpen, backpack.Open)),
            lineup = Gate(BlueprintOnboarding.UnlockLineup, () => SceneTransition.Load(GameScenes.Lineup)),
            alliance = () => { CloseScreens(); OpenBuildingScreen(Buildings.AllianceTower); },
            summon = Gate(BlueprintOnboarding.UnlockHudSummon, () =>
            {
                if (!LiveGameData.AllowSummon)
                {
                    Toast(BlueprintLiveOps.StringOrDefault("toast.summon_disabled", "Summon is unavailable"));
                    return;
                }
                CloseScreens();
                OpenGacha();
            }),
            chat = () => { CloseScreens(); chatScreen.Open(ChatTickerView.Tab); },
            research = () => { CloseScreens(); OpenBuildingScreen(Buildings.Academy); },
            helpAsked = () => Toast("Your allies have been asked for help"),
            toast = t => Toast(t),
            events = Gate(BlueprintOnboarding.UnlockEvents, () =>
            {
                if (TownFeatures.IsUnlocked(TownFeatures.Events)) OpenEvents(EventsTab.Live);
                else Toast($"Events open at {TownFeatures.Requirement(TownFeatures.Events)}");
            }),
            calendar = Gate(BlueprintOnboarding.UnlockEvents, () => OpenEvents(EventsTab.Calendar)),
            idle = () => _ = ClaimIdleChest(),
            goal = () => _ = TapGoal(),
            goalSkip = () => _ = SkipGoal(),
            firstDays = () => { CloseScreens(); this.newPlayer.Open(); },
            divinePath = () => { CloseScreens(); this.divinePath.Open(); },
            pvp = () =>
            {
                if (TownFeatures.IsUnlocked(TownFeatures.Arena)) OpenEvents(EventsTab.Arena);
                else Toast($"PvP opens at {TownFeatures.Requirement(TownFeatures.Arena)}");
            },
            quests = OpenQuests,
            deals = DealsEntry(Gate(BlueprintOnboarding.UnlockDeals, () => Toggle(dealsScreen.IsOpen, dealsScreen.Open))),
            mail = Gate(BlueprintOnboarding.UnlockMail, () => Toggle(mailScreen.IsOpen, mailScreen.Open)),
            worldMap = Gate(Onboarding.Done, OpenWorldMap),
            building = id => { CloseScreens(); OpenBuilding(id); },
            march = squad => { World.FollowSquad = squad; SceneTransition.Load(GameScenes.WorldMap); },
            buildingSprite = id => FindObjectsByType<TownBuilding>().FirstOrDefault(x => x.id == id)?.GetComponent<SpriteRenderer>()?.sprite,
        });
        toastPill.transform.SetAsLastSibling();   // messages show over the HUD
    }

    /// <summary>A cheat the server does; the menu says how it went.</summary>
    /// <summary>A cheat the server carries out too (Development): the device's change shows at once, the server's makes it
    /// stick, then the game takes the server's data again (else the next sync undid it).</summary>
    string ServerCheat(System.Threading.Tasks.Task<string> call, string done)
    {
        Show();
        return done;
        async void Show()
        {
            var error = await call;
            if (this == null) return;
            if (error != null) { string said = "On this device only: the server said " + error; if (debugMenu.IsOpen) debugMenu.Say(said); else Toast(said); return; }
            await Account.Resync();
            hud?.Refresh();
        }
    }

    static async System.Threading.Tasks.Task<string> TownCheat(string action)
    {
        SaveSync.SendTown("/debug/town", action: action);   // Development servers only
        await System.Threading.Tasks.Task.Delay(800);           // its answer comes in the background
        return null;
    }

    string DebugEvent(System.Threading.Tasks.Task<(WorldServer.EventsReply reply, string error)> call, string done)
    {
        Show();
        return "Asking the server...";
        async void Show()
        {
            var (_, error) = await call;
            if (this == null) return;
            string said = error == null ? done : "Not done: " + error;
            if (debugMenu.IsOpen) debugMenu.Say(said); else Toast(said);   // the menu covers the toast
            LiveEvents.Refresh(true);
        }
    }

    /// <summary>The cheats, a tab for each kind. Date and events: development server only (world-server/EventCheats.cs).</summary>
    /// <summary>The idle chest (RetentionPlan step 2): the server pays it, the rewards fly in.</summary>
    async System.Threading.Tasks.Task ClaimIdleChest()
    {
        var (items, error) = await IdleChestClient.ClaimAsync();
        if (this == null) return;   // left the Town meanwhile
        if (items != null && items.Count > 0) { RewardsPopup.Show(canvasRoot, items, "Idle chest"); hud?.Refresh(); return; }
        if (error == "busy") return;
        Toast(error == "too_soon" ? "The chest has only just started filling: come back a little later"
            : "The chest couldn't be opened right now. Try again in a moment");
    }

    /// <summary>The Next goal pill (RetentionPlan 5b): a reached goal is claimed, else it takes the player where it's done.</summary>
    async System.Threading.Tasks.Task TapGoal()
    {
        if (MainQuestClient.Current is not { } g) return;
        if (!g.ready)
        {
            if (NewPlayerScreen.Where(g.kind) is { } where) QuestGoTo(where);
            return;
        }
        var (items, error) = await MainQuestClient.ClaimAsync();
        if (this == null) return;
        if (items != null) { RewardsPopup.Show(canvasRoot, items, "Goal done"); hud?.Refresh(); return; }
        if (error != "busy") Toast(error);
    }

    float tutorialSkipArmedAt = -99f;

    /// <summary>
    /// The tutorial's Skip (user 2027-01-02): a second tap within 4 s confirms. The first tutorial: the server mails what
    /// it still had to give and starts the 7 days. A short intro (Quests, Arena, a feature): all of them are marked seen.
    /// </summary>
    async System.Threading.Tasks.Task SkipTutorial()
    {
        if (Time.unscaledTime - tutorialSkipArmedAt > 4f)
        {
            tutorialSkipArmedAt = Time.unscaledTime;
            onboarding.SkipLabel("Tap again");
            StartCoroutine(ResetSkipLabel());
            return;
        }
        tutorialSkipArmedAt = -99f;
        onboarding.SkipLabel("Skip");
        if (!Onboarding.IsDone)
        {
            if (!Account.SignedIn) { Toast("Connect to the server to skip: its rewards come by Mail"); return; }
            var (sent, _) = await WorldServer.SendAsync("/rewards/tutorial/skip", "{}");
            if (this == null) return;
            if (sent == WorldServer.Sent.Offline) { Toast("The server didn't answer. Try again in a moment"); return; }
            onboarding.Hide();
            Onboarding.Step = Onboarding.Done;
            Tracking.Event("tutorial_skipped");
            LiveEvents.Refresh(true);   // the letter with its rewards
            hud?.Refresh();
            Toast("Tutorial skipped: its rewards are in your Mail");
            return;
        }
        // a short intro: this one and the rest are marked seen
        onboarding.Hide();
        foreach (var key in new[] { Onboarding.QuestsTutorialKey, Onboarding.TownHall3TutorialKey }) PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.SetString(Onboarding.UnlockIntrosKey, string.Join(",", TownFeatures.Alliances, TownFeatures.WorldMap, TownFeatures.Events));
        PlayerPrefs.Save();
        SaveSync.ProfileChanged();
        unlockIntroRunning = questsTutorialRunning = townHall3Running = false;
    }

    System.Collections.IEnumerator ResetSkipLabel()
    {
        yield return new WaitForSecondsRealtime(4f);
        if (Time.unscaledTime - tutorialSkipArmedAt >= 4f) onboarding.SkipLabel("Skip");
    }

    float goalSkipArmedAt = -99f;

    /// <summary>The gem button on the Next goal: the first tap asks, a second within 4 s finishes it for the gems.</summary>
    async System.Threading.Tasks.Task SkipGoal()
    {
        if (MainQuestClient.Current is not { } g || g.ready) return;
        if (Time.unscaledTime - goalSkipArmedAt > 4f)
        {
            goalSkipArmedAt = Time.unscaledTime;
            TownHudView.GoalSkipArmed = true;
            Toast($"Tap again to finish this goal now for {g.skipGems} gems");
            StartCoroutine(DisarmGoalSkip());
            return;
        }
        goalSkipArmedAt = -99f;
        TownHudView.GoalSkipArmed = false;
        if (PlayerInventory.Current.gems < g.skipGems) { Toast($"You need {g.skipGems} gems"); return; }
        var (items, error) = await MainQuestClient.ClaimAsync(skip: true);
        if (this == null) return;
        if (items != null) { RewardsPopup.Show(canvasRoot, items, "Goal done"); hud?.Refresh(); return; }
        if (error != "busy") Toast(error);
    }

    System.Collections.IEnumerator DisarmGoalSkip()
    {
        yield return new WaitForSecondsRealtime(4f);
        if (Time.unscaledTime - goalSkipArmedAt >= 4f) TownHudView.GoalSkipArmed = false;
    }

    void BuildDebugMenu()
    {
        debugMenu = new DebugMenu(ui, canvasRoot);
        void Event(string label, Sprite look, string action, string done) => debugMenu.Add(label, look, () => DebugEvent(WorldServer.DebugEventsAsync(action), done));

        debugMenu.TextTab("INFO", DebugInfo.Text);   // values + last errors for checking a build (COPY to send them)
        debugMenu.Tab("FIREBASE");   // checking analytics + Crashlytics on a phone (RetentionPlan step 1)
        debugMenu.Add("SEND TEST EVENT", ui.Orange, () =>
        {
            Tracking.Event("debug_test", ("at", System.DateTime.UtcNow.ToString("HH:mm:ss")));
            return Tracking.Consent == Tracking.ConsentState.Allowed
                ? "Sent 'debug_test': it shows in Firebase > Analytics > DebugView within a minute (Realtime: a few minutes)"
                : "Share usage data is off (Settings): nothing is sent";
        });
        debugMenu.Add("TEST CRASH (CRASHLYTICS)", ui.Violet, () =>
        {
            if (Application.isEditor) return "Only on a phone (it would crash the editor)";
            if (Tracking.Consent != Tracking.ConsentState.Allowed) return "Share usage data is off (Settings): a crash wouldn't be reported";
            UnityEngine.Diagnostics.Utils.ForceCrash(UnityEngine.Diagnostics.ForcedCrashCategory.FatalError);   // the app closes; open it again to send the report
            return "";
        });
        debugMenu.Tab("DATE");
        Event("GAME DATE: +1 DAY", ui.Orange, "nextDay", "It is a day later: quests, sign-in, deals, Arena, alliance and events");
        Event("GAME DATE: +7 DAYS", ui.Orange, "nextWeek", "It is a week later: weekly resets and prizes");
        Event("GAME DATE: BACK TO TODAY", ui.Violet, "today", "The game goes by the real date again");

        debugMenu.Add("NEW KINGDOM WITH ME", ui.Orange, () => DebugEvent(WorldServer.DebugKingdomAsync("new"), "You left your alliance and are alone in a new kingdom: open the World Map"));
        debugMenu.Add("BACK TO KINGDOM 1", ui.Violet, () => DebugEvent(WorldServer.DebugKingdomAsync("first"), "You left your alliance and are in Kingdom 1 again: open the World Map"));

        debugMenu.Tab("EVENTS");
        Event("START ALL EVENTS (7 DAYS)", ui.Green, "startAll", "Every event runs now: Events > Live");
        Event("END ALL: PRIZES BY MAIL", ui.Orange, "endAll", "Every event is over: look in the Mail");
        Event("BACK TO THE SCHEDULE", ui.Violet, "schedule", "Events follow their schedule again");
        Event("CLEAR ALL EVENTS", ui.Green, "fill", "Every chest can be opened, the draft has 7 wins, the Labyrinth is cleared, the pass is at level 40");
        Event("TRIES AND FIGHTS AGAIN", ui.Green, "tries", "Three tries, today's question, brawl fights, draft and Labyrinth runs again");
        Event("20 RIVALS ON THE BOARDS", ui.Green, "rivals", "20 made-up players are on the boards");
        debugMenu.Add("+500 EVENT TOKENS", ui.Green, () => DebugEvent(WorldServer.DebugTokensAsync(500), "+500 event tokens"));
        Event("RESET MY EVENTS", ui.Violet, "startOver", "Your part in every event is gone (also the tower and the pass)");

        debugMenu.Tab("EACH EVENT");
        debugMenu.Add("POWER SURGE: +500 POINTS", ui.Green, () => DebugEvent(WorldServer.DebugEventPointsAsync(500), "+500 points today"));
        debugMenu.Add("LIFT GOVARDHAN: +200 POINTS", ui.Green, () => DebugEvent(WorldServer.DebugGovardhanAsync(200), "+200 points for the hill"));
        debugMenu.Add("TOWER: +10 FLOORS", ui.Green, () => DebugEvent(WorldServer.DebugTowerAsync(10), "+10 floors, without their first-win rewards"));
        debugMenu.Add("BATTLE HONORS: +200 POINTS", ui.Green, () => DebugEvent(WorldServer.DebugBattleHonorsAsync(200), "+200 points for you and your alliance"));
        debugMenu.Add("ASURA INVASION: START NOW", ui.Orange, () => DebugEvent(WorldServer.DebugInvasionAsync("start"), "Demon camps stand around your alliance's castles: World Map"));
        debugMenu.Add("ASURA INVASION: DEMON LORD", ui.Orange, () => DebugEvent(WorldServer.DebugInvasionAsync("lord"), "The last half hour: the Demon Lord is on the World Map"));
        debugMenu.Add("ASURA INVASION: END", ui.Violet, () => DebugEvent(WorldServer.DebugInvasionAsync("end"), "The invasion is over"));
        debugMenu.Add("ASURA INVASION: CHOOSE AGAIN", ui.Violet, () => DebugEvent(WorldServer.DebugInvasionAsync("forget"), "Today's start can be chosen again"));
        void Knockout(string label, Sprite look, string action, string done) => debugMenu.Add("KNOCKOUT: " + label, look, () => DebugEvent(WorldServer.DebugKnockoutAsync(action), done));
        void War(string label, Sprite look, string action, string done) => debugMenu.Add("KINGDOM WAR: " + label, look, () => DebugEvent(WorldServer.DebugKingdomWarAsync(action), done));
        War("START NOW", ui.Orange, "start", "A war against a made-up kingdom, day 1. DATE: +1 DAY goes on");
        War("POINTS FOR BOTH", ui.Orange, "points", "Points on every day so far, for you and both kingdoms");
        War("I AM THE KING", ui.Orange, "king", "You are the King: pick the fighters from day 4 on");
        War("BATTLE IN 5 MINUTES", ui.Orange, "lobby", "Day 7 only: the battlefield is open, with bots on both sides");
        War("BATTLE NOW", ui.Orange, "battle", "Day 7 only: the last battle, with bots on both sides");
        War("END THE BATTLE", ui.Violet, "finish", "The battle and the war are over");
        War("FORGET IT", ui.Violet, "forget", "This war never was");
        Knockout("86 RIVALS JOIN", ui.Orange, "fill", "You and 86 made-up players are signed up");
        Knockout("NEXT ROUND NOW", ui.Orange, "next", "Sign-up is closed, or the next round is fought: open the event");
        Knockout("RIVALS BET", ui.Orange, "bets", "Made-up players bet on the open matches (from the last 16 on)");
        Knockout("ALL ROUNDS", ui.Violet, "finish", "The champion is found: rewards by Mail");
        Knockout("+500 LAURELS", ui.Violet, "laurels", "500 more laurels");
        Knockout("START AGAIN", ui.Violet, "forget", "This knockout never was: sign up again");
        debugMenu.Add("BARBARIAN SIEGE: CAMP NOW", ui.Orange, () => DebugEvent(WorldServer.DebugSiegeAsync("camp"), "The barbarians stand on the World Map, the first wave comes in a minute (you need an alliance)"));
        debugMenu.Add("BARBARIAN SIEGE: 10 WAVES ON", ui.Orange, () => DebugEvent(WorldServer.DebugSiegeAsync("waves"), "Ten waves further: open the event"));
        debugMenu.Add("BARBARIAN SIEGE: ALL WAVES", ui.Violet, () => DebugEvent(WorldServer.DebugSiegeAsync("end"), "The siege is over: chests in the event, alliance coins by Mail"));
        debugMenu.Add("BARBARIAN SIEGE: CHOOSE AGAIN", ui.Violet, () => DebugEvent(WorldServer.DebugSiegeAsync("forget"), "Today's start can be chosen again"));
        debugMenu.Add("DRAGON FEAST: FIVE ATTACKS AGAIN", ui.Green, () => DebugEvent(WorldServer.DebugDragonAsync("again"), "Five new attacks (the best one stays)"));
        debugMenu.Add("ALLIANCE DUEL: +500 POINTS", ui.Green, () => DebugEvent(WorldServer.DebugAllianceDuelAsync(500), "+500 points for you and your alliance (from the day after you joined it)"));
        debugMenu.Add("KURUKSHETRA DRAFT: 7 WINS", ui.Green, () => DebugEvent(WorldServer.DebugDraftAsync("finish"), "Your draft is over with 7 wins: take the reward"));
        debugMenu.Add("KURUKSHETRA DRAFT: WIN THE NEXT", ui.Green, () => DebugEvent(WorldServer.DebugDraftAsync("win"), "Your draft has one more win"));
        debugMenu.Add("KURUKSHETRA DRAFT: LOSE THE NEXT", ui.Orange, () => DebugEvent(WorldServer.DebugDraftAsync("lose"), "Your draft has one more loss"));
        debugMenu.Add("LABYRINTH: WIN THIS FIGHT", ui.Green, () => DebugEvent(WorldServer.DebugLabyrinthAsync("win"), "The fight you stand before is won"));
        debugMenu.Add("LABYRINTH: HEAL EVERYONE", ui.Green, () => DebugEvent(WorldServer.DebugLabyrinthAsync("heal"), "All ten are at full health"));
        debugMenu.Add("LABYRINTH: CLEAR ALL FLOORS", ui.Green, () => DebugEvent(WorldServer.DebugLabyrinthAsync("finish"), "All three floors are cleared: take the reward"));
        debugMenu.Add("SAMUDRA MANTHAN: OPENS NOW", ui.Green, () => DebugEvent(WorldServer.DebugManthanAsync("lobby"), "A battle against bots starts in five minutes, you can enter now (you need an alliance)"));
        debugMenu.Add("SAMUDRA MANTHAN: BATTLE NOW", ui.Green, () => DebugEvent(WorldServer.DebugManthanAsync("start"), "A battle against bots has started: open the event (you need an alliance)"));
        debugMenu.Add("SAMUDRA MANTHAN: 5 MINUTES ON", ui.Orange, () => DebugEvent(WorldServer.DebugManthanAsync("skip"), "Your battle is five minutes further"));
        debugMenu.Add("SAMUDRA MANTHAN: +1,000 POINTS", ui.Green, () => DebugEvent(WorldServer.DebugManthanAsync("points"), "+1,000 points for you and your side"));
        debugMenu.Add("SAMUDRA MANTHAN: END THE BATTLE", ui.Violet, () => DebugEvent(WorldServer.DebugManthanAsync("finish"), "Your battle is over: take the reward"));
        debugMenu.Add("SUMMON FESTIVAL: HERO WITH THE NEXT", ui.Green, () => DebugEvent(WorldServer.DebugFestivalAsync("next"), "The festival's hero comes with your next summon: open the Shrine again"));
        debugMenu.Add("SUMMON FESTIVAL: +100 SUMMONS", ui.Green, () => DebugEvent(WorldServer.DebugFestivalAsync("summons"), "+100 summons towards the rewards: open the Shrine again"));
        debugMenu.Add("KUBERA'S WHEEL: +10 SPINS", ui.Green, () => DebugEvent(WorldServer.DebugWheelAsync("spins"), "+10 spins towards the chests"));
        debugMenu.Add("KUBERA'S WHEEL: TODAY AGAIN", ui.Green, () => DebugEvent(WorldServer.DebugWheelAsync("again"), "The free spin and the ten for tokens are back"));
        debugMenu.Add("MOKSHA PATAM: +10 DICE", ui.Green, () => DebugEvent(WorldServer.DebugMokshaAsync(10), "+10 dice"));
        debugMenu.Add("DEPOT RAIDS: TODAY AGAIN", ui.Green, () => DebugEvent(WorldServer.DebugCaravanAsync("again"), "All of today's depot raids are back"));
        debugMenu.Add("CARAVAN: SEND ONE", ui.Green, () => DebugEvent(WorldServer.DebugCaravanAsync("mine"), "A caravan with 2,700 Food is on its way to you"));
        debugMenu.Add("TREASURE HUNT: SCOUT EVERY SITE", ui.Orange, () => DebugEvent(WorldServer.DebugTreasureHuntAsync("reveal"), "You know every dig site: World Map"));
        debugMenu.Add("TREASURE HUNT: FINISH DIGGING", ui.Green, () => DebugEvent(WorldServer.DebugTreasureHuntAsync("finish"), "Your squads are done digging"));
        debugMenu.Add("TREASURE HUNT: DIG AGAIN", ui.Green, () => DebugEvent(WorldServer.DebugTreasureHuntAsync("again"), "Five new digs today"));
        debugMenu.Add("DIVINE PATH: +500 POINTS", ui.Green, () => DebugEvent(WorldServer.DebugDivinePathAsync(500), "+5 levels"));
        debugMenu.Add("FIRST 7 DAYS: START (AGAIN)", ui.Orange, () => DebugEvent(WorldServer.DebugNewPlayerAsync("start"), "Your first 7 days start now: Events > Live"));
        debugMenu.Add("FIRST 7 DAYS: NEXT DAY", ui.Orange, () => DebugEvent(WorldServer.DebugNewPlayerAsync("nextDay"), "The next day is open"));
        debugMenu.Add("FIRST 7 DAYS: FINISH OPEN DAYS", ui.Green, () => DebugEvent(WorldServer.DebugNewPlayerAsync("finishDay"), "Every open task is claimed"));
        debugMenu.Add("FIRST 7 DAYS: END", ui.Orange, () => DebugEvent(WorldServer.DebugNewPlayerAsync("end"), "They are over: unopened chests come by Mail"));

        debugMenu.Tab("RESOURCES");
        debugMenu.Add("+10,000 COINS", ui.Green, () =>
        {
            PlayerInventory.Current.AddCoins(10000);
            return $"+10,000 coins (now {RewardItem.Short(PlayerInventory.Current.coins)})";
        });
        debugMenu.Add("+1M FOOD/WOOD/STONE", ui.Green, () =>
        {
            PlayerInventory.Current.Grant(new ResourceCost(1000000, 1000000, 1000000), "debug");
            var inv = PlayerInventory.Current;
            return $"+1,000,000 of each (now {RewardItem.Short(inv.food)} Food, {RewardItem.Short(inv.wood)} Wood, {RewardItem.Short(inv.stone)} Stone)";
        });
        debugMenu.Add("FILL MINE, FARM, MILL, QUARRY", ui.Green, () =>
        {
            PlayerBuildings.Current.FillProducers();
            return ServerCheat(TownCheat("fill"), "Every producer is full");
        });

        debugMenu.Tab("TOWN");
        debugMenu.Add("FINISH ALL BUILDS", ui.Orange, () =>
        {
            int n = PlayerBuildings.Current.FinishAll();
            return n > 0 ? $"Finished {n} build{(n == 1 ? "" : "s")}" : "Nothing is being built";
        });
        debugMenu.Add("MAX ALL BUILDINGS (LV 25)", ui.Orange, () =>
        {
            int n = PlayerBuildings.Current.MaxAll();
            return n > 0 ? $"{n} building{(n == 1 ? "" : "s")} now at level {Buildings.MaxLevel}" : "Every building is already at the max";
        });
        debugMenu.Add("FINISH RESEARCH", ui.Orange, () =>
        {
            var n = PlayerResearch.Current.FinishNow();
            return n != null ? $"{n.name} reached level {PlayerResearch.Current.Level(n.id)}" : "Nothing is being researched";
        });
        debugMenu.Add("FINISH TRAINING + PILGRIMAGES", ui.Orange, () =>
        {
            PlayerGurukul.Current.FinishAll();
            PlayerTirtha.Current.ReturnAll();
            return ServerCheat(TownCheat("duties"), "Gurukul trainings done, pilgrims back: claim them");
        });

        debugMenu.Tab("HEROES");
        debugMenu.Add("+5 RANDOM HEROES", ui.Orange, () =>
        {
            // five random heroes you don't own yet, to test the Town walkers / Lineup without summoning
            var inv = PlayerInventory.Current;
            var cat = GameCatalog.Instance;
            var add = cat.heroes.Where(h => h != null && !inv.OwnsHero(h.name)).OrderBy(_ => Random.value).Take(5).ToList();
            foreach (var h in add) inv.GrantHero(h.name, false);
            inv.Save();
            return add.Count > 0 ? "New heroes: " + string.Join(", ", add.Select(h => h.displayName)) : "You own every hero";
        });
        debugMenu.Add("+5 RANDOM SKILLS", ui.Orange, () =>
        {
            // five random equip skills you don't own yet, to test the Skills / Heroes screens without summoning
            var inv = PlayerInventory.Current;
            var cat = GameCatalog.Instance;
            var add = cat.equipSkills.Where(s => s != null && !inv.OwnsSkill(s.name)).OrderBy(_ => Random.value).Take(5).ToList();
            foreach (var s in add) inv.GrantSkill(s.name, false);
            inv.Save();
            return add.Count > 0 ? "New skills: " + string.Join(", ", add.Select(s => s.DisplayName)) : "You own every skill";
        });
        debugMenu.Add("+500 XP TO ALL HEROES", ui.Green, () =>
        {
            var inv = PlayerInventory.Current;
            var owned = GameCatalog.Instance.heroes.Where(h => h != null && inv.OwnsHero(h.name)).Select(h => h.name).ToList();
            if (owned.Count == 0) return "You own no heroes";
            foreach (var id in owned) PlayerHeroes.Current.AddXp(id, 500, false);
            PlayerHeroes.Current.Save();
            return $"+500 XP to {owned.Count} heroes";
        });
        debugMenu.Add("MAX ALL HEROES + SKILLS", ui.Orange, () =>
        {
            int n = PlayerHeroes.Current.MaxAllOwned();
            return n > 0 ? ServerCheat(WorldServer.DebugHeroesAsync("max"), $"{n} owned heroes and skills at their max") : "You own no heroes or skills";
        });
        debugMenu.Add("+50 SHARDS TO ALL HEROES", ui.Green, () =>
        {
            // every hero, owned or not: unowned ones can then be combined
            var inv = PlayerInventory.Current;
            var all = GameCatalog.Instance.heroes.Where(h => h != null).ToList();
            foreach (var h in all) inv.AddHeroShards(h.name, 50, false);
            inv.Save();
            return $"+50 shards to {all.Count} heroes";
        });
        debugMenu.Add("+50 SHARDS TO ALL SKILLS", ui.Green, () =>
        {
            var inv = PlayerInventory.Current;
            var all = GameCatalog.Instance.equipSkills.Where(s => s != null).ToList();
            foreach (var s in all) inv.AddSkillShards(s.name, 50, false);
            inv.Save();
            return $"+50 shards to {all.Count} skills";
        });

        debugMenu.Tab("RESET");
        debugMenu.Add("RESET COLLECTION", ui.Violet, () =>
        {
            PlayerInventory.ResetAll();
            PlayerMail.ResetAll();
            return ServerCheat(WorldServer.DebugHeroesAsync("reset-collection"), "Collection reset: no coins, heroes, skills or shards");
        });
        debugMenu.Add("RESET FIGHT PROGRESS", ui.Violet, () =>
        {
            PlayerProgress.ResetAll();
            hud?.Refresh();
            return ServerCheat(WorldServer.DebugHeroesAsync("reset-progress"), "Fight progress reset: back to level 1-1, nothing cleared");
        });
        debugMenu.Add("RESET RESEARCH", ui.Violet, () =>
        {
            PlayerResearch.ResetAll();
            return "All research back to level 0";
        });
        debugMenu.Add("RESET BUILDINGS", ui.Violet, () =>
        {
            PlayerBuildings.ResetAll();
            return "Every building is back to level I";
        });
        debugMenu.Add("RESET ALLIANCE", ui.Violet, () =>
        {
            Alliance.Reset();
            return "Out of any alliance, no cooldown, alliances regenerated";
        });
        debugMenu.Add("RESET ALL GAME DATA", ui.Orange, () =>
        {
            GameSave.ResetAll();   // also the server (Dev, Staging): the Boot scene does it before it syncs
            UnityEngine.SceneManagement.SceneManager.LoadScene(Bootstrap.Scene);   // signs in, resets, syncs, then the Town
            return "All saves wiped — restarting";
        });
    }

    /// <summary>B: Backpack, H: Heroes, S: Skills (until the HUD icons exist). Esc closes the open screen.</summary>
    void HandleKeys()
    {
        var kb = Keyboard.current;
        if (kb == null || UiKit.Typing || (debugMenu != null && debugMenu.IsOpen) || (gacha != null && gacha.IsOpen)) return;
        if (onboarding != null && onboarding.IsOpen) return;   // the tutorial takes one tap at a time
        if (chatScreen != null && chatScreen.IsOpen) { if (kb.escapeKey.wasPressedThisFrame) chatScreen.Close(); return; }
        if (buildingMenu != null && buildingMenu.IsOpen) { if (kb.escapeKey.wasPressedThisFrame) buildingMenu.Close(); return; }
        if (townHallScreen.IsOpen || producerScreen.IsOpen || researchScreen.IsOpen || allianceScreen.IsOpen || (profileScreen != null && profileScreen.IsOpen))
        {
            if (kb.escapeKey.wasPressedThisFrame) { if (allianceScreen.IsOpen) allianceScreen.Back(); else { townHallScreen.Close(); producerScreen.Close(); researchScreen.Close(); profileScreen?.Close(); } }
            return;
        }
        if (buildingPanel != null && buildingPanel.IsOpen)
        {
            if (kb.escapeKey.wasPressedThisFrame) buildingPanel.Close();
            return;
        }

        if (campaign.IsOpen && !kb.escapeKey.wasPressedThisFrame) return;   // the campaign screens use Esc only
        if (kb.bKey.wasPressedThisFrame) Toggle(backpack.IsOpen, backpack.Open);
        else if (kb.hKey.wasPressedThisFrame) Toggle(heroes.IsOpen, heroes.Open);
        else if (kb.sKey.wasPressedThisFrame) Toggle(skills.IsOpen, skills.Open);
        else if (kb.escapeKey.wasPressedThisFrame)
        {
            if (campaign.IsOpen) campaign.Back();
            else if (dealsScreen.IsOpen) dealsScreen.Close();
            else if (storeScreen.IsOpen) storeScreen.Close();
            else if (market.IsOpen) market.Close();
            else if (gurukul.IsOpen) gurukul.Back();
            else if (yagna.IsOpen) yagna.Close();
            else if (tirtha.IsOpen) tirtha.Back();
            else if (mailScreen.IsOpen) { if (mailScreen.PopupOpen) mailScreen.CloseDetails(); else mailScreen.Close(); }
            else if (quests.IsOpen) quests.Close();
            else if (knockout.IsOpen) knockout.Back();
            else if (tokenShop.IsOpen && (eventFight.IsOpen || tower.IsOpen || battleHonors.IsOpen || allianceDuel.IsOpen || mokshaPatam.IsOpen || kuberasWheel.IsOpen || mirrorBrawl.IsOpen || kurukshetraDraft.IsOpen || relicLabyrinth.IsOpen || samudraManthan.IsOpen || asuraInvasion.IsOpen || barbarianSiege.IsOpen || dragonFeast.IsOpen)) tokenShop.Close();   // opened over them
            else if (divinePath.IsOpen) { if (divinePath.PopupOpen) divinePath.ClosePopup(); else divinePath.Close(); }
            else if (tower.IsOpen) tower.Close();
            else if (battleHonors.IsOpen) battleHonors.Close();
            else if (allianceDuel.IsOpen) allianceDuel.Close();
            else if (mokshaPatam.IsOpen) mokshaPatam.Close();
            else if (kuberasWheel.IsOpen) kuberasWheel.Back();
            else if (mirrorBrawl.IsOpen) mirrorBrawl.Back();
            else if (kurukshetraDraft.IsOpen) kurukshetraDraft.Close();
            else if (relicLabyrinth.IsOpen) relicLabyrinth.Close();
            else if (samudraManthan.IsOpen) samudraManthan.Back();
            else if (asuraInvasion.IsOpen) asuraInvasion.Close();
            else if (barbarianSiege.IsOpen) barbarianSiege.Close();
            else if (dragonFeast.IsOpen) dragonFeast.Close();
            else if (eventFight.IsOpen) eventFight.Close();
            else if (liftGovardhan.IsOpen) liftGovardhan.Close();
            else if (mythQuiz.IsOpen) mythQuiz.Close();
            else if (newPlayer.IsOpen) newPlayer.Close();
            else if (tokenShop.IsOpen) tokenShop.Close();
            else if (powerSurge.IsOpen) powerSurge.Close();
            else if (kingdomWar.IsOpen) kingdomWar.Back();   // after the events that open over it
            else if (events.IsOpen) events.Close();
            else if (heroes.IsOpen) heroes.Back();
            else if (skills.IsOpen) skills.Back();
            else if (backpack.IsOpen) backpack.Close();
        }
    }

    /// <summary>One screen at a time: the key closes its screen if open, else closes the others and opens it.</summary>
    void Toggle(bool isOpen, System.Action open)
    {
        CloseScreens();
        if (!isOpen) open();
    }

    void CloseScreens()
    {
        backpack.Close();
        heroes.Close();
        skills.Close();
        campaign.Close();
        quests.Close();
        eventFight.Close();
        tower.Close();
        divinePath.Close();
        battleHonors.Close();
        allianceDuel.Close();
        mokshaPatam.Close();
        kuberasWheel.Close();
        mirrorBrawl.Close();
        kurukshetraDraft.Close();
        relicLabyrinth.Close();
        samudraManthan.Close();
        asuraInvasion.Close();
        barbarianSiege.Close();
        dragonFeast.Close();
        knockout.Close();
        kingdomWar.Close();
        liftGovardhan.Close();
        mythQuiz.Close();
        newPlayer.Close();
        tokenShop.Close();
        powerSurge.Close();
        events.Close();
        mailScreen.Close();
        dealsScreen.Close();
        storeScreen.Close();
        market.Close();
        gurukul.Close();
        yagna.Close();
        tirtha.Close();
        chatScreen?.Close();
    }

    // ================================================================ actions

    /// <summary>The Events, PvP and Calendar buttons: one screen showing that group's tabs (EventsScreen.Group).</summary>
    void OpenEvents(EventsTab tab)
    {
        Tracking.Event("event_open", ("tab", tab.ToString()));
        bool wasOpen = events.IsOpen;
        CloseScreens();
        if (!wasOpen) events.Open(tab);
    }

    /// <summary>The Quests side button (Daily Quests unlock with the Town Hall).</summary>
    void OpenQuests()
    {
        if (!TownFeatures.IsUnlocked(TownFeatures.DailyQuests))
        {
            Toast($"Quests open at {TownFeatures.Requirement(TownFeatures.DailyQuests)}");
            return;
        }
        bool wasOpen = quests.IsOpen;
        CloseScreens();
        if (!wasOpen) quests.Open();
    }

    /// <summary>Set before loading the Town: the screen to open once it's up (a defeat tip's GO).</summary>
    public static QuestGo? GoOnArrival;

    /// <summary>A quest's Go button: takes the player where that quest is done.</summary>
    void QuestGoTo(QuestGo where)
    {
        CloseScreens();
        switch (where)
        {
            case QuestGo.Campaign: Fight(); break;
            case QuestGo.Summon: OpenGacha(); break;
            case QuestGo.Heroes: heroes.Open(); break;
            case QuestGo.CoinMine: OpenBuildingScreen(Buildings.CoinMine); break;
            case QuestGo.Buildings:
                // the town's buildings were switched off under the Quests screen: show them, then open the card
                SetWorldVisible(true);
                OpenBuilding(Buildings.TownHall);
                break;
            case QuestGo.Academy: OpenBuildingScreen(Buildings.Academy); break;
            case QuestGo.Alliance: OpenBuildingScreen(Buildings.AllianceTower); break;
            case QuestGo.Gurukul: OpenBuildingScreen(Buildings.Gurukul); break;
            case QuestGo.Yagna: OpenBuildingScreen(Buildings.YagnaAltar); break;
            case QuestGo.Tirtha: OpenBuildingScreen(Buildings.TirthaHall); break;
            case QuestGo.Skills: skills.Open(); break;
            case QuestGo.World: OpenWorldMap(); break;
            case QuestGo.Arena: events.Open(EventsTab.Arena); break;
        }
    }

    /// <summary>FIGHT: opens the Area select (then an area's map, where a level is picked and started).</summary>
    void Fight()
    {
        if (!Onboarding.Reached(Onboarding.GoodLuck)) { Onboarding.StartLevel0(); return; }   // the tutorial battle until it's won
        var db = LevelDatabase.Instance;
        if (db == null || db.Count == 0) { Toast("No levels yet"); return; }
        CloseScreens();
        campaign.Open();
    }

    void OpenWorldMap()
    {
        if (TownFeatures.IsUnlocked(TownFeatures.WorldMap)) SceneTransition.Load(GameScenes.WorldMap);
        else Toast($"The World Map opens at {TownFeatures.Requirement(TownFeatures.WorldMap)}");
    }

    void OpenGacha()
    {
        if (gacha == null || gacha.IsOpen || backpack.IsOpen || heroes.IsOpen || skills.IsOpen || campaign.IsOpen) return;
        if (PlayerBuildings.Current.IsRuined(Buildings.SummonShrine)) { Toast("Rebuild the Summon Shrine first"); return; }
        gacha.Open();
    }

    /// <summary>Tapping a building: the small Open / Upgrade card over it.</summary>
    static (string id, bool screen) reopen;

    /// <summary>Loads the Town and opens a building on arrival: its upgrade panel, or with screen its own screen (the Academy's research).</summary>
    public static void Open(string building, bool screen)
    {
        reopen = (building, screen);
        SceneTransition.Load(GameScenes.Town);
    }

    static string reopenEvent;
    public const string TokenShopEvent = "tokenShop";

    /// <summary>Loads the Town and opens an event's screen there (its type), or the token shop.</summary>
    public static void OpenEvent(string type)
    {
        reopenEvent = type;
        SceneTransition.Load(GameScenes.Town);
    }

    void OpenBuilding(string id)
    {
        if (buildingPanel == null || buildingPanel.IsOpen || buildingMenu.IsOpen) return;
        if ((gacha != null && gacha.IsOpen) || backpack.IsOpen || heroes.IsOpen || skills.IsOpen || campaign.IsOpen || quests.IsOpen || events.IsOpen || mailScreen.IsOpen || dealsScreen.IsOpen || storeScreen.IsOpen) return;
        if (townHallScreen.IsOpen || producerScreen.IsOpen || researchScreen.IsOpen || allianceScreen.IsOpen || (profileScreen != null && profileScreen.IsOpen) || BuildingScreenOpen) return;
        if (debugMenu != null && debugMenu.IsOpen) return;
        var b = FindObjectsByType<TownBuilding>().FirstOrDefault(x => x.id == id);
        if (b != null) buildingMenu.Open(b);
    }

    /// <summary>OPEN on the building card: the building's own screen (or why it's still locked).</summary>
    void OpenBuildingScreen(string id)
    {
        string feature = TownFeatures.ForBuilding(id);
        if (feature != null && !TownFeatures.IsUnlocked(feature))
        {
            Toast($"{Buildings.Name(id)} opens at {TownFeatures.Requirement(feature)}");
            return;
        }
        // a building in ruins has nothing inside until it is rebuilt (tapping the ruin itself offers the rebuild)
        if (id != Buildings.TownHall && PlayerBuildings.Current.IsRuined(id))
        {
            Toast($"Rebuild the {Buildings.Name(id)} first");
            return;
        }
        switch (id)
        {
            case Buildings.SummonShrine: OpenGacha(); break;
            case Buildings.TownHall: townHallScreen.Open(); break;
            case Buildings.CoinMine:
            case Buildings.Farm:
            case Buildings.LumberMill:
            case Buildings.Quarry: producerScreen.Open(id); break;
            case Buildings.Academy: researchScreen.Open(); break;
            case Buildings.AllianceTower: allianceScreen.Open(); break;
            case Buildings.Storehouse:
            case Buildings.Workshop: UpgradeBuilding(id); break;   // their benefit table is their screen
            case Buildings.KuberaMarket: market.Open(); break;
            case Buildings.Gurukul: gurukul.Open(); break;
            case Buildings.YagnaAltar: yagna.Open(); break;
            case Buildings.TirthaHall: tirtha.Open(); break;
            default: Toast($"{Buildings.Name(id)}: coming soon"); break;
        }
    }

    /// <summary>UPGRADE on the building card: the upgrade panel.</summary>
    void UpgradeBuilding(string id)
    {
        if (PlayerBuildings.Current.IsRuined(id))
        {
            var err = PlayerBuildings.Current.Rebuild(id);
            Toast(err ?? $"Rebuilding the {Buildings.Name(id)}…");
            return;
        }
        var b = FindObjectsByType<TownBuilding>().FirstOrDefault(x => x.id == id);
        buildingPanel.Open(id, b != null ? b.GetComponent<SpriteRenderer>().sprite : null);
    }

    void OpenBackpack()
    {
        if (gacha != null && gacha.IsOpen) return;
        backpack.Open();
    }

    void Toast(string msg)
    {
        toast.text = msg;
        toastPill.gameObject.SetActive(!string.IsNullOrEmpty(msg));
        toastPill.transform.SetAsLastSibling();   // over any open screen
        toastPill.rectTransform.sizeDelta = toast.GetPreferredValues(msg, 1300f, 0f) + new Vector2(60f, 24f);
        toastPill.rectTransform.anchoredPosition = new Vector2(0f, -112f);   // the event callout moved to the bottom bar
        toastUntil = Time.unscaledTime + 2.5f;
    }
}
