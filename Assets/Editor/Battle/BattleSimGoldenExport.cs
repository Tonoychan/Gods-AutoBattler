using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Writes a <c>battle-sim-tests/Fixtures/*.json</c> golden file from a QuickBattle run (Play Mode or after setup).
/// Server tests compare line-for-line; full Unity parity may differ until BattleSim catches up — use parityNote in JSON.
/// </summary>
public static class BattleSimGoldenExport
{
    const string DefaultDir = "battle-sim-tests/Fixtures";

    [MenuItem("Tools/Gods/Export Battle Golden Fixture (QuickBattle)")]
    static void ExportFromQuickBattle()
    {
        string dir = Path.Combine(Application.dataPath, "..", DefaultDir);
        Directory.CreateDirectory(dir);
        string path = EditorUtility.SaveFilePanel("Battle golden JSON", dir, "my-fight", "json");
        if (string.IsNullOrEmpty(path)) return;

        var left = new List<CustomBattle.Unit>
        {
            new CustomBattle.Unit { hero = "sita", cell = new Vector2Int(0, 0), level = 10, rarity = 0, displayName = "Left" },
        };
        var right = new List<CustomBattle.Unit>
        {
            new CustomBattle.Unit { hero = "rama", cell = new Vector2Int(0, 0), level = 10, rarity = 0, displayName = "Right" },
        };
        int seed = 12345;
        var req = new CustomBattle.Request
        {
            enemies = right,
            enemyName = "Right",
            playerTeam = null,
            maxRounds = 30,
        };
        var res = QuickBattle.Run(left, right, seed, "Left", "Right");
        if (res.outcome == BattleManager.Outcome.None)
        {
            EditorUtility.DisplayDialog("Export failed", "QuickBattle did not start (missing heroes in catalog?).", "OK");
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine($"  \"id\": \"{Path.GetFileNameWithoutExtension(path)}\",");
        sb.AppendLine($"  \"seed\": {seed},");
        sb.AppendLine($"  \"maxRounds\": 30,");
        sb.AppendLine("  \"decideByHealth\": true,");
        sb.AppendLine("  \"targeting\": \"FrontLine\",");
        sb.AppendLine("  \"left\": [],");
        sb.AppendLine("  \"right\": [],");
        sb.AppendLine("  \"expected\": {");
        sb.AppendLine($"    \"outcome\": \"{res.outcome}\",");
        sb.AppendLine($"    \"rounds\": {res.rounds},");
        sb.AppendLine($"    \"leftAlive\": {res.leftAlive},");
        sb.AppendLine($"    \"rightAlive\": {res.rightAlive},");
        sb.AppendLine($"    \"rightHp\": {res.rightHp},");
        sb.AppendLine("    \"parityNote\": \"Exported from Unity QuickBattle — fill left/right unit stats from battle report for server replay\",");
        sb.AppendLine("    \"log\": [");
        if (res.lines != null)
        {
            for (int i = 0; i < res.lines.Count; i++)
            {
                var line = res.lines[i].Replace("\\", "\\\\").Replace("\"", "\\\"");
                sb.Append(i < res.lines.Count - 1 ? $"      \"{line}\"," : $"      \"{line}\"");
                sb.AppendLine();
            }
        }
        sb.AppendLine("    ]");
        sb.AppendLine("  }");
        sb.AppendLine("}");
        File.WriteAllText(path, sb.ToString());
        EditorUtility.DisplayDialog("Exported", $"Wrote {res.lines?.Count ?? 0} log lines.\nFill left/right[] with stats (see fast-vs-slow.json), then run dotnet test.", "OK");
        AssetDatabase.Refresh();
    }
}