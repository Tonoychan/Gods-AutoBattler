using System;
using UnityEngine;

/// <summary>The Lift Govardhan window (event 21), opened from its card or the Town's banner. The gifts come by Mail; there is
/// nothing to claim. Asked again every 20 s while open: the others lift too.</summary>
public class LiftGovardhanScreen
{
    const float RefreshSeconds = 20f;

    readonly LiftGovardhanView v;
    readonly RewardTiles[] tiles;
    readonly RewardTiles helper;
    WorldServer.GovardhanState s;
    bool busy;
    float asked;

    public bool IsOpen => v.gameObject.activeSelf;

    public LiftGovardhanScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.liftGovardhan, canvasRoot, false);
        v.name = "LiftGovardhan";
        UiKit.Stretch((RectTransform)v.transform);
        tiles = Array.ConvertAll(v.tiers, t => new RewardTiles(t.tiles, v.tilePrefab, 90f));
        helper = new RewardTiles(v.helperTiles, v.tilePrefab, 90f);
        v.close.onClick.AddListener(Close);
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Fill(s == null ? "Asking the server..." : "");
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);   // the card and the banner follow
    }

    async void Load()
    {
        if (busy) return;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            var (reply, error) = await WorldServer.GovardhanAsync();
            if (v == null || !IsOpen) return;
            s = reply?.state;
            Fill(error);
        }
        finally { busy = false; }
    }

    void Tick()
    {
        if (s != null) v.timer.text = LiveEvents.Left(new DateTime(WorldMarchMapper.Ticks(s.endsUtc), DateTimeKind.Utc)) + " left";
        if (Time.unscaledTime - asked > RefreshSeconds) Load();
    }

    void Fill(string message)
    {
        v.content.SetActive(s != null);
        v.message.text = s == null ? message : "";
        if (s == null) return;
        v.title.text = s.name;
        var hero = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(EventLook.Of("liftGovardhan").hero) : null;
        v.heroArt.sprite = hero != null ? HeroMenuArt.Portrait(hero) : null;
        v.heroArt.enabled = v.heroArt.sprite != null;
        v.bar.Value = Mathf.Clamp01(s.total / (float)Math.Max(1, s.goal));
        v.barText.text = $"{s.percent}% lifted";
        int next = Array.FindIndex(s.tiers, t => t.points > s.percent);
        for (int i = 0; i < v.tiers.Length; i++)
        {
            var row = v.tiers[i];
            row.root.SetActive(i < s.tiers.Length);
            if (i >= s.tiers.Length) continue;
            var t = s.tiers[i];
            bool done = t.points <= s.percent;
            row.back.color = done ? v.doneBack : i == next ? v.nextBack : v.laterBack;
            row.line.color = done ? v.doneLine : i == next ? v.nextLine : v.laterLine;
            row.percent.text = $"{t.points}%";
            row.state.text = done ? "Sent by Mail" : i == next ? $"{t.points - s.percent}% to go" : "";
            tiles[i].Show(WorldServer.EventRewardWire.Items(t.rewards));
        }
        v.mine.text = $"Your part: {s.mine:N0} points";
        v.toHelper.text = s.mine >= s.helperPoints ? "You got the helper's bonus by Mail" : $"{s.helperPoints - s.mine:N0} more for the helper's bonus";
        helper.Show(WorldServer.EventRewardWire.Items(s.helper));
        Tick();
    }
}
