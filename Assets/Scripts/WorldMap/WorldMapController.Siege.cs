using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>The Barbarian Siege on the map: the camp, a barbarian squad on its way to every member who still stands, and the banner.</summary>
public partial class WorldMapController
{
    const float SiegeWalkSeconds = 25f;
    const int SeenSquads = 30;   // a full alliance would be a hundred squads of five

    Transform siegeCamp;
    TMP_Text siegeLabel;
    Vector2Int siegeAt;
    (Func<Vector2> at, float radius, Action open, MapSite site) siegeTap;
    int siegeWave = -1;
    bool siegeButtons;
    bool siegeFallen;
    readonly List<(string key, March march)> siegeMarches = new List<(string, March)>();

    void TickSiege()
    {
        var w = Siege.Now;
        if (hud.Siege != null)
        {
            hud.Siege.gameObject.SetActive(w != null);
            if (w != null) hud.Siege.Show(w);
            if (!siegeButtons)
            {
                siegeButtons = true;
                hud.Siege.who.onClick.AddListener(OpenSiegeEvent);
                hud.Siege.defence.onClick.AddListener(() => EditLineup(WorldRules.CastleDefence));
            }
        }
        bool camp = Siege.Stands && w.x >= 0;
        if (siegeCamp != null && (!camp || siegeAt != new Vector2Int(w.x, w.y)))
        {
            Destroy(siegeCamp.gameObject);
            siegeCamp = null;
            tappables.Remove(siegeTap);
        }
        if (!camp) { siegeMarches.Clear(); siegeWave = -1; return; }
        if (siegeCamp == null)
        {
            siegeAt = new Vector2Int(w.x, w.y);
            siegeCamp = Place("BarbarianCamp", Resources.Load<Sprite>("Map/BarbarianCamp"), w.x, w.y, 3.4f, "", Hostile);
            siegeLabel = siegeCamp.GetComponentInChildren<TMP_Text>();
            tappables.Add(siegeTap = (() => siegeAt, 1.8f, OpenSiege, null));
        }
        int next = Mathf.Min(w.waves, w.wave + 1);
        siegeLabel.text = "Barbarian camp" + (w.nextPower > 0 ? $"\n<size=80%>Wave {next}: power {w.nextPower:N0}</size>" : "");
        if (w.wave == siegeWave) return;

        // a wave has hit: say how it went, and send the next squads out
        if (siegeWave >= 0 && w.inIt && !siegeFallen && w.wave > 0) hud.Toast(w.fallen ? $"Your castle fell at wave {w.held + 1}" : $"You held wave {w.held}! {w.hp}% health left");
        siegeWave = w.wave;
        siegeFallen = w.fallen;
        siegeMarches.Clear();
        if (w.wave >= w.waves) return;
        long arrive = DateTime.UtcNow.Ticks + (Siege.Utc(w.nextUtc) - LiveEvents.Now).Ticks;   // squads walk by the device's clock
        foreach (var m in w.members.Where(m => !m.fallen && m.x >= 0).OrderByDescending(m => m.me).Take(SeenSquads))
            siegeMarches.Add(($"b{w.wave} {m.x} {m.y}", new March
            {
                fromX = w.x, fromY = w.y, toX = m.x, toY = m.y, target = "siege", start = arrive - TimeSpan.FromSeconds(SiegeWalkSeconds).Ticks, arrive = arrive, back = arrive,
                heroes = (w.nextHeroes ?? new string[0]).ToList(), owner = "Barbarians",
            }));
    }

    /// <summary>With every other march, each frame.</summary>
    void DrawSiege(long now)
    {
        foreach (var (key, m) in siegeMarches)
        {
            if (now < m.start) continue;
            live.Add(key);
            DrawMarch(key, m, "Barbarians", Hostile, now);
        }
    }

    void OpenSiege()
    {
        var w = Siege.Now;
        if (w == null) return;
        Select(w.x, w.y, 3.2f);
        hud.ShowCard(Resources.Load<Sprite>("Map/BarbarianCamp"), "Barbarian camp", $"X {w.x} · Y {w.y}", "A wave a minute hits every member of your alliance. Your Castle Defence fights by itself, and nothing is lost.", "Who still stands", OpenSiegeEvent);
    }

    static void OpenSiegeEvent() => TownController.OpenEvent(BarbarianSiegeScreen.Type);
}
