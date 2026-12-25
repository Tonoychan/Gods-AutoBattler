using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// The cheat menu's INFO tab: build, server and account values plus the last warnings and errors, so a tester can copy
/// them and send them on. Catches log lines from start-up (before the Town exists).
/// </summary>
public static class DebugInfo
{
    const int Keep = 25;
    static readonly Queue<string> lines = new Queue<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Listen()
    {
        lines.Clear();
        Application.logMessageReceived -= OnLog;
        Application.logMessageReceived += OnLog;
    }

    static void OnLog(string msg, string stack, LogType type)
    {
        bool sign = type == LogType.Log && msg.StartsWith("Account:");   // sign-in lines, the rest of the plain logs is noise
        if (type == LogType.Log && !sign) return;
        if (msg.Length > 300) msg = msg.Substring(0, 300) + "...";
        lines.Enqueue($"{System.DateTime.Now:HH:mm:ss} {type}: {msg}");
        while (lines.Count > Keep) lines.Dequeue();
    }

    public static string Text()
    {
        var inv = PlayerInventory.Current;
        var bp = Resources.Load<ServerBlueprintSettings>(ServerBlueprintSettings.ResourcePath);
        var s = new StringBuilder();
        s.AppendLine($"Build {Application.version}  ·  stage {GameEnvironment.Stage}  ·  {SystemInfo.deviceModel}");
        s.AppendLine($"World server: {Or(GameEnvironment.WorldServerUrl, "(WorldServerSettings)")}");
        s.AppendLine($"Blueprint: {(bp != null ? bp.BuildBlueprintUrl() : "(no settings)")}");
        s.AppendLine($"UGS environment: {Or(GameEnvironment.UgsEnvironment, "(project default)")}");
        s.AppendLine($"Player id: {Or(Account.PlayerId, "not signed in")}  ·  sign-in error: {Or(Account.Error, "none")}");
        s.AppendLine($"Server reached: {(SaveSync.ServerReachable ? "yes" : "no")}");
        s.AppendLine($"Name: {Or(PlayerPrefs.GetString(PlayerNamePrompt.Key, ""), "(none)")}  ·  coins {inv.coins}  ·  gems {inv.gems}  ·  heroes {inv.heroes.Count}");
        s.AppendLine();
        s.AppendLine(lines.Count == 0 ? "No warnings or errors yet." : $"Last {lines.Count} warnings / errors:");
        foreach (var l in lines) s.AppendLine(l);
        return s.ToString();
    }

    static string Or(string v, string empty) => string.IsNullOrEmpty(v) ? empty : v;
}
