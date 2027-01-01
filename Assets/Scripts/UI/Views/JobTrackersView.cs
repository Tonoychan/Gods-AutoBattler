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
        /// <summary>Shows a short message.</summary>
        public Action<string> toast;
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
    [Tooltip("The march rows scroll once they are taller than the room above the chat.")] [SerializeField] ScrollRect marchScroll;
    [SerializeField] LayoutElement marchScrollSize;
    [SerializeField] RallySquadView squadTemplate;
    [SerializeField] TownJobRowView jobTemplate;
    [SerializeField] Sprite researchIcon;
    [Tooltip("The bar above the pills: a tap folds them away or opens them.")] [SerializeField] Button fold;
    [SerializeField] RectTransform foldArrow;
    [Tooltip("Holds the three pills; hidden while folded.")] [SerializeField] GameObject body;
    /// <summary>Unfolded: its list covers what sits under it (the Town's idle chest and goal hide meanwhile).</summary>
    public bool IsOpen => body != null && body.activeSelf;

    /// <summary>Folded or open, the same on the Town and the World Map; starts folded each session.</summary>
    static bool open;

    enum Kind { Build, Research, March }
    readonly List<(TownJobRowView row, Kind kind, string id)> rows = new List<(TownJobRowView, Kind, string)>();
    readonly List<(RallySquadView view, long joinAt, int power)> squads = new List<(RallySquadView, long, int)>();
    Actions act;
    string shown;
    long openRally;            // start of the rally whose squads are listed
    float cancelArmedUntil;
    float nextTick;

    public void Bind(Actions a)
    {
        act = a;
        if (jobTemplate != null) jobTemplate.gameObject.SetActive(false);
        if (squadTemplate != null) squadTemplate.gameObject.SetActive(false);
        if (fold != null)
        {
            fold.onClick.RemoveAllListeners();
            fold.onClick.AddListener(() => { open = !open; ShowFold(); });
            ShowFold();
        }
        if (buildersPlus != null)
        {
            buildersPlus.onClick.RemoveAllListeners();
            if (a.builders != null) buildersPlus.onClick.AddListener(() => a.builders());
        }
        Refresh();
    }

    void ShowFold()
    {
        if (body != null) body.SetActive(open);
        if (foldArrow != null) foldArrow.localEulerAngles = new Vector3(0f, 0f, open ? -90f : 90f);   // as TownJobRowView: down while folded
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
    string Signature()
    {
        long now = DateTime.UtcNow.Ticks;
        var b = PlayerBuildings.Current;
        return string.Join(",", Buildings.All.Where(b.IsBuilding)) + "|" + PlayerResearch.Current.busy + "|" + b.builders + "|"
             + string.Join(",", Marches().Select(x => x.squad + ":" + x.m.start + (x.m.rally ? $"{now < x.m.start}{now < x.m.arrive}{x.m.start == openRally}{x.m.joined.Count}" : "")));
    }

    public void Refresh()
    {
        if (jobsList == null || jobTemplate == null) return;
        shown = Signature();
        // hidden first: Destroy waits for the frame's end, and the list is measured before that
        foreach (var (row, _, _) in rows) if (row != null) { row.gameObject.SetActive(false); Destroy(row.gameObject); }
        foreach (var (view, _, _) in squads) if (view != null) { view.gameObject.SetActive(false); Destroy(view.gameObject); }
        rows.Clear();
        squads.Clear();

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
            if (m.rally && DateTime.UtcNow.Ticks < m.arrive) RallyRow(row, squad, m);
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

    /// <summary>A rally's row: call it off (two taps) while it gathers, and a dropdown with its squads.</summary>
    void RallyRow(TownJobRowView row, int squad, March m)
    {
        if (row.expand == null || squadTemplate == null) return;
        bool open = openRally == m.start;
        row.ShowRally(DateTime.UtcNow.Ticks < m.start, open);
        row.expand.onClick.AddListener(() => { openRally = open ? 0 : m.start; Refresh(); });
        row.cancel.onClick.AddListener(() => CancelRally(squad));
        if (!open) return;
        AddSquad("Your squad", m.heroes, 0, World.Service.SquadPower(squad));
        foreach (var j in m.joined.OrderBy(x => x.joinAt)) AddSquad(j.name, j.team.Select(u => u.hero).ToList(), j.joinAt, j.power);
    }

    void AddSquad(string who, List<string> heroes, long joinAt, int power)
    {
        var v = Instantiate(squadTemplate, marchList, false);
        v.gameObject.SetActive(true);
        v.title.text = who;
        var cat = GameCatalog.Instance;
        for (int i = 0; i < v.faces.Length; i++)
        {
            v.faces[i].gameObject.SetActive(i < heroes.Count);
            if (i < heroes.Count) v.faces[i].Show(cat != null ? cat.Hero(heroes[i]) : null);
        }
        squads.Add((v, joinAt, power));
    }

    /// <summary>The squad is in an ally's rally, not one of its own.</summary>
    static bool Joined(int squad) => !string.IsNullOrEmpty(World.Service.MarchOf(squad)?.rallyOf);

    async void CancelRally(int squad)
    {
        if (Time.unscaledTime > cancelArmedUntil)
        {
            cancelArmedUntil = Time.unscaledTime + 3f;
            act.toast?.Invoke(Joined(squad) ? "Tap X again to leave the rally" : "Tap X again to call off the rally");
            return;
        }
        cancelArmedUntil = 0f;
        bool joined = Joined(squad);
        var err = await World.Service.CancelRallyAsync(squad);
        if (this == null) return;
        act.toast?.Invoke(err ?? (joined ? "You left the rally. Your squad stays home." : "Rally called off. Your squad stays home."));
        Refresh();
    }

    /// <summary>The march rows take the room down to the chat strip, then scroll.</summary>
    void SizeMarches()
    {
        if (marchScroll == null) return;
        bool any = rows.Any(r => r.kind == Kind.March);
        if (marchScroll.gameObject.activeSelf != any) marchScroll.gameObject.SetActive(any);
        if (!any) return;
        LayoutRebuilder.ForceRebuildLayoutImmediate(marchList);
        var column = (RectTransform)transform;
        float above = -column.anchoredPosition.y + MarchPillFrame + ChatRoom;
        foreach (var pill in new[] { jobs, researchJobs })
            if (pill != null && pill.activeSelf) above += LayoutUtility.GetPreferredHeight((RectTransform)pill.transform) + 12f;
        float room = Mathf.Max(MinMarches, ((RectTransform)column.parent).rect.height - above);
        float want = LayoutUtility.GetPreferredHeight(marchList);
        marchScrollSize.preferredHeight = Mathf.Min(want, room);
        marchScroll.vertical = want > room + 1f;
    }

    /// <summary>The Marches pill's header and padding; the chat strip under the column; at least about two rows.</summary>
    const float MarchPillFrame = 76f, ChatRoom = 180f, MinMarches = 132f;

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
        SizeMarches();
        foreach (var (view, joinAt, power) in squads)
        {
            bool here = now >= joinAt;
            view.info.text = here ? $"Power {power:N0}" : $"Joins in {Clock(Secs(joinAt - now))}";
            view.group.alpha = here ? 1f : 0.55f;
        }
        foreach (var (row, kind, id) in rows)
        {
            if (row == null) continue;
            if (kind == Kind.March)
            {
                var m = World.Service.MarchOf(int.Parse(id));
                if (m == null) continue;
                var (phase, progress, left) = MarchPhase(m, now);
                int allies = m.joined.Count(j => j.joinAt <= Math.Min(now, m.start));
                row.title.text = m.rally && now < m.arrive ? $"Rally · {1 + allies} squad{(allies == 0 ? "" : "s")}" : $"Squad {int.Parse(id) + 1} · {phase}";
                row.bar.Value = progress;
                row.time.text = left < 0 ? "" : Clock(left);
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
        long holdEnds = World.StayEnds(m);
        if (m.rally && now < m.start)
        {
            long gather = TimeSpan.FromSeconds(RallyRules.GatherSeconds).Ticks;
            return ("Rally gathering", Progress(m.start - gather, m.start, now), Secs(m.start - now));
        }
        if (now < m.arrive) return ("Marching", Progress(m.start, m.arrive, now), Secs(m.arrive - now));
        if (now < holdEnds && World.Endless(m)) return (World.Staying(m.target), 1f, -1);   // a camp has no end: a full bar, no clock
        if (now < holdEnds) return (World.Staying(m.target), Progress(m.arrive, holdEnds, now), Secs(holdEnds - now));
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
