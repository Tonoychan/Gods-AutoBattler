using System;
using System.Collections;
using System.Linq;
using UnityEngine;

/// <summary>
/// The new player's first 7 days (event 32), opened from its card on the Live tab. The server keeps the tasks, points and
/// chests; this shows them and asks for claims.
/// </summary>
public class NewPlayerScreen
{
    const float RefreshSeconds = 30f;

    readonly NewPlayerView v;
    readonly Action<QuestGo> go;
    WorldServer.NewPlayerState s;
    int day = -1;   // the day whose tasks show; -1 = pick one
    bool busy, opened;
    float asked;

    public bool IsOpen => v.gameObject.activeSelf;

    public NewPlayerScreen(RectTransform canvasRoot, Action<QuestGo> go)
    {
        this.go = go;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.newPlayer, canvasRoot, false);
        v.name = "NewPlayer";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        v.flyIcon.gameObject.SetActive(false);
        for (int i = 0; i < v.days.Length; i++) { int n = i; v.days[i].button.onClick.AddListener(() => { day = n; opened = false; Fill(); }); }
        for (int i = 0; i < v.tasks.Length; i++)
        {
            int n = i;
            v.tasks[i].go.onClick.AddListener(() => { if (Task(n) is { } t && Where(t.kind) is { } to) go(to); });
            v.tasks[i].claim.onClick.AddListener(() => { if (Task(n) is { } t) ClaimTask(t, (RectTransform)v.tasks[n].claim.transform); });
        }
        for (int i = 0; i < v.chests.Length; i++)
        {
            int n = i;
            v.chests[i].tap.onClick.AddListener(() => Inside(n, (RectTransform)v.chests[n].root.transform));
            v.chests[i].claim.onClick.AddListener(() => ClaimChest(n, (RectTransform)v.chests[n].claim.transform));
        }
        v.heroTap.onClick.AddListener(() => Inside(Last, (RectTransform)v.heroTap.transform));
        v.heroClaim.onClick.AddListener(() => ClaimChest(Last, (RectTransform)v.heroClaim.transform));
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    int Last => s != null ? s.chests.Length - 1 : -1;
    WorldServer.NewPlayerTask Task(int i) => s != null && day >= 0 && day < s.days.Length && i < s.days[day].tasks.Length ? s.days[day].tasks[i] : null;

    /// <summary>Where a task kind is done (also the main quest's goals).</summary>
    public static QuestGo? Where(string kind) => kind switch
    {
        "campaign" => QuestGo.Campaign, "summon" or "coinsSpent" => QuestGo.Summon, "heroLevel" or "heroTop" or "heroStar" => QuestGo.Heroes,
        "build" or "townHall" or "rebuilt" => QuestGo.Buildings, "collect" => QuestGo.CoinMine, "skillUpgrade" => QuestGo.Skills,
        "inAlliance" or "help" => QuestGo.Alliance, "research" => QuestGo.Academy, "trainHours" => QuestGo.Gurukul, "arenaFight" => QuestGo.Arena,
        "daysDone" => null, _ => QuestGo.World,
    };

    // ---------------------------------------------------------------- starting it

    const string WaitingKey = "newPlayer.start";

    /// <summary>The tutorial was just finished: the seven days start as soon as the server can be told.</summary>
    public static void TutorialFinished() { PlayerPrefs.SetInt(WaitingKey, 1); PlayerPrefs.Save(); }
    /// <summary>A reset or a new account: a note left from the old save must not tell the new account's server.</summary>
    public static void ForgetTutorialFinished() => PlayerPrefs.DeleteKey(WaitingKey);

    static bool telling;
    static float told = -999f;

