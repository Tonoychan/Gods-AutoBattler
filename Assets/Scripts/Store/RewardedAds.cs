using System.Threading.Tasks;
using Unity.Services.LevelPlay;
using UnityEngine;

/// <summary>
/// Rewarded video ads through Unity LevelPlay (Ads Mediation), in test mode. The app key and ad unit come from the
/// GameEnvironment profile; while they are empty (now, and always in the editor) the ad is simulated: a short wait,
/// then the reward. <see cref="ShowAsync"/> is true only when the player watched to the end.
/// </summary>
public static class RewardedAds
{
    static LevelPlayRewardedAd ad;
    static Task<bool> starting;
    static TaskCompletionSource<bool> showing;
    static bool rewarded;

    static bool Simulated => Application.isEditor || string.IsNullOrEmpty(GameEnvironment.AdsAppKey) || string.IsNullOrEmpty(GameEnvironment.AdsRewardedUnit);

    public static async Task<bool> ShowAsync(string placement)
    {
        if (showing != null) return false;   // one at a time
        if (Simulated) { await Task.Delay(1000); Debug.Log($"Rewarded ad (simulated): {placement}"); return true; }
        if (!await (starting ??= StartAsync()) || !ad.IsAdReady()) { ad?.LoadAd(); return false; }
        showing = new TaskCompletionSource<bool>();
        rewarded = false;
        ad.ShowAd(placement);
        bool ok = await showing.Task;
        showing = null;
        ad.LoadAd();   // the next one
        return ok;
    }

    /// <summary>True when an ad can be shown now (always in the simulation).</summary>
    public static bool Ready => Simulated || (ad != null && ad.IsAdReady());

    /// <summary>Starts LevelPlay early so the first ad is loaded by the time the Store opens.</summary>
    public static void Warm() { if (!Simulated) starting ??= StartAsync(); }

    static async Task<bool> StartAsync()
    {
        var done = new TaskCompletionSource<bool>();
        LevelPlay.OnInitSuccess += _ => done.TrySetResult(true);
        LevelPlay.OnInitFailed += e => { Debug.LogWarning("LevelPlay: " + e); done.TrySetResult(false); };
        LevelPlay.SetMetaData("is_test_suite", "enable");   // test mode only (the overnight decision 2027-01-02)
        LevelPlay.Init(GameEnvironment.AdsAppKey);
        if (!await done.Task) { starting = null; return false; }
        ad = new LevelPlayRewardedAd(GameEnvironment.AdsRewardedUnit);
        ad.OnAdRewarded += (_, _) => rewarded = true;
        // shortcut: some networks send the reward just after the close; wait briefly if real ads lose rewards
        ad.OnAdClosed += _ => showing?.TrySetResult(rewarded);
        ad.OnAdDisplayFailed += (_, _) => showing?.TrySetResult(false);
        ad.LoadAd();
        return true;
    }
}
