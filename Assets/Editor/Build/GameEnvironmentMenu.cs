using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Tools > Environment: pick the stage (Dev / Staging / Production) of Play mode and of the next build. Dev also ticks
/// Development Build; Staging and Production untick it. Builds log which stage they were made for.
/// </summary>
static class GameEnvironmentMenu
{
    const string Root = "Tools/Environment/";
    const string AssetPath = "Assets/Resources/GameEnvironment.asset";

    [MenuItem(Root + "Dev", false, 0)] static void Dev() => Set(GameStage.Dev);
    [MenuItem(Root + "Staging", false, 1)] static void Staging() => Set(GameStage.Staging);
    [MenuItem(Root + "Production", false, 2)] static void Production() => Set(GameStage.Production);
    [MenuItem(Root + "Select Settings", false, 20)] static void SelectAsset() => Selection.activeObject = Asset();

    [MenuItem(Root + "Dev", true)] static bool DevCheck() => Check(GameStage.Dev);
    [MenuItem(Root + "Staging", true)] static bool StagingCheck() => Check(GameStage.Staging);
    [MenuItem(Root + "Production", true)] static bool ProductionCheck() => Check(GameStage.Production);

    static bool Check(GameStage s)
    {
        Menu.SetChecked(Root + s, Asset().stage == s);
        return !EditorApplication.isPlaying;   // the stage is read at start-up: switch it outside Play mode
    }

    public static GameEnvironment Asset()
    {
        var a = AssetDatabase.LoadAssetAtPath<GameEnvironment>(AssetPath);
        if (a != null) return a;
        a = ScriptableObject.CreateInstance<GameEnvironment>();
        AssetDatabase.CreateAsset(a, AssetPath);
        AssetDatabase.SaveAssets();
        return a;
    }

    public static void Set(GameStage s)
    {
        var a = Asset();
        a.stage = s;
        EditorUserBuildSettings.development = s == GameStage.Dev;
        EditorUtility.SetDirty(a);
        AssetDatabase.SaveAssets();
        var p = a.Of(s);
        Debug.Log($"Environment: {s} (cheats {(p.cheats ? "on" : "off")}, mock purchases {(p.mockPurchases ? "on" : "off")}, " +
                  $"UGS '{(p.ugsEnvironment.Length > 0 ? p.ugsEnvironment : "project default")}', Development Build {(EditorUserBuildSettings.development ? "on" : "off")})");
    }
}

/// <summary>Every build says which stage it is for; a Production build with cheats or mock purchases on is stopped.</summary>
class GameEnvironmentBuildCheck : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        var a = GameEnvironmentMenu.Asset();
        var p = a.Of(a.stage);
        Debug.Log($"Building for the {a.stage} environment");
        if (a.stage == GameStage.Production && (p.cheats || p.mockPurchases))
            throw new BuildFailedException("Production build with cheats or mock purchases on: turn them off in Tools > Environment > Select Settings.");
    }
}
