using System.Collections;
using UnityEngine;

/// <summary>
/// Knows whether battle visuals are still playing (effect bursts, outlines, damage numbers / callouts,
/// skill animations), so the battle can let them finish before a new round starts.
/// Visuals report themselves with <see cref="BusyFor"/> (timed) or <see cref="Track"/> (a coroutine).
/// </summary>
public static class BattleVisuals
{
    /// <summary>One visual never holds the battle longer than this.</summary>
    const float MaxHold = 1.5f;

    static float busyUntil;
    static int running;

    public static bool IsBusy => running > 0 || Time.time < busyUntil;

    /// <summary>A visual that plays for the given seconds from now.</summary>
    public static void BusyFor(float seconds)
    {
        if (seconds <= 0f) return;
        busyUntil = Mathf.Max(busyUntil, Time.time + Mathf.Min(seconds, MaxHold));
    }

    /// <summary>Wraps a visual's coroutine so the battle knows while it runs.</summary>
    public static IEnumerator Track(IEnumerator routine)
    {
        running++;
        try { yield return routine; }
        finally { running = Mathf.Max(0, running - 1); }
    }

    /// <summary>Waits until every visual is done (at most maxWait seconds, so a stuck effect can't freeze the fight).</summary>
    /// <summary>Instant hidden fights (QuickBattle): every battle sound and effect is skipped.</summary>
    public static bool Quiet;

    public static IEnumerator WaitUntilDone(float maxWait = 3f)
    {
        yield return null;   // effects started this frame register first
        float waited = 0f;
        while (IsBusy && waited < maxWait)
        {
            waited += Time.deltaTime;
            yield return null;
        }
    }

    /// <summary>Forget anything left over (a new fight starts).</summary>
    public static void Reset()
    {
        busyUntil = 0f;
        running = 0;
    }
}
