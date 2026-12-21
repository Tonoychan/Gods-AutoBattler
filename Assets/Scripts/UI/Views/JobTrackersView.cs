using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The tracker column on the Town HUD and the World Map HUD: Builders (always), Research (once the Academy stands) and
/// Marches (once the World Map opens), each a pill with one timer row per job. Tapping a row goes there.
/// Built by HyperCasualKit.Trackers; the HUDs call <see cref="Bind"/> and <see cref="Refresh"/>.
/// </summary>
public class JobTrackersView : MonoBehaviour
{
    public struct Actions
    {
        /// <summary>The builders' "+" (buy a builder); null hides it.</summary>
        public Action builders, research, helpAsked;
        public Action<string> building;
        /// <summary>A march row was tapped (squad index).</summary>
        public Action<int> march;
        /// <summary>A building's picture for its row, or null.</summary>
        public Func<string, Sprite> buildingSprite;
    }

    [SerializeField] GameObject jobs;
    [SerializeField] TMP_Text jobsCount;
    [SerializeField] Button buildersPlus;
    [SerializeField] RectTransform jobsList;
    [SerializeField] GameObject researchJobs;
    [SerializeField] TMP_Text researchCount;
    [SerializeField] RectTransform researchList;
    [SerializeField] GameObject marchJobs;
    [SerializeField] TMP_Text marchCount;
    [SerializeField] RectTransform marchList;
    [SerializeField] TownJobRowView jobTemplate;
    [SerializeField] Sprite researchIcon;

    enum Kind { Build, Research, March }
    readonly List<(TownJobRowView row, Kind kind, string id)> rows = new List<(TownJobRowView, Kind, string)>();
    Actions act;
    string shown;
    float nextTick;

    public void Bind(Actions a)
    {
        act = a;
        if (jobTemplate != null) jobTemplate.gameObject.SetActive(false);
        if (buildersPlus != null)
        {
            buildersPlus.onClick.RemoveAllListeners();
            if (a.builders != null) buildersPlus.onClick.AddListener(() => a.builders());
        }
        Refresh();
    }

    /// <summary>Once a second: rebuild the rows when a job starts or ends, else just move the timers.</summary>
    void Update()
    {
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 1f;
        if (Signature() != shown) Refresh();
        else UpdateTimers();
    }

    static bool MarchesOpen => LiveGameData.AllowWorldMap && TownFeatures.IsUnlocked(TownFeatures.WorldMap);

    /// <summary>The player's marches still out (a finished one waits for the World Map to bring it home: hidden here).</summary>
    static IEnumerable<(int squad, March m)> Marches()
    {
        if (!MarchesOpen) yield break;
        long now = DateTime.UtcNow.Ticks;
        var w = World.Service;
        for (int i = 0; i < WorldRules.MaxSquads; i++)
        {
            var m = w.MarchOf(i);
            if (m != null && now < m.back) yield return (i, m);
        }
    }

    /// <summary>Which jobs run: changes when one starts or ends.</summary>
    static string Signature()
    {
        var b = PlayerBuildings.Current;
        return string.Join(",", Buildings.All.Where(b.IsBuilding)) + "|" + PlayerResearch.Current.busy + "|" + b.builders + "|"
             + string.Join(",", Marches().Select(x => x.squad + ":" + x.m.start));
    }

    public void Refresh()
    {
        if (jobsList == null || jobTemplate == null) return;
        shown = Signature();
        foreach (var (row, _, _) in rows) if (row != null) Destroy(row.gameObject);
        rows.Clear();

        var b = PlayerBuildings.Current;
        foreach (var id in Buildings.All.Where(b.IsBuilding))
        {
            var row = NewRow(act.buildingSprite?.Invoke(id), b.IsRuined(id) ? $"Rebuilding {Buildings.Name(id)}" : $"{Buildings.Name(id)} → {b.Level(id) + 1}", jobsList);
            string building = id;
            row.button.onClick.AddListener(() => act.building?.Invoke(building));
            WireHelp(row, "build", id);
            rows.Add((row, Kind.Build, id));
        }
        var research = PlayerResearch.Current;
        if (research.IsBusy)
        {
            var node = Research.Get(research.busy);
            var row = NewRow(researchIcon, $"{(node != null ? node.name : research.busy)} → {research.Level(research.busy) + 1}", researchList != null ? researchList : jobsList);
            row.button.onClick.AddListener(() => act.research?.Invoke());
            WireHelp(row, "research", research.busy);
            rows.Add((row, Kind.Research, null));
        }
        var cat = GameCatalog.Instance;
        int marching = 0;
        foreach (var (squad, m) in Marches())
        {
            var lead = m.heroes.Count > 0 && cat != null ? cat.Hero(m.heroes[0]) : null;
            var row = NewRow(lead != null ? lead.FaceSprite : null, "", marchList != null ? marchList : jobsList);
            int s = squad;
            row.button.onClick.AddListener(() => act.march?.Invoke(s));
            if (row.help != null) row.help.gameObject.SetActive(false);
            rows.Add((row, Kind.March, squad.ToString()));
            marching++;
        }

        // the builder pill: always shown, busy / owned builders, the builds' timers under it
        if (jobs != null) jobs.SetActive(true);
        if (jobsCount != null) jobsCount.text = $"{b.BusyBuilders}/{Mathf.Max(1, b.builders)}";
        bool plus = act.builders != null && LiveGameData.AllowShop && b.builders < PlayerBuildings.MaxBuilders;
        if (buildersPlus != null) buildersPlus.gameObject.SetActive(plus);
        // the counts end on one line: at the edge, or left of the "+" while it shows
        foreach (var t in new[] { jobsCount, researchCount, marchCount })
            if (t != null) t.rectTransform.offsetMax = new Vector2(plus ? -54f : 0f, t.rectTransform.offsetMax.y);
        bool academy = !b.IsRuined(Buildings.Academy) && TownFeatures.IsUnlocked(TownFeatures.Research);
        if (researchJobs != null) researchJobs.SetActive(academy);
        if (researchCount != null) researchCount.text = $"{(research.IsBusy ? 1 : 0)}/{Buildings.ResearchSlots}";
        if (marchJobs != null) marchJobs.SetActive(MarchesOpen);
        if (marchCount != null && MarchesOpen) marchCount.text = $"{marching}/{World.Service.MarchSlots}";
        UpdateTimers();
    }

