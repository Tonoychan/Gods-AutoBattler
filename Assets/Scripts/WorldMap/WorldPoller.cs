using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Asks the server for the World Map's news (POST /world/tick) in every scene, so a squad's fight is decided, and its
/// mail sent, the moment it arrives. The open World Map gets each answer's reports (<see cref="OnMap"/>); anywhere else
/// it asks only once a march is due, and the mail is all the player sees.
/// </summary>
public class WorldPoller : MonoBehaviour
{
    const float MapIdleSec = 1f, MapMarchSec = 0.45f, AwaySec = 1f, AwayRetrySec = 5f;

    /// <summary>Set by the World Map while it is open and built.</summary>
    public static Action<List<WorldReport>> OnMap;

    float next;
    bool busy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        OnMap = null;   // the editor keeps statics between Plays (domain reload is off)
        DontDestroyOnLoad(new GameObject("WorldPoller", typeof(WorldPoller)));
    }

    void Update()
    {
        if (busy) return;
        bool map = OnMap != null;
        if (!map && !CanRunAway()) return;
        if (!map && World.Service.Scout.Out) World.Service.TickScout();
        var marches = World.Service.State.marches;
        if (World.AuthoritativeWorld)
        {
            if (World.Online != null && World.Online.ConsumePollRequest()) next = 0f;
            else if (!map && !marches.Any(DueCheck) && !Caravans.Due(DateTime.UtcNow.Ticks)) return;
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + (!map ? AwaySec : marches.Any(MovingCheck) ? MapMarchSec : MapIdleSec);
            Poll();
        }
        // offline, the map ticks itself; a march the server knows waits for the server, or it would pay twice
        else if (!map && Time.unscaledTime >= next && marches.Any(DueCheck) && marches.All(m => string.IsNullOrEmpty(m.marchId)))
        {
            next = Time.unscaledTime + AwaySec;
            World.Service.Tick();
        }
    }

    /// <summary>Outside the map: the game is loaded and synced, and the player has the World Map.</summary>
    // the checks made once: a method group made a new delegate every frame, the scene's name a new string (profiler 2026-12-27)
    static readonly Func<March, bool> DueCheck = Due, MovingCheck = Moving;
    static bool inBoot = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void WatchScene()
    {
        inBoot = SceneManager.GetActiveScene().name == Bootstrap.Scene;
        SceneManager.activeSceneChanged += (_, now) => inBoot = now.name == Bootstrap.Scene;
    }

    static bool CanRunAway() =>
        !inBoot && GameCatalog.Instance != null
        && (Account.Syncing == null || Account.Syncing.IsCompleted)
        && LiveGameData.AllowWorldMap && TownFeatures.IsUnlocked(TownFeatures.WorldMap);

    /// <summary>It reached its target (a rally: it set off, or was called off because nobody joined), or it has dug up a treasure.</summary>
    static bool Due(March m)
    {
        long now = DateTime.UtcNow.Ticks;
        return m.fought ? TreasureHunt.IsSite(m.target) && m.HomeFrom <= now : (m.rally ? m.start : m.arrive) <= now;
    }

    static bool Moving(March m)
    {
        long now = DateTime.UtcNow.Ticks;
        return m.fought ? m.back > now : m.arrive > now;
    }

    async void Poll()
    {
        busy = true;
        try
        {
            var tick = await WorldServer.TickWorldAsync();
            if (this == null || World.Online == null) return;
            // away from the map a failed call is only tried again: no switch to the offline map behind the player's back
            if (tick == null && OnMap == null) { next = Time.unscaledTime + AwayRetrySec; return; }
            var reports = World.Online.ApplyServerTick(tick);
            OnMap?.Invoke(reports);
        }
        catch (Exception e) { Debug.LogException(e); }
        finally { busy = false; }
    }
}
