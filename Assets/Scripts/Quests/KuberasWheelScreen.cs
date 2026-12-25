using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Kubera's Wheel (event 31), opened from its card on the Live tab. The server picks and pays; the screen turns the wheel to what it picked.</summary>
public class KuberasWheelScreen
{
    public const string Type = "kuberasWheel";
    const float RefreshSeconds = 30f, SpinSeconds = 3.2f, ManySeconds = 1.1f, SliceAngle = 45f;
    const int Many = 5;

    readonly KuberasWheelView v;
    readonly RewardTiles[] tiles;
    WorldServer.WheelState s;
    bool busy, turning, hurry;
    float asked;

    public Action OpenShop;
    public bool IsOpen => v.gameObject.activeSelf;

    public KuberasWheelScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.kuberasWheel, canvasRoot, false);
        v.name = "KuberasWheel";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Back);
        v.tokens.onClick.AddListener(() => { if (!turning) OpenShop?.Invoke(); });
        v.spin.onClick.AddListener(() => Spin(1));
        v.spinMany.onClick.AddListener(() => Spin(Many));
        v.chances.onClick.AddListener(() => { if (s != null) v.odds.SetActive(true); });
        v.oddsClose.onClick.AddListener(() => v.odds.SetActive(false));
        tiles = v.chests.Select(c => new RewardTiles(c.tiles, v.tilePrefab, 84f)).ToArray();
        for (int i = 0; i < v.chests.Length; i++) { int n = i; v.chests[i].claim.onClick.AddListener(() => Claim(n)); }
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        v.odds.SetActive(false);
        v.gain.text = "";
        if (s != null) Fill(); else v.transform.Wait(v.timer);
        Load();
    }

    /// <summary>The chances first, then the screen.</summary>
    public void Back()
    {
        if (v.odds.activeSelf) v.odds.SetActive(false); else Close();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.StopAllCoroutines();   // the server has paid already
        if (turning) LiveEvents.TakeRewards();
        turning = false;
        v.callout.Hide();
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);
    }

    // ---------------------------------------------------------------- the server

    async void Load()
    {
        if (busy || turning) return;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            var (reply, error) = await WorldServer.WheelAsync();
            if (v == null || !IsOpen || turning) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.timer.transform); return; }
            s = reply.state;
            Fill();
        }
        finally { busy = false; }
    }

    async void Spin(int count)
    {
        if (turning) { hurry = true; return; }   // a tap while it turns: the rest at once
        if (busy || s == null) return;
        var at = (RectTransform)(count == 1 ? v.spin : v.spinMany).transform;
        if ((count > 1 || !s.free) && s.paidLeft < count) { v.callout.Say(s.paidLeft == 0 ? "No more spins today" : $"Only {s.paidLeft} more today", at); return; }
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.SpinWheelAsync(count);
            if (v == null) return;
            if (reply?.state == null || reply.spins == null || reply.spins.Length == 0) { v.callout.Say(error ?? "The server didn't answer. Try again in a moment.", at); return; }
            if (!IsOpen) { s = reply.state; LiveEvents.TakeRewards(); return; }
            v.StartCoroutine(Turning(reply));
        }
        finally { busy = false; }
    }

    async void Claim(int i)
    {
        if (busy || turning || s == null) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.ClaimWheelAsync(s.chests[i].points);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.chests[i].claim.transform); return; }
            s = reply.state;
            Fill();
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), $"{s.chests[i].points} spins");
            LiveEvents.TakeRewards();
            LiveEvents.Refresh(true);
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- turning

    IEnumerator Turning(WorldServer.WheelReply reply)
    {
        turning = true;
        hurry = false;
        v.callout.Hide();
        v.odds.SetActive(false);
        v.spinLabel.text = "Hurry up";
        v.spinToken.SetActive(false);
        bool many = reply.spins.Length > 1, jackpot = false, chest = false;
        var all = new List<RewardItem>();
        foreach (var one in reply.spins)
        {
            v.gain.text = "";
            float from = v.wheel.localEulerAngles.z, land = one.slice * SliceAngle + UnityEngine.Random.Range(-16f, 16f);   // the slice's middle at the top is its own angle
            float to = land - 360f * (many ? 2 : 5);   // clockwise
            while (to > from - 360f) to -= 360f;
            for (float t = 0f; t < 1f && !hurry; t += Time.unscaledDeltaTime / (many ? ManySeconds : SpinSeconds))
            {
                v.wheel.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(from, to, 1f - Mathf.Pow(1f - t, 3f)));
                yield return null;
            }
            v.wheel.localRotation = Quaternion.Euler(0f, 0f, land);
            var got = WorldServer.EventRewardWire.Items(one.rewards);
            all.AddRange(got);
            var prize = s.prizes[one.slice];
            jackpot |= one.slice == s.prizes.Length - 1;
            chest |= prize.rewards.Any(r => r.kind == "chest");
            v.gain.text = "+" + string.Join(", ", got.Select(x => x.ToString()));
            if (Mixed(one.slice) && one.rewards.Length > 0)
            {
                (heldSlice, heldIcon, heldUntil) = (one.slice, IconOf(one.rewards[0]), Time.unscaledTime + 4f);
                v.slices[one.slice].icon.sprite = heldIcon;
            }
            if (many && !hurry) yield return new WaitForSecondsRealtime(0.35f);
        }
        turning = false;
        s = reply.state;
        Fill();
        // every spin's rewards in the rewards panel (user), not only a line of text under the wheel
        if (all.Count > 0) RewardsPopup.Show(v.transform, RewardItem.Merge(all), jackpot ? s.prizes[s.prizes.Length - 1].name + "!" : many ? $"{reply.spins.Length} spins" : chest ? "Chest opened" : "Kubera's Wheel");
        LiveEvents.TakeRewards();
        LiveEvents.Refresh(true);
    }

    // ---------------------------------------------------------------- drawing

    static DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);

    void Tick()
    {
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (s == null) return;
        v.timer.text = "Ends in " + LiveEvents.Left(Utc(s.endsUtc));
        bool due = Utc(s.dayEndsUtc) <= LiveEvents.Now || Utc(s.endsUtc) <= LiveEvents.Now;
        if (Time.unscaledTime - asked > (due ? 2f : RefreshSeconds)) Load();
    }

    void Fill()
    {
        v.transform.Ready();
        v.title.text = s.name;
        for (int i = 0; i < v.slices.Length; i++)
        {
            var p = s.prizes[i];
            bool jackpot = i == s.prizes.Length - 1;
            var icon = Icon(p, jackpot);
            v.slices[i].icon.sprite = v.oddsRows[i].icon.sprite = icon;
            if (Mixed(i) && i == heldSlice && Time.unscaledTime < heldUntil) v.slices[i].icon.sprite = heldIcon;
            v.slices[i].amount.text = jackpot ? "Jackpot" : p.rewards[0].kind == "chest" ? "" : p.rewards[0].Item().Quantity;
            v.oddsRows[i].label.text = p.name;
            v.oddsRows[i].note.text = jackpot ? string.Join(" and ", p.rewards.Select(r => r.kind == "chest" ? $"a {r.id} chest" : r.Item().ToString())) : p.oneOf ? "One of them, picked by luck" : "";
            v.oddsRows[i].chance.text = $"{p.chance:0.##}%";
        }
        if (!cycling && v.gameObject.activeInHierarchy) v.StartCoroutine(Cycle());
        v.rules.text = $"•<indent=1.1em>One free spin every day.</indent>\n•<indent=1.1em>Up to {s.paidPerDay} more a day for tokens.</indent>\n•<indent=1.1em>Every spin counts for the chests.</indent>";
        bool canPay = s.paidLeft > 0;
        v.spinLabel.text = s.free ? "Free spin" : canPay ? $"Spin  {s.tokenPrice}" : "Tomorrow";
        v.spinToken.SetActive(!s.free && canPay);
        v.spinManyLabel.text = $"Spin x{Many}  {s.tokenPrice * Many}";
        v.spinMany.interactable = s.paidLeft >= Many;

        v.spins.text = s.spins == 1 ? "1 spin" : $"{s.spins:N0} spins";
        var next = s.chests.FirstOrDefault(c => c.points > s.spins);
        v.toNext.text = next == null ? "Every chest is reached!" : $"{next.points - s.spins} more to the next chest";
        v.bar.Value = Mathf.Clamp01(s.spins / (float)s.chests[s.chests.Length - 1].points);
        for (int i = 0; i < v.chests.Length; i++)
        {
            var c = i < s.chests.Length ? s.chests[i] : null;
            var row = v.chests[i];
            row.root.SetActive(c != null);
            if (c == null) continue;
            bool there = s.spins >= c.points;
            row.back.color = there ? v.reached : v.notReached;
            row.label.text = $"{c.points} spins";
            row.state.text = c.claimed ? "Claimed" : "";
            row.claim.gameObject.SetActive(there && !c.claimed);
            tiles[i].Show(WorldServer.EventRewardWire.Items(c.rewards));
        }
        Tick();
    }

    Sprite Icon(WorldServer.WheelPrizeWire p, bool jackpot) => jackpot ? v.pot : IconOf(p.rewards[0]);

    // a "one of these" slice (Food, Wood or Stone) shows each of them in turn: one picture read as that prize only (user);
    // after a spin it holds the one that was won for a while
    bool cycling;
    int heldSlice = -1;
    float heldUntil;
    Sprite heldIcon;

    bool Mixed(int i) => s != null && i < s.prizes.Length - 1 && s.prizes[i].oneOf && s.prizes[i].rewards.Length > 1;

    System.Collections.IEnumerator Cycle()
    {
        cycling = true;
        for (int k = 0; v != null && v.gameObject.activeInHierarchy && s != null; k++)
        {
            for (int i = 0; i < v.slices.Length && i < s.prizes.Length; i++)
                if (Mixed(i)) v.slices[i].icon.sprite = i == heldSlice && Time.unscaledTime < heldUntil ? heldIcon : IconOf(s.prizes[i].rewards[k % s.prizes[i].rewards.Length]);
            yield return new WaitForSecondsRealtime(0.9f);
        }
        cycling = false;
    }

    Sprite IconOf(WorldServer.EventRewardWire r)
    {
        return r.kind switch
        {
            "chest" => v.chestArt[r.id switch { "divine" => 3, "epic" => 2, "rare" => 1, _ => 0 }], "gems" => v.gems, "tokens" => UiTheme.Instance.eventTokenIcon, "heroShards" => v.heroShard, "skillShards" => v.skillShard,
            "food" => UiTheme.Instance.foodIcon, "wood" => UiTheme.Instance.woodIcon, "stone" => UiTheme.Instance.stoneIcon, _ => v.coins,
        };
    }
}
