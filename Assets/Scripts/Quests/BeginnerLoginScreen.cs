using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The 7-day beginner login (Docs/RetentionPlan.md step 4): opens by itself in the Town while today's gift is waiting
/// (after the tutorial), shows the seven days, claims through the server, and says what tomorrow brings.
/// </summary>
public class BeginnerLoginScreen
{
    readonly Transform canvasRoot;
    BeginnerLoginView v;
    readonly List<CalendarDayView> days = new List<CalendarDayView>();
    WorldServer.BeginnerStateWire state;
    bool claiming;

    public BeginnerLoginScreen(Transform canvasRoot) => this.canvasRoot = canvasRoot;

    /// <summary>Opens if a gift is waiting today (a server game, the tutorial done).</summary>
    public async System.Threading.Tasks.Task ShowIfReady()
    {
        if (!ShardChatSync.Active || !Onboarding.IsDone || UiScreens.Instance == null || UiScreens.Instance.beginnerLogin == null) return;
        var s = await WorldServer.GetBeginnerAsync();
        if (s == null || !s.canClaim || s.done || canvasRoot == null) return;
        state = s;
        Open();
    }

    void Open()
    {
        if (v == null)
        {
            v = Object.Instantiate(UiScreens.Instance.beginnerLogin, canvasRoot, false);
            UiKit.Stretch((RectTransform)v.transform);
            v.claim.onClick.AddListener(() => _ = Claim());
            v.close.onClick.AddListener(Close);
            if (v.dim != null) v.dim.onClick.AddListener(Close);
        }
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Fill();
    }

    void Close() { if (v != null) v.gameObject.SetActive(false); }

    void Fill()
    {
        BlueprintRewards.AddMissing(state.rewards);
        // one tile per day (Preview merges same-kind rewards across a list)
        var items = new List<RewardItem>();
        foreach (var id in state.rewardIds ?? new string[0])
        {
            var one = BlueprintRewards.Preview(new[] { id });
            items.Add(one.Count > 0 ? one[0] : RewardItem.Coins(0));
        }
        while (days.Count < state.days)
        {
            var d = Object.Instantiate(v.dayPrefab, v.row, false);
            d.tile = Object.Instantiate(v.tilePrefab, d.rewardSlot, false);
            var trt = (RectTransform)d.tile.transform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, ((RectTransform)d.tile.background.transform).rect.height * v.tileScale * 0.5f);
            trt.localScale = Vector3.one * v.tileScale;
            if (d.tile.label != null) d.tile.label.gameObject.SetActive(false);
            foreach (var g in d.tile.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) g.raycastTarget = false;
            days.Add(d);
        }
        for (int i = 0; i < days.Count; i++)
        {
            var d = days[i];
            bool on = i < state.days;
            d.gameObject.SetActive(on);
            if (!on) continue;
            if (i < items.Count) d.tile.Show(items[i]);
            var st = i < state.claimed ? PlayerSignIn.DayState.Claimed : i == state.claimed && state.canClaim ? PlayerSignIn.DayState.Today : PlayerSignIn.DayState.Future;
            d.Set(i + 1, i == state.days - 1, st);
        }
        v.subtitle.text = state.done ? "All seven gifts claimed. Welcome to the battle!" : $"Day {Mathf.Min(state.claimed + 1, state.days)} of {state.days}: a gift every day you play";
        v.claim.interactable = state.canClaim && !claiming;
        v.claimLabel.text = state.canClaim ? "Claim" : "Claimed";
        int next = state.canClaim ? state.claimed + 1 : state.claimed;   // the gift tomorrow brings (index)
        v.tomorrow.text = !state.canClaim && next < items.Count ? $"Come back tomorrow for: {Describe(next, items[next])}" : "";
    }

    /// <summary>A random hero/skill reward is named as random (its preview tile shows one possible pick).</summary>
    string Describe(int i, RewardItem item)
    {
        var e = state.rewards != null && i < state.rewards.Length ? state.rewards[i] : null;
        if (e == null) return item.ToString();
        string type = (e.type ?? "").ToLowerInvariant();
        if (type == "heroshards" && string.IsNullOrEmpty(e.heroId)) return e.amount >= 10 ? "a random hero" : $"{e.amount} shards of a random hero";
        if (type == "skillshards" && string.IsNullOrEmpty(e.skillId)) return $"{e.amount} skill shards";
        return item.ToString();
    }

    async System.Threading.Tasks.Task Claim()
    {
        if (claiming || state == null || !state.canClaim) return;
        claiming = true;
        v.claim.interactable = false;
        try
        {
            await SaveSync.DrainAsync();
            var (reply, error) = await WorldServer.ClaimBeginnerAsync();
            if (v == null) return;
            if (error != null || reply?.claim == null) { Debug.LogWarning($"Beginner gift not claimed: {error}"); return; }
            SaveSync.ApplyGachaSummon(reply.claim);
            if (reply.state != null) state = reply.state;
            Tracking.Event("login_reward", ("calendar", "beginner"), ("day", state.claimed));
            var got = WorldServer.ToRewardItems(reply.claim.results);
            if (got != null && got.Count > 0) RewardsPopup.Show(canvasRoot, got, $"Day {state.claimed} gift");
        }
        finally
        {
            claiming = false;
            if (v != null && state != null) Fill();
        }
    }
}
