using UnityEngine;

/// <summary>
/// Where the code finds the UI prefabs (Assets/UI/Prefabs/Screens and Items). Lives in Resources so every scene can
/// load it; Tools > UI fills it in when it builds a prefab.
/// </summary>
[CreateAssetMenu(fileName = "UiScreens", menuName = "Heroes/UI Screens")]
public class UiScreens : ScriptableObject
{
    public const string ResourcePath = "UiScreens";

    [Header("Heroes")]
    public HeroesView heroes;
    public HeroTileView heroTile;
    [Tooltip("A pantheon on the Heroes screen: header + its cards (Rebuild Heroes builds it).")]
    public HeroSectionView heroSection;
    public SkillRowView skillRow;
    public StatItemView statItem;
    public SkillsView skills;
    public SkillCardView skillCard;
    public ChooserRowView chooserRow;
    public SkillPopupView skillPopup;
    public SkillPickerView skillPicker;
    public PickerRowView pickerRow;

    [Header("Summon")]
    public SummonView summon;
    public RewardCardView rewardCard;
    public SummonInfoView summonInfo;
    public InfoRowView infoRow;
    public SummonLogView summonLog;
    public LogEntryView logEntry;

    [Header("Rewards")]
    public RewardsPopupView rewardsPopup;
    public RewardTileView rewardTile;
    public CurrencyRefillView currencyRefill;
    [Tooltip("Another player's card (Tools > UI > Parchment > Rebuild Player Card).")]
    public PlayerCardView playerCard;

    [Header("Quests")]
    public QuestsView quests;
    public MailView mail;
    public DealsView deals;
    public StoreView store;
    [Tooltip("Kubera's Market (Tools > UI > Parchment > Rebuild Market).")]
    public MarketView market;
    [Tooltip("The Gurukul (Tools > UI > Parchment > Rebuild Gurukul).")]
    public GurukulView gurukul;
    [Tooltip("The Yagna Altar (Tools > UI > Parchment > Rebuild Yagna Altar).")]
    public YagnaView yagna;
    [Tooltip("Tirtha Hall (Tools > UI > Parchment > Rebuild Tirtha Hall).")]
    public TirthaView tirtha;

    [Header("Events")]
    public EventsView events;
    [Tooltip("Power Surge (Tools > UI > Parchment > Rebuild Power Surge).")]
    public PowerSurgeView powerSurge;
    [Tooltip("Token shop (Tools > UI > Parchment > Rebuild Token Shop).")]
    public TokenShopView tokenShop;
    [Tooltip("The new player's first 7 days (Tools > UI > Parchment > Rebuild New Player Tasks).")]
    public NewPlayerView newPlayer;
    [Tooltip("Myth Quiz (Tools > UI > Parchment > Rebuild Myth Quiz).")]
    public MythQuizView mythQuiz;
    [Tooltip("Lift Govardhan (Tools > UI > Parchment > Rebuild Lift Govardhan).")]
    public LiftGovardhanView liftGovardhan;
    [Tooltip("Boss Rush and Tandava (Tools > UI > Parchment > Rebuild Event Fight).")]
    public EventFightView eventFight;
    [Tooltip("Trial of the Trimurti (Tools > UI > Parchment > Rebuild Trimurti Tower).")]
    public TrimurtiTowerView trimurtiTower;
    [Tooltip("Divine Path (Tools > UI > Parchment > Rebuild Divine Path).")]
    public DivinePathView divinePath;
    [Tooltip("Battle Honors (Tools > UI > Parchment > Rebuild Battle Honors).")]
    public BattleHonorsView battleHonors;
    [Tooltip("Alliance Duel (Tools > UI > Parchment > Rebuild Alliance Duel).")]
    public AllianceDuelView allianceDuel;
    [Tooltip("Moksha Patam (Tools > UI > Parchment > Rebuild Moksha Patam).")]
    public MokshaPatamView mokshaPatam;
    [Tooltip("Kubera's Wheel (Tools > UI > Parchment > Rebuild Kubera's Wheel).")]
    public KuberasWheelView kuberasWheel;
    [Tooltip("Mirror Brawl (Tools > UI > Parchment > Rebuild Mirror Brawl).")]
    public MirrorBrawlView mirrorBrawl;
    [Tooltip("Kurukshetra Draft (Tools > UI > Parchment > Rebuild Kurukshetra Draft).")]
    public KurukshetraDraftView kurukshetraDraft;
    [Tooltip("Relic Labyrinth (Tools > UI > Parchment > Rebuild Relic Labyrinth).")]
    public RelicLabyrinthView relicLabyrinth;
    [Tooltip("Samudra Manthan (Tools > UI > Parchment > Rebuild Samudra Manthan).")]
    public SamudraManthanView samudraManthan;
    [Tooltip("Asura Invasion (Tools > UI > Parchment > Rebuild Asura Invasion).")]
    public AsuraInvasionView asuraInvasion;
    [Tooltip("Barbarian Siege (Tools > UI > Parchment > Rebuild Barbarian Siege).")]
    public BarbarianSiegeView barbarianSiege;
    [Tooltip("Dragon Feast and the page after an attack (Tools > UI > Parchment > Rebuild Dragon Feast).")]
    public DragonFeastView dragonFeast;
    public DragonResultView dragonResult;
    [Tooltip("Kingdom Knockout with the laurel shop (Tools > UI > Parchment > Rebuild Kingdom Knockout).")]
    public KingdomKnockoutView kingdomKnockout;
    [Tooltip("Kingdom War (Tools > UI > Parchment > Rebuild Kingdom War).")]
    public KingdomWarView kingdomWar;
    [Tooltip("Chat: World / Alliance / Private (Tools > UI > Parchment > Rebuild Chat Screen).")]
    public ChatView chat;

