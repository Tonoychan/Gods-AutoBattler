using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>The Dragon Feast event's screen (event 39), opened from its card on the Live tab. The attacks themselves start on the World Map.</summary>
public class DragonFeastScreen
{
    public const string Type = "dragonFeast";
    const float RefreshSeconds = 15f;
    const int SeenRows = 7;

    readonly DragonFeastView v;
    readonly List<BoardRowView> rows = new List<BoardRowView>();
    readonly RewardTiles[] tiles;
    WorldServer.DragonState s;
    bool busy;
    float asked;

    public Action OpenShop;
    public bool IsOpen => v.gameObject.activeSelf;

    public DragonFeastScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.dragonFeast, canvasRoot, false);
        v.name = "DragonFeast";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        v.tokens.onClick.AddListener(() => OpenShop?.Invoke());
        v.rowTemplate.gameObject.SetActive(false);
        v.rankRewards.onClick.AddListener(() => { if (s != null) EventRanks.Show(v.transform.parent, "Kingdom prizes", s.ranks, s.board.rank, "For your best attack."); });
        v.go.onClick.AddListener(Go);
        tiles = v.chests.Select(c => new RewardTiles(c.tiles, v.tilePrefab, 66f)).ToArray();
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        if (s != null) Fill(); else v.transform.Wait(v.timer);
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);
    }

    void Go()
    {
        if (!TownFeatures.IsUnlocked(TownFeatures.WorldMap)) { v.callout.Say($"The World Map opens at Town Hall {TownFeatures.RequiredTownHall(TownFeatures.WorldMap)}", (RectTransform)v.go.transform); return; }
        DragonFeast.Apply(s.map);   // the map may not have asked for news since it landed
        World.FocusTarget = DragonFeast.Id;
        SceneTransition.Load(GameScenes.WorldMap);
    }

    async void Load()
    {
        if (busy) return;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            var (reply, error) = await WorldServer.DragonFeastAsync();
            if (v == null || !IsOpen) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.timer.transform); return; }
            s = reply.state;
            Fill();
        }
        finally { busy = false; }
    }

    void Tick()
    {
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (s == null) return;
        FillClock();
        bool turn = Siege.Utc(s.on ? s.endsUtc : s.startsUtc) <= LiveEvents.Now;   // it lands or flies away now
        if (Time.unscaledTime - asked > (turn ? 2f : RefreshSeconds)) Load();
    }

    void FillClock() => v.timer.text = s.on ? $"Flies away in {Siege.Until(s.endsUtc)}" : $"Comes in {LiveEvents.Left(Siege.Utc(s.startsUtc))}";

    void Fill()
    {
        v.transform.Ready();
        v.title.text = s.name;
        var def = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(s.hero) : null;
        v.dragon.sprite = HeroMenuArt.Portrait(def);
        v.dragon.enabled = v.dragon.sprite != null;
        v.dragonName.text = s.dragonName;
        var unique = def != null ? def.skills.unique : null;
        v.skill.text = (unique != null ? $"{unique.DisplayName}: {unique.description} " : "") + "It can't be beaten, and your heroes never need rest after it.";
        v.go.gameObject.SetActive(s.on);

        v.left.text = !s.on ? $"{s.attacks} attacks" : s.left == 0 ? "None left" : $"{s.left} left";
        var made = s.made ?? new WorldServer.DragonAttack[0];
        for (int i = 0; i < v.attacks.Length; i++)
        {
            var a = v.attacks[i];
            a.root.SetActive(i < s.attacks);
            bool has = i < made.Length;
            a.empty.SetActive(!has);
            a.face.gameObject.SetActive(has && made[i].damage >= 0);
            a.back.color = has && made[i].best ? v.attackBest : v.attackOff;
            a.damage.text = !has ? "" : made[i].damage < 0 ? "On its way" : made[i].damage.ToString("N0");
            a.best.text = has && made[i].best ? "Best" : "";
            if (has && made[i].damage >= 0) a.face.Show(GameCatalog.Instance != null ? GameCatalog.Instance.Hero(made[i].hero) : null);
        }
        for (int i = 0; i < v.chests.Length; i++)
        {
            var c = v.chests[i];
            c.root.SetActive(i < s.tiers.Length);
            if (i >= s.tiers.Length) continue;
            bool reached = s.best >= s.tiers[i].points;
            c.need.text = s.tiers[i].points <= 1 ? "Any attack" : s.tiers[i].points.ToString("N0");
            c.back.color = reached ? v.chestReached : v.chestOff;
            c.state.text = reached ? "Reached" : "";
            tiles[i].Show(WorldServer.EventRewardWire.Items(s.tiers[i].rewards));
        }
        var list = s.board.rows ?? new WorldServer.BoardRowWire[0];
        while (rows.Count < list.Length) rows.Add(UnityEngine.Object.Instantiate(v.rowTemplate, v.rows, false));
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].gameObject.SetActive(i < list.Length);
            if (i < list.Length) rows[i].Show(list[i].rank, list[i].name, list[i].score, list[i].me);
        }
        v.emptyBoard.gameObject.SetActive(list.Length == 0);
        v.mine.gameObject.SetActive(s.board.rank == 0 || s.board.rank > SeenRows);
        v.mine.Show(s.board.rank, "You", s.board.score, true, s.board.rank > 0 ? null : "–");
        FillClock();
    }
}