    /// <summary>The row's alliance help button: shown while this job can be asked about; asking hides it.</summary>
    void WireHelp(TownJobRowView row, string kind, string target)
    {
        if (row.help == null) return;
        row.help.gameObject.SetActive(Alliance.Service.CanAskForHelp(kind, target));
        row.help.onClick.RemoveAllListeners();
        row.help.onClick.AddListener(() =>
        {
            if (Alliance.Service.AskForHelp(kind, target)) act.helpAsked?.Invoke();
            row.help.gameObject.SetActive(Alliance.Service.CanAskForHelp(kind, target));
        });
    }

    TownJobRowView NewRow(Sprite icon, string title, RectTransform list)
    {
        var row = Instantiate(jobTemplate, list, false);
        row.gameObject.SetActive(true);
        row.icon.sprite = icon;
        row.icon.enabled = icon != null;
        row.title.text = title;
        return row;
    }

    void UpdateTimers()
    {
        long now = DateTime.UtcNow.Ticks;
        foreach (var (row, kind, id) in rows)
        {
            if (row == null) continue;
            if (kind == Kind.March)
            {
                var m = World.Service.MarchOf(int.Parse(id));
                if (m == null) continue;
                var (phase, progress, left) = MarchPhase(m, now);
                row.title.text = $"Squad {int.Parse(id) + 1} · {phase}";
                row.bar.Value = progress;
                row.time.text = Clock(left);
                continue;
            }
            bool building = kind == Kind.Build;
            double secs = building ? PlayerBuildings.Current.BuildSecondsLeft(id) : PlayerResearch.Current.SecondsLeft;
            row.bar.Value = building ? PlayerBuildings.Current.BuildProgress(id) : PlayerResearch.Current.Progress;
            row.time.text = Clock(secs);
            // the server's answer to an ask comes later than the tap: keep the button in step with it
            if (row.help != null) row.help.gameObject.SetActive(Alliance.Service.CanAskForHelp(building ? "build" : "research", building ? id : PlayerResearch.Current.busy));
        }
    }

    /// <summary>What a march is doing now, how far into that step, and the seconds the step has left (as the map's labels).</summary>
    public static (string phase, float progress, double secondsLeft) MarchPhase(March m, long now)
    {
        long trip = m.arrive - m.start, holdEnds = m.back - trip;
        if (m.rally && now < m.start)
        {
            long gather = TimeSpan.FromSeconds(RallyRules.GatherSeconds).Ticks;
            return ("Rally gathering", Progress(m.start - gather, m.start, now), Secs(m.start - now));
        }
        if (now < m.arrive) return ("Marching", Progress(m.start, m.arrive, now), Secs(m.arrive - now));
        if (now < holdEnds) return (World.TryTile(m.target, out _) ? "Camping" : "Holding", Progress(m.arrive, holdEnds, now), Secs(holdEnds - now));
        return ("Coming back", Progress(holdEnds, m.back, now), Secs(m.back - now));
    }

    static double Secs(long ticks) => ticks / (double)TimeSpan.TicksPerSecond;
    // not Mathf.InverseLerp: a float can't tell ticks (~6e17) apart closer than hours
    static float Progress(long a, long b, long now) => b <= a ? 1f : Mathf.Clamp01((float)((double)(now - a) / (b - a)));

    static string Clock(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling(seconds)));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
    }
}
