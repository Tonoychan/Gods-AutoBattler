using System;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>The Dragon Feast on the map: the dragon, its card, the banner that leads to it, and the page after an attack.</summary>
public partial class WorldMapController
{
    const float DragonScale = 3.4f;

    bool dragonButton;
    DragonResultView dragonPage;

    /// <summary>Puts the dragon up; SyncCamps takes it away.</summary>
    void SyncDragon()
    {
        var s = DragonFeast.Site;
        if (s == null) return;
        if (!camps.TryGetValue(s.id, out var c))
        {
            var root = AddCreature(s, "Dragon_", "", DragonScale);
            camps[s.id] = c = (root, root.GetComponentInChildren<TMP_Text>(), 5f);
            tappables.Add((() => new Vector2(s.x, s.y), 2.6f, OpenDragon, s));
        }
        c.label.text = $"{s.name}\n<size=80%>Flies away in {Siege.Until(DragonFeast.Now.endsUtc)}</size>";
    }

    void TickDragon()
    {
        var w = DragonFeast.Now;
        if (hud.Dragon != null)
        {
            hud.Dragon.gameObject.SetActive(w != null);
            if (w != null) hud.Dragon.Show(w);
            if (!dragonButton)
            {
                dragonButton = true;
                hud.Dragon.go.onClick.AddListener(() => { if (DragonFeast.Site != null) { LookAtDragon(); OpenDragon(); } });
            }
        }
        var hit = DragonFeast.LastHit;
        if (hit == null) return;
        // the squad fights it for a moment first
        var march = World.Service.State.marches.FirstOrDefault(m => m.marchId == hit.marchId);
        if (march != null && DateTime.UtcNow.Ticks < march.arrive + TimeSpan.FromSeconds(FightSec).Ticks) return;
        DragonFeast.LastHit = null;
        ShowDragonHit(hit);
    }

    void LookAtDragon() => mapCamera.LookAt(World.TileToWorld(DragonFeast.Site.x, DragonFeast.Site.y) + new Vector3(0f, 1.5f, 0f));

    void OpenDragon()
    {
        var s = DragonFeast.Site;
        var w = DragonFeast.Now;
        if (s == null || w == null) return;
        Select(s.x, s.y, 4.4f);
        openSite = s;
        var def = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(w.hero) : null;
        string place = $"X {s.x} · Y {s.y}", shareText = $"{w.name} · {place}";
        hud.ShowSiteCard(new SiteCardView.Data
        {
            picture = def != null ? def.PreviewSprite : null, name = w.name, coords = place, kind = "Dragon Feast", kindColor = new Color(0.48f, 0.18f, 0.12f), level = $"Lv {w.level}",
            rewardsLabel = $"{w.left} OF {w.attacks} ATTACKS LEFT  ·  YOUR BEST: {(w.best > 0 ? w.best.ToString("N0") : "NONE YET")}\nIT CAN'T BE BEATEN: HIT AS HARD AS YOU CAN IN {w.rounds} ROUNDS",
            shareGlobal = () => { GameChat.SendWorld(shareText); hud.Toast("Shared in Global chat"); },
            shareAlliance = () => { Alliance.Service.SendChat(shareText); hud.Toast("Shared in Alliance chat"); },
            actionLabel = "Attack", action = AttackDragon,
        });
    }

    void AttackDragon()
    {
        if (DragonFeast.Now == null) return;
        if (DragonFeast.Now.left > 0) OpenSquads(DragonFeast.Id, DragonFeast.Now.name); else hud.Toast("You have no attacks left");
    }

    async void ShowDragonHit(WorldServer.WorldPveFightWire f)
    {
        if (dragonPage == null)
        {
            dragonPage = Instantiate(UiScreens.Instance.dragonResult, hud.transform.parent, false);
            UiKit.Stretch((RectTransform)dragonPage.transform);
            dragonPage.done.onClick.AddListener(() => dragonPage.gameObject.SetActive(false));
            dragonPage.again.onClick.AddListener(() => { dragonPage.gameObject.SetActive(false); AttackDragon(); });
        }
        dragonPage.transform.SetAsLastSibling();
        dragonPage.Show(f.dragon);
        dragonPage.watch.onClick.RemoveAllListeners();
        dragonPage.watch.onClick.AddListener(async () => { var why = await Replays.Watch(f.replayId); if (why != null && this != null) hud.Toast(why); });
        // who did how much: the kept fight once more, unseen
        var record = await Replays.Load(f.replayId);
        if (this == null || dragonPage == null || !dragonPage.gameObject.activeSelf || record == null) return;
        dragonPage.ShowTeam(record.left.Select(u => u.hero).ToList(), QuickBattle.Run(record).leftDamage);
    }
}
