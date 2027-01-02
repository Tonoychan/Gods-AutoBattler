using System;
using UnityEngine;

public enum GameStage { Dev, Staging, Production }

/// <summary>
/// Which stage this build talks to (Resources/GameEnvironment; switch it from Tools > Environment or the asset's
/// inspector). Each stage has its own servers, Unity Gaming Services environment (sign-in, cloud save), purchases and
/// cheats. An empty URL or environment name keeps the old setting (WorldServerSettings / ServerBlueprintSettings /
/// the project's default UGS environment).
/// </summary>
[CreateAssetMenu(fileName = "GameEnvironment", menuName = "Gods/Game Environment")]
public class GameEnvironment : ScriptableObject
{
    public const string ResourcePath = "GameEnvironment";

    [Serializable]
    public class Profile
    {
        [Tooltip("World Map server root, no trailing slash. Empty: WorldServerSettings.")]
        public string worldServerUrl = "";
        [Tooltip("Blueprint (game data) server root. Empty: ServerBlueprintSettings.")]
        public string blueprintServerUrl = "";
        [Tooltip("Unity Gaming Services environment for sign-in (must exist in the Unity dashboard). Empty: the project's default.")]
        public string ugsEnvironment = "";
        [Tooltip("The debug menu (Space x3 in the Town) and other cheats.")]
        public bool cheats;
        [Tooltip("Store / Deals give their contents without real billing. Off: purchases are refused until billing is wired.")]
        public bool mockPurchases;
        [Tooltip("Unity LevelPlay app key (Android). Empty: rewarded ads are simulated (a short wait, then the reward).")]
        public string adsAppKeyAndroid = "";
        [Tooltip("Unity LevelPlay app key (iOS). Empty: simulated ads.")]
        public string adsAppKeyIos = "";
        [Tooltip("The LevelPlay rewarded ad unit id. Empty: simulated ads.")]
        public string adsRewardedUnit = "";
    }

    public GameStage stage = GameStage.Dev;
    [Tooltip("In the Unity editor the Dev stage uses the local servers (WorldServerSettings / ServerBlueprintSettings), not the Dev profile's hosted ones. Off: the editor tries the hosted Dev servers too.")]
    public bool devEditorUsesLocal = true;
    public Profile dev = new Profile { cheats = true, mockPurchases = true };
    public Profile staging = new Profile { cheats = true, mockPurchases = true };
    public Profile production = new Profile();

    public Profile Of(GameStage s) => s == GameStage.Production ? production : s == GameStage.Staging ? staging : dev;

    static GameEnvironment instance;
    public static GameEnvironment Instance => instance != null ? instance : instance = Resources.Load<GameEnvironment>(ResourcePath);

    /// <summary>The active stage (Dev when the asset is missing).</summary>
    public static GameStage Stage => Instance != null ? Instance.stage : GameStage.Dev;
    static Profile Current => Instance != null ? Instance.Of(Instance.stage) : new Profile { cheats = true, mockPurchases = true };

    public static bool Cheats => Current.cheats;
    public static bool MockPurchases => Current.mockPurchases;
    public static string AdsAppKey => (Application.platform == RuntimePlatform.IPhonePlayer ? Current.adsAppKeyIos : Current.adsAppKeyAndroid)?.Trim() ?? "";
    public static string AdsRewardedUnit => Current.adsRewardedUnit?.Trim() ?? "";
    /// <summary>The editor on the Dev stage plays against the local servers (an empty URL falls back to them); phone builds of
    /// the Dev stage go to the hosted Dev server.</summary>
    static bool LocalHere => Application.isEditor && Stage == GameStage.Dev && Instance != null && Instance.devEditorUsesLocal;
    public static string WorldServerUrl => LocalHere ? "" : Current.worldServerUrl?.Trim().TrimEnd('/') ?? "";
    public static string BlueprintServerUrl => LocalHere ? "" : Current.blueprintServerUrl?.Trim().TrimEnd('/') ?? "";
    public static string UgsEnvironment => Current.ugsEnvironment?.Trim() ?? "";

    /// <summary>Said instead of buying when this stage has no billing yet.</summary>
    public const string NoPurchases = "Purchases aren't available yet";

    /// <summary>The blueprint server's environment for this stage.</summary>
    public static BlueprintEnvironment Blueprint => Stage == GameStage.Production ? BlueprintEnvironment.Production
        : Stage == GameStage.Staging ? BlueprintEnvironment.Staging : BlueprintEnvironment.Development;
}
