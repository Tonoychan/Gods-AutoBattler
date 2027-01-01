using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

/// <summary>
/// The World Map scene: draws the server's land (a 2:1 isometric diamond), every Player-Castle, Neutral-Building,
/// beast and coin point from <see cref="World.Service"/>, and the HUD. Tapping something opens its card; the
/// player's castle leads back into the Town.
/// </summary>
public partial class WorldMapController : MonoBehaviour, ISceneReady
{
    [SerializeField] RectTransform canvasRoot;
    [SerializeField] WorldMapHudView hudPrefab;
    [SerializeField] WorldMapCamera mapCamera;

    [Header("Art (placeholders until map art exists)")]
    [SerializeField] Sprite castleSprite;
    [SerializeField] Sprite coinPointSprite;
    [Tooltip("Small, Medium, Big, Throne.")]
    [SerializeField] Sprite[] buildingSprites = new Sprite[4];

    static readonly Color Mine = new Color(0.45f, 0.75f, 1f), Ally = new Color(0.5f, 0.95f, 0.55f), Other = new Color(1f, 0.55f, 0.5f),
                          Neutral = Color.white, Gold = new Color(1f, 0.85f, 0.4f);

    WorldMapHudView hud;
    readonly List<(System.Func<Vector2> tile, float reach, System.Action open, MapSite site)> tappables = new List<(System.Func<Vector2>, float, System.Action, MapSite)>();
    /// <summary>Something standing on the map that can be shielded or burn; the effects are made the first time they show.</summary>
    class Standing
    {
        public SpriteRenderer art;
        public float width, baseDrop;
        public Vector2Int at;        // castles: the tile it was drawn on (it is redrawn after a teleport)
        public TMP_Text label;       // buildings: owner and lock shown on it
        GameObject shield, fire;

        public void Show(bool shielded, bool burning)
        {
            if (shielded && shield == null) shield = MapFx.Shield(art, width, baseDrop, label != null);
            if (burning && fire == null) fire = MapFx.Fire(art, width, baseDrop);
            if (shield != null) shield.SetActive(shielded);
            if (fire != null) fire.SetActive(burning);
            art.color = burning ? MapFx.Scorched : Color.white;
        }
    }
    readonly Dictionary<string, Standing> castleObjects = new Dictionary<string, Standing>();
    readonly Dictionary<string, Standing> buildingObjects = new Dictionary<string, Standing>();
    /// <summary>Each rally boss's name tag, which shows its HP.</summary>
    readonly Dictionary<string, TMP_Text> bossLabels = new Dictionary<string, TMP_Text>();
    /// <summary>The building whose panel is open.</summary>
    MapSite openBuilding;
    readonly Dictionary<string, GameObject> siteObjects = new Dictionary<string, GameObject>();
    /// <summary>Beasts and rally bosses: animated (Idle, Attack while fought, Death when beaten, then a poof).</summary>
    class Creature { public MapSite site; public Transform root; public MarchSquadView view; public bool shown = true, dying; public Vector3 at; }
    readonly Dictionary<string, Creature> creatures = new Dictionary<string, Creature>();
    const float DieSec = 1f;
    readonly Dictionary<string, (Transform marker, LineRenderer path, TMP_Text label, MarchSquadView squad)> markers = new Dictionary<string, (Transform, LineRenderer, TMP_Text, MarchSquadView)>();
    /// <summary>Seconds a squad fights at its target before heading home; reports wait for it.</summary>
    const float FightSec = 2.5f;
    float reportsHoldUntil;
    readonly Queue<WorldReport> reports = new Queue<WorldReport>();
    bool reportOpen;
    /// <summary>The castle or site the Squads panel will march on (null = just looking at squads), and its name.</summary>
    string marchTarget, marchName;
    const float VisualTickSec = 0.25f;

    float nextTick;
    bool mapReady;
    /// <summary>The loading clouds stay closed until the map, its sites and the HUD are built.</summary>
    public bool SceneReady => mapReady;

    async void Start()
    {
        if (World.Online != null)
        {
            await World.Online.RefreshShardAsync();
        }
        World.Service.Refresh();
        var w = World.Service.State;
        var me = World.Service.Player;
        BuildGround(w.size);
        foreach (var s in w.sites) Spawn(s);
        foreach (var c in w.castles) Spawn(c);

        hud = Instantiate(hudPrefab, canvasRoot, false);
        UiKit.Stretch((RectTransform)hud.transform);
        hud.Bind(new WorldMapHudView.Actions
        {
            town = EnterTown,
            myCastle = () => mapCamera.LookAt(World.TileToWorld(me.x, me.y)),
            squads = () => OpenSquads(null, null),
            honorShop = OpenShop,
            find = ToggleFind,
            heal = async () =>
            {
                if (!Begin()) return;
                var err = await World.Service.HealAllAsync();
                if (!End()) return;
                hud.Toast(err ?? "Your heroes are back on their feet"); hud.Refresh(); FillSquads();
            },
            cardClosed = StopPlacing,
            profile = () => profileScreen.Open(),
            mail = () => { if (mailScreen.IsOpen) mailScreen.Close(); else mailScreen.Open(); },
            quests = () => { if (questsScreen.IsOpen) questsScreen.Close(); else questsScreen.Open(); },
            events = () => { if (eventsScreen.IsOpen) eventsScreen.Close(); else eventsScreen.Open(); },
            deals = () =>
            {
                if (!LiveGameData.AllowShop) return;
                if (dealsScreen.IsOpen) dealsScreen.Close();
                else dealsScreen.Open();
            },
            chat = () => chatScreen.Open(ChatTickerView.Tab),
        });
        // Builders / Research / Marches, as in the Town: a building or research row leads to the Town, a march row follows the squad
        if (hud.Trackers != null) hud.Trackers.Bind(new JobTrackersView.Actions
        {
            building = id => TownController.Open(id, false),
            research = () => TownController.Open(Buildings.Academy, true),
            march = FollowSquad,
            helpAsked = () => hud.Toast("Your allies have been asked for help"),
            toast = t => hud.Toast(t),
            buildingSprite = id => TownBuildingArt.Instance != null ? TownBuildingArt.Instance.For(id, PlayerBuildings.Current.Level(id))?.sprite : null,
        });
        // the same Profile, Mail, Quests, Events, Deals and Store as in the Town (made after the HUD so they draw over it)
        mailScreen = new MailScreen(canvasRoot);
        questsScreen = new QuestsScreen(canvasRoot, _ => EnterTown());   // a quest's Go leads to the Town
        eventsScreen = new EventsScreen(canvasRoot)
        {
            OpenShop = () => TownController.OpenEvent(TownController.TokenShopEvent),
            OpenEvent = e =>
            {
                if (e.type != TreasureHunt.Type) { TownController.OpenEvent(e.type); return; }
                eventsScreen.Close();   // it is on this map
                NextDig();
            },
        };
        dealsScreen = new DealsScreen(canvasRoot);
        storeScreen = new StoreScreen(canvasRoot);
        chatScreen = new ChatScreen(canvasRoot, _ => EnterTown());
        profileScreen = new ProfileScreen(null, canvasRoot, () => namePrompt.OpenRename(PlayerProfile.Name));
        namePrompt = new PlayerNamePrompt(null, canvasRoot, _ => { hud.Refresh(); profileScreen.Refresh(); });
        if (World.EditingSquad >= 0) World.EditingSquad = -1;
        SafeAreaLayout.Apply(canvasRoot);

        float span = w.size * World.HalfW;
        var bounds = new Bounds(World.TileToWorld((w.size - 1) * 0.5f, (w.size - 1) * 0.5f), new Vector3(2f * span, span, 1f));
        mapCamera.Moved += () => hud.SetCoords(World.Online?.Shard.kingdom, World.WorldToTile(mapCamera.transform.position));
        mapCamera.Tapped += OnTap;
        // opened from a scout report: start on its target, with its card (and the Squads panel to attack)
        string focus = World.FocusTarget;
        bool focusAttack = World.FocusAttack;
        World.FocusTarget = null;
        var fc = focus != null ? World.Service.Castle(focus) : null;
        var fs = focus != null && fc == null ? World.Service.Site(focus) : null;
        mapCamera.Init(bounds, fc != null ? World.TileToWorld(fc.x, fc.y) : fs != null ? World.TileToWorld(fs.x, fs.y) : World.TileToWorld(me.x, me.y));
        mapReady = true;
        if (fc != null) { OpenCastle(fc); if (focusAttack && !fc.Shielded(System.DateTime.UtcNow.Ticks)) OpenSquads(fc.id, fc.name); }
        else if (fs != null)
        {
            if (fs.kind == SiteKind.Building) OpenBuilding(fs);
            else if (fs.kind is SiteKind.Boss or SiteKind.Camp or SiteKind.Dig) OpenSite(fs);
            else if (fs.kind == SiteKind.Beast) OpenBeast(fs);
            else OpenCoinPoint(fs);
            if (focusAttack && fs.kind != SiteKind.Building) OpenSquads(fs.id, Invasion.Label(fs));
        }
        else if (focus != null) hud.Toast("It is not on the map any more.");
        WorldPoller.OnMap = OnServerTick;
        World.Online?.RequestServerPoll();
        Tick();
        if (World.FollowSquad >= 0) { FollowSquad(World.FollowSquad); World.FollowSquad = -1; }   // from the Town's march tracker
    }

    /// <summary>Glides to a squad's march and keeps it in view until the player touches the map.</summary>
    /// <summary>A march shows one figure (user, 2026-12-29): the player's highest-level hero in it, any one on a tie.
    /// Others' marches carry no levels: their first hero.</summary>
    static List<string> Leader(March m)
    {
        if (m.heroes.Count == 0) return m.heroes;
        string best = string.IsNullOrEmpty(m.owner) ? m.heroes.OrderByDescending(h => PlayerHeroes.Current.Hero(h).level).First() : m.heroes[0];
        return new List<string> { best };
    }

