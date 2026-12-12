using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Each Android build gets the next version code, so phones (and Firebase / Play) accept it as an update.</summary>
class AndroidVersionBump : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.Android) return;
        if (Application.isBatchMode) return;   // CI (GitHub Actions) sets the code from the run number
        PlayerSettings.Android.bundleVersionCode++;
        AssetDatabase.SaveAssets();
        Debug.Log($"Android version code is now {PlayerSettings.Android.bundleVersionCode}");
    }
}