    [Header("Backpack")]
    public BackpackView backpack;
    public ShardCardView shardCard;

    [Header("Profile and avatars")]
    public AvatarIconView avatarIcon;
    public AvatarTileView avatarTile;
    public ProfileView profile;
    public NamePromptView namePrompt;
    [Tooltip("Black loading screen while the blueprint downloads (Tools > UI > Parchment > Rebuild Loading Screen).")]
    public LoadingView loading;
    public ServerErrorView serverError;
    [Tooltip("The one-time analytics question (Tools > UI > Parchment > Rebuild Server Error Popup builds it too).")]
    public ConsentPopupView consent;
    [Tooltip("The 7-day Welcome Gifts popup (Tools > UI > Parchment > Rebuild Events builds it).")]
    public BeginnerLoginView beginnerLogin;
    [Tooltip("The civilization choice (Tools > UI > Parchment > Rebuild Civilization Choice).")]
    public CivChoiceView civChoice;
    [Tooltip("Cloud transition on every scene change (Tools > UI > Parchment > Rebuild Scene Transition).")]
    public SceneTransitionView sceneTransition;
    [Tooltip("First-launch tutorial overlay (Tools > UI > Parchment > Rebuild Onboarding).")]
    public OnboardingView onboarding;
    [Tooltip("Rewards by rank (Arena weekly chest, Ranked season ladder).")] public TierRewardsView tierRewards;
    [Tooltip("Shown in place of a ruined building (new games start with all but the Town Hall in ruins).")]
    public Sprite ruinedBuilding;
    public BracketView bracket;

    [Header("Town buildings")]
    public BuildingMenuView buildingMenu;
    public BuildingPanelView buildingPanel;
    public BenefitRowView benefitRow;
    public TownHallView townHall;
    public FeatureRowView featureRow;
    public CoinMineView coinMine;
    public ResearchView research;
    public ResearchNodeView researchNode;

    [Header("Campaign")]
    public CampaignView campaign;
    public AreaCardView areaCard;
    public LevelNodeView levelNode;
    public EnemyTileView enemyTile;
    public MapMarkerView mapMarker;

    [Header("Lineup")]
    public LineupView lineup;
    public LineupCellView lineupCell;
    public RosterCardView rosterCard;

    [Header("Battle")]
    public BattleHeaderView battleHeader;
    public BattleResultView battleResult;

    [Header("Alliance")]
    public AllianceView alliance;
    public AlliancePanelView alliancePanel;
    [Tooltip("Every Alliance panel prefab; the code finds them by name.")]
    public AlliancePanelView[] alliancePanels;
    public AllianceRowView allianceRow;
    public ChatMessageView chatMessage;
    public ShopCardView shopCard;
    public EmblemView emblem;

    static UiScreens instance;
    public static UiScreens Instance => instance != null ? instance : instance = Resources.Load<UiScreens>(ResourcePath);
}