    void FollowSquad(int squad)
    {
        string key = SquadKeys[squad];
        mapCamera.Follow = () => markers.TryGetValue(key, out var mk) && mk.marker != null ? mk.marker.position : (Vector3?)null;
    }

    void Update()
    {
        if (!mapReady || hud == null) return;
        // Find was closed by another panel opening: its ring goes too
        if (findMarker != null && findMarker.gameObject.activeSelf && !hud.FindOpen) ClearFind();
        TickSelect();
        // builds and research finish here too, as in the Town (they sat at 00:00 until the Town opened)
        var built = PlayerBuildings.Current.Tick();
        if (built != null)
            foreach (var id in built)
            {
                hud.Toast(PlayerBuildings.Current.Level(id) <= 1 ? $"{Buildings.Name(id)} rebuilt!" : $"{Buildings.Name(id)} reached level {PlayerBuildings.Current.Level(id)}!");
                if (id == Buildings.TownHall) LiveEvents.Refresh(true);   // events open with it
            }
        var researched = PlayerResearch.Current.Tick();
        if (researched != null) hud.Toast($"{researched.name} reached level {PlayerResearch.Current.Level(researched.id)}!");
        if (Time.unscaledTime < nextTick)
        {
            MoveMarkers();
            return;
        }
        nextTick = Time.unscaledTime + VisualTickSec;
        Tick();
    }

    /// <summary>The server's news, from <see cref="WorldPoller"/>.</summary>
    void OnServerTick(List<WorldReport> news)
    {
        foreach (var r in news)
        {
            reportsHoldUntil = Time.unscaledTime + FightSec;
            AddReport(r);
        }
        if (hud.SquadsOpen) FillSquads();
        MoveMarkers();
        ShowNextReport();
    }

    /// <summary>Any screen, panel or card over the map: a fight's report is then only the mail.</summary>
    bool UiOpen => hud.CardOpen || hud.SquadsOpen || hud.BuildingOpen || hud.ShopOpen || hud.FindOpen
        || mailScreen.IsOpen || questsScreen.IsOpen || eventsScreen.IsOpen || dealsScreen.IsOpen || storeScreen.IsOpen
        || chatScreen.IsOpen || profileScreen.IsOpen || namePrompt.IsOpen || PlayerCardPopup.IsOpen || CurrencyRefillPrompt.IsOpen;

    /// <summary>Resolves arrivals, shows their reports, keeps the map's beasts, markers and Squads panel current.</summary>
    void Tick()
    {
        if (!mapReady || hud == null) return;
        foreach (var r in World.Service.Tick())
        {
            reportsHoldUntil = Time.unscaledTime + FightSec + DieSec + 0.6f;   // let the fight, a beaten foe's death and its poof play out first
            AddReport(r);
        }
        long now = System.DateTime.UtcNow.Ticks;
        SyncCamps(now);
        TickInvasion();
        TickSiege();
        TickDragon();
        TickHunt(now);
        foreach (var t in tappables)
            if (t.site != null && !creatures.ContainsKey(t.site.id) && siteObjects.TryGetValue(t.site.id, out var go)) go.SetActive(!t.site.Gone(now));
        foreach (var c in World.Service.State.castles)
        {
            if (!castleObjects.TryGetValue(c.id, out var o)) continue;
            if (o.at != new Vector2Int(c.x, c.y)) { Destroy(o.art.gameObject); Spawn(c); o = castleObjects[c.id]; }
            o.Show(c.Shielded(now), c.BurnLeft(now) > 0);
        }
        string myTag = World.Service.Player.tag ?? "";
        foreach (var b in World.Service.State.sites)
        {
            if (!buildingObjects.TryGetValue(b.id, out var o)) continue;
            o.Show(b.Shielded(now), false);
            if (o.label != null)
            {
                o.label.text = (string.IsNullOrEmpty(b.owner) ? "" : $"[{b.owner}] ") + b.name + (b.Locked(now) ? $"\n<size=80%>Fight · {Clock(b.lockUntil - now)}</size>" : "");
                o.label.color = string.IsNullOrEmpty(b.owner) ? (b.size == BuildingSize.Throne ? Gold : Neutral) : b.owner == myTag ? Ally : Other;
            }
        }
        foreach (var b in World.Service.State.sites)
            if (bossLabels.TryGetValue(b.id, out var bl) && bl != null)
                bl.text = $"T{b.level} {b.name}\n<size=80%>HP {Mathf.CeilToInt(100f * b.hp / System.Math.Max(1, b.maxHp))}%</size>";
        if (hud.BuildingOpen && openBuilding != null) OpenBuilding(openBuilding); else openBuilding = null;
        TickSiteCard(now);
        var myRally = MyRally();
        var shown = myRally != null && now < myRally.arrive ? myRally : AllyRally(null, now);
        hud.SetRally(shown == myRally ? RallyStatus(myRally, now) : $"{shown.owner}'s rally on {BossName(shown.target)} · {Squads(shown, now)}\n<size=85%>Tap to join · sets off in {Clock(shown.start - now)}</size>",
            shown == null ? null : () => { if (World.Service.Site(shown.target) is MapSite b) OpenSite(b); });
        if (hamsaOut && !World.Service.Scout.Out) { hamsaOut = false; hud.Toast("Your Hamsa is back. The scout report is in Mail."); }
        else if (World.Service.Scout.Out) hamsaOut = true;
        if (hud.CastleCardOpen && openCastle != null) { var (st, col) = CastleStatus(openCastle, World.Service, now); hud.SetCastleStatus(st, col); hud.SetDouse(openCastle.isPlayer ? World.Service.DouseCost() : 0); }
        else openCastle = null;
        MoveMarkers();
        if (hud.SquadsOpen) FillSquads();
        ShowNextReport();
    }

    /// <summary>Queues a report; a march's fight first pops its outcome over the target, once the swinging ends.</summary>
    void AddReport(WorldReport r)
    {
        reports.Enqueue(r);
        if (r.march == null || r.noFight) return;
        float wait = Mathf.Max(0f, FightSec - (float)TimeSpan.FromTicks(DateTime.UtcNow.Ticks - r.march.arrive).TotalSeconds);
        reportsHoldUntil = Mathf.Max(reportsHoldUntil, Time.unscaledTime + wait + OutcomeSec);
        StartCoroutine(ShowOutcome(World.TileToWorld(r.march.toX, r.march.toY), r.won, wait));
    }

    /// <summary>How long the outcome word is up before the report may cover it.</summary>
    const float OutcomeSec = 1.6f;

    static IEnumerator ShowOutcome(Vector3 target, bool won, float wait)
    {
        yield return new WaitForSecondsRealtime(wait);
        MapFx.Outcome(target, won);
    }

    void ShowNextReport()
    {
        if (reportOpen || reports.Count == 0 || Time.unscaledTime < reportsHoldUntil) return;
        var r = reports.Dequeue();
        hud.Refresh();
        if ((r.march != null || r.caravan) && UiOpen) { ShowNextReport(); return; }   // busy with something else: its mail is there
        string extra = string.Join("\n", r.lines);
        if (r.won && r.rewards.Count > 0)
        {
            reportOpen = true;
            RewardsPopup.Show(canvasRoot, r.rewards, r.title, () => { reportOpen = false; if (extra.Length > 0) hud.Toast(extra); ShowNextReport(); });
        }
        else
        {
            hud.Toast(r.title + (extra.Length > 0 ? " · " + extra : ""));
            ShowNextReport();
        }
    }

    // ------------------------------------------------------------------ squads and marches

    static string Clock(long ticks)
    {
        var t = System.TimeSpan.FromSeconds(System.Math.Ceiling(System.Math.Max(0, ticks) / (double)System.TimeSpan.TicksPerSecond));   // rounded up, as in the march tracker
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }

    void OpenSquads(string targetId, string targetName)
    {
        marchTarget = targetId;
        marchName = targetName;
        joining = null;
        hud.ShowSquads(targetId == null ? "Tap Edit to set a squad's heroes. A hero is in one squad only." : World.TryTile(targetId, out _) ? $"Pick a squad to camp at {targetName}: it stays until you send it on or call it home" : Caravans.Find(targetId)?.wire.mine == true ? "Pick a squad to guard your caravan" : $"Pick a squad to march on {targetName}");
        FillSquads();
    }

    /// <summary>The ally's rally the Squads panel picks a squad for; null = a march of the player's own.</summary>
    March joining;

    void OpenJoin(March rally)
    {
        OpenSquads(rally.target, $"{rally.owner}'s rally");
        joining = rally;
    }

