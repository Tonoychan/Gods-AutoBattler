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

    // Dev in the editor: the local servers (this PC) or the hosted Dev server (dev-api); phone builds of Dev always use the hosted one
    const string DevLocal = "Dev (local servers)", DevHosted = "Dev (hosted server)";
    [MenuItem(Root + DevLocal, false, 0)] static void Dev() => Set(GameStage.Dev, local: true);
    [MenuItem(Root + DevHosted, false, 1)] static void DevServer() => Set(GameStage.Dev, local: false);
    [MenuItem(Root + "Staging", false, 2)] static void Staging() => Set(GameStage.Staging);
    [MenuItem(Root + "Production", false, 3)] static void Production() => Set(GameStage.Production);
    [MenuItem(Root + "Select Settings", false, 20)] static void SelectAsset() => Selection.activeObject = Asset();

    [MenuItem(Root + DevLocal, true)] static bool DevCheck() => Check(DevLocal, Asset().stage == GameStage.Dev && Asset().devEditorUsesLocal);
    [MenuItem(Root + DevHosted, true)] static bool DevServerCheck() => Check(DevHosted, Asset().stage == GameStage.Dev && !Asset().devEditorUsesLocal);
    [MenuItem(Root + "Staging", true)] static bool StagingCheck() => Check("Staging", Asset().stage == GameStage.Staging);
    [MenuItem(Root + "Production", true)] static bool ProductionCheck() => Check("Production", Asset().stage == GameStage.Production);

    static bool Check(string item, bool on)
    {
        Menu.SetChecked(Root + item, on);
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

    public static void Set(GameStage s, bool local = true)
    {
        var a = Asset();
        a.stage = s;
        if (s == GameStage.Dev) a.devEditorUsesLocal = local;
        EditorUserBuildSettings.development = s == GameStage.Dev;
        EditorUtility.SetDirty(a);
        AssetDatabase.SaveAssets();
        var p = a.Of(s);
        Debug.Log($"Environment: {s}{(s == GameStage.Dev ? a.devEditorUsesLocal ? " on this PC's servers" : " on the hosted Dev server" : "")} (cheats {(p.cheats ? "on" : "off")}, mock purchases {(p.mockPurchases ? "on" : "off")}, " +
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
