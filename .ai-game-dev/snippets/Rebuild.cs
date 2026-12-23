using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

/// <summary>Agent helper: after scripts changed, call Rebuild.Compile() in one exec, then Rebuild.Menu(path) in the next
/// (types reload between execs) and Rebuild.Errors() to see compile errors.</summary>
public static class Rebuild
{
    public static async Task<string> Compile(int maxSeconds = 120)
    {
        AssetDatabase.Refresh();
        for (int i = 0; i < maxSeconds * 2 && EditorApplication.isCompiling; i++) await Task.Delay(500);
        return EditorApplication.isCompiling ? "still compiling" : "compiled";
    }

    public static string Menu(string path) => EditorApplication.ExecuteMenuItem(path) ? "ran " + path : "no menu " + path;
}
