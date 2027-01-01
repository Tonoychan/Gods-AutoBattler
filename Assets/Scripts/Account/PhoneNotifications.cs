using System;
using System.Collections;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.Notifications.Android;
#endif

/// <summary>
/// Phone notifications (Docs/RetentionPlan.md step 3): scheduled when the game goes to the background, cancelled when it
/// comes back. Idle chest full, the first building upgrade done, and tomorrow's daily reward; never at night (22:00-08:00
/// local: moved to 08:00). Permission is asked once the tutorial is done, not at first launch. Android only for now.
/// </summary>
public class PhoneNotifications : MonoBehaviour
{
    const string OnKey = "settings.notifications", AskedKey = "notifications.asked", Channel = "reminders";

    /// <summary>The player's Settings switch (on by default; Android still needs its own permission).</summary>
    public static bool On
    {
        get => PlayerPrefs.GetInt(OnKey, 1) == 1;
        set { PlayerPrefs.SetInt(OnKey, value ? 1 : 0); PlayerPrefs.Save(); if (!value) CancelAll(); }
    }

    static PhoneNotifications instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null) return;
        instance = new GameObject("PhoneNotifications").AddComponent<PhoneNotifications>();
        DontDestroyOnLoad(instance.gameObject);
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(Channel, "Reminders", "Chest full, upgrades done, daily reward", Importance.Default));
#endif
        CancelAll();   // the game is open: nothing should pop up now
    }

    /// <summary>Asks Android for permission once, after the tutorial (call from the Town when it's done).</summary>
    public static void AskOnceAfterTutorial()
    {
        if (instance == null || PlayerPrefs.GetInt(AskedKey, 0) == 1 || !Onboarding.IsDone) return;
        PlayerPrefs.SetInt(AskedKey, 1);
        PlayerPrefs.Save();
        instance.StartCoroutine(instance.Ask());
    }

    IEnumerator Ask()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        var request = new PermissionRequest();
        while (request.Status == PermissionStatus.RequestPending) yield return null;
        Tracking.Event("notifications_permission", ("status", request.Status.ToString()));
#else
        yield break;
#endif
    }

    void OnApplicationPause(bool paused) { if (paused) ScheduleAll(); else CancelAll(); }
    void OnApplicationQuit() => ScheduleAll();

    static void CancelAll()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidNotificationCenter.CancelAllNotifications();
#endif
    }

    static void ScheduleAll()
    {
        CancelAll();
        if (!On) return;
        var now = DateTime.Now;
        // the idle chest fills up
        if (IdleChestClient.Available && !IdleChestClient.Full)
            Send("Your chest is full!", "Your heroes brought back loot while you were away. Come and collect it.",
                 now.AddHours(IdleChestClient.CapHours - IdleChestClient.Hours));
        // the first building upgrade finishes
        long soonest = long.MaxValue, nowUtc = DateTime.UtcNow.Ticks;
        foreach (var e in PlayerBuildings.Current.entries)
            if (e.buildEnds > nowUtc && e.buildEnds < soonest) soonest = e.buildEnds;
        if (soonest != long.MaxValue)
            Send("Upgrade complete", "A building in your town has finished upgrading. Start the next one!",
                 new DateTime(soonest, DateTimeKind.Utc).ToLocalTime());
        // tomorrow's daily reward, around the time they play today
        Send("Your daily reward is waiting", "Sign in today to keep your streak and claim your reward.", now.AddHours(22));
    }

    /// <summary>Night-time (22:00-08:00 local) moves to 08:00.</summary>
    static DateTime Daytime(DateTime at)
    {
        if (at.Hour >= 22) return at.Date.AddDays(1).AddHours(8);
        if (at.Hour < 8) return at.Date.AddHours(8);
        return at;
    }

    static void Send(string title, string text, DateTime at)
    {
        at = Daytime(at);
        if (at <= DateTime.Now.AddMinutes(1)) return;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidNotificationCenter.SendNotification(new AndroidNotification { Title = title, Text = text, FireTime = at }, Channel);
#else
        if (Tracking.LogInEditor) Debug.Log($"Notification at {at:g}: {title}");
#endif
    }
}