    void FillSquads()
    {
        var w = World.Service;
        int healCost = w.HealCost();
        hud.SetHeal(healCost > 0 ? $"Heal all down · {healCost}" : "No heroes down", healCost > 0);
        var cat = GameCatalog.Instance;
        long now = System.DateTime.UtcNow.Ticks;
        var rows = hud.SquadRows;
        float y = -136f;
        for (int i = 0; i < rows.Length; i++)
        {
            int index = i;
            var row = rows[i];
            bool open = i < w.MarchSlots;

            // open rows 150 tall, locked ones a single 90-tall line, stacked under the hint
            var rt = (RectTransform)row.transform;
            float h = open ? 150f : 90f;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
            y -= h + 14f;
            row.title.rectTransform.anchoredPosition = new Vector2(24f, open ? -14f : -25f);
            row.GetComponent<UnityEngine.UI.Image>().color = open ? Color.white : new Color(0.86f, 0.82f, 0.76f, 0.85f);
            row.content.SetActive(open);
            row.locked.SetActive(!open);
            if (!open)
            {
                int th = 1 + 3 * i;   // WorldRules.MarchSlots: one more at IV, VII and X
                row.lockedText.text = $"Unlocks at Town Hall {th}";
                continue;
            }

            var team = w.Squad(i).team;
            int down = 0;
            long backUp = 0;
            for (int f = 0; f < row.faces.Length; f++)
            {
                var e = f < team.Count ? team[f] : null;
                var def = e != null ? cat.Hero(e.hero) : null;
                long until = e != null ? w.DownUntil(e.hero) : 0;
                if (until > 0) { down++; backUp = backUp == 0 ? until : System.Math.Min(backUp, until); }
                string duty = until > 0 || e == null ? null : HeroDuties.Tag(e.hero);   // a down hero shows its Heal button instead
                row.faces[f].Show(def, until == 0, "+");
                if (duty != null) row.faces[f].Dim();
                row.dutyTags[f].SetActive(duty != null);
                if (duty != null) row.dutyTexts[f].text = duty;
                if (row.faces[f].lockIcon != null) row.faces[f].lockIcon.SetActive(false);
                row.downMarks[f].SetActive(until > 0);
                if (until <= 0) continue;
                string hero = e.hero;
                row.downTimers[f].text = Clock(until - now);
                row.healCosts[f].text = w.HealCost(hero).ToString();
                row.heals[f].onClick.RemoveAllListeners();
                row.heals[f].onClick.AddListener(async () =>
                {
                    if (!Begin()) return;
                    var err = await w.HealHeroAsync(hero);
                    if (!End()) return;
                    hud.Toast(err ?? $"{cat.Hero(hero)?.displayName ?? hero} is back on their feet");
                    hud.Refresh();
                    FillSquads();
                });
            }
            row.power.text = w.SquadPower(i).ToString("N0");
            var m = w.MarchOf(i);
            var away = team.FirstOrDefault(e => HeroDuties.IsBusy(e.hero));   // on a pilgrimage or training
            int awayCount = team.Count(e => HeroDuties.IsBusy(e.hero));
            row.status.text = team.Count == 0 ? "No heroes yet"
                : m != null ? (m.fought ? (now < World.StayEnds(m) ? $"{(World.Staying(m.target) is "Holding" ? "Holding a slot" : World.Staying(m.target))}{(World.Endless(m) ? "" : " · " + Clock(World.StayEnds(m) - now))}" : $"Coming back · {Clock(m.back - now)}") : m.rally && now < m.start ? $"Rally gathering · {Clock(m.start - now)}" : $"Marching · {Clock(m.arrive - now)}")
                : down == team.Count ? $"All down · {Clock(backUp - now)}"
                : awayCount > 1 ? $"{awayCount} heroes away"
                : away != null ? $"{cat.Hero(away.hero)?.displayName ?? away.hero}: {HeroDuties.Busy(away.hero)}"
                : down > 0 ? $"{down} down · {team.Count - down} ready" : "Ready";
            row.edit.onClick.RemoveAllListeners();
            row.edit.onClick.AddListener(() =>
            {
                if (w.MarchOf(index) != null) { hud.Toast("This squad is marching. Edit it when it is home."); return; }
                World.EditingSquad = index;
                SceneTransition.Load(GameScenes.Lineup);
            });
            // Auto: the Lineup screen's Auto, here: the strongest free heroes by role, skills filled (user, 2026-12-23)
            row.auto.onClick.RemoveAllListeners();
            row.auto.onClick.AddListener(() =>
            {
                if (w.MarchOf(index) != null) { hud.Toast("This squad is marching. Set it when it is home."); return; }
                bool Taken(string hero) => Enumerable.Range(0, WorldRules.MaxSquads).Any(j => j != index
                    && (w.Squad(j).team.Any(e => e.hero == hero) || w.MarchOf(j) is March mj && mj.heroes.Contains(hero)));
                var free = PlayerInventory.Current.OwnedHeroes(cat).Where(h => h != null && HeroDuties.Busy(h.name) == null && !Taken(h.name));
                var lineup = new PlayerLineup { entries = w.Squad(index).team.Select(e => new LineupEntry { hero = e.hero, cell = e.cell, equipped = (string[])e.equipped?.Clone() }).ToList() };
                lineup.Sanitize();
                if (LineupController.AutoTeam(free, lineup, PlayerInventory.Current.OwnedSkills(cat), false) == null) { hud.Toast("No free heroes to place"); return; }
                w.SaveSquad(index, lineup);
                hud.Toast($"Squad {index + 1} is set");
                FillSquads();
            });

            // March: grey while a hero is down or away, or the squad is out; tapping it then explains why. A camping squad can go:
            // on from its camp (as its camp card's orders; user), not to join a rally (that starts at the castle)
            bool camping = m != null && !m.rally && World.TryTile(m.target, out _) && m.arrive <= now && now < m.HomeFrom;
            bool fromCamp = camping && joining == null && marchTarget != null;   // OrderAsync says why when the target won't do (a rally boss)
            bool blocked = down > 0 || m != null && !fromCamp || away != null;
            row.march.gameObject.SetActive(marchTarget != null);
            row.march.image.color = blocked ? new Color(0.55f, 0.55f, 0.55f, 0.75f) : Color.white;
            row.marchCallout.SetActive(marchTarget != null && down > 0 && Time.unscaledTime < calloutUntil[i]);
            row.march.onClick.RemoveAllListeners();
            row.march.onClick.AddListener(async () =>
            {
                if (marchTarget == null) return;
                if (w.Squad(index).team.Any(e => w.DownUntil(e.hero) > 0)) { calloutUntil[index] = Time.unscaledTime + 3f; FillSquads(); return; }
                var out_ = w.MarchOf(index);
                if (out_ != null && !fromCamp)
                {
                    hud.Toast(joining != null && camping ? "A rally starts from your castle: bring this squad home first" : "This squad is out. Send it when it is home.");
                    return;
                }
                if (!Begin()) return;
                var err = await (joining != null ? w.JoinRallyAsync(index, joining) : out_ != null ? w.OrderAsync(index, marchTarget) : w.StartMarchAsync(index, marchTarget));
                if (!End()) return;
                if (err != null) { hud.Toast(err); return; }
                hud.HideSquads();
                marchTarget = null;
                MoveMarkers();
            });
        }
        // the panel fits its rows (locked ones are short), the Heal button under the last (no empty band)
        if (rows.Length > 0 && rows[0].transform.parent is RectTransform panel)
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, -y + 84f + 40f);
    }

    /// <summary>A server action is on its way: other action taps wait (no double sends). The map keeps running meanwhile.</summary>
    bool acting;
    bool Begin() { if (acting) { hud.Toast("One moment…"); return false; } acting = true; return true; }
    /// <summary>After the await: false when the map was closed meanwhile (nothing left to update).</summary>
    bool End() { acting = false; return this != null && hud != null; }

    /// <summary>Until when each squad's "a hero is down" callout shows (unscaled time).</summary>
    readonly float[] calloutUntil = new float[WorldRules.MaxSquads];

    // per-frame march bookkeeping, kept between frames so hundreds of marches allocate nothing
    readonly HashSet<string> live = new HashSet<string>();
    readonly List<string> gone = new List<string>();
    readonly Dictionary<string, string> otherKeys = new Dictionary<string, string>();
    static readonly string[] SquadKeys = Enumerable.Range(0, WorldRules.MaxSquads).Select(i => "s" + i).ToArray();
    /// <summary>What the camera sees this frame, with a margin: marches outside it skip their animation and label.</summary>
    Rect view;

    /// <summary>Every march on the map: the player's squads, bots marching on the player, other players online.</summary>
    void MoveMarkers()
    {
        var w = World.Service;
        long now = System.DateTime.UtcNow.Ticks;
        live.Clear();
        var cam = Camera.main;
        if (cam != null)
        {
            float h = cam.orthographicSize + 2f, wd = cam.orthographicSize * cam.aspect + 2f;
            var c = cam.transform.position;
            view = new Rect(c.x - wd, c.y - h, 2f * wd, 2f * h);
        }
        for (int i = 0; i < WorldRules.MaxSquads; i++)
        {
            var m = w.MarchOf(i);
            if (m == null || Caravans.WalksAlong(m, now)) continue;
            live.Add(SquadKeys[i]);
            DrawMarch(SquadKeys[i], m, m.rally && !m.fought ? "Rally" : $"Squad {i + 1}", Mine, now);
        }
        // allies walking over to your castle to join your rally (on arrival they become part of it)
        var rally = MyRally();
        if (rally != null && now < rally.start)
        {
            long created = rally.start - System.TimeSpan.FromSeconds(RallyRules.GatherSeconds).Ticks;
            foreach (var j in rally.joined)
            {
                if (now >= j.joinAt || (j.fromX == 0 && j.fromY == 0)) continue;
                long trip = LocalWorldService.Trip(j.fromX, j.fromY, rally.fromX, rally.fromY);
                var walk = new March
                {
                    fromX = j.fromX, fromY = j.fromY, toX = rally.fromX, toY = rally.fromY,
                    start = System.Math.Max(created, j.joinAt - trip), arrive = j.joinAt, back = j.joinAt,
                    heroes = j.team.Select(u => u.hero).ToList(), owner = j.name,
                };
                string key = "j" + j.name;
                live.Add(key);
                DrawMarch(key, walk, $"{j.name} · joining your rally", Ally, now);
            }
        }
        AnimateCreatures(now);
        string myTag = w.Player.tag ?? "";
        foreach (var m in w.OtherMarches)
        {
            if (m.fought && m.back <= now || Caravans.WalksAlong(m, now)) continue;
            if (rally != null && m.marchId == rally.rallyOf) continue;   // the rally I joined: my own march shows it
            if (!otherKeys.TryGetValue(m.marchId ?? "", out var key)) otherKeys[m.marchId ?? ""] = key = "o" + m.marchId;
            live.Add(key);
            bool ally = myTag != "" && m.ownerTag == myTag;
            if (m.hostile && warned.Add(key) && now < m.arrive)
                hud.Toast($"{m.owner} is marching on your castle! Arrives in {Clock(m.arrive - now)}");
            DrawMarch(key, m, null, m.hostile ? Hostile : ally ? Ally : Neutral, now);   // null: "[TAG] owner", built only when the label changes
        }
        DrawSiege(now);
        MoveCaravans(now);
        var scout = w.Scout;
        if (scout.Out && now < scout.back)
        {
            live.Add("hamsa");
            DrawScout(scout, now);
        }
        gone.Clear();
        foreach (var key in markers.Keys) if (!live.Contains(key)) gone.Add(key);
        foreach (var key in gone)
        {
            var mk = markers[key];
            Destroy(mk.marker.gameObject);
            Destroy(mk.path.gameObject);
            markers.Remove(key);
            labelSecond.Remove(key);
            if (key.Length > 1 && key[0] == 'o') otherKeys.Remove(key.Substring(1));
        }
    }

    /// <summary>The Hamsa flying to its target and back: no fight, it only looks (Idle art with a bob until it has a flying animation).</summary>
    void DrawScout(ScoutTrip t, long now)
    {
        markers.TryGetValue("hamsa", out var mk);
        Vector3 home = World.TileToWorld(t.fromX, t.fromY), target = World.TileToWorld(t.toX, t.toY);
        Vector3 over = target + (home - target).normalized * 1.0f;
        if (mk.marker == null)
        {
            var tr = Place("Hamsa", null, t.fromX, t.fromY, 1f, "", Color.white);
            var path = DottedPath("HamsaPath", home, over, 0.1f, new Color(1f, 1f, 1f, 0.8f));
            mk = (tr, path, tr.GetComponentInChildren<TMP_Text>(), MarchSquadView.Create(tr, new List<string> { "Hamsa" }));
            markers["hamsa"] = mk;
        }
        bool going = now < t.arrive;
        Vector3 at = going ? Vector3.Lerp(home, over, Progress(t.start, t.arrive, now)) : Vector3.Lerp(over, home, Progress(t.arrive, t.back, now));
        Vector3 toward = going ? over : home;
        float bob = 0.35f + Mathf.Sin(Time.time * 4f) * 0.08f;
        mk.marker.position = at;
        mk.label.transform.position = at + Vector3.down * 0.55f;
        mk.squad.Tick(at, toward.x < at.x, MarchSquadView.Mode.Wait, 29600, bob);
        mk.label.text = going ? $"Hamsa · scouting · {Clock(t.arrive - now)}" : $"Hamsa · coming back · {Clock(t.back - now)}";
    }

    Material dotMat;

    /// <summary>A fixed dotted line from a march's start to its end: drawn once, the squad walks along it.</summary>
    LineRenderer DottedPath(string name, Vector3 from, Vector3 to, float width, Color color)
    {
        if (dotMat == null)
        {
            // one round dot then a gap, tiled along the line (each tile is as long as the line is wide)
            var tex = new Texture2D(32, 16, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 32; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8f, 8f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(7f - d)));
                }
            tex.Apply();
            dotMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
        }
        var path = new GameObject(name).AddComponent<LineRenderer>();
        path.positionCount = 2;
        path.widthMultiplier = width;
        path.material = dotMat;
        path.textureMode = LineTextureMode.Tile;
        path.startColor = path.endColor = color;
        path.sortingOrder = 29000;
        path.SetPosition(0, from);
        path.SetPosition(1, to);
        return path;
    }

    /// <summary>Sends the Hamsa; says why not, or that it flew off.</summary>
    void StartScout(string targetId)
    {
        var err = World.Service.StartScout(targetId);
        if (err != null) { hud.Toast(err); return; }
        hamsaOut = true;
        var t = World.Service.Scout;
        hud.Toast($"Your Hamsa flew off to scout. The report comes to Mail in {Clock(t.back - System.DateTime.UtcNow.Ticks)}");
        if (openSite != null && hud.SiteCard != null && hud.SiteCard.Open) TickSiteCard(System.DateTime.UtcNow.Ticks);
    }

    /// <summary>"Hamsa is out · back in 0:07" while it flies (Scout buttons go grey); null when it is home.</summary>
    string ScoutBusy(long now)
    {
        var t = World.Service.Scout;
        return t.Out ? $"Hamsa is out · back in {Clock(System.Math.Max(0, t.back - now))}" : null;
    }

    /// <summary>The Hamsa was out at the last tick (to say when it is back).</summary>
    bool hamsaOut;

    /// <summary>Hostile marches already announced with a toast.</summary>
    readonly HashSet<string> warned = new HashSet<string>();
    static readonly Color Hostile = new Color(1f, 0.35f, 0.3f);

    /// <summary>One march: its heroes run to the target, fight there, and run home, with a path and a timer.</summary>
    void DrawMarch(string key, March m, string who, Color color, long now)
    {
        long fightTicks = System.TimeSpan.FromSeconds(FightSec).Ticks, dieTicks = System.TimeSpan.FromSeconds(DieSec).Ticks;
        markers.TryGetValue(key, out var mk);
        Vector3 home = Gate(m.fromX, m.fromY), target = World.TileToWorld(m.toX, m.toY);
        // a squad sent on from its camp set off there, but walks home to the castle
        Vector3 castle = m.owner == "" && m.returnTicks > 0 ? Gate(World.Service.Player.x, World.Service.Player.y) : home;
        // the squad stops in front of the target, not on top of it
        // it stops short of a foe or a site so it doesn't stand on it; camping on empty ground it stands on its own tile
        Vector3 stand = World.TryTile(m.target, out _) ? target : target + (home - target).normalized * 1.3f;
        if (mk.marker == null)
        {
            var t = Place($"March {key}", null, m.fromX, m.fromY, 1f, "", color);
            var path = DottedPath($"MarchPath {key}", home, stand, 0.14f, new Color(color.r, color.g, color.b, 0.85f));
            mk = (t, path, t.GetComponentInChildren<TMP_Text>(), MarchSquadView.Create(t, Leader(m)));
            markers[key] = mk;
        }
        Vector3 feet, toward;
        MarchSquadView.Mode mode;
        string clock = null;
        // the label's text is rebuilt a few times a second (the clock shows whole seconds), staggered across marches
        // (only on screen: the last frame's spot tells, a march moves a hair a frame)
        // and only when its clock's second has turned: its words are the same until then (150 marches made 6 KB of garbage a frame)
        long second = now / System.TimeSpan.TicksPerSecond;
        bool label = view.Contains(mk.marker.position)
            && (mk.label.text.Length == 0 || ((key.GetHashCode() & 0x7fffffff) + Time.frameCount) % LabelEvery == 0
                && (!labelSecond.TryGetValue(key, out long had) || had != second));
        if (label) labelSecond[key] = second;
        if (label && who == null) who = (m.ownerTag != "" ? $"[{m.ownerTag}] " : "") + m.owner;
        if (m.rally && now < m.start)
        {
            feet = home + (target - home).normalized * 1.8f;   // a gathering rally waits just outside the castle, clear of its name
            toward = target;
            mode = MarchSquadView.Mode.Wait;
            int squads = 1 + m.joined.Count(j => j.joinAt <= now);
            if (label) clock = $"Rally · {squads} squad{(squads == 1 ? "" : "s")} · sets off {Clock(m.start - now)}";
        }
        else if (now < m.arrive)
        {
            feet = Vector3.Lerp(home, stand, Progress(m.start, m.arrive, now));
            toward = target;
            mode = MarchSquadView.Mode.Run;
            if (label) clock = $"{who} · {Clock(m.arrive - now)}";
        }
        else if (!World.TryTile(m.target, out _) && !(TreasureHunt.IsSite(m.target) && World.Service.Site(m.target)?.camp == null) && (now < m.arrive + fightTicks + dieTicks || !m.fought))
        {
            // the fight is decided at arrival; this is its show (also while the server's answer is on the way)
            feet = stand;
            toward = target;
            // after the fight it stands and watches the foe fall
            mode = now < m.arrive + fightTicks || !m.fought ? MarchSquadView.Mode.Fight : MarchSquadView.Mode.Wait;
            if (label) clock = m.owner != "" ? $"{who} · Fighting!" : "Fighting!";
        }
        else if (now < m.HomeFrom)
        {
            // a squad holding a Neutral-Building slot: it stands there until the fight window ends or it's beaten
            feet = stand;
            toward = target;
            mode = TreasureHunt.IsSite(m.target) ? MarchSquadView.Mode.Dig : MarchSquadView.Mode.Wait;
            if (label) clock = m.owner != "" ? $"{who} · {World.Staying(m.target).ToLowerInvariant()}" : World.Endless(m) ? World.Staying(m.target) : $"{World.Staying(m.target)} · {Clock(m.HomeFrom - now)}";
        }
        else
        {
            feet = Vector3.Lerp(stand, castle, Progress(System.Math.Max(m.arrive + fightTicks + dieTicks, m.HomeFrom), m.back, now));
            toward = castle;
            mode = MarchSquadView.Mode.Run;
            if (label) clock = m.owner != "" ? $"{who} · going home" : $"Coming back · {Clock(m.back - now)}";
        }
        mk.marker.position = feet;
        if (!view.Contains(feet)) return;   // off screen: no animation or label work (picked up again when it comes into view)
        mk.label.transform.position = feet + Vector3.down * 0.55f;
        mk.squad.Tick(feet, toward.x < feet.x, mode, SquadOrder(feet));   // among the castles, trees and beasts by height (user)
        if (clock != null) mk.label.text = clock;
    }

    /// <summary>Frames between a march label's text updates.</summary>
    const int LabelEvery = 6;
    readonly Dictionary<string, long> labelSecond = new Dictionary<string, long>();   // the second each march's label was last written for

    /// <summary>0..1 of the way from tick a to tick b. Not Mathf.InverseLerp: a float can't tell ticks (~6e17) apart closer than hours.</summary>
    static float Progress(long a, long b, long now) => b <= a ? 1f : Mathf.Clamp01((float)((double)(now - a) / (b - a)));

    static void EnterTown() => SceneTransition.Load(GameScenes.Town);

    MailScreen mailScreen;
    QuestsScreen questsScreen;
    EventsScreen eventsScreen;
    DealsScreen dealsScreen;
    StoreScreen storeScreen;
    ChatScreen chatScreen;
    ProfileScreen profileScreen;
    PlayerNamePrompt namePrompt;

    void OnDestroy()
    {
        if (WorldPoller.OnMap == OnServerTick) WorldPoller.OnMap = null;
        mailScreen?.Dispose();
        questsScreen?.Dispose();
        eventsScreen?.Dispose();
        dealsScreen?.Dispose();
        storeScreen?.Dispose();
        chatScreen?.Dispose();
    }

    // ------------------------------------------------------------------ drawing

    /// <summary>Grass with a faint diamond grid, plus a dark edge where the server's land ends.</summary>
    void BuildGround(int size)
    {
        const int W = 128, H = 64;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        var px = new Color32[W * H];
        var rnd = new System.Random(7);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                // distance to the diamond's edge (|dx|/W + |dy|/H = 0.5 on the edge)
                float e = Mathf.Abs(x + 0.5f - W * 0.5f) / W + Mathf.Abs(y + 0.5f - H * 0.5f) / H;
                float n = (float)rnd.NextDouble() * 0.05f;
                var g = new Color(0.47f + n, 0.70f + n, 0.31f + n * 0.5f);
                if (Mathf.Abs(e - 0.5f) < 0.012f) g *= 0.88f;
                g.a = 1f;
                px[y * W + x] = g;
            }
        tex.SetPixels32(px);
        tex.Apply();
        // one quad whose texture repeats (a tiled sprite needs a vertex set per tile: too many for a 240-tile map)
        float w = size * 2f * World.HalfW + 8f, h = size * 2f * World.HalfH + 4f;
        float tilesX = w / (2f * World.HalfW), tilesY = h / (2f * World.HalfH);   // one texture = one diamond tile
        var mesh = new Mesh { name = "Ground" };
        mesh.vertices = new[] { new Vector3(-w / 2f, -h / 2f), new Vector3(w / 2f, -h / 2f), new Vector3(-w / 2f, h / 2f), new Vector3(w / 2f, h / 2f) };
        mesh.uv = new[] { Vector2.zero, new Vector2(tilesX, 0f), new Vector2(0f, tilesY), new Vector2(tilesX, tilesY) };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateBounds();
        var groundGo = new GameObject("Ground");
        groundGo.AddComponent<MeshFilter>().sharedMesh = mesh;
        var ground = groundGo.AddComponent<MeshRenderer>();
        ground.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
        ground.sortingOrder = -32000;
        groundGo.transform.position = World.TileToWorld((size - 1) * 0.5f, (size - 1) * 0.5f);

        var edge = new GameObject("MapEdge").AddComponent<LineRenderer>();
        edge.useWorldSpace = true;
        edge.loop = true;
        edge.positionCount = 4;
        edge.SetPositions(new[] { World.TileToWorld(-0.5f, -0.5f), World.TileToWorld(size - 0.5f, -0.5f), World.TileToWorld(size - 0.5f, size - 0.5f), World.TileToWorld(-0.5f, size - 0.5f) });
        edge.widthMultiplier = 0.25f;
        edge.material = new Material(Shader.Find("Sprites/Default"));
        edge.startColor = edge.endColor = new Color(0.25f, 0.18f, 0.1f, 0.8f);
        edge.sortingOrder = -31999;
    }

    /// <summary>A sprite standing on a tile, its width in world units, with a name tag under it. Lower tiles draw in front.</summary>
    /// <summary>Where a march leaves and comes home: a castle's front point (its art's bottom, as Place stands it), so the squad walks out of
    /// the gate in front of it, not out of its middle behind the walls (user); anywhere else the tile itself.</summary>
    Vector3 Gate(int x, int y) => World.TileToWorld(x, y) + (castleTiles.Contains(new Vector2Int(x, y)) ? Vector3.down * (World.HalfH * 0.6f + 0.05f) : Vector3.zero);
    readonly HashSet<Vector2Int> castleTiles = new HashSet<Vector2Int>();

    const float WideBase = 2.2f, Columns = 48;
    /// <summary>The wide pieces (castles, camps): layered against squads by their art's bottom outline (Bottom).</summary>
    readonly List<(Transform t, SpriteRenderer sr)> bases = new List<(Transform, SpriteRenderer)>();
    readonly Dictionary<Sprite, float[]> bottoms = new Dictionary<Sprite, float[]>();

    /// <summary>The lowest point of a sprite's outline (its tight mesh) in each of Columns columns across its width, in the sprite's own units:
    /// the front edge of a castle's base, whatever its shape or where its point is (the art isn't a centred diamond).</summary>
    float[] Bottom(Sprite s)
    {
        if (bottoms.TryGetValue(s, out var low)) return low;
        low = new float[(int)Columns];
        for (int i = 0; i < low.Length; i++) low[i] = float.MaxValue;
        var v = s.vertices;
        var tri = s.triangles;
        float x0 = s.bounds.min.x, w = Mathf.Max(0.0001f, s.bounds.size.x);
        void Edge(Vector2 a, Vector2 b)
        {
            if (a.x > b.x) (a, b) = (b, a);
            int from = Mathf.Clamp(Mathf.CeilToInt((a.x - x0) / w * (Columns - 1)), 0, low.Length - 1), to = Mathf.Clamp(Mathf.FloorToInt((b.x - x0) / w * (Columns - 1)), 0, low.Length - 1);
            for (int c = from; c <= to; c++)
            {
                float x = x0 + w * c / (Columns - 1);
                float y = b.x - a.x < 0.0001f ? Mathf.Min(a.y, b.y) : Mathf.Lerp(a.y, b.y, (x - a.x) / (b.x - a.x));
                if (y < low[c]) low[c] = y;
            }
        }
        for (int i = 0; i + 2 < tri.Length; i += 3) { Edge(v[tri[i]], v[tri[i + 1]]); Edge(v[tri[i + 1]], v[tri[i + 2]]); Edge(v[tri[i + 2]], v[tri[i]]); }
        for (int i = 0; i < low.Length; i++) if (low[i] == float.MaxValue) low[i] = s.bounds.min.y;   // shortcut: a column no edge crossed lies on the bounds' bottom
        bottoms[s] = low;
        return low;
    }

    /// <summary>A squad's layer: by its feet like everything else, but beside a wide piece by that piece's art (user: squads in front of a
    /// castle were drawn behind it). In front when its feet are below the art's bottom outline there, behind when above it and under its top.</summary>
    int SquadOrder(Vector3 feet)
    {
        for (int i = bases.Count - 1; i >= 0; i--)
        {
            var b = bases[i];
            if (b.t == null) { bases.RemoveAt(i); continue; }   // a castle moved or gone
            var at = b.t.position;
            if (Mathf.Abs(feet.x - at.x) > 5f || Mathf.Abs(feet.y - at.y) > 5f) continue;   // far from it: nothing else to look at (150 squads x 100 castles a frame)
            var s = b.sr.sprite;
            if (s == null) continue;
            float k = b.t.lossyScale.x;
            float lx = (feet.x - b.t.position.x) / k * (b.sr.flipX ? -1f : 1f);
            float c = (lx - s.bounds.min.x) / s.bounds.size.x * (Columns - 1);
            if (c < 0f || c > Columns - 1) continue;   // not beside it
            float top = b.t.position.y + s.bounds.max.y * k;
            float edge = b.t.position.y + Bottom(s)[Mathf.RoundToInt(c)] * k;   // its sprite now (a castle's look follows its Town Hall)
            if (feet.y > top || feet.y < edge - 0.6f) continue;   // well above or below it: the usual rule
            return feet.y < edge ? b.sr.sortingOrder + 10 : b.sr.sortingOrder - 10;   // room for the squad's own rows (MarchSquadView: slot offsets)
        }
        return MarchSquadView.ByFeet;
    }

    Transform Place(string name, Sprite sprite, float x, float y, float width, string label, Color labelColor, bool flip = false)
    {
        var go = new GameObject(name);
        var feet = World.TileToWorld(x, y);
        go.transform.position = feet;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.flipX = flip;
        if (sprite != null)
        {
            float k = width / Mathf.Max(0.01f, sprite.bounds.size.x);
            go.transform.localScale = new Vector3(k, k, 1f);
            // stand the sprite's bottom on the tile, whatever its pivot
            go.transform.position = feet + Vector3.up * (k * (sprite.bounds.extents.y - sprite.bounds.center.y) - World.HalfH * 0.6f);
        }
        sr.sortingOrder = Mathf.RoundToInt(-feet.y * 20f);
        // a wide piece (castle, camp): its art's bottom outline, so a squad beside it is layered by that edge, not by the tile's middle
        if (sprite != null && width >= WideBase) bases.Add((go.transform, sr));

        var t = new GameObject("Label").AddComponent<TextMeshPro>();
        t.transform.position = feet + Vector3.down * 0.55f;
        var theme = UiTheme.Instance;
        if (theme != null) { t.font = theme.titleFont; if (theme.titleMaterial != null) t.fontSharedMaterial = theme.titleMaterial; }
        t.text = label;
        t.fontSize = 3.2f;
        t.color = labelColor;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(8f, 1f);
        t.sortingOrder = 30000;
        t.transform.SetParent(go.transform, true);
        return go.transform;
    }

    /// <summary>A castle looks like its owner's Town Hall in their Town (a new look every 5 levels).</summary>
    Sprite CastleSprite(MapCastle c)
    {
        int level = c.isPlayer ? PlayerBuildings.Current.Level(Buildings.TownHall) : PlayerCardInfo.Of(c, World.Service).townHall;
        var look = TownBuildingArt.Instance != null ? TownBuildingArt.Instance.For(Buildings.TownHall, level) : null;
        return look != null && look.sprite != null ? look.sprite : castleSprite;
    }

    void Spawn(MapCastle c)
    {
        var me = World.Service.Player;
        bool ally = !c.isPlayer && !string.IsNullOrEmpty(c.tag) && c.tag == me.tag;
        string tag = string.IsNullOrEmpty(c.tag) ? "" : $"[{c.tag}] ";
        var t = Place("Castle_" + c.name, CastleSprite(c), c.x, c.y, c.isPlayer ? 3.4f : 2.8f, tag + c.name, c.isPlayer ? Mine : ally ? Ally : Other);
        if (!castleObjects.ContainsKey(c.id)) tappables.Add((() => new Vector2(c.x, c.y), 1.8f, () => OpenCastle(c), null));
        float width = c.isPlayer ? 3.4f : 2.8f;
        castleTiles.Add(new Vector2Int(c.x, c.y));   // shortcut: a moved castle's old tile stays in the set (a march from there starts at its foot)
        castleObjects[c.id] = new Standing { art = t.GetComponent<SpriteRenderer>(), width = width, baseDrop = width * 0.2f, at = new Vector2Int(c.x, c.y) };
    }

    static float BuildingWidth(BuildingSize size) => size switch { BuildingSize.Small => 2.2f, BuildingSize.Medium => 3f, BuildingSize.Big => 4f, _ => 5.6f };

    void Spawn(MapSite s)
    {
        switch (s.kind)
        {
            case SiteKind.Building:
                float width = BuildingWidth(s.size);
                var bt = Place(s.name, buildingSprites[(int)s.size], s.x, s.y, width, s.name, s.size == BuildingSize.Throne ? Gold : Neutral);
                var art = bt.GetComponent<SpriteRenderer>();
                buildingObjects[s.id] = new Standing { label = bt.GetComponentInChildren<TMP_Text>(), art = art, width = width, baseDrop = art.bounds.extents.y - width * 0.18f };
                tappables.Add((() => new Vector2(s.x, s.y), s.size == BuildingSize.Throne ? 3.5f : 2.2f, () => OpenBuilding(s), null));
                break;
            case SiteKind.CoinPoint:
                siteObjects[s.id] = Place(WorldRules.IsResource(s.look) ? "ResourcePoint" : "CoinPoint", PointSprite(s), s.x, s.y, 1.9f, $"Lv {s.level} {WorldRules.PointName(s)}", Gold).gameObject;
                tappables.Add((() => new Vector2(s.x, s.y), 1.2f, () => OpenCoinPoint(s), s));
                break;
            case SiteKind.Boss:
                var bossT = AddCreature(s, "Boss_", "", 1.6f);
                creatures[s.id].view.Tint(BeastTypes.BossOf(s.name).tint);
                bossLabels[s.id] = bossT.GetComponentInChildren<TMP_Text>();
                tappables.Add((() => new Vector2(s.x, s.y), 1.6f, () => OpenBoss(s), s));
                break;
            default:
                AddCreature(s, "Beast_", $"Lv {s.level} {s.name}", 1.2f);
                tappables.Add((() => new Vector2(s.x, s.y), 1.2f, () => OpenBeast(s), s));
                break;
        }
    }

    Transform AddCreature(MapSite s, string prefix, string label, float scale)
    {
        var root = Place(prefix + s.name, null, s.x, s.y, 1f, label, Other);
        var view = MarchSquadView.Create(root, new[] { s.look });
        view.transform.localScale = Vector3.one * scale;
        siteObjects[s.id] = root.gameObject;
        creatures[s.id] = new Creature { site = s, root = root, view = view, at = root.position };
        return root;
    }

    /// <summary>
    /// Every frame: each beast and boss idles where it stands; while a squad fights it, it attacks back (facing the squad);
    /// if it lost, it plays its Death for <see cref="DieSec"/>, then vanishes in a poof. Gone ones stay hidden until they respawn.
    /// </summary>
    void AnimateCreatures(long now)
    {
        var w = World.Service;
        long fightTicks = System.TimeSpan.FromSeconds(FightSec).Ticks, dieTicks = System.TimeSpan.FromSeconds(DieSec).Ticks;
        var fights = new Dictionary<string, March>();
        void Consider(March m)
        {
            if (m == null || string.IsNullOrEmpty(m.target) || now < m.arrive || (m.fought && now >= m.arrive + fightTicks + dieTicks)) return;
            if (!fights.TryGetValue(m.target, out var had) || had.arrive < m.arrive) fights[m.target] = m;
        }
        for (int i = 0; i < WorldRules.MaxSquads; i++) Consider(w.MarchOf(i));
        foreach (var m in w.OtherMarches) Consider(m);

        foreach (var c in creatures.Values)
        {
            var s = c.site;
            bool dead = s.Gone(now) || (s.kind == SiteKind.Boss && s.hp <= 0);
            fights.TryGetValue(s.id, out var f);
            var mode = MarchSquadView.Mode.Wait;
            bool faceLeft = true, show = !dead;
            if (f != null)
            {
                // where the fight happened: a killed boss has already moved to its next spot
                c.at = World.TileToWorld(f.toX, f.toY);
                faceLeft = World.TileToWorld(f.fromX, f.fromY).x < c.at.x;   // face the squad
                bool fighting = now < f.arrive + fightTicks || !f.fought;
                mode = fighting ? MarchSquadView.Mode.Fight : dead ? MarchSquadView.Mode.Die : MarchSquadView.Mode.Wait;
                show = true;
            }
            else c.at = World.TileToWorld(s.x, s.y);

            if (c.dying && !show && BattleFxLibrary.Instance != null)
            {
                // a puff of smoke where it fell
                BattleFx.Spawn(BattleFxLibrary.Instance.koDust, c.at + Vector3.up * 0.4f, 1.2f, 31000);
                BattleFx.Spawn(BattleFxLibrary.Instance.koMagicPoof, c.at + Vector3.up * 0.5f, 0.9f, 31001);
            }
            c.dying = show && mode == MarchSquadView.Mode.Die;
            if (show != c.shown) { c.shown = show; c.root.gameObject.SetActive(show); }
            if (!show) continue;
            c.root.position = c.at;
            c.view.Tick(c.at, faceLeft, mode, Mathf.RoundToInt(-c.at.y * 20f));
        }
    }

    /// <summary>The player's rally that hasn't fought yet, or null.</summary>
    March MyRally()
    {
        for (int i = 0; i < WorldRules.MaxSquads; i++)
        {
            var m = World.Service.MarchOf(i);
            if (m != null && m.rally && !m.fought) return m;
        }
        return null;
    }

    static string BossName(string id) => World.Service.Site(id) is MapSite b ? Invasion.Label(b) : "a boss";
    static string Squads(March m, long now) { int n = 1 + m.joined.Count(j => j.joinAt <= now); return $"{n} squad{(n == 1 ? "" : "s")}"; }

    /// <summary>An alliance member's rally that gathers and has room (on that boss; null = any), the one that sets off first.</summary>
    static March AllyRally(string boss, long now)
    {
        string tag = World.Service.Player.tag;
        return string.IsNullOrEmpty(tag) ? null : World.Service.OtherMarches.Where(m => m.rally && m.start > now && m.ownerTag == tag && !string.IsNullOrEmpty(m.marchId)
            && (boss == null || m.target == boss) && 1 + m.joined.Count(j => !j.bot) < RallyRules.MaxSquads).OrderBy(m => m.start).FirstOrDefault();
    }

    /// <summary>The rally pill under the coords: how many joined and when it sets off (it needs at least one ally to go).</summary>
    string RallyStatus(March m, long now)
    {
        if (m == null || now >= m.arrive) return null;
        string name = BossName(m.target);
        int joined = m.joined.Count(j => j.joinAt <= System.Math.Min(now, m.start));
        if (now >= m.start) return $"Rally on {name} · {1 + joined} squads\n<size=85%>Marching · arrives in {Clock(m.arrive - now)}</size>";
        string who = joined == 0 ? "Nobody joined yet · needs at least 1 ally" : $"You + {joined} {(joined == 1 ? "ally" : "allies")} joined";
        return $"Rally on {name} · {1 + joined} {(joined == 0 ? "squad" : "squads")}\n<size=85%>{who} · sets off in {Clock(m.start - now)}</size>";
    }

    // ------------------------------------------------------------------ taps and cards

    void OnTap(Vector3 worldPos)
    {
        var p = World.WorldToTile(worldPos);
        if (placing >= 0) { PickSpot(p); return; }
        if (ordering >= 0) { PickOrderTarget(p, World.WorldToTile(worldPos + Vector3.down * 0.8f)); return; }
        if (CampingAt(p) is { } camping) { OpenCamp(camping); return; }
        // a tap on the map closes the Find panel (and still opens what was tapped, e.g. the found beast)
        if (FindView != null && FindView.gameObject.activeSelf) CloseFind();
        // the art stands above its tile: a tap on a castle's roof is a tap on the castle, so also look a little lower
        var below = World.WorldToTile(worldPos + Vector3.down * 0.8f);
        (System.Func<Vector2> tile, float reach, System.Action open, MapSite site) best = default;
        float bestD = float.MaxValue;
        long now = System.DateTime.UtcNow.Ticks;
        foreach (var t in tappables)
        {
            if (t.site != null && t.site.Gone(now)) continue;
            var at = t.tile();
            float d = Mathf.Min(Vector2.Distance(at, p), Vector2.Distance(at, below));
            if (d <= t.reach && d < bestD) { best = t; bestD = d; }
        }
        if (best.open != null) best.open();
        else if (!hud.TileCardOpen && (hud.CardOpen || hud.SquadsOpen || hud.BuildingOpen)) { hud.HideCard(); hud.HideSquads(); hud.HideBuilding(); }   // the first tap beside a card closes it
        else OpenTile(p);
    }

    // ------------------------------------------------------------------ Honor shop and teleport

    /// <summary>The teleport item being used while the player picks a tile (-1 = not picking).</summary>
    int placing = -1;
    GameObject ghost;

    void OpenShop()
    {
        StopPlacing();
        var w = World.Service;
        hud.ShowShop(w.Honor.ToString("N0"));
        var cards = hud.ShopCards;
        for (int i = 0; i < cards.Length && i < HonorShop.Items.Length; i++)
        {
            int index = i;
            // an Honor price you can't pay yet is greyed (still tappable: buying then says why)
            var it = HonorShop.Items[i];
            bool cantAfford = it.honor > 0 && w.Honor < it.honor;
            cards[i].button.image.color = cantAfford ? new Color(0.55f, 0.55f, 0.55f, 0.75f) : Color.white;
            cards[i].button.onClick.RemoveAllListeners();
            cards[i].button.onClick.AddListener(() => BuyItem(index));
        }
    }

    async void BuyItem(int index)
    {
        var w = World.Service;
        var it = HonorShop.Items[index];
        if (it.kind == HonorShop.Kind.Teleport)
        {
            var why = w.CanTeleport();
            if (why != null) { hud.Toast(why); return; }
            hud.HideShop();
            placing = index;
            hud.ShowCard(CastleSprite(World.Service.Player), "Teleport", $"Pay {it.Price} when you confirm", "Tap an empty spot on the map for your castle.");
            return;
        }
        var got = new List<RewardItem>();
        if (!Begin()) return;
        var err = await w.BuyAsync(index, got);
        if (!End()) return;
        if (err != null) { hud.Toast(err); return; }
        hud.Refresh();
        OpenShop();   // new Honor total
        if (got.Count > 0) RewardsPopup.Show(canvasRoot, got, it.name, null);
        else hud.Toast($"Your castle is shielded for {Clock(w.Player.shieldUntil - System.DateTime.UtcNow.Ticks)}");
    }

    /// <summary>Teleport: shows a faded castle on the tapped tile and asks to confirm, or says why it can't go there.</summary>
    void PickSpot(Vector2 tile)
    {
        var w = World.Service;
        int x = Mathf.RoundToInt(tile.x), y = Mathf.RoundToInt(tile.y);
        if (ghost != null) Destroy(ghost);
        var why = w.CanPlace(x, y);
        if (why != null) { hud.Toast(why); return; }
        ghost = Place("TeleportGhost", CastleSprite(World.Service.Player), x, y, 2.6f, "", Mine).gameObject;
        ghost.GetComponent<SpriteRenderer>().color = new Color(1f, 1f, 1f, 0.55f);
        var it = HonorShop.Items[placing];
        hud.ShowCard(CastleSprite(World.Service.Player), "Move your castle here?", $"X {x} · Y {y} · {it.Price}", "Tap another spot to change it. Your shield stays up.", "Move", async () =>
        {
            if (!Begin()) return;
            var err = await w.TeleportToAsync(x, y, placing);
            if (!End()) return;
            if (err != null) { hud.Toast(err); return; }
            StopPlacing();
            hud.HideCard();
            hud.Refresh();
            mapCamera.LookAt(World.TileToWorld(x, y));
            hud.Toast($"Teleported to X {x} · Y {y}");
        });
    }

    void StopPlacing()
    {
        placing = -1;
        if (ghost != null) Destroy(ghost);
    }

    static string PlayerCastleStatus(MapCastle c, IWorldService w, long now)
    {
        if (c.Shielded(now)) return $"Shielded · {Clock(c.shieldUntil - now)}";
        if (c.BurnLeft(now) > 0) return $"Burning · {Clock(c.BurnLeft(now))}";
        foreach (var m in w.State.marches)
        {
            if (!m.fought && m.arrive > now && !string.IsNullOrEmpty(m.target) && m.target.StartsWith("c", StringComparison.Ordinal))
                return "Attacking";
        }
        return "Peaceful";
    }

    /// <summary>The castle whose card is open, so its status (shield or burning timer) ticks.</summary>
    MapCastle openCastle;

    void OpenCastle(MapCastle c)
    {
        openCastle = c;
        SelectBase(c.x, c.y, c.isPlayer ? 3.4f : 2.8f);
        var w = World.Service;
        long now = DateTime.UtcNow.Ticks;
        string tag = c.tag ?? "";
        string place = $"X {c.x} · Y {c.y}";
        string shareText = (string.IsNullOrEmpty(tag) ? c.name : $"{c.name} [{tag}]") + " · " + place;
        var card = new WorldMapHudView.CastleCard
        {
            name = c.name, tag = tag, coords = place,
            shareGlobal = () => { GameChat.SendWorld(shareText); hud.Toast("Shared in Global chat"); },
            shareAlliance = Alliance.Service.Mine != null
                ? () => { Alliance.Service.SendChat(shareText); hud.Toast("Shared in Alliance chat"); } : (Action)null,
        };
        if (c.isPlayer)
        {
            card.mine = true;
            card.level = PlayerXp.Level;
            card.profile = () => profileScreen.Open();
            card.avatar = PlayerAvatar.Current();
            card.power = PlayerPower.Total();
            card.honor = w.Honor;
            card.defencePoints = w.DefencePoints;
            (card.status, card.statusColor) = CastleStatus(c, w, now);
            card.actionLabel = "Enter Town";
            card.action = EnterTown;
            card.defenceLineup = () => EditLineup(WorldRules.CastleDefence);
            card.douseGems = w.DouseCost();
            card.douse = () => { hud.Toast(w.Douse() ?? "The fire is out"); hud.Refresh(); OpenCastle(c); };
            hud.ShowCastleCard(card);
            return;
        }
        card.avatar = GameCatalog.Instance.Hero(c.avatar);
        card.power = c.power;
        card.honor = c.honor >= 0 ? c.honor : WorldRules.BotHonor(c.power);
        card.defencePoints = -1;
        (card.status, card.statusColor) = CastleStatus(c, w, now);
        var info = PlayerCardInfo.Of(c, w);
        card.level = info.level;
        card.profile = () => OpenPlayerCard(c, info, card);
        if (!w.IsAlly(c))
        {
            card.scout = () => StartScout(c.id);
            if (!c.Shielded(now))
            {
                card.actionLabel = "Attack";
                card.action = () => OpenSquads(c.id, c.name);
            }
        }
        hud.ShowCastleCard(card);
    }

    /// <summary>The Player card of another castle (from its avatar on the castle card).</summary>
    void OpenPlayerCard(MapCastle c, PlayerCardInfo info, WorldMapHudView.CastleCard castle)
    {
        var person = new ChatPerson { id = c.id, name = c.name, hero = c.avatar, tag = c.tag ?? "" };
        var mine = Alliance.Service.Mine;
        bool canInvite = mine != null && Alliance.Service.MyRank != AllianceRank.Member && string.IsNullOrEmpty(c.tag);
        PlayerCardPopup.Open(canvasRoot, new PlayerCardPopup.Data
        {
            id = c.id, name = c.name, tag = c.tag, status = castle.status, statusColor = castle.statusColor,
            avatar = castle.avatar, power = castle.power, honor = castle.honor, info = info,
            message = GameChat.CanMessage(person.id) ? () => chatScreen.OpenPrivate(person) : (Action)null,   // online: real players only
            invite = canInvite && GameChat.CanMessage(person.id) ? () =>
            {
                GameChat.Open(person);
                GameChat.SendPrivate(person.id, $"Join my alliance {mine.name} [{mine.tag}]!");
                hud.Toast($"Invite sent to {c.name} in chat");
            } : (Action)null,
            scout = castle.scout,
            // the castle card's action is Attack for an unshielded enemy (else none)
            attack = castle.actionLabel == "Attack" ? castle.action : null,
        });
    }

    static (string, Color) CastleStatus(MapCastle c, IWorldService w, long now)
    {
        if (c.isPlayer) return StatusLook(PlayerCastleStatus(c, w, now));
        return StatusLook(c.Shielded(now) ? $"Shielded · {Clock(c.shieldUntil - now)}"
            : c.BurnLeft(now) > 0 ? $"Burning · {Clock(c.BurnLeft(now))}" : "Peaceful");
    }

    static (string, Color) StatusLook(string status) => (status,
        status.StartsWith("Shielded") ? new Color(0.18f, 0.5f, 0.82f)
        : status.StartsWith("Burning") ? new Color(0.88f, 0.27f, 0.23f)
        : status == "Attacking" ? new Color(0.96f, 0.65f, 0.14f)
        : new Color(0.24f, 0.6f, 0.16f));

    void EditLineup(int index)
    {
        World.EditingSquad = index;
        SceneTransition.Load(GameScenes.Lineup);
    }

    /// <summary>The Neutral-Building panel: owner, shield or lock, the 5 defence slots, Attack and Place my lineup.</summary>
    void OpenBuilding(MapSite s)
    {
        openBuilding = s;
        Select(s.x, s.y, BuildingWidth(s.size) * 1.45f, BuildingWidth(s.size) * 0.1f);   // temples fill their picture to its edges
        var w = World.Service;
        long now = System.DateTime.UtcNow.Ticks;
        string myTag = w.Player.tag ?? "";
        bool mine = !string.IsNullOrEmpty(myTag) && s.owner == myTag;
        var defenders = w.Defenders(s);
        string size = s.size == BuildingSize.Throne ? "The Throne" : $"{s.size} Neutral-Building";
        string held = string.IsNullOrEmpty(s.owner) ? "held by a bot garrison" : mine ? $"held by your alliance [{s.owner}]" : $"held by [{s.owner}]";
        bool fight = s.Locked(now);
        string state = s.Shielded(now) ? $" · Shielded {Clock(s.shieldUntil - now)}" : fight ? $" · Fight ends in {Clock(s.lockUntil - now)}" : "";
        string info = fight
            ? $"Now: {LocalWorldService.Count(s)}. Beat a lineup to take its slot, or take an empty one. Most lineups at the end wins; then everyone goes home."
            : $"Holder's alliance gets {BuildingRules.Buff(s.size)} and {RewardItem.Short(BuildingRules.IncomePerHour[(int)s.size])} coins an hour. "
              + (mine ? "Any member can place a lineup; Leader and Officers can remove others'." : "The first hit starts a 2 h fight. Most lineups at the end wins.");
        string attackWhy = string.IsNullOrEmpty(myTag) ? "Join an alliance to fight for Neutral-Buildings" : s.Shielded(now) ? "It's shielded" : null;
        bool canAttack = !mine || fight, canPlace = mine && !fight;

        hud.ShowBuilding(s.name, $"{size} · {held}{state}", info,
            canAttack ? () => { if (attackWhy != null) hud.Toast(attackWhy); else OpenSquads(s.id, s.name); } : null,
            w.DefendingAt == s.id ? "Edit my lineup" : "Place my lineup",
            canPlace ? async () =>
            {
                if (w.DefendingAt == s.id) { EditLineup(WorldRules.BuildingDefence); return; }
                if (!Begin()) return;
                var err = await w.DefendBuildingAsync(s.id);
                if (!End()) return;
                if (err == "EMPTY") { hud.Toast("Set up your Building Defence lineup first"); EditLineup(WorldRules.BuildingDefence); return; }
                hud.Toast(err ?? "Your lineup now defends " + s.name + ". You can hold one building lineup at a time.");
            } : null,
            !mine ? () => StartScout(s.id) : null);

        var rows = hud.BuildingRows;
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            int index = i;
            var d = i < defenders.Count ? defenders[i] : null;
            string side = d == null || string.IsNullOrEmpty(d.tag) ? "" : $"[{d.tag}] ";
            row.title.text = d == null ? "Empty slot" : side + (d.isPlayer ? $"{d.name} (you)" : d.name);
            row.power.text = d == null ? "" : $"Power {d.power:N0}";
            row.status.text = d == null ? "" : d.stationed ? "Holding" : fight ? "Defending" : "Ready";
            row.back.color = d != null && d.tag != myTag ? new Color(1f, 0.88f, 0.84f) : Color.white;   // other alliances' slots in red
            bool canRemove = d != null && w.CanRemove(s, i);
            row.remove.gameObject.SetActive(canRemove);
            row.remove.onClick.RemoveAllListeners();
            if (canRemove) row.remove.onClick.AddListener(async () =>
            {
                if (!Begin()) return;
                var err = await w.RemoveDefenderAsync(s.id, index);
                if (End() && err != null) hud.Toast(err);
            });
        }
    }

    void OpenCoinPoint(MapSite s) { SelectBase(s.x, s.y, 1.9f); hud.ShowSiteCard(SiteData(s)); }

    /// <summary>A coin point's picture, or a resource point's: the Town's Farm, Lumber Mill or Quarry art.</summary>
    Sprite PointSprite(MapSite s)
    {
        if (!WorldRules.IsResource(s.look)) return coinPointSprite;
        string building = s.look == "food" ? Buildings.Farm : s.look == "wood" ? Buildings.LumberMill : Buildings.Quarry;
        var art = TownBuildingArt.Instance != null ? TownBuildingArt.Instance.For(building, 1) : null;
        return art != null && art.sprite != null ? art.sprite : coinPointSprite;
    }

    /// <summary>The beast or rally boss whose card is open, so its HP and the Scout button stay current.</summary>
    MapSite openSite;

    /// <summary>A rally boss: shared HP and heal timer, power, what a kill pays, Scout, and Rally (or your rally's progress).</summary>
    void OpenBoss(MapSite s) { Select(s.x, s.y, 3.2f); hud.ShowSiteCard(SiteData(s)); }

    /// <summary>A beast: level, power, what a win pays, Scout and Attack.</summary>
    void OpenBeast(MapSite s) { Select(s.x, s.y, 2.5f); hud.ShowSiteCard(SiteData(s)); }

    SiteCardView.Data SiteData(MapSite s)
    {
        openSite = s;
        var w = World.Service;
        long now = System.DateTime.UtcNow.Ticks;
        bool boss = s.kind == SiteKind.Boss, point = s.kind == SiteKind.CoinPoint;
        string siteName = point ? WorldRules.PointName(s) : s.name;
        var def = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(s.look) : null;
        string place = $"X {s.x} · Y {s.y}";
        string label = boss ? $"T{s.level} {s.name}" : $"Lv {s.level} {siteName}";
        string shareText = $"{label} · {place}";
        var d = new SiteCardView.Data
        {
            picture = point ? PointSprite(s) : def != null ? def.PreviewSprite : null,
            name = siteName, coords = place,
            kind = boss ? "Rally boss" : point ? "Depot" : "Beast", kindColor = boss ? new Color(0.69f, 0.25f, 0.18f) : point ? new Color(0.72f, 0.48f, 0.1f) : new Color(0.31f, 0.56f, 0.23f),
            level = boss ? $"Tier {s.level}" : $"Lv {s.level}",
            power = LocalWorldService.EnemyPower(w.Enemies(s)),
            rewards = new List<SiteCardView.Reward>(),
            shareGlobal = () => { GameChat.SendWorld(shareText); hud.Toast("Shared in Global chat"); },
            shareAlliance = Alliance.Service.Mine != null ? () => { Alliance.Service.SendChat(shareText); hud.Toast("Shared in Alliance chat"); } : (Action)null,
            scout = () => StartScout(s.id),
            scoutBusy = ScoutBusy(now),
        };
        void Add(RewardKind k, string amount, string tag = null) => d.rewards.Add(new SiteCardView.Reward { kind = k, amount = amount, tag = tag });
        if (boss)
        {
            d.hp = s.maxHp > 0 ? (float)s.hp / s.maxHp : 0f;
            d.hpText = BossHpLine(s, now);
            var type = BeastTypes.BossOf(s.name);
            d.rewardsLabel = "Kill rewards, every squad";
            d.rewardsTag = type.twist;
            Add(RewardKind.Coins, RewardItem.Short(s.level * RallyRules.CoinsPerTier * type.coinFactor), type.coinFactor > 1 ? "x2" : null);
            Add(RewardKind.Gems, RewardItem.Short(s.level * RallyRules.GemsPerTier * type.gemFactor), type.gemFactor > 1 ? "x2" : null);
            Add(RewardKind.XpScroll, RewardItem.Short(s.level * RallyRules.XpPerTier), "each");
            Add(RewardKind.HeroShards, RewardItem.Short(s.level * RallyRules.ShardsPerTier * type.shardFactor), type.shardFactor > 1 ? "x2" : null);
            RallyAction(ref d, s, label, now);
        }
        else if (point)
        {
            d.rewardsLabel = "Win rewards";
            d.rewardsTag = "One fight, paid at once";
            bool res = WorldRules.IsResource(s.look);
            int pays = s.level * (res ? WorldRules.ResourcePerLevel(s.look) : WorldRules.CoinPointCoinsPerLevel);
            Add(!res ? RewardKind.Coins : s.look == "food" ? RewardKind.Food : s.look == "wood" ? RewardKind.Wood : RewardKind.Stone, RewardItem.Short(pays));
            if (Caravans.Load > 0f)
            {
                d.rewardsLabel = "You win, then a caravan brings more";
                d.rewardsTag = null;
                Add(d.rewards[0].kind, "+" + RewardItem.Short(Mathf.RoundToInt(pays * Caravans.Load)));
            }
            AddRaids(ref d);
            d.actionLabel = "Raid";
            d.action = () => { if (Caravans.RaidsLeft(World.Service.State) > 0) OpenSquads(s.id, label); else hud.Toast(Caravans.NoneLeft); };
        }
        else
        {
            var type = BeastTypes.BeastOf(s.name);
            d.rewardsLabel = "Win rewards";
            d.rewardsTag = type.twist;
            int shardsMin = 1 + s.level / 10 + type.shardBonus;
            Add(RewardKind.Coins, RewardItem.Short(Mathf.RoundToInt(s.level * WorldRules.BeastCoinsPerLevel * type.coinFactor)), type.coinFactor > 1f ? "x2" : null);
            Add(RewardKind.XpScroll, RewardItem.Short(s.level * WorldRules.BeastXpPerLevel), "each");
            Add(RewardKind.HeroShards, $"{shardsMin}-{shardsMin + 1}", type.shardBonus > 0 ? $"+{type.shardBonus}" : null);
            if (type.foodPerLevel > 0) Add(RewardKind.Food, RewardItem.Short(s.level * type.foodPerLevel));
            else Add(RewardKind.Gems, "5-10", $"{Mathf.RoundToInt(type.gemChance * 100f)}%");
            d.actionLabel = "Attack";
            d.action = () => OpenSquads(s.id, label);
        }
        return d;
    }

    static string BossHpLine(MapSite s, long now) => $"HP {s.hp:N0} / {s.maxHp:N0}";

    /// <summary>Keeps an open beast/boss card current (boss HP and heal timer, Scout greyed while the Hamsa is out).</summary>
    void TickSiteCard(long now)
    {
        var card = hud.SiteCard;
        if (card == null || !card.Open || openSite == null) { openSite = null; return; }
        var s = openSite;
        if (s.kind == SiteKind.Dig && DigState(s) != shownDig) { hud.ShowSiteCard(DigData(s)); return; }   // scouted, or somebody digs now
        if (Caravans.Find(s.id) is { } c)
        {
            if (CaravanState(c) != shownCaravan) { hud.ShowSiteCard(CaravanData(c)); return; }   // a guard came or left
            card.level.text = HomeIn(c, now);
            card.coords.text = $"X {s.x} · Y {s.y}";
            return;
        }
        if (s.kind == SiteKind.CoinPoint && Caravans.PerDay > 0) card.SetRaids(Caravans.RaidsLeft(World.Service.State), Caravans.PerDay, RaidsNote());
        card.SetLive(s.maxHp > 0 ? (float)s.hp / s.maxHp : 0f, s.NeedsRally ? BossHpLine(s, now) : null, ScoutBusy(now), () => StartScout(s.id));
    }
}