    /// <summary>Tells the server that the tutorial is finished, until it has answered (every second from the Town).</summary>
    public static async void TellServer()
    {
        if (telling || PlayerPrefs.GetInt(WaitingKey, 0) == 0 || !Account.SignedIn || !SaveSync.ServerReachable || Time.realtimeSinceStartup - told < 10f) return;
        telling = true;
        told = Time.realtimeSinceStartup;
        try
        {
            var sent = await WorldServer.StartNewPlayerAsync();
            if (sent == WorldServer.Sent.Offline) return;   // tried again
            PlayerPrefs.DeleteKey(WaitingKey);
            PlayerPrefs.Save();
            LiveEvents.Refresh(true);
        }
        finally { telling = false; }
    }

    // ---------------------------------------------------------------- the server

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        day = -1;
        opened = true;
        if (s != null) Fill(); else { v.transform.Wait(v.ends); v.nextDay.text = "..."; }
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        v.StopAllCoroutines();
        v.flyIcon.gameObject.SetActive(false);
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);   // the card and the red dots follow
    }

    async void Load()
    {
        if (busy) return;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            await SaveSync.DrainAsync();   // campaign progress is sent in the background: the tasks must see it
            var (reply, error) = await WorldServer.NewPlayerAsync();
            if (v == null || !IsOpen) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.ends.transform); return; }
            s = reply.state;
            if (opened) day = -1;   // the first fresh answer picks the day again
            opened = false;
            Fill();
        }
        finally { busy = false; }
    }

    async void ClaimTask(WorldServer.NewPlayerTask t, RectTransform at)
    {
        if (busy) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.ClaimNewPlayerAsync(t.id, 0);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, at); return; }
            var from = at.position;
            s = reply.state;
            if (IsOpen) v.StartCoroutine(Fly(from));
        }
        finally { busy = false; }
    }

    async void ClaimChest(int i, RectTransform at)
    {
        if (busy || s == null || i < 0 || i >= s.chests.Length) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.ClaimNewPlayerAsync("", s.chests[i].points);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, at); return; }
            s = reply.state;
            Fill();
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), $"{s.chests[i].points:N0} points");
            LiveEvents.TakeRewards();
        }
        finally { busy = false; }
    }

    /// <summary>The points fly from the claimed task into the track, then the bar grows.</summary>
    IEnumerator Fly(Vector3 from)
    {
        FillTasks();
        var icon = v.flyIcon;
        icon.gameObject.SetActive(true);
        icon.SetAsLastSibling();
        Vector3 to = v.points.transform.position;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.5f)
        {
            float k = t * t * (3f - 2f * t);
            icon.position = Vector3.Lerp(from, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.12f * Vector3.Distance(from, to));
            icon.localScale = Vector3.one * Mathf.Lerp(1.2f, 0.7f, k);
            yield return null;
        }
        icon.gameObject.SetActive(false);
        Fill();
    }

    // ---------------------------------------------------------------- drawing

    static DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);

    void Tick()
    {
        if (s == null) return;
        bool last = s.day >= s.days.Length - 1;
        v.nextDay.text = last ? "The last day" : $"Day {s.day + 2} opens in {LiveEvents.Left(Utc(s.nextDayUtc))}";
        v.ends.text = "Ends in " + LiveEvents.Left(Utc(s.endsUtc));
        bool turned = Utc(s.nextDayUtc) <= LiveEvents.Now;
        if (Time.unscaledTime - asked > (turned ? 2f : RefreshSeconds)) Load();
    }

    static bool Ready(WorldServer.NewPlayerTask t) => !t.claimed && t.progress >= t.goal;

    void Fill()
    {
        v.transform.Ready();
        // the first open day with something to claim, else today
        if (day < 0) day = Mathf.Max(0, Array.FindIndex(s.days, d => d.open && d.tasks.Any(Ready)) is var i and >= 0 ? i : s.day);
        int max = s.chests[Last].points;
        v.points.text = s.points.ToString("N0");
        v.goal.text = $"of {max:N0} points";
        v.bar.Value = s.points / (float)max;
        for (int i = 0; i < v.chests.Length; i++)
        {
            var c = v.chests[i];
            c.root.SetActive(i < Last);
            if (i >= Last) continue;
            var t = s.chests[i];
            var rt = (RectTransform)c.root.transform;
            rt.anchorMin = new Vector2(t.points / (float)max, rt.anchorMin.y);
            rt.anchorMax = new Vector2(t.points / (float)max, rt.anchorMax.y);
            bool reached = s.points >= t.points;
            c.art.sprite = t.claimed ? v.openChest : v.chestArt[Mathf.Min(i, v.chestArt.Length - 1)];
            c.art.color = reached ? Color.white : new Color(1f, 1f, 1f, 0.75f);
            c.points.text = t.points.ToString("N0");
            c.claim.gameObject.SetActive(reached && !t.claimed);
            c.state.text = t.claimed ? "Claimed" : "";
        }
        FillHero(max);
        FillDays();
        FillTasks();
        Tick();
    }

    void FillHero(int max)
    {
        var t = s.chests[Last];
        var main = t.rewards.FirstOrDefault(r => r.kind == "hero") ?? t.rewards.FirstOrDefault();
        var hero = main != null && GameCatalog.Instance != null ? GameCatalog.Instance.Hero(main.id) : null;
        v.heroArt.sprite = hero != null ? HeroMenuArt.Portrait(hero) : null;
        v.heroArt.enabled = v.heroArt.sprite != null;
        v.heroName.text = hero != null ? hero.displayName : "Grand chest";
        bool owned = hero != null && PlayerInventory.Current.OwnsHero(hero.name) && !t.claimed;
        v.heroPoints.text = owned ? $"Yours already:\n{main.amount} shards" : $"{max:N0} points";
        v.heroClaim.gameObject.SetActive(s.points >= max && !t.claimed);
        v.heroState.transform.parent.gameObject.SetActive(!v.heroClaim.gameObject.activeSelf);
        v.heroState.text = t.claimed ? "Claimed" : $"{max - s.points:N0} to go";
    }

    void FillDays()
    {
        for (int i = 0; i < v.days.Length; i++)
        {
            var d = v.days[i];
            d.button.gameObject.SetActive(i < s.days.Length);
            if (i >= s.days.Length) continue;
            var w = s.days[i];
            d.back.color = i == day ? v.dayOn : w.open ? v.dayOpen : v.dayLocked;
            d.title.text = $"{i + 1}. {w.name}";
            d.locked.SetActive(!w.open);
            d.count.text = w.open ? $"{w.tasks.Where(t => t.claimed).Sum(t => t.points)}/{w.tasks.Sum(t => t.points)}" : "";
            int ready = w.open ? w.tasks.Count(Ready) : 0;
            d.dot.SetActive(ready > 0);
            d.dotText.text = ready.ToString();
        }
    }

    void FillTasks()
    {
        var w = s.days[day];
        for (int i = 0; i < v.tasks.Length; i++)
        {
            var r = v.tasks[i];
            var t = Task(i);
            r.root.SetActive(t != null);
            if (t == null) continue;
            bool ready = w.open && Ready(t);
            r.back.color = t.claimed ? v.taskDone : ready ? v.taskReady : v.taskOpen;
            r.text.text = t.text;
            r.bar.Value = t.progress / (float)Mathf.Max(1, t.goal);
            r.progressText.text = $"{t.progress:N0} / {t.goal:N0}";
            r.points.text = $"+{t.points}\n<size=55%>points</size>";
            r.claim.gameObject.SetActive(ready);
            r.go.gameObject.SetActive(w.open && !t.claimed && !ready && Where(t.kind) != null);
            r.state.text = t.claimed ? "Claimed" : !w.open ? $"Day {day + 1}" : "";
            var icon = v.icons.FirstOrDefault(x => x.kind == t.kind)?.icon;
            r.icon.sprite = icon;
            r.icon.enabled = icon != null;
        }
    }

    void Inside(int i, RectTransform at)
    {
        if (s == null || i < 0 || i >= s.chests.Length) return;
        v.callout.Say(string.Join("\n", s.chests[i].rewards.Select(r => r.kind == "hero" ? $"{r.Item().Label}, or {r.amount} shards if you own the hero" : r.Item().ToString())), at);
    }
}
