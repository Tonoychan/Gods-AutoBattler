using System.Collections.Generic;
using UnityEngine;
#if !UNITY_EDITOR
using Firebase;
using Firebase.Analytics;
using Firebase.Crashlytics;
using Firebase.Extensions;
#endif

/// <summary>
/// Device analytics and crash reports through Firebase (Docs/RetentionPlan.md step 1). Firebase itself records sessions,
/// first open and time in game; the game adds the tutorial funnel, stage results and summons. Every event carries the
/// stage (Dev / Staging / Production) and the server's player id, so it lines up with the server event log.
/// In the editor nothing is sent (events go to the console when <see cref="LogInEditor"/> is on).
/// </summary>
public static class Tracking
{
    const string ConsentKey = "analytics.consent";
    public static bool LogInEditor;

    public enum ConsentState { Unasked = -1, Declined = 0, Allowed = 1 }

    /// <summary>The player's answer to the consent question (ConsentPopup) or the Settings switch. Nothing is sent
    /// until it is Allowed; events from before the answer wait, and are sent or dropped with it.</summary>
    public static ConsentState Consent
    {
        get => (ConsentState)PlayerPrefs.GetInt(ConsentKey, (int)ConsentState.Unasked);
        set
        {
            PlayerPrefs.SetInt(ConsentKey, (int)value);
            PlayerPrefs.Save();
            if (value == ConsentState.Declined) waiting.Clear();
#if !UNITY_EDITOR
            if (!ready) return;
            FirebaseAnalytics.SetAnalyticsCollectionEnabled(value == ConsentState.Allowed);
            Crashlytics.IsCrashlyticsCollectionEnabled = value == ConsentState.Allowed;
            if (value == ConsentState.Allowed) Flush();
#endif
        }
    }

    static bool ready;
    static string userId = "";
    static readonly List<(string name, (string key, object value)[] args)> waiting = new List<(string, (string, object)[])>();

    // shortcut: Firebase starts natively before this runs, so first_open and crash capture can happen before the answer;
    // before the public EU release add firebase_analytics_collection_enabled / firebase_crashlytics_collection_enabled
    // = false to a custom AndroidManifest so nothing at all is collected until Consent is Allowed
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Start()
    {
#if !UNITY_EDITOR
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(t =>
        {
            if (t.Result != DependencyStatus.Available) { Debug.LogWarning($"Tracking: Firebase unavailable ({t.Result})"); return; }
            bool allowed = Consent == ConsentState.Allowed;
            Crashlytics.ReportUncaughtExceptionsAsFatal = true;
            Crashlytics.IsCrashlyticsCollectionEnabled = allowed;
            FirebaseAnalytics.SetAnalyticsCollectionEnabled(allowed);
            FirebaseAnalytics.SetUserProperty("stage", GameEnvironment.Stage.ToString());
            ready = true;
            if (allowed) Flush();
        });
#endif
    }

    /// <summary>The admin switch an event belongs to (Live ops &gt; Game rules &gt; Analytics, Docs/Analytics.md).</summary>
    static string Category(string name, (string key, object value)[] args) => name switch
    {
        "earn_virtual_currency" or "spend_virtual_currency" =>
            args.Length > 0 && args[0].value is string c && (c == "food" || c == "wood" || c == "stone") ? "resources" : "currency",
        "level_start" or "level_end" or "fight_end" => "levels",
        "lineup_change" => "lineup",
        "unlock_achievement" or "main_goal" or "login_reward" => "achievements",
        "reward_received" or "idle_claim" => "rewards",
        "screen_view" or "event_open" => "screens",
        "march_send" => "world",
        "summon" => "activity",
        "purchase" or "store_open" => "purchases",
        "ad_offer" or "ad_reward" or "ad_impression" => "ads",
        _ => null,
    };

    /// <summary>One event: a short snake_case name and up to a few values (numbers or short text).</summary>
    public static void Event(string name, params (string key, object value)[] args)
    {
        if (Category(name, args) is { } cat && !BlueprintLiveOps.Track(cat)) return;   // switched off in the admin tool
#if UNITY_EDITOR
        if (LogInEditor) Debug.Log($"Tracking: {name} {string.Join(", ", System.Array.ConvertAll(args, a => $"{a.key}={a.value}"))}");
#else
        if (Consent == ConsentState.Declined) return;
        if (!ready || Consent != ConsentState.Allowed) { if (waiting.Count < 100) waiting.Add((name, args)); return; }
        Send(name, args);
#endif
    }

#if !UNITY_EDITOR
    static void Flush()
    {
        foreach (var (name, args) in waiting) Send(name, args);
        waiting.Clear();
    }

    static void Send(string name, (string key, object value)[] args)
    {
        string id = Account.SignedIn ? Account.PlayerId ?? "" : "";
        if (id != userId)
        {
            userId = id;
            FirebaseAnalytics.SetUserId(id);
            Crashlytics.SetUserId(id);
        }
        var ps = new Parameter[args.Length];
        for (int i = 0; i < args.Length; i++)
        {
            var (k, v) = args[i];
            ps[i] = v switch
            {
                int n => new Parameter(k, n),
                long n => new Parameter(k, n),
                float f => new Parameter(k, f),
                double d => new Parameter(k, d),
                bool b => new Parameter(k, b ? 1 : 0),
                _ => new Parameter(k, v?.ToString() ?? ""),
            };
        }
        FirebaseAnalytics.LogEvent(name, ps);
    }
#endif
}
