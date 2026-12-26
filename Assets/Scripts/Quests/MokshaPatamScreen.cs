using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Moksha Patam event's screen (event 33), opened from its card on the Live tab. The server rolls, moves and pays; the screen
/// shows it: the dice tumble, the piece hops square by square, then a virtue or a vice carries it on.</summary>
public class MokshaPatamScreen
{
    const float RefreshSeconds = 30f, TumbleSeconds = 0.55f, HopSeconds = 0.17f, SlideSeconds = 0.55f, PauseSeconds = 0.35f;

    readonly MokshaPatamView v;
    readonly RewardTiles[] lapTiles;
    WorldServer.MokshaState s;
    bool busy, rolling, stop;
    float asked;

    public Action OpenShop;
    /// <summary>Opens the quests (dice come from the daily ones).</summary>
    public Action OpenQuests;
    public bool IsOpen => v.gameObject.activeSelf;

    public MokshaPatamScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.mokshaPatam, canvasRoot, false);
        v.name = "MokshaPatam";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        v.tokens.onClick.AddListener(() => OpenShop?.Invoke());
        lapTiles = v.laps.Select(l => new RewardTiles(l.tiles, v.tilePrefab, 76f)).ToArray();
        for (int i = 0; i < v.squares.Length; i++) { int n = i; v.squares[i].tap.onClick.AddListener(() => Tell(n)); }
        v.hold.tapped = () => { if (rolling) stop = true; else Roll(false); };
        v.hold.held = () => { if (!rolling) Roll(true); };
        v.quests.button.onClick.AddListener(() => { if (!rolling) OpenQuests?.Invoke(); });
        v.eventChests.button.onClick.AddListener(() => v.callout.Say("Open a chest of any event: each gives dice.", (RectTransform)v.eventChests.button.transform));
        v.withTokens.button.onClick.AddListener(() => Buy("tokens", v.withTokens));
        v.withGems.button.onClick.AddListener(() => Buy("gems", v.withGems));
        // the two buys looked like the info rows above them (user: "they didn't feel like buy"): the Roll button's gold
        foreach (var row in new[] { v.withTokens, v.withGems }) AsBuyButton(row);
        v.tick = Tick;
        v.ShowFace(6);
        v.gameObject.SetActive(false);
    }

    void AsBuyButton(MokshaPatamView.DiceRow row)
    {
        if (row.button.targetGraphic is Image img && v.roll.targetGraphic is Image gold)
        {
            img.sprite = gold.sprite;
            img.type = gold.type;
            img.pixelsPerUnitMultiplier = gold.pixelsPerUnitMultiplier;
            img.color = Color.white;
        }
        row.text.text = "Buy 1 die";
        row.text.fontStyle |= FontStyles.Bold;
    }

    MapMarkerView marker;   // the player's piece: the campaign's marker, standing on its square (user)

    public void Open()
    {
        // the piece is the campaign's marker (their hero, idling, "Me" overhead) in place of the avatar disc and its YOU (user)
        if (marker == null && UiScreens.Instance.mapMarker != null)
        {
            foreach (Transform child in v.piece) child.gameObject.SetActive(false);
            marker = UnityEngine.Object.Instantiate(UiScreens.Instance.mapMarker, v.piece, false);
            marker.name = "Marker";
            marker.height = v.piece.rect.height * 1.1f;
            var rt = (RectTransform)marker.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -v.piece.rect.height * 0.55f);   // its feet low in the square, so it and its bubble cover less of the board
            foreach (var g in marker.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;   // the square under it stays tappable
        }
        if (marker != null)
        {
            var hero = PlayerAvatar.Current();
            if (hero == null && PlayerLineup.Load().entries.FirstOrDefault() is { } first && GameCatalog.Instance != null) hero = GameCatalog.Instance.Hero(first.hero);
            marker.Show(hero);
        }

        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        v.gain.text = "";
        v.head.text = "Roll the dice!";
        if (s != null) Fill(true); else v.transform.Wait(v.timer);
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.StopAllCoroutines();   // a roll on its way is done on the server; the next look shows where it ended
        if (rolling) LiveEvents.TakeRewards();
        rolling = false;
        v.callout.Hide();
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);
    }

    async void Load()
    {
        if (busy || rolling) return;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            var (reply, error) = await WorldServer.MokshaPatamAsync();
            if (v == null || !IsOpen || rolling) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.timer.transform); return; }
            s = reply.state;
            Fill(true);
        }
        finally { busy = false; }
    }

    async void Buy(string with, MokshaPatamView.DiceRow row)
    {
        if (busy || rolling || s == null) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.BuyDiceAsync(with);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)row.button.transform); return; }
            s = reply.state;
            Fill(true);
            v.callout.Say("+1 to roll", (RectTransform)v.roll.transform);
            _ = SaveSync.SyncWalletAsync();
            LiveEvents.Refresh(true);   // the tokens on the pill
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- rolling

    void Roll(bool untilChest)
    {
        if (busy || rolling || s == null) return;
        if (s.dice <= 0) { v.callout.Say("No dice left. Get more on the right.", (RectTransform)v.roll.transform); return; }
        v.StartCoroutine(Rolling(untilChest));
    }

    IEnumerator Rolling(bool untilChest)
    {
        rolling = true;
        stop = false;
        v.callout.Hide();
        var big = new List<RewardItem>();   // chests: shown in a popup once the piece rests
        bool chest = false, more;
        do
        {
            v.rollLabel.text = untilChest ? "Stop" : "Rolling...";
            v.gain.text = "";
            v.head.text = "Rolling...";
            Task<(WorldServer.MokshaReply reply, string error)> ask = WorldServer.RollMokshaAsync();
            float t = 0f, face = 0f;
            while (t < TumbleSeconds || !ask.IsCompleted)
            {
                t += Time.unscaledDeltaTime;
                if (t >= face) { v.ShowFace(UnityEngine.Random.Range(1, 7)); face = t + 0.07f; }
                v.die.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 28f) * 16f);
                v.die.localScale = Vector3.one * (1f + 0.08f * Mathf.Abs(Mathf.Sin(t * 14f)));
                yield return null;
            }
            v.die.localRotation = Quaternion.identity;
            v.die.localScale = Vector3.one;
            var (reply, error) = ask.Result;
            if (reply?.state == null || reply.roll == null || reply.roll.die == 0)
            {
                v.callout.Say(error ?? "The server didn't answer. Try again in a moment.", (RectTransform)v.roll.transform);
                break;
            }
            var r = reply.roll;
            v.ShowFace(r.die);
            v.head.text = $"You rolled {r.die}";
            int count = v.squares.Length;
            for (int i = 1; i <= r.die; i++) yield return Hop((r.from + i - 1) % count, (r.from + i) % count);
            if (r.to != r.land)
            {
                var q = s.squares[r.land];
                v.gain.text = $"{q.name}: {Mathf.Abs(q.move)} {(q.move > 0 ? "forward" : "back")}";
                Light(r.land);
                yield return new WaitForSecondsRealtime(PauseSeconds);
                yield return Slide(r.land, r.to);
            }
            s = reply.state;
            var got = WorldServer.EventRewardWire.Items(r.rewards);
            var lap = WorldServer.EventRewardWire.Items(r.lap);
            big.AddRange(lap.Count > 0 ? lap.Concat(got) : got);   // every square's reward goes in the panel, not only chests (user)
            Fill(true);
            if (got.Count > 0) v.gain.text = "+" + string.Join(", ", got.Select(x => x.ToString()));
            chest = r.chest;
            more = untilChest && !chest && !stop && s.dice > 0;
            if (more) yield return new WaitForSecondsRealtime(PauseSeconds);
        } while (more);
        rolling = false;
        if (s != null) FillDice();
        if (big.Count > 0) RewardsPopup.Show(v.transform, RewardItem.Merge(big), chest ? "Chest opened" : "Moksha Patam");
        LiveEvents.TakeRewards();
        LiveEvents.Refresh(true);
    }

    Vector2 At(int square) => v.squares[square].root.anchoredPosition;

    IEnumerator Hop(int from, int to)
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / HopSeconds)
        {
            v.piece.anchoredPosition = Vector2.Lerp(At(from), At(to), t) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * 46f);
            yield return null;
        }
        v.piece.anchoredPosition = At(to);
    }

    IEnumerator Slide(int from, int to)
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / SlideSeconds)
        {
            v.piece.anchoredPosition = Vector2.Lerp(At(from), At(to), Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        v.piece.anchoredPosition = At(to);
    }

    // ---------------------------------------------------------------- drawing

    void Tick()
    {
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (s == null) return;
        var end = new DateTime(WorldMarchMapper.Ticks(s.endsUtc), DateTimeKind.Utc);
        v.timer.text = LiveEvents.Left(end) + " left";
        if (Time.unscaledTime - asked > (end <= LiveEvents.Now ? 2f : RefreshSeconds)) Load();
    }

    static bool Pays(WorldServer.MokshaSquareWire q) => !string.IsNullOrEmpty(q.reward?.kind);

    void Tell(int i)
    {
        if (s == null || rolling) return;
        var q = s.squares[i];
        string text = i == 0 ? "Start: pass it and the lap chest is yours." : q.move > 0 ? $"{q.name}: go {q.move} forward and get what is there."
            : q.move < 0 ? $"{q.name}: go {-q.move} back. A small gift: {string.Join(", ", WorldServer.EventRewardWire.Items(s.viceGift).Select(x => x.ToString()))}." : q.reward.Item().Label;
        v.callout.Say(text, v.squares[i].root, Pays(q) ? new List<RewardItem> { q.reward.Item() } : null);
    }

    /// <summary>The square under the piece.</summary>
    void Light(int here)
    {
        for (int i = 0; i < v.squares.Length; i++)
        {
            var q = s.squares[i];
            v.squares[i].back.color = i == here ? v.hereColor : q.move > 0 ? v.virtueColor : q.move < 0 ? v.viceColor : i == 0 || q.reward.kind == "chest" ? v.specialColor : v.plainColor;
        }
    }

    void Fill(bool place)
    {
        v.transform.Ready();
        v.title.text = s.name;
        for (int i = 0; i < v.squares.Length; i++) FillSquare(v.squares[i], s.squares[i], i);
        Light(s.place);
        if (place) v.piece.anchoredPosition = At(s.place);
        var hero = PlayerAvatar.Current();
        v.avatar.Show(hero, true, PlayerProfile.Name.Length > 0 ? PlayerProfile.Name.Substring(0, 1).ToUpper() : "?");
        FillDice();

        v.quests.amount.text = $"{s.questDice} / {s.questDicePerDay}";
        v.eventChests.amount.text = $"+{s.dicePerChest} each";
        v.withTokens.amount.text = s.tokenPrice.ToString("N0");
        v.withGems.button.gameObject.SetActive(s.gemPrice > 0);
        v.withGems.amount.text = RewardItem.Short(s.gemPrice);
        v.leftovers.text = $"Each one left at the end becomes {s.tokensPerDie} event tokens.";
        for (int i = 0; i < v.laps.Length; i++)
        {
            var l = i < s.lapChests.Length ? s.lapChests[i] : null;
            v.laps[i].root.SetActive(l != null);
            if (l == null) continue;
            v.laps[i].label.text = $"Lap {l.lap}{(l.last ? "+" : "")}";
            v.laps[i].back.color = l.now ? v.lapNow : v.lapLater;
            lapTiles[i].Show(WorldServer.EventRewardWire.Items(l.rewards));
        }
        Tick();
    }

    void FillDice()
    {
        if (!rolling) v.rollLabel.text = s.dice > 0 ? $"Roll  ({s.dice} {(s.dice == 1 ? "die" : "dice")})" : "No dice";
        if (v.head.text.Length == 0 || v.head.text == "Rolling..." && !rolling) v.head.text = "Roll the dice!";
        int left = v.squares.Length - s.place;
        v.sub.text = $"Lap {s.lap}, {left} square{(left == 1 ? "" : "s")} to the lap chest";
    }

    void FillSquare(MokshaPatamView.Square c, WorldServer.MokshaSquareWire q, int i)
    {
        bool pays = Pays(q), chest = pays && q.reward.kind == "chest";
        c.band.gameObject.SetActive(pays && !chest);
        c.icon.gameObject.SetActive(pays);
        c.arrow.gameObject.SetActive(q.move != 0);
        c.title.gameObject.SetActive(!pays);
        if (q.move != 0)
        {
            c.title.text = q.name;
            c.amount.text = $"{Mathf.Abs(q.move)} {(q.move > 0 ? "forward" : "back")}";
            c.amount.color = c.arrow.color = q.move > 0 ? v.virtueInk : v.viceInk;
            c.arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, q.move > 0 ? 0f : 180f);
            return;
        }
        c.amount.color = ParchmentInk;
        if (!pays) { c.title.text = "START"; c.amount.text = "lap chest"; return; }
        var item = q.reward.Item();
        c.amount.text = chest ? item.Label : q.reward.amount >= 1000 ? $"{q.reward.amount / 1000f:0.#}K" : item.Quantity;
        c.icon.sprite = q.reward.kind switch
        {
            "chest" => v.chests[q.reward.id switch { "divine" => 3, "epic" => 2, "rare" => 1, _ => 0 }], "gems" => v.gems, "tokens" => UiTheme.Instance.eventTokenIcon, "heroShards" => v.heroShard, "skillShards" => v.skillShard,
            "food" => UiTheme.Instance.foodIcon, "wood" => UiTheme.Instance.woodIcon, "stone" => UiTheme.Instance.stoneIcon, _ => v.coins,
        };
        c.band.color = q.reward.kind switch { "coins" => v.coinBand, "gems" => v.gemBand, "tokens" => v.tokenBand, "heroShards" or "skillShards" => v.shardBand, _ => v.resourceBand };
    }

    static readonly Color ParchmentInk = new Color(0.23f, 0.165f, 0.118f);
}
